//! Mira qué ventana está al frente. En un navegador lee la barra de direcciones, y se queda solo con el sitio.
use crate::activity::{host_of, Seen};
use crate::win::edges;
use std::cell::RefCell;
use std::collections::{HashMap, VecDeque};
use std::path::Path;
use std::sync::mpsc::{channel, Receiver, Sender};
use std::time::Instant;
use windows::core::*;
use windows::Win32::Foundation::*;
use windows::Win32::System::Com::*;
use windows::Win32::System::Threading::*;
use windows::Win32::UI::Accessibility::*;
use windows::Win32::UI::WindowsAndMessaging::*;

const BROWSERS: [&str; 6] = ["chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe"];
const SKIP: [&str; 7] = ["lockapp.exe", "logonui.exe", "shellexperiencehost.exe", "startmenuexperiencehost.exe", "searchhost.exe", "searchapp.exe", "textinputhost.exe"];

#[derive(Default)]
struct Watch { hwnd: isize, pid: u32, title: String, last: Option<Seen>, reading: bool, read_at: Option<Instant>, io: Option<(Sender<Seen>, Receiver<Seen>)>, names: HashMap<String, String>, shut: bool }
thread_local! { static W: RefCell<Watch> = RefCell::new(Watch::default()); }
fn browser(s: &Option<Seen>) -> bool { s.as_ref().is_some_and(|s| BROWSERS.contains(&s.app.as_str())) }
fn word(f: impl FnOnce(&mut [u16]) -> i32) -> String { let mut b = [0u16; 512]; let n = f(&mut b); String::from_utf16_lossy(&b[..n.max(0) as usize]) }

/// Barato si nada cambió: dos preguntas a Windows.
pub fn look(out: &mut Option<Seen>, cover: isize) {
    W.with(|w| unsafe {
        let w = &mut *w.borrow_mut();
        while let Some(r) = w.io.as_ref().and_then(|io| io.1.try_recv().ok()) { w.reading = false; if w.hwnd == r.hwnd { w.last = Some(Seen { private: w.shut, ..r }); } }
        let h = GetForegroundWindow();
        let hw = h.0 as isize;
        if hw == 0 { w.last = None; *out = None; return; }
        if hw == cover { return; } // con la pausa al frente, sigue valiendo lo de atrás
        let mut pid = 0;
        GetWindowThreadProcessId(h, Some(&mut pid));
        if pid == std::process::id() { w.hwnd = 0; w.last = None; *out = None; return; }
        let title = word(|b| GetWindowTextW(h, b));
        let same = hw == w.hwnd && pid == w.pid;
        *out = if same { w.last.clone() } else { None };
        if same && title == w.title && (!browser(&w.last) || w.read_at.is_some_and(|t| t.elapsed().as_secs() < 4)) { return; }
        if !same {
            (w.hwnd, w.pid) = (hw, pid);
            w.last = w.who(h, pid, &title);
            *out = w.last.clone();
            if !browser(&w.last) { w.title = title; return; }
            // Hasta leer la barra no se sabe qué sitio es.
            *out = None;
        } else if !browser(&w.last) { w.title = title; return; }
        if w.reading { return; }
        w.shut = ["incógnito", "incognito", "inprivate", "navegación privada", "private browsing"].iter().any(|p| title.to_lowercase().contains(p));
        w.title = title;
        w.reading = true;
        w.read_at = Some(Instant::now());
        let io = w.io.get_or_insert_with(|| { let ((a, b), (c, d)) = (channel(), channel()); std::thread::spawn(move || reader(b, c)); (a, d) });
        if let Some(s) = &w.last { let _ = io.0.send(s.clone()); }
    });
}
impl Watch {
    unsafe fn who(&mut self, h: HWND, pid: u32, title: &str) -> Option<Seen> {
        let class = word(|b| GetClassNameW(h, b));
        if ["Progman", "WorkerW", "Shell_TrayWnd"].contains(&class.as_str()) { return None; } // escritorio y barra de tareas
        let mut f = path_of(pid);
        if f.to_lowercase().ends_with("\\applicationframehost.exe") { // apps de la tienda
            let mut real = (pid, 0u32);
            unsafe extern "system" fn each(k: HWND, p: LPARAM) -> BOOL { let r = &mut *(p.0 as *mut (u32, u32)); let mut q = 0; GetWindowThreadProcessId(k, Some(&mut q)); if q == r.0 { return TRUE; } r.1 = q; FALSE }
            let _ = EnumChildWindows(h, Some(each), LPARAM(&mut real as *mut _ as isize));
            if real.1 != 0 { f = path_of(real.1); }
        }
        let app = Path::new(&f).file_name()?.to_string_lossy().to_lowercase();
        if SKIP.contains(&app.as_str()) { return None; }
        let hwnd = h.0 as isize;
        if (app == "javaw.exe" || app == "java.exe") && title.starts_with("Minecraft") { return Some(Seen { app: "minecraft.exe".into(), name: "Minecraft".into(), hwnd, ..Default::default() }); }
        let name = self.names.entry(f.clone()).or_insert_with(|| ["FileDescription", "ProductName"].iter().filter_map(|k| crate::setup::file_info(Path::new(&f), k)).map(|s| s.trim().to_string()).find(|s| !s.is_empty()).filter(|s| s.chars().count() <= 40).unwrap_or_else(|| Path::new(&f).file_stem().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default())).clone();
        Some(Seen { app, name, hwnd, ..Default::default() })
    }
}
pub unsafe fn path_of(pid: u32) -> String {
    let Ok(p) = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid) else { return String::new() };
    let (mut b, mut n) = ([0u16; 1024], 1024);
    let ok = QueryFullProcessImageNameW(p, PROCESS_NAME_WIN32, PWSTR(b.as_mut_ptr()), &mut n).is_ok();
    let _ = CloseHandle(p);
    if ok { String::from_utf16_lossy(&b[..n as usize]) } else { String::new() }
}

// ---------- Barra de direcciones, en otro hilo ----------
fn reader(ask: Receiver<Seen>, tell: Sender<Seen>) {
    unsafe {
        let _ = CoInitializeEx(None, COINIT_MULTITHREADED);
        let ui: Option<IUIAutomation> = CoCreateInstance(&CUIAutomation, None, CLSCTX_INPROC_SERVER).ok();
        let mut bar: Option<(isize, IUIAutomationElement)> = None;
        for mut s in ask {
            // El navegador puede rehacer su barra: se busca de nuevo una vez.
            if let Some(ui) = &ui { for _ in 0..2 { if read(ui, &mut bar, &mut s).is_ok() { break; } bar = None; } }
            let _ = tell.send(s);
            crate::wake();
        }
    }
}
unsafe fn read(ui: &IUIAutomation, bar: &mut Option<(isize, IUIAutomationElement)>, s: &mut Seen) -> Result<()> {
    if bar.as_ref().is_none_or(|b| b.0 != s.hwnd) { *bar = find_bar(ui, &ui.ElementFromHandle(HWND(s.hwnd as _))?)?.map(|e| (s.hwnd, e)); }
    let Some((_, b)) = bar else { s.host.clear(); s.top = 0; return Ok(()) };
    let v = b.GetCurrentPatternAs::<IUIAutomationValuePattern>(UIA_ValuePatternId)?.CurrentValue()?.to_string();
    let r = b.CurrentBoundingRectangle()?;
    let hidden = r.right <= r.left || b.CurrentIsOffscreen()?.as_bool();
    if !(b.CurrentHasKeyboardFocus()?.as_bool() && !v.is_empty()) { s.host = host_of(&v); } // a medio escribir no es una página
    s.top = if hidden { 0 } else { (r.bottom + 8 - edges(s.hwnd).1).max(0) };
    Ok(())
}
/// Por niveles y sin entrar a la página: ahí puede haber miles de elementos y otras cajas de texto.
unsafe fn find_bar(ui: &IUIAutomation, root: &IUIAutomationElement) -> Result<Option<IUIAutomationElement>> {
    let (all, ask) = (ui.CreateTrueCondition()?, ui.CreateCacheRequest()?);
    ask.AddProperty(UIA_ControlTypePropertyId)?;
    ask.AddProperty(UIA_IsValuePatternAvailablePropertyId)?;
    let (mut q, mut seen) = (VecDeque::from([(root.clone(), 0)]), 0);
    while let Some((e, deep)) = q.pop_front().filter(|_| seen < 400) {
        let l = e.FindAllBuildCache(TreeScope_Children, &all, &ask)?;
        for i in 0..l.Length()? {
            seen += 1;
            let k = l.GetElement(i)?;
            let c = k.CachedControlType()?;
            if c == UIA_DocumentControlTypeId { continue; }
            if c == UIA_EditControlTypeId && bool::try_from(&k.GetCachedPropertyValue(UIA_IsValuePatternAvailablePropertyId)?).unwrap_or(false) { return Ok(Some(k)); }
            if deep < 14 { q.push_back((k, deep + 1)); }
        }
    }
    Ok(None)
}
