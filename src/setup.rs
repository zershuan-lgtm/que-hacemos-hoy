//! Instalar, abrir con Windows, no abrirse dos veces y lo que queda de versiones anteriores.
use crate::app::App;
use crate::data::{dir, set_dir};
use crate::lang::t;
use crate::win::message;
use crate::{updater, wide};
use std::cell::RefCell;
use std::io::{Error, ErrorKind};
use std::os::windows::ffi::{OsStrExt, OsStringExt};
use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;
use windows::core::*;
use windows::Win32::Foundation::*;
use windows::Win32::Storage::FileSystem::*;
use windows::Win32::System::Com::*;
use windows::Win32::System::Diagnostics::ToolHelp::*;
use windows::Win32::System::Registry::*;
use windows::Win32::System::Threading::*;
use windows::Win32::UI::Shell::*;

const NAME: &str = "Enfoca";
const RUN: &str = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
const APPROVED: &str = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";
// Hasta la 3.6.1 la app se llamaba "¿Qué hacemos hoy?".
const OLD: &str = "QueHacemosHoy";
const OLD_EXE: &str = "Que hacemos hoy.exe";

/// --datos: otra carpeta de datos; --datos-antes: la de la versión con el nombre viejo; --destino: instalar en otra carpeta. Para pruebas.
#[derive(Default, Clone)]
struct Opt { own: bool, before: Option<PathBuf>, dest: Option<PathBuf> }
thread_local! { static OPT: RefCell<Opt> = RefCell::new(Opt::default()); static LOCKS: RefCell<Vec<HANDLE>> = const { RefCell::new(vec![]) }; }
fn opt() -> Opt { OPT.with(|o| o.borrow().clone()) }
fn env(k: &str) -> PathBuf { PathBuf::from(std::env::var_os(k).unwrap_or_default()) }
fn exe() -> PathBuf { std::env::current_exe().unwrap_or_default() }
fn same(a: &Path, b: &Path) -> bool { a.to_string_lossy().to_lowercase() == b.to_string_lossy().to_lowercase() }
fn home() -> PathBuf { opt().dest.unwrap_or_else(|| env("LOCALAPPDATA").join("Programs").join(NAME)) }
fn old_home() -> PathBuf { opt().dest.map_or_else(|| env("LOCALAPPDATA").join("Programs"), |d| d).join(OLD) }
fn installed() -> PathBuf { home().join("Enfoca.exe") }
fn old_exe() -> PathBuf { old_home().join(OLD_EXE) }
fn wpath(p: &Path) -> Vec<u16> { p.as_os_str().encode_wide().chain(Some(0)).collect() }
pub fn log(s: &str) {
    use std::io::Write;
    let f = dir().join("errores.log");
    if std::fs::metadata(&f).is_ok_and(|m| m.len() > 500_000) { let _ = std::fs::remove_file(&f); }
    if let Ok(mut f) = std::fs::OpenOptions::new().create(true).append(true).open(f) { let n = crate::time::now(); let _ = writeln!(f, "{} {} {s}", n.key(), n.hm()); }
}

// ---------- Datos de un ejecutable ----------
fn info<T>(f: &Path, q: &dyn Fn(&[u8]) -> Option<T>) -> Option<T> {
    unsafe {
        let p = wpath(f);
        let n = GetFileVersionInfoSizeW(PCWSTR(p.as_ptr()), None);
        if n == 0 { return None; }
        let mut b = vec![0u8; n as usize];
        GetFileVersionInfoW(PCWSTR(p.as_ptr()), 0, n, b.as_mut_ptr() as _).ok()?;
        q(&b)
    }
}
fn value(b: &[u8], k: &str) -> Option<(*const u8, u32)> { unsafe { let (mut p, mut n) = (std::ptr::null_mut(), 0); VerQueryValueW(b.as_ptr() as _, PCWSTR(wide(k).as_ptr()), &mut p, &mut n).as_bool().then_some((p as *const u8, n)).filter(|x| x.1 > 0) } }
pub fn file_info(f: &Path, k: &str) -> Option<String> {
    info(f, &|b| unsafe {
        let (l, _) = value(b, "\\VarFileInfo\\Translation")?;
        let l = std::slice::from_raw_parts(l as *const u16, 2);
        let (s, n) = value(b, &format!("\\StringFileInfo\\{:04x}{:04x}\\{k}", l[0], l[1]))?;
        Some(String::from_utf16_lossy(std::slice::from_raw_parts(s as *const u16, n as usize)).trim_end_matches('\0').to_string())
    })
}
pub fn file_version(f: &Path) -> Option<String> { info(f, &|b| unsafe { let (p, _) = value(b, "\\")?; let v = &*(p as *const VS_FIXEDFILEINFO); Some(format!("{}.{}.{}.{}", v.dwFileVersionMS >> 16, v.dwFileVersionMS & 0xFFFF, v.dwFileVersionLS >> 16, v.dwFileVersionLS & 0xFFFF)) }) }

// ---------- Una sola abierta ----------
/// El mismo número que calculaba la versión anterior, para verse entre las dos.
pub fn hash(s: &str) -> i32 {
    let u: Vec<u16> = s.encode_utf16().collect();
    let (mut a, mut b) = (5381i32, 5381i32);
    for p in u.chunks(2) { a = (a << 5).wrapping_add(a) ^ p[0] as i32; if let Some(q) = p.get(1) { b = (b << 5).wrapping_add(b) ^ *q as i32; } }
    a.wrapping_add(b.wrapping_mul(1566083941))
}
fn old_data() -> PathBuf { let o = opt(); o.before.unwrap_or_else(|| env("APPDATA").join(OLD)) }
fn take(ms: u32) -> bool {
    let o = opt();
    LOCKS.with(|l| unsafe {
        let mut l = l.borrow_mut();
        if l.is_empty() {
            let m = |n: &str, d: &Path| CreateMutexW(None, false, PCWSTR(wide(&format!("{n}-{}", hash(&d.to_string_lossy().to_lowercase()))).as_ptr())).unwrap_or_default();
            *l = vec![m(NAME, &dir()), m(OLD, &if o.own && o.before.is_none() { dir() } else { old_data() })];
        }
        for (i, m) in l.iter().enumerate() {
            let r = WaitForSingleObject(*m, ms);
            if r != WAIT_OBJECT_0 && r != WAIT_ABANDONED { for m in &l[..i] { let _ = ReleaseMutex(*m); } return false; }
        }
        true
    })
}
fn free() { LOCKS.with(|l| for m in l.borrow().iter() { unsafe { let _ = ReleaseMutex(*m); } }); }
fn start(f: &Path, args: &[String]) -> std::io::Result<()> { Command::new(f).args(args).spawn().map(|_| ()) }
/// Los mismos argumentos con los que se abrió esta, para la que sigue.
fn again() -> Vec<String> { std::iter::once("--instalada".to_string()).chain(std::env::args().skip(1).filter(|a| a != "--instalada")).collect() }

/// Falso: no hay que seguir abriendo.
pub fn begin() -> bool {
    let args: Vec<String> = std::env::args().collect();
    OPT.with(|o| { let o = &mut *o.borrow_mut(); for p in args.windows(2) { match p[0].as_str() { "--datos" => { set_dir((&p[1]).into()); o.own = true; } "--datos-antes" => o.before = Some((&p[1]).into()), "--destino" => o.dest = Some((&p[1]).into()), _ => {} } } });
    crate::lang::peek(&dir());
    // Tras instalar, la versión nueva espera a que cierre la anterior.
    if !take(if args.iter().any(|a| a == "--instalada") { 8000 } else { 0 }) { upgrade(); return false; }
    move_data();
    crate::lang::peek(&dir());
    // La actualización deja el programa nuevo en la carpeta del nombre anterior: se muda a la suya. Si no puede, sigue desde ahí.
    if same(&exe(), &old_exe()) {
        let r = std::fs::create_dir_all(home()).and_then(|_| std::fs::copy(exe(), installed())).and_then(|_| { free(); start(&installed(), &again()).inspect_err(|_| { take(5000); }) });
        match r { Ok(()) => return false, Err(e) => log(&e.to_string()) }
    }
    true
}
/// Abrieron una copia nueva con otra andando: ofrece reemplazarla.
/// Con otros datos y sin destino: no instala, no reemplaza y no toca el inicio de Windows.
fn trial() -> bool { let o = opt(); o.own && o.dest.is_none() }
fn upgrade() {
    if trial() { return; }
    let l: Vec<(u32, PathBuf)> = running().into_iter().filter(|p| p.0 != std::process::id() && (opt().dest.is_none() || same(&p.1, &installed()) || same(&p.1, &old_exe()))).collect();
    if l.is_empty() || l.iter().any(|p| same(&p.1, &exe())) { return; }
    if !message(t("Hay otra versión abierta. ¿Reemplazarla por esta?\n\nTus tareas, tu calendario y tus ajustes se conservan.", "Another version is open. Replace it with this one?\n\nYour tasks, calendar and settings are kept."), true) { return; }
    let there = l.iter().any(|p| same(&p.1, &installed()) || same(&p.1, &old_exe()));
    for p in &l { unsafe { if let Ok(h) = OpenProcess(PROCESS_TERMINATE | PROCESS_SYNCHRONIZE, false, p.0) { let _ = TerminateProcess(h, 0); WaitForSingleObject(h, 5000); let _ = CloseHandle(h); } } }
    take(5000);
    let to = if there { installed() } else { exe() };
    let r = (|| { if there { std::fs::create_dir_all(home())?; std::fs::copy(exe(), &to)?; } free(); start(&to, &again()) })();
    if let Err(e) = r { log(&e.to_string()); message(&format!("{}{e}", t("No se pudo reemplazar: ", "Couldn't replace it: ")), false); }
}
fn running() -> Vec<(u32, PathBuf)> {
    let mut l = vec![];
    unsafe {
        let Ok(s) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) else { return l };
        let mut e = PROCESSENTRY32W { dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32, ..Default::default() };
        let mut more = Process32FirstW(s, &mut e).is_ok();
        while more {
            let n = String::from_utf16_lossy(&e.szExeFile).split('\0').next().unwrap_or("").to_lowercase();
            if n == "enfoca.exe" || n == OLD_EXE.to_lowercase() { let p = crate::watch::path_of(e.th32ProcessID); if !p.is_empty() { l.push((e.th32ProcessID, p.into())); } }
            more = Process32NextW(s, &mut e).is_ok();
        }
        let _ = CloseHandle(s);
    }
    l
}
/// Con la app cerrada. Si no se puede mover, se usan donde están y se prueba al abrir otra vez.
fn move_data() {
    let o = opt();
    if o.own && o.before.is_none() { return; }
    let (from, to) = (old_data(), dir());
    let ready = || to.join("datos.json").exists();
    if !from.is_dir() || ready() { return; }
    for i in 0.. {
        let r = (|| -> std::io::Result<()> {
            if !to.exists() { if let Some(p) = to.parent() { std::fs::create_dir_all(p)?; } return std::fs::rename(&from, &to); }
            // Ya había una carpeta sin tareas: se juntan, y datos.json va al final para poder retomar si se corta.
            let mut l: Vec<PathBuf> = std::fs::read_dir(&from)?.filter_map(|e| e.ok().map(|e| e.path())).collect();
            l.sort_by_key(|f| f.file_name().is_some_and(|n| n == "datos.json"));
            for f in l { let mut t = to.join(f.file_name().ok_or(ErrorKind::NotFound)?); if t.exists() { let mut s = t.into_os_string(); s.push(".anterior"); t = s.into(); } std::fs::rename(&f, t)?; }
            std::fs::remove_dir(&from)
        })();
        match r {
            Ok(()) => return,
            Err(_) if ready() => return,
            Err(_) if i < 20 => std::thread::sleep(std::time::Duration::from_millis(100)),
            Err(e) => { set_dir(from); log(&e.to_string()); return; }
        }
    }
}

// ---------- Abrir con Windows ----------
fn reg_get(k: &str, n: &str) -> Option<(u32, Vec<u8>)> {
    unsafe {
        let (k, v, mut len, mut ty) = (wide(k), wide(n), 0u32, REG_VALUE_TYPE(0));
        RegGetValueW(HKEY_CURRENT_USER, PCWSTR(k.as_ptr()), PCWSTR(v.as_ptr()), RRF_RT_ANY, Some(&mut ty), None, Some(&mut len)).ok().ok()?;
        let mut b = vec![0u8; len as usize];
        RegGetValueW(HKEY_CURRENT_USER, PCWSTR(k.as_ptr()), PCWSTR(v.as_ptr()), RRF_RT_ANY, None, Some(b.as_mut_ptr() as _), Some(&mut len)).ok().ok()?;
        b.truncate(len as usize);
        Some((ty.0, b))
    }
}
fn reg_set(k: &str, n: &str, ty: u32, v: &[u8]) { unsafe { let _ = RegSetKeyValueW(HKEY_CURRENT_USER, PCWSTR(wide(k).as_ptr()), PCWSTR(wide(n).as_ptr()), ty, Some(v.as_ptr() as _), v.len() as u32); } }
fn reg_del(k: &str, n: &str) { unsafe { let _ = RegDeleteKeyValueW(HKEY_CURRENT_USER, PCWSTR(wide(k).as_ptr()), PCWSTR(wide(n).as_ptr())); } }
pub fn auto_run() -> bool { reg_get(RUN, NAME).is_some() }
pub fn set_auto_run(on: bool) { if trial() { return; }
    if !on { return reg_del(RUN, NAME); }
    let f = if installed().exists() { installed() } else { exe() };
    let s: Vec<u8> = wide(&format!("\"{}\"", f.display())).iter().flat_map(|c| c.to_le_bytes()).collect();
    reg_set(RUN, NAME, REG_SZ.0, &s);
}
/// Ya abierta: acomoda accesos y limpia lo anterior.
pub fn opened(a: &mut App) {
    let o = opt();
    a.installable = !trial() && !same(&exe(), &installed());
    if a.installable {
        let mine = if installed().exists() { installed() } else { old_exe() };
        let n = |s: &str| s.split('.').filter_map(|x| x.parse().ok()).collect::<Vec<u32>>();
        if file_version(&mine).is_some_and(|v| n(&v) < n(&format!("{}.0", updater::MINE))) {
            use crate::brain::{Act, Kind, Notice};
            a.b.show(Notice::new("version", t("Versión nueva", "New version"), t("Se puede actualizar la que está instalada. Tus datos se conservan.", "The installed one can be updated. Your data is kept.")).kind(Kind::Timer).level(1).add(t("Actualizar", "Update"), Act::Install).add(t("Ahora no", "Not now"), Act::Ok));
        }
    }
    if o.dest.is_none() && !o.own {
        if reg_get(RUN, OLD).is_some() {
            set_auto_run(true);
            reg_del(RUN, OLD);
            // Con la elección del Administrador de tareas incluida.
            if let Some((ty, v)) = reg_get(APPROVED, OLD) { reg_set(APPROVED, NAME, ty, &v); reg_del(APPROVED, OLD); }
        }
        if auto_run() { set_auto_run(true); } // refresca la ruta si se movió el programa
    }
    a.after(3000, |_| { updater::clean(&exe()); tidy(); });
}

// ---------- Accesos directos ----------
fn folder(id: &GUID) -> Option<PathBuf> { unsafe { let p = SHGetKnownFolderPath(id, KF_FLAG_DEFAULT, None).ok()?; let s = std::ffi::OsString::from_wide(p.as_wide()); CoTaskMemFree(Some(p.0 as _)); Some(s.into()) } }
fn link(lnk: &Path, to: &Path) -> Result<()> {
    unsafe {
        let l: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)?;
        let f: IPersistFile = l.cast()?;
        let w = wpath(lnk);
        if lnk.exists() { let _ = f.Load(PCWSTR(w.as_ptr()), STGM_READWRITE); }
        l.SetPath(PCWSTR(wpath(to).as_ptr()))?;
        if let Some(d) = to.parent() { l.SetWorkingDirectory(PCWSTR(wpath(d).as_ptr()))?; }
        f.Save(PCWSTR(w.as_ptr()), true)
    }
}
fn target(lnk: &Path) -> Option<PathBuf> {
    unsafe {
        let l: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER).ok()?;
        l.cast::<IPersistFile>().ok()?.Load(PCWSTR(wpath(lnk).as_ptr()), STGM_READ).ok()?;
        let mut b = [0u16; 1024];
        l.GetPath(&mut b, std::ptr::null_mut(), 0).ok()?;
        Some(String::from_utf16_lossy(&b[..b.iter().position(|c| *c == 0)?]).into())
    }
}
/// Ya en su carpeta: pasa los accesos directos al nombre nuevo y borra el programa anterior, no los datos.
fn tidy() {
    if !same(&exe(), &installed()) || !old_exe().exists() { return; }
    if opt().dest.is_none() {
        // Los anclados a la barra de tareas conservan su archivo: si no, Windows los suelta.
        let bar = env("APPDATA").join("Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar");
        for (d, keep) in [(folder(&FOLDERID_Desktop), false), (folder(&FOLDERID_Programs), false), (Some(bar), true)] {
            for f in d.and_then(|d| std::fs::read_dir(d).ok()).into_iter().flatten().filter_map(|e| e.ok().map(|e| e.path())).filter(|f| f.extension().is_some_and(|e| e.eq_ignore_ascii_case("lnk"))) {
                if !target(&f).is_some_and(|t| same(&t, &old_exe())) { continue; }
                if keep || f.file_name().is_none_or(|n| !n.eq_ignore_ascii_case("Que hacemos hoy.lnk")) { let _ = link(&f, &installed()); } else if link(&f.with_file_name("Enfoca.lnk"), &installed()).is_ok() { let _ = std::fs::remove_file(&f); }
            }
        }
    }
    let _ = std::fs::remove_file(old_exe());
    let _ = std::fs::remove_file(old_home().join(format!("{OLD_EXE}.viejo")));
    let _ = std::fs::remove_dir(old_home()); // solo si quedó vacía
}
pub fn install(a: &mut App) {
    if trial() { return; }
    let r = (|| -> std::io::Result<()> {
        std::fs::create_dir_all(home())?;
        std::fs::copy(exe(), installed())?;
        if opt().dest.is_none() {
            for d in [&FOLDERID_Desktop, &FOLDERID_Programs] { if let Some(d) = folder(d) { link(&d.join("Enfoca.lnk"), &installed()).map_err(Error::other)?; } }
            if auto_run() { set_auto_run(true); }
        }
        start(&installed(), &again())
    })();
    match r { Ok(()) => a.quit = true, Err(e) => { log(&e.to_string()); let s = format!("{}{e}", t("No se pudo instalar: ", "Couldn't install it: ")); a.modal = Some(Box::new(move || { message(&s, false); Box::new(|_| ()) })); } }
}
pub fn restart(a: &mut App) { let _ = Command::new(exe()).args(again()).creation_flags(0).spawn(); a.quit = true; }

#[cfg(test)]
mod tests {
    #[test]
    fn mismo_cerrojo_que_antes() { assert_eq!((super::hash("abc"), super::hash("hola mundo")), (1099313834, -1837545133)); }
}
