//! Busca la última versión publicada en GitHub, comprueba que llegó entera y reemplaza el programa.
use crate::app::{section, App};
use crate::el::*;
use crate::json::J;
use crate::lang::{self, t};
use crate::net::{self, Fail};
use crate::setup;
use crate::theme::C;
use std::path::Path;
use std::sync::mpsc::{channel, Receiver, Sender};
use windows::Win32::Security::Cryptography::*;

const API: &str = "https://api.github.com/repos/zershuan-lgtm/enfoca/releases/latest";
const FROM: &str = "https://github.com/zershuan-lgtm/enfoca/releases/download/";
pub const MINE: &str = env!("CARGO_PKG_VERSION");

#[derive(Clone, PartialEq, Debug)]
pub struct Release { pub v: String, pub notes: String, url: String, sha: String }
enum News { Found(Result<Option<Release>, String>), Part(f64), Done(Result<(), String>) }
#[derive(Default)]
pub struct State { msg: String, found: Option<Release>, rx: Option<Receiver<News>> }

pub fn number(v: &str) -> Option<[u32; 3]> { let l: Option<Vec<u32>> = v.trim_start_matches('v').split('.').map(|x| x.parse().ok()).collect(); l?.try_into().ok() }
/// None si ya tienes la última.
pub fn read(s: &str, mine: &str) -> Result<Option<Release>, String> {
    let bad = || t("La respuesta de GitHub no se pudo leer. Prueba más tarde.", "GitHub's response couldn't be read. Try again later.").to_string();
    let j = J::parse(s).ok_or_else(bad)?;
    let tag = j.str("tag_name").ok_or_else(bad)?;
    let v = number(tag).ok_or_else(|| t("La versión publicada no se pudo leer.", "The published version couldn't be read.").to_string())?;
    if Some(v) <= number(mine) { return Ok(None); }
    let name = format!("{}.{}.{}", v[0], v[1], v[2]);
    let Some(J::Arr(l)) = j.get("assets") else { return Err(bad()) };
    let a = l.iter().find(|a| a.str("name").is_some_and(|n| n.to_lowercase().ends_with(".exe")));
    match a.and_then(|a| a.str("browser_download_url").zip(a.str("digest"))).filter(|(u, _)| u.starts_with(FROM)).and_then(|(u, d)| Some((u, d.strip_prefix("sha256:")?))) {
        Some((u, d)) => Ok(Some(Release { v: name, notes: j.str("body").unwrap_or("").trim().replace("### ", "").replace('\r', ""), url: u.into(), sha: d.into() })),
        None => Err(format!("{}{name}{}", t("La versión ", "Version "), t(" todavía no está lista para descargar.", " isn't ready to download yet."))),
    }
}
fn check_() -> Result<Option<Release>, String> {
    let s = net::text(API, 4 << 20).map_err(|e| match e {
        Fail::Code(404) => t("Todavía no hay versiones públicas para descargar.", "No public versions to download yet."),
        Fail::Code(403 | 429) => t("GitHub limitó las consultas por un rato. Prueba más tarde.", "GitHub is limiting requests for a while. Try again later."),
        _ => t("Sin conexión con GitHub. Revisa tu internet y prueba de nuevo.", "Can't reach GitHub. Check your internet and try again."),
    }.to_string())?;
    read(&s, MINE)
}
fn sha256(d: &[u8]) -> Option<String> { let mut h = [0u8; 32]; unsafe { BCryptHash(BCRYPT_SHA256_ALG_HANDLE, None, d, &mut h) }.is_ok().then(|| h.iter().map(|b| format!("{b:02x}")).collect()) }
fn with_ext(exe: &Path, e: &str) -> std::path::PathBuf { let mut s = exe.as_os_str().to_owned(); s.push(e); s.into() }
fn fetch(r: &Release, exe: &Path, tell: &Sender<News>) -> Result<(), String> {
    let d = net::get_with(&r.url, 60 << 20, &mut |p| { let _ = tell.send(News::Part(p)); crate::wake(); }).map_err(|_| t("Se cortó la descarga. Prueba de nuevo.", "The download was interrupted. Try again.").to_string())?;
    if !sha256(&d).is_some_and(|s| s.eq_ignore_ascii_case(&r.sha)) { return Err(t("La descarga no coincide con la versión publicada y no se instaló.", "The download doesn't match the published version and wasn't installed.").into()); }
    swap(&d, &r.v, exe)
}
fn swap(d: &[u8], v: &str, exe: &Path) -> Result<(), String> {
    let no = |e: std::io::Error| format!("{}{e}", t("No se pudo instalar: ", "Couldn't install it: "));
    let (tmp, old) = (with_ext(exe, ".nuevo"), with_ext(exe, ".viejo"));
    let r = (|| {
        std::fs::write(&tmp, d).map_err(no)?;
        if setup::file_version(&tmp).is_none_or(|f| f != format!("{v}.0")) { return Err(format!("{}{v}.", t("El archivo descargado no es la versión ", "The downloaded file isn't version "))); }
        // Windows deja renombrar un programa abierto; si algo falla, vuelve el que estaba.
        let _ = std::fs::remove_file(&old);
        std::fs::rename(exe, &old).map_err(no)?;
        std::fs::rename(&tmp, exe).map_err(|e| { let _ = std::fs::rename(&old, exe); no(e) })
    })();
    let _ = std::fs::remove_file(&tmp);
    r
}
pub fn clean(exe: &Path) { let _ = std::fs::remove_file(with_ext(exe, ".viejo")); }

/// Primero busca; con una versión encontrada, la instala.
pub fn act(a: &mut App) {
    if a.up.rx.is_some() { return; }
    let (tx, rx) = channel();
    a.up.rx = Some(rx);
    match a.up.found.clone() {
        None => { a.up.msg = t("Buscando...", "Searching...").into(); std::thread::spawn(move || { let _ = tx.send(News::Found(check_())); crate::wake(); }); }
        Some(r) => { a.up.msg = t("Descargando...", "Downloading...").into(); std::thread::spawn(move || { let d = std::env::current_exe().map_err(|e| e.to_string()).and_then(|e| fetch(&r, &e, &tx)); let _ = tx.send(News::Done(d)); crate::wake(); }); }
    }
}
pub fn check(a: &mut App) { if a.up.found.is_none() { act(a); } }
pub fn poll(a: &mut App) {
    while let Some(n) = a.up.rx.as_ref().and_then(|r| r.try_recv().ok()) {
        a.stale = true;
        match n {
            News::Part(p) => a.up.msg = if p < 1.0 { format!("{}{}", t("Descargando: ", "Downloading: "), lang::pct((p * 100.0).floor())) } else { t("Instalando...", "Installing...").into() },
            News::Found(r) => { a.up.rx = None; match r {
                Ok(None) => a.up.msg = format!("{}{MINE}.", t("Ya tienes la última versión: ", "You have the latest version: ")),
                Ok(Some(r)) => { a.up.msg = format!("{}{}.", t("Hay una versión nueva: ", "New version available: "), r.v); a.up.found = Some(r); a.main().anims.bump("actualizar", 1.12); }
                Err(e) => a.up.msg = e,
            } }
            News::Done(r) => { a.up.rx = None; match r { Ok(()) => setup::restart(a), Err(e) => a.up.msg = e } }
        }
    }
}
pub fn part(a: &App) -> El {
    let u = &a.up;
    let mut v = vec![wrap(if u.msg.is_empty() { format!("{}{MINE}.", t("Versión ", "Version ")) } else { u.msg.clone() }, 14.0, C::Ink)];
    if let Some(r) = u.found.as_ref().filter(|r| !r.notes.is_empty()) { v.push(wrap(&r.notes, 13.0, C::Soft).m(0.0, 6.0, 0.0, 0.0)); }
    v.push(act_btn(u.found.as_ref().map_or(t("Buscar actualizaciones", "Check for updates").into(), |r| format!("{}{}", t("Instalar ", "Install "), r.v)), 42.0).name("actualizar").fx("actualizar").enabled(u.rx.is_none()).left().m(0.0, 9.0, 0.0, 0.0).on(act));
    v.push(wrap(t("Al instalar, la app se cierra y se vuelve a abrir. Tus datos se conservan.", "Installing closes and reopens the app. Your data is kept."), 12.0, C::Soft).m(0.0, 8.0, 0.0, 0.0));
    section(t("Actualizaciones", "Updates"), v)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn solo_versiones_nuevas_y_propias() {
        let _l = crate::tests::lab();
        let j = |tag: &str, url: &str, d: &str| format!(r##"{{"tag_name":"{tag}","body":"Cambios","assets":[{{"name":"Enfoca.exe","browser_download_url":"{url}","digest":"{d}"}}]}}"##);
        let url = format!("{FROM}v4.1.0/Enfoca.exe");
        assert_eq!(read(&j("v4.1.0", &url, "sha256:ab"), "4.0.0").unwrap().unwrap().v, "4.1.0");
        assert_eq!(read(&j("v4.0.0", &url, "sha256:ab"), "4.0.0"), Ok(None));
        assert_eq!(read(&j("v3.9.9", &url, "sha256:ab"), "4.0.0"), Ok(None));
        assert!(read(&j("v4.1.0", "https://otro.com/Enfoca.exe", "sha256:ab"), "4.0.0").is_err());
        assert!(read(&j("v4.1.0", &url, ""), "4.0.0").is_err());
        assert!(read("nada", "4.0.0").is_err());
    }
}
