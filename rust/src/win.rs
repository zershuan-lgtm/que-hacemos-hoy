//! Las ventanas de verdad: crearlas, moverlas, pintarlas sobre el escritorio y recibir el ratón y el teclado.
use crate::app::*;
use crate::draw::{Canvas, Pen, R};
use crate::el::{View, INF};
use crate::lang::t;
use crate::theme::{th, Rgb, N};
use crate::view::Call;
use crate::{small, wide};
use std::cell::RefCell;
use std::sync::atomic::{AtomicBool, AtomicIsize, Ordering::Relaxed};
use std::time::Instant;
use windows::core::*;
use windows::Foundation::Numerics::Matrix3x2;
use windows::Win32::Foundation::*;
use windows::Win32::Graphics::Dwm::*;
use windows::Win32::Graphics::Gdi::*;
use windows::Win32::Graphics::Imaging::*;
use windows::Win32::System::Com::*;
use windows::Win32::System::DataExchange::*;
use windows::Win32::System::LibraryLoader::*;
use windows::Win32::System::Memory::*;
use windows::Win32::UI::Controls::Dialogs::*;
use windows::Win32::UI::Controls::*;
use windows::Win32::UI::HiDpi::*;
use windows::Win32::UI::Input::KeyboardAndMouse::*;
use windows::Win32::UI::Shell::*;
use windows::Win32::UI::WindowsAndMessaging::*;

pub const WAKE: u32 = WM_APP + 1;
const TRAY: u32 = WM_APP + 2;
const REVEAL: u32 = WM_APP + 3;
/// La ventana escondida que recibe la bandeja, el atajo y los avisos de otros hilos.
pub static HUB: AtomicIsize = AtomicIsize::new(0);
static BOTTOM: AtomicBool = AtomicBool::new(false);
thread_local! { static APP: RefCell<Option<App>> = const { RefCell::new(None) }; }

/// None si la app está ocupada: un mensaje que llega en medio de otro lo atiende Windows.
fn with<T>(f: impl FnOnce(&mut App) -> T) -> Option<T> { APP.with(|a| a.try_borrow_mut().ok().and_then(|mut a| a.as_mut().map(f))) }
fn h(n: isize) -> HWND { HWND(n as _) }

#[derive(Clone, Copy, PartialEq, Default)]
enum Grab { #[default] No, Move, Edge(i32) }
const L: i32 = 1;
const T: i32 = 2;
const RI: i32 = 4;
const B: i32 = 8;
#[derive(Default)]
pub struct Win {
    pub v: View, hwnd: HWND, canvas: Option<Canvas>, /** Debe verse. */ pub want: bool, /** Al mostrarse, toma el teclado. */ pub front: bool, pub was_active: bool, /** Cambió entre completo y compacto: va a su otro lugar. */ pub jump: bool,
    shown: bool, painted: Option<Instant>, next: Option<u32>, pos: (i32, i32), size: (i32, i32), grab: Grab, from: POINT, box0: RECT, tracking: bool, topped: Option<Instant>, blur: HWND, blurred: bool, eat: bool, high: u16,
}
impl Win {
    pub fn id(&self) -> isize { self.hwnd.0 as isize }
    pub fn open(&self) -> bool { self.want }
    pub fn active(&self) -> bool { unsafe { !self.hwnd.is_invalid() && GetForegroundWindow() == self.hwnd } }
    pub fn held(&self) -> bool { self.grab != Grab::No || !self.v.press.is_empty() }
    pub fn hide(&mut self) { self.want = false; self.was_active = false; if self.shown { self.shown = false; self.tracking = false; self.v.moved(None); unsafe { let _ = ShowWindow(self.hwnd, SW_HIDE); } } }
    pub fn to_top(&self) { unsafe { let _ = SetWindowPos(self.hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE); } }
    pub fn pixels(&self) -> Option<Vec<u32>> { self.canvas.as_ref().map(|c| c.pixels().to_vec()) }
    fn dpi(&self) -> f32 { if self.hwnd.is_invalid() { 1.5 } else { unsafe { GetDpiForWindow(self.hwnd) as f32 / 96.0 } } }
    fn area(&self) -> RECT { let (x, y) = (self.pos.0 + self.size.0 / 2, self.pos.1 + self.size.1 / 2); area_at(x, y) }
    /// Qué tan claro es el fondo de escritorio detrás, de 0 a 1.
    pub fn behind(&self) -> f32 { if self.hwnd.is_invalid() { 0.5 } else { paper(self.pos, self.size).unwrap_or(0.5) } }
    /// Ventana aparte, justo debajo, que desenfoca lo que haya detrás.
    pub fn frost(&mut self, tint: Option<(Rgb, f32)>) {
        if self.hwnd.is_invalid() { return; }
        unsafe {
            let Some((c, a)) = tint else { self.blurred = false; if !self.blur.is_invalid() { let _ = ShowWindow(self.blur, SW_HIDE); } return };
            if self.blur.is_invalid() {
                let Ok(b) = CreateWindowExW(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, w!("EnfocaFondo"), w!("Vidrio"), WS_POPUP, -4000, 0, 10, 10, None, None, GetModuleHandleW(None).unwrap_or_default(), None) else { return };
                // Esquinas de Windows, sin borde.
                let (round, none) = (2i32, 0xFFFFFFFEu32);
                let _ = DwmSetWindowAttribute(b, DWMWA_WINDOW_CORNER_PREFERENCE, &round as *const _ as _, 4);
                let _ = DwmSetWindowAttribute(b, DWMWA_BORDER_COLOR, &none as *const _ as _, 4);
                self.blur = b;
            }
            #[repr(C)] struct Accent { state: i32, flags: i32, color: u32, anim: i32 }
            #[repr(C)] struct Attr { attr: i32, data: *mut Accent, size: usize }
            let q = |v: f32| (v * 255.0) as u32;
            let mut ac = Accent { state: 4, flags: 0, color: q(a).max(1) << 24 | q(c[2]) << 16 | q(c[1]) << 8 | q(c[0]), anim: 0 };
            let mut at = Attr { attr: 19, data: &mut ac, size: 16 };
            if let Some(f) = GetModuleHandleW(w!("user32.dll")).ok().and_then(|m| GetProcAddress(m, s!("SetWindowCompositionAttribute"))) { let f: extern "system" fn(HWND, *mut Attr) -> i32 = std::mem::transmute(f); f(self.blur, &mut at); }
            self.blurred = true;
            self.follow();
            let _ = ShowWindow(self.blur, SW_SHOWNA);
        }
    }
    /// Un pelo más chica que el panel: sus esquinas, que Windows redondea a 8, caen dentro de la curva.
    fn follow(&self) {
        if !self.blurred { return; }
        unsafe {
            let own = GetWindowLongPtrW(self.hwnd, GWLP_HWNDPARENT);
            if GetWindowLongPtrW(self.blur, GWLP_HWNDPARENT) != own { SetWindowLongPtrW(self.blur, GWLP_HWNDPARENT, own); } // mismo dueño: si no, quedaría detrás del escritorio
            let s = self.v.k;
            let m = (s * ((RAD * th().round - 8.0) * 0.3).max(1.0)).ceil() as i32;
            let _ = SetWindowPos(self.blur, self.hwnd, self.pos.0 + m, self.pos.1 + m, self.size.0 - 2 * m, self.size.1 - 2 * m - (8.0 * th().depth * s) as i32, SWP_NOACTIVATE);
        }
    }
}
fn area_at(x: i32, y: i32) -> RECT { unsafe { let mut i = MONITORINFO { cbSize: std::mem::size_of::<MONITORINFO>() as u32, ..Default::default() }; let _ = GetMonitorInfoW(MonitorFromPoint(POINT { x, y }, MONITOR_DEFAULTTONEAREST), &mut i); i.rcWork } }
fn inside(a: RECT, p: (i32, i32), s: (i32, i32)) -> (i32, i32) { (p.0.min(a.right - s.0).max(a.left), p.1.min(a.bottom - s.1).max(a.top)) }

// ---------- Fondo de escritorio ----------
const PW: usize = 48;
const PH: usize = 27;
thread_local! { static PAPER: RefCell<(String, Vec<u8>)> = const { RefCell::new((String::new(), vec![])) }; }
fn paper(pos: (i32, i32), size: (i32, i32)) -> Option<f32> {
    unsafe {
        let mut b = [0u16; 520];
        SystemParametersInfoW(SPI_GETDESKWALLPAPER, 520, Some(b.as_mut_ptr() as _), Default::default()).ok()?;
        let f = String::from_utf16_lossy(&b[..b.iter().position(|c| *c == 0)?]);
        let c = GetSysColor(COLOR_DESKTOP);
        let Some(m) = std::fs::metadata(&f).ok().filter(|_| !f.is_empty()) else { return Some((0.299 * (c & 255) as f32 + 0.587 * (c >> 8 & 255) as f32 + 0.114 * (c >> 16 & 255) as f32) / 255.0) };
        let key = format!("{f}{:?}", m.modified().ok());
        PAPER.with(|p| {
            let mut p = p.borrow_mut();
            if p.0 != key {
                let w: IWICImagingFactory = CoCreateInstance(&CLSID_WICImagingFactory, None, CLSCTX_INPROC_SERVER).ok()?;
                let d = w.CreateDecoderFromFilename(PCWSTR(wide(&f).as_ptr()), None, GENERIC_READ, WICDecodeMetadataCacheOnDemand).ok()?;
                let s = w.CreateBitmapScaler().ok()?;
                s.Initialize(&d.GetFrame(0).ok()?, PW as u32, PH as u32, WICBitmapInterpolationModeFant).ok()?;
                let g = w.CreateFormatConverter().ok()?;
                g.Initialize(&s, &GUID_WICPixelFormat8bppGray, WICBitmapDitherTypeNone, None, 0.0, WICBitmapPaletteTypeCustom).ok()?;
                let mut px = vec![0u8; PW * PH];
                g.CopyPixels(std::ptr::null(), PW as u32, &mut px).ok()?;
                *p = (key, px);
            }
            let (sw, sh) = (GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN));
            let avg = |l: &mut dyn Iterator<Item = u8>| { let (mut s, mut n) = (0f32, 0f32); for v in l { s += v as f32; n += 255.0; } if n == 0.0 { 0.5 } else { s / n } };
            if pos.0 < 0 || pos.0 >= sw || pos.1 >= sh { return Some(avg(&mut p.1.iter().copied())); } // otro monitor: el promedio alcanza
            let at = |v: i32, max: i32, n: usize| ((v.max(0) as usize * n) / max.max(1) as usize).min(n - 1);
            let (x0, x1, y0, y1) = (at(pos.0, sw, PW), at(pos.0 + size.0, sw, PW), at(pos.1, sh, PH), at(pos.1 + size.1, sh, PH));
            let px = &p.1;
            Some(avg(&mut (y0..=y1).flat_map(|y| (x0..=x1).map(move |x| px[y * PW + x]))))
        })
    }
}

// ---------- Armar ----------
fn zoom(a: &App) -> f32 { (if a.compact() { a.s().mini_scale } else { a.s().scale } as f32 / 100.0).clamp(0.5, 2.0) }
/// Vuelve a armar las pantallas abiertas y acomoda sus ventanas.
pub fn build(a: &mut App) {
    build_main(a);
    for i in [TOAST, QUICK, COVER] {
        if i == TOAST { a.wins[TOAST].want = a.b.current().is_some(); }
        if !a.wins[i].want { continue; }
        let e = match i { TOAST => small::toast(a), QUICK => Some(small::quick_box(a)), _ => small::cover(a) };
        let (Some(mut e), at) = (e, a.cover.at) else { continue };
        let w = &mut a.wins[i];
        w.v.k = w.dpi();
        let k = w.v.k;
        if i == COVER {
            w.pos = (at.0, at.1);
            w.size = (at.2, at.3);
            w.v.set(e, at.2 as f32 / k, at.3 as f32 / k);
        } else {
            let (x, y) = e.measure(INF, INF);
            w.size = ((x * k).round() as i32, (y * k).round() as i32);
            let r = area_at(0, 0);
            w.pos = if i == TOAST { (r.right - w.size.0 - (6.0 * k) as i32, r.bottom - w.size.1 - (6.0 * k) as i32) } else { (r.left + (r.right - r.left - w.size.0) / 2, r.top + ((r.bottom - r.top) as f32 * 0.28) as i32) };
            w.v.set(e, x, y);
        }
    }
}
fn build_main(a: &mut App) {
    let (mini, auto, desk) = (a.compact(), a.auto(), a.desk);
    let s = a.s();
    let w = if mini { s.mini_w } else if a.page == Page::Solo { s.win_w.min(420.0) } else { s.win_w } as f32;
    let (mut w, mut h) = (w.max(if mini { 130.0 } else { 250.0 }), (s.win_h as f32).max(220.0));
    let k = a.wins[MAIN].dpi() * zoom(a);
    let r = if desk { a.wins[MAIN].area() } else { RECT { right: 1 << 20, bottom: 1 << 20, ..Default::default() } };
    let gap = 12.0 * k / zoom(a);
    let max_h = (r.bottom - r.top) as f32 - gap;
    w = w.min(((r.right - r.left) as f32 - gap) / k);
    h = h.min(max_h / k);
    let w = (w * k).round() / k;
    let mut e = root(a, w, h);
    if auto { h = e.measure(w, INF).1.min(max_h / k); }
    let size = ((w * k).round() as i32, (h * k).round() as i32);
    let m = &mut a.wins[MAIN];
    let was = std::mem::replace(&mut m.size, size);
    m.v.k = k;
    m.v.set(e, w, size.1 as f32 / k);
    if !desk || m.hwnd.is_invalid() { return; }
    if was.0 == 0 || std::mem::take(&mut m.jump) { place(a); return; }
    if was == size { return; }
    if let Grab::Edge(d) = m.grab { if d & L != 0 { m.pos.0 = m.box0.right - size.0; } if d & T != 0 && !auto { m.pos.1 = m.box0.bottom - size.1; } return; }
    // Al cambiar de tamaño se queda pegado a la esquina más cercana de la pantalla.
    if m.pos.0 + was.0 / 2 > (r.left + r.right) / 2 { m.pos.0 += was.0 - size.0; }
    if m.pos.1 + was.1 / 2 > (r.top + r.bottom) / 2 { m.pos.1 += was.1 - size.1; }
    m.pos = inside(r, m.pos, size);
}
/// Donde quedó la última vez; si ese lugar ya no existe (otro monitor), vuelve a su esquina.
fn place(a: &mut App) {
    let s = a.s();
    let (x, y) = if a.compact() { (s.mini_x, s.mini_y) } else { (a.b.place.x, a.b.place.y) };
    let (d, size) = (a.wins[MAIN].dpi() as f64, a.wins[MAIN].size);
    let ok = x.zip(y).map(|(x, y)| ((x * d) as i32, (y * d) as i32)).filter(|p| unsafe {
        let v = |i| GetSystemMetrics(i);
        let (l, t) = (v(SM_XVIRTUALSCREEN), v(SM_YVIRTUALSCREEN));
        let e = (80.0 * d) as i32;
        p.0 > l - size.0 / 2 && p.1 > t - e / 2 && p.0 < l + v(SM_CXVIRTUALSCREEN) - e && p.1 < t + v(SM_CYVIRTUALSCREEN) - e
    });
    let m = &mut a.wins[MAIN];
    m.pos = match ok {
        Some(p) => inside(area_at(p.0 + size.0 / 2, p.1 + size.1 / 2), p, size),
        None if x.is_some() || m.pos == (0, 0) => { let r = area_at(0, 0); (r.right - size.0 - (28.0 * d) as i32, r.top + (r.bottom - r.top - size.1) / 2) }
        None => inside(m.area(), m.pos, size),
    };
    m.v.dirty = true;
}
impl App {
    pub fn keep_place(&mut self) {
        if !self.desk || self.wins[MAIN].size.0 == 0 { return; }
        let (d, p) = (self.wins[MAIN].dpi() as f64, self.wins[MAIN].pos);
        let (x, y) = (Some(p.0 as f64 / d), Some(p.1 as f64 / d));
        if self.compact() { self.b.d.s.mini_x = x; self.b.d.s.mini_y = y; } else { self.b.place.x = x; self.b.place.y = y; }
    }
    /// Siempre visible, o colgada del escritorio y detrás de todo: así sobrevive a Win+D.
    pub fn layer(&mut self) {
        let (on, w) = (self.s().on_top, self.wins[MAIN].hwnd);
        if w.is_invalid() { return; }
        BOTTOM.store(!on, Relaxed);
        unsafe {
            SetWindowLongPtrW(w, GWLP_HWNDPARENT, if on { 0 } else { FindWindowW(w!("Progman"), None).unwrap_or_default().0 as isize });
            let _ = SetWindowPos(w, if on { HWND_TOPMOST } else { HWND_NOTOPMOST }, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            if !on { let _ = SetWindowPos(w, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE); }
        }
    }
    pub fn reveal(&mut self) { if self.desk { unsafe { let _ = PostMessageW(h(HUB.load(Relaxed)), REVEAL, WPARAM(0), LPARAM(0)); } } }
    pub fn set_scale(&mut self, v: i32) { let v = v.clamp(60, 180); let c = self.compact(); let s = &mut self.b.d.s; if c { s.mini_scale = v } else { s.scale = v } self.stale = true; self.save_soon(); }
    pub fn reset_size(&mut self) { let d = crate::data::Settings::default(); let c = self.compact(); let s = &mut self.b.d.s; if c { s.mini_w = d.mini_w } else { (s.win_w, s.win_h, s.scale) = (d.win_w, d.win_h, 100); } self.stale = true; self.b.store(); }
    pub fn finish(&mut self) { self.b.act.save(); self.b.store(); crate::data::flush(); }
}

// ---------- Pintar ----------
fn over(a: f32) -> impl Fn(&Pen, &View) {
    move |p, v| {
        if a > 0.002 {
            // Filo de luz: brilla arriba a la izquierda y vuelve abajo a la derecha, como el borde de un vidrio grueso.
            let r = R::new(0.0, 0.0, v.w, v.h - 8.0 * th().depth);
            let (rad, w) = (RAD * th().round, [1.0; 3]);
            p.with(Matrix3x2::identity(), a, || {
                p.fade(r, rad, (0.0, 0.0), (r.w * 0.35, r.h), &[(0.0, w, 0.149), (0.22, w, 0.0), (0.85, w, 0.0), (1.0, w, 0.11)]);
                p.fade_border(r, rad, &[(0.0, 0.588), (0.32, 0.196), (0.68, 0.098), (1.0, 0.431)]);
            });
        }
        // Los puntos ganados vuelan hacia el nivel.
        if let (Some(ms), Some(r)) = (v.anims.get("fly"), v.rect("level")) {
            let (x, u) = ((ms / 900.0).min(1.0), 1.0 - (ms / 900.0).min(1.0));
            let e = 1.0 - (u * u * u - u * (u * std::f32::consts::PI).sin());
            let (s, y) = (format!("+{}", v.fly), r.y + 40.0 + 26.0 - 40.0 * e);
            let _ = x;
            p.with(Matrix3x2::translation(r.x + 12.0, y), (1.0 - (ms - 800.0) / 400.0).clamp(0.0, 1.0), || for (g, x) in crate::draw::spread(&s, 20.0).0 { p.with(Matrix3x2::translation(x, 0.0), 1.0, || p.glyph(&g, 20.0, crate::theme::C::Act)); });
        }
    }
}
/// Pinta lo que cambió. Dice cuánto falta para el próximo cuadro.
pub fn paint(a: &mut App) -> u32 {
    let (pal, op, rim) = a.tint.now();
    let moving = a.tint.moving();
    let flat = th().pal;
    let mut wait = 1000;
    for (i, w) in a.wins.iter_mut().enumerate() {
        if !w.want || w.hwnd.is_invalid() || w.size.0 <= 0 || w.size.1 <= 0 { continue; }
        let main = i == MAIN;
        let since = w.painted.map_or(u128::MAX, |p| p.elapsed().as_millis());
        let due = w.next.is_some_and(|n| since >= n as u128) || main && moving && since >= 14;
        let fresh = w.canvas.as_ref().is_none_or(|c| (c.w, c.h) != w.size);
        if fresh { w.canvas = Canvas::new(w.size.0, w.size.1).ok(); }
        if w.v.dirty || due || fresh || !w.shown {
            let Some(c) = &w.canvas else { continue };
            if main { w.v.draw(c, &pal, &op, &over(rim)); } else { w.v.draw(c, &flat, &[1.0; N], &|_, _| ()); }
            w.next = w.v.next_frame().map(|n| n.max(14));
            w.painted = Some(Instant::now());
            unsafe {
                let b = BLENDFUNCTION { BlendOp: AC_SRC_OVER as u8, BlendFlags: 0, SourceConstantAlpha: 255, AlphaFormat: AC_SRC_ALPHA as u8 };
                let _ = UpdateLayeredWindow(w.hwnd, None, Some(&POINT { x: w.pos.0, y: w.pos.1 }), Some(&SIZE { cx: w.size.0, cy: w.size.1 }), c.dc, Some(&POINT::default()), COLORREF(0), Some(&b), ULW_ALPHA);
            }
            w.follow();
        }
        if !w.shown {
            w.shown = true;
            unsafe { let _ = ShowWindow(w.hwnd, SW_SHOWNOACTIVATE); if !main { w.to_top(); } }
        }
        if std::mem::take(&mut w.front) { unsafe { let _ = SetForegroundWindow(w.hwnd); } }
        if !main { w.was_active |= w.active(); if i == TOAST && w.topped.is_none_or(|t| t.elapsed().as_secs() >= 3) { w.topped = Some(Instant::now()); w.to_top(); } if i == COVER { wait = wait.min(150); } }
        if let Some(n) = w.next { wait = wait.min(n); }
        if main && moving { wait = wait.min(14); }
    }
    wait
}

// ---------- Lo que pasa alrededor ----------
pub fn look(a: &mut App) {
    if !a.desk { return; }
    unsafe {
        let mut l = LASTINPUTINFO { cbSize: 8, dwTime: 0 };
        let _ = GetLastInputInfo(&mut l);
        a.b.act.idle = windows::Win32::System::SystemInformation::GetTickCount().wrapping_sub(l.dwTime) as f64 / 1000.0;
        a.b.away = a.b.act.idle > 180.0;
        // Juego, video o presentación a pantalla completa.
        a.b.full_screen = SHQueryUserNotificationState().is_ok_and(|s| (2..=4).contains(&s.0));
    }
    if a.b.d.track { let c = a.wins[COVER].id(); crate::watch::look(&mut a.b.act.now, c); } else { a.b.act.now = None; }
}
pub fn front() -> isize { unsafe { GetForegroundWindow().0 as isize } }
pub fn on_screen(w: isize) -> bool { unsafe { IsWindowVisible(h(w)).as_bool() && !IsIconic(h(w)).as_bool() } }
pub fn minimize(w: isize) { unsafe { let _ = ShowWindowAsync(h(w), SW_MINIMIZE); } }
/// Lo que se ve de una ventana, sin su sombra: x, y, ancho, alto.
pub fn edges(w: isize) -> (i32, i32, i32, i32) { unsafe { let mut r = RECT::default(); if DwmGetWindowAttribute(h(w), DWMWA_EXTENDED_FRAME_BOUNDS, &mut r as *mut _ as _, 16).is_err() { let _ = GetWindowRect(h(w), &mut r); } (r.left, r.top, r.right - r.left, r.bottom - r.top) } }
pub fn overlaps(w: isize, b: (i32, i32, i32, i32), me: isize) -> bool { if w == 0 || w == me { return false; } let a = edges(w); a.0 < b.0 + b.2 && b.0 < a.0 + a.2 && a.1 < b.1 + b.3 && b.1 < a.1 + a.3 }
pub fn open(u: &str) { unsafe { ShellExecuteW(None, w!("open"), PCWSTR(wide(u).as_ptr()), None, None, SW_SHOWNORMAL); } }
/// Falso si otro programa ya usa esa combinación.
pub fn hot_key(name: &str) -> bool {
    let hub = h(HUB.load(Relaxed));
    if hub.is_invalid() { return true; }
    unsafe {
        let _ = UnregisterHotKey(hub, 1);
        let (m, k) = match crate::settings::KEYS.iter().position(|x| *x == name) { Some(0) => (MOD_CONTROL | MOD_ALT, VK_SPACE), Some(1) => (MOD_CONTROL | MOD_SHIFT, VK_SPACE), Some(2) => (MOD_SHIFT, VK_F9), _ => return true };
        RegisterHotKey(hub, 1, m | MOD_NOREPEAT, k.0 as u32).is_ok()
    }
}
pub fn message(s: &str, ask: bool) -> bool { unsafe { MessageBoxW(None, PCWSTR(wide(s).as_ptr()), w!("Enfoca"), if ask { MB_YESNO | MB_ICONQUESTION } else { MB_OK | MB_ICONWARNING }) == IDYES } }
/// La ventana de Windows para elegir letra.
pub fn ask_font(now: String) -> Modal {
    Box::new(move || {
        let mut f = LOGFONTW { lfHeight: -24, ..Default::default() };
        for (a, b) in f.lfFaceName.iter_mut().zip(now.encode_utf16().take(31)) { *a = b; }
        let mut c = CHOOSEFONTW { lStructSize: std::mem::size_of::<CHOOSEFONTW>() as u32, lpLogFont: &mut f, Flags: CF_SCREENFONTS | CF_NOVERTFONTS | CF_NOSIZESEL | CF_NOSTYLESEL | CF_NOSCRIPTSEL | if now.is_empty() { CF_NOFACESEL } else { CF_INITTOLOGFONTSTRUCT }, ..Default::default() };
        let ok = unsafe { ChooseFontW(&mut c).as_bool() };
        let n = String::from_utf16_lossy(&f.lfFaceName);
        let n = n.trim_end_matches('\0').split('\0').next().unwrap_or("").to_string();
        Box::new(move |a: &mut App| if ok && !n.is_empty() { a.b.d.s.font = n; a.restyle(); })
    })
}
pub fn copy(w: HWND, s: &str) -> bool {
    let d = wide(s);
    unsafe {
        if OpenClipboard(w).is_err() { return false; }
        let _ = EmptyClipboard();
        let ok = GlobalAlloc(GMEM_MOVEABLE, d.len() * 2).is_ok_and(|g| {
            let p = GlobalLock(g) as *mut u16;
            if p.is_null() { return false; }
            std::ptr::copy_nonoverlapping(d.as_ptr(), p, d.len());
            let _ = GlobalUnlock(g);
            SetClipboardData(13, HANDLE(g.0)).is_ok()
        });
        let _ = CloseClipboard();
        ok
    }
}
pub fn paste(w: HWND) -> Option<String> {
    unsafe {
        OpenClipboard(w).ok()?;
        let s = GetClipboardData(13).ok().and_then(|g| {
            let g = HGLOBAL(g.0);
            let p = GlobalLock(g) as *const u16;
            if p.is_null() { return None; }
            let v = std::slice::from_raw_parts(p, GlobalSize(g) / 2);
            let s = String::from_utf16_lossy(&v[..v.iter().position(|c| *c == 0).unwrap_or(v.len())]);
            let _ = GlobalUnlock(g);
            Some(s)
        });
        let _ = CloseClipboard();
        s
    }
}

// ---------- Explicación al dejar el cursor quieto ----------
#[derive(Default)]
struct Tip { hwnd: HWND, text: String, since: Option<Instant>, up: bool }
thread_local! { static TIP: RefCell<Tip> = RefCell::new(Tip::default()); }
fn tip(a: &App) -> u32 {
    TIP.with(|t| unsafe {
        let mut t = t.borrow_mut();
        let w = a.wins.iter().find(|w| w.v.inside() && !w.held());
        let s = w.map(|w| w.v.tip()).unwrap_or_default();
        let info = |p: *mut u16| TTTOOLINFOW { cbSize: std::mem::size_of::<TTTOOLINFOW>() as u32, uFlags: TTF_TRACK | TTF_ABSOLUTE, uId: 1, lpszText: PWSTR(p), ..Default::default() };
        if s != t.text {
            if t.up { SendMessageW(t.hwnd, TTM_TRACKACTIVATE, WPARAM(0), LPARAM(&info(std::ptr::null_mut()) as *const _ as _)); }
            t.up = false;
            t.since = (!s.is_empty()).then(Instant::now);
            t.text = s;
        }
        let Some(at) = t.since else { return 1000 };
        let ms = at.elapsed().as_millis() as u32;
        if t.up && ms > 9000 { SendMessageW(t.hwnd, TTM_TRACKACTIVATE, WPARAM(0), LPARAM(&info(std::ptr::null_mut()) as *const _ as _)); t.up = false; t.since = None; return 1000; }
        if t.up { return 1000; }
        if ms < 500 { return 501 - ms; }
        let mut s = wide(&t.text);
        if t.hwnd.is_invalid() {
            t.hwnd = CreateWindowExW(WS_EX_TOPMOST | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT, TOOLTIPS_CLASSW, None, WS_POPUP | WINDOW_STYLE(TTS_NOPREFIX | TTS_ALWAYSTIP), 0, 0, 0, 0, None, None, GetModuleHandleW(None).unwrap_or_default(), None).unwrap_or_default();
            SendMessageW(t.hwnd, TTM_ADDTOOLW, WPARAM(0), LPARAM(&info(s.as_mut_ptr()) as *const _ as _));
        }
        let (k, mut p) = (w.map_or(1.0, |w| w.dpi()), POINT::default());
        SendMessageW(t.hwnd, TTM_SETMAXTIPWIDTH, WPARAM(0), LPARAM((320.0 * k) as isize));
        SendMessageW(t.hwnd, TTM_UPDATETIPTEXTW, WPARAM(0), LPARAM(&info(s.as_mut_ptr()) as *const _ as _));
        let _ = GetCursorPos(&mut p);
        // Cerca del borde de abajo sale hacia arriba.
        let size = SendMessageW(t.hwnd, TTM_GETBUBBLESIZE, WPARAM(0), LPARAM(&info(s.as_mut_ptr()) as *const _ as _)).0 as i32;
        let (r, tw, hh) = (area_at(p.x, p.y), size & 0xFFFF, size >> 16);
        let (x, y) = (p.x.min(r.right - tw).max(r.left), if p.y + (20.0 * k) as i32 + hh > r.bottom { p.y - hh - (6.0 * k) as i32 } else { p.y + (20.0 * k) as i32 });
        SendMessageW(t.hwnd, TTM_TRACKPOSITION, WPARAM(0), LPARAM(((y as u32) << 16 | (x as u32 & 0xFFFF)) as isize));
        SendMessageW(t.hwnd, TTM_TRACKACTIVATE, WPARAM(1), LPARAM(&info(s.as_mut_ptr()) as *const _ as _));
        t.up = true;
        1000
    })
}

// ---------- Mensajes ----------
fn run(a: &mut App, l: Vec<Call>) { if !l.is_empty() { a.stale = true; for f in l { f(a); } } }
/// El borde que queda bajo ese punto, si es de los que se arrastran.
fn edge_at(a: &App, x: f32, y: f32) -> i32 {
    let (v, auto) = (&a.wins[MAIN].v, a.auto());
    let (r, b) = (v.w - x, v.h - y);
    if x < 12.0 && y < 12.0 { return L | T; }
    if r < 12.0 && y < 12.0 { return RI | T; }
    if x < 14.0 && b < 14.0 { return L | B; }
    if r < 16.0 && b < 16.0 { return RI | B; }
    if x < 6.0 { L } else if r < 6.0 { RI } else if auto { 0 } else if y < 5.0 { T } else if b < 6.0 { B } else { 0 }
}
fn pull(a: &mut App, w: usize) {
    let mut p = POINT::default();
    unsafe { let _ = GetCursorPos(&mut p); }
    let (mini, auto, k) = (a.compact(), a.auto(), a.wins[w].v.k);
    let m = &mut a.wins[w];
    let (dx, dy, b) = (p.x - m.from.x, p.y - m.from.y, m.box0);
    match m.grab {
        Grab::Move => { m.pos = (b.left + dx, b.top + dy); unsafe { let _ = SetWindowPos(m.hwnd, None, m.pos.0, m.pos.1, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE); } m.follow(); }
        Grab::Edge(d) => {
            let (mut nw, mut nh) = (b.right - b.left, b.bottom - b.top);
            if d & RI != 0 { nw += dx; } else if d & L != 0 { nw -= dx; }
            if d & B != 0 { nh += dy; } else if d & T != 0 { nh -= dy; }
            let (nw, nh) = ((nw as f32 / k).max(if mini { 130.0 } else { 250.0 }) as f64, (nh as f32 / k).max(220.0) as f64);
            let s = &mut a.b.d.s;
            if mini { s.mini_w = nw } else { if d & (L | RI) != 0 { s.win_w = nw; } if !auto && d & (T | B) != 0 { s.win_h = nh; } }
            a.stale = true;
        }
        _ => {}
    }
}
fn let_go(a: &mut App, w: usize) {
    let g = std::mem::take(&mut a.wins[w].grab);
    if g == Grab::No || w != MAIN { return; }
    if let Grab::Edge(_) = g { let s = &mut a.b.d.s; (s.win_w, s.win_h, s.mini_w) = (s.win_w.round(), s.win_h.round(), s.mini_w.round()); a.stale = true; }
    a.keep_place();
    a.b.store();
}
fn start(a: &mut App, w: usize, g: Grab) {
    let m = &mut a.wins[w];
    unsafe { let _ = GetCursorPos(&mut m.from); SetCapture(m.hwnd); }
    m.box0 = RECT { left: m.pos.0, top: m.pos.1, right: m.pos.0 + m.size.0, bottom: m.pos.1 + m.size.1 };
    m.grab = g;
}
fn key(a: &mut App, w: usize, k: VIRTUAL_KEY) {
    let down = |k: VIRTUAL_KEY| unsafe { GetKeyState(k.0 as i32) } < 0;
    let (ctrl, shift) = (down(VK_CONTROL) && !down(VK_MENU), down(VK_SHIFT));
    if w == MAIN {
        a.b.touch();
        if ctrl {
            let now = if a.compact() { a.s().mini_scale } else { a.s().scale };
            match k { VK_OEM_PLUS | VK_ADD => return a.set_scale(now + 10), VK_OEM_MINUS | VK_SUBTRACT => return a.set_scale(now - 10), VK_0 | VK_NUMPAD0 => return a.set_scale(100), _ => {} }
        }
    }
    let typing = a.wins[w].v.typing();
    a.wins[w].eat = false;
    match a.wins[w].v.key(k, ctrl, shift) {
        Some(l) => { a.wins[w].eat = !typing; run(a, l); }
        None if k == VK_ESCAPE => { if w == QUICK { small::quick_key(a); a.stale = true; } else if w == MAIN { a.back(); } }
        None => {}
    }
}
unsafe extern "system" fn proc(hwnd: HWND, m: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    let i = GetWindowLongPtrW(hwnd, GWLP_USERDATA) as usize;
    let at = || ((l.0 & 0xFFFF) as i16 as i32, (l.0 >> 16 & 0xFFFF) as i16 as i32);
    let done = match m {
        WM_MOUSEMOVE => with(|a| {
            a.cur = i;
            if a.wins[i].grab != Grab::No { return pull(a, i); }
            let (p, k) = (at(), a.wins[i].v.k);
            if !a.wins[i].tracking { a.wins[i].tracking = TrackMouseEvent(&mut TRACKMOUSEEVENT { cbSize: std::mem::size_of::<TRACKMOUSEEVENT>() as u32, dwFlags: TME_LEAVE, hwndTrack: hwnd, dwHoverTime: 0 }).is_ok(); a.stale |= i == MAIN; }
            let c = a.wins[i].v.moved(Some((p.0 as f32 / k, p.1 as f32 / k)));
            run(a, c);
        }),
        WM_MOUSELEAVE => with(|a| { a.wins[i].tracking = false; if a.wins[i].grab == Grab::No { let c = a.wins[i].v.moved(None); run(a, c); } }),
        WM_LBUTTONDOWN | WM_LBUTTONDBLCLK => with(|a| {
            a.cur = i;
            let (p, k, two) = (at(), a.wins[i].v.k, m == WM_LBUTTONDBLCLK);
            let (x, y) = (p.0 as f32 / k, p.1 as f32 / k);
            if i == MAIN { a.b.touch(); let e = edge_at(a, x, y); if e != 0 { return start(a, i, Grab::Edge(e)); } }
            SetCapture(hwnd);
            let (hit, c) = a.wins[i].v.down(x, y, two);
            run(a, c);
            if hit || i == COVER { return; }
            if i == MAIN && !a.compact() && a.wins[MAIN].v.rect("head").is_none_or(|r| y > r.bottom()) { return; }
            if i == MAIN && two && a.compact() { let _ = ReleaseCapture(); return a.go(Page::Today); }
            if i == MAIN { start(a, i, Grab::Move); }
        }),
        WM_LBUTTONUP => { let r = with(|a| { a.cur = i; if a.wins[i].grab != Grab::No { let_go(a, i); } else { let c = a.wins[i].v.up(); run(a, c); } }); let _ = ReleaseCapture(); r }
        WM_CAPTURECHANGED => with(|a| { let_go(a, i); if !a.wins[i].v.press.is_empty() { a.wins[i].v.lost(); } }),
        WM_MOUSEWHEEL => with(|a| {
            let d = (w.0 >> 16) as i16 as f32 / 120.0;
            if i == MAIN && w.0 & 8 != 0 { let now = if a.compact() { a.s().mini_scale } else { a.s().scale }; a.set_scale(now + if d > 0.0 { 5 } else { -5 }); } else { a.wins[i].v.wheel(d); }
        }),
        WM_KEYDOWN => with(|a| { a.cur = i; key(a, i, VIRTUAL_KEY(w.0 as u16)); }),
        WM_CHAR => with(|a| {
            a.cur = i;
            let c = w.0 as u16;
            if std::mem::take(&mut a.wins[i].eat) { return; }
            if (0xD800..0xDC00).contains(&c) { a.wins[i].high = c; return; }
            let s = if (0xDC00..0xE000).contains(&c) { String::from_utf16_lossy(&[a.wins[i].high, c]) } else { String::from_utf16_lossy(&[c]) };
            let l = a.wins[i].v.char(&s);
            run(a, l);
        }),
        WM_SETCURSOR if l.0 & 0xFFFF == HTCLIENT as isize => {
            let c = with(|a| {
                let mut p = POINT::default();
                let _ = GetCursorPos(&mut p);
                let (v, o) = (&a.wins[i].v, a.wins[i].pos);
                let e = if let Grab::Edge(e) = a.wins[i].grab { e } else if i == MAIN && a.wins[i].grab == Grab::No { edge_at(a, (p.x - o.0) as f32 / v.k, (p.y - o.1) as f32 / v.k) } else { 0 };
                if e == L | T || e == RI | B { IDC_SIZENWSE } else if e == RI | T || e == L | B { IDC_SIZENESW } else if e & (L | RI) != 0 { IDC_SIZEWE } else if e != 0 { IDC_SIZENS } else { match v.cursor() { 1 => IDC_HAND, 2 => IDC_IBEAM, 3 => IDC_CROSS, _ => IDC_ARROW } }
            });
            if let Some(c) = c { SetCursor(LoadCursorW(None, c).unwrap_or_default()); return LRESULT(1); }
            None
        }
        WM_MOUSEACTIVATE if i == TOAST => return LRESULT(MA_NOACTIVATE as isize),
        WM_ACTIVATE => { if i == MAIN && w.0 & 0xFFFF == 0 && BOTTOM.load(Relaxed) { let _ = SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE); } with(|a| { a.wins[i].v.dirty = true; }); None }
        WM_DPICHANGED | WM_DPICHANGED_AFTERPARENT => with(|a| a.stale = true),
        WM_DISPLAYCHANGE if i == MAIN => with(|a| { a.after(1000, place); }),
        WM_CLOSE => Some(()),
        // Si se reinicia el Explorador se lleva la ventana: se vuelve a crear.
        WM_DESTROY => { let _ = with(|a| { let w = &mut a.wins[i]; (w.hwnd, w.blur, w.shown, w.blurred) = (HWND::default(), HWND::default(), false, false); w.v.hwnd = HWND::default(); if i == MAIN && !a.quit { a.after(2000, |a| { make(a, MAIN); a.layer(); }); } }); None }
        _ => None,
    };
    if done.is_some() { LRESULT(0) } else { DefWindowProcW(hwnd, m, w, l) }
}

// ---------- Bandeja ----------
fn tray(add: bool) {
    unsafe {
        let mut n = NOTIFYICONDATAW { cbSize: std::mem::size_of::<NOTIFYICONDATAW>() as u32, hWnd: h(HUB.load(Relaxed)), uID: 1, uFlags: NIF_MESSAGE | NIF_ICON | NIF_TIP, uCallbackMessage: TRAY, ..Default::default() };
        // Con el dibujo de su tamaño: reducir el de 32 lo deja borroso.
        n.hIcon = LoadImageW(GetModuleHandleW(None).unwrap_or_default(), PCWSTR(1 as _), IMAGE_ICON, GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), LR_SHARED).map(|i| HICON(i.0)).unwrap_or_default();
        for (a, b) in n.szTip.iter_mut().zip("Enfoca".encode_utf16()) { *a = b; }
        let _ = Shell_NotifyIconW(if add { NIM_ADD } else { NIM_DELETE }, &n);
    }
}
type Item = (String, Box<dyn FnOnce(&mut App)>);
fn menu() {
    let Some(l) = with(|a| {
        let s = a.s();
        let mut l: Vec<Item> = vec![];
        fn add(l: &mut Vec<Item>, s: impl Into<String>, f: impl FnOnce(&mut App) + 'static) { l.push((s.into(), Box::new(f))); }
        let c = s.compact;
        add(&mut l, t("Mostrar panel", "Show panel"), |a| a.reveal());
        add(&mut l, if c { t("Panel completo", "Full panel") } else { t("Modo compacto", "Compact mode") }, move |a| { a.go(if c { Page::Today } else { Page::Mini }); a.reveal(); });
        add(&mut l, format!("{}{}", t("Agregar tarea", "Add task"), if a.hot_ok && s.shortcut != crate::settings::KEYS[3] { format!("  ({})", crate::lang::show(&s.shortcut)) } else { String::new() }), small::quick);
        add(&mut l, if a.b.d.running { t("Pausar", "Pause") } else if a.b.d.phase == crate::data::Phase::Idle { t("Empezar foco", "Start focus") } else { t("Continuar", "Resume") }, |a| a.b.play_pause());
        add(&mut l, "", |_| ());
        if a.b.quiet() { add(&mut l, format!("{}{}", t("Reactivar avisos, en silencio hasta las ", "Turn alerts back on, muted until "), a.b.quiet_until.hm()), |a| a.b.hush(0)); } else {
            add(&mut l, t("Silenciar avisos 30 min", "Mute alerts for 30 min"), |a| a.b.hush(30));
            add(&mut l, t("Silenciar avisos 2 h", "Mute alerts for 2 h"), |a| a.b.hush(120));
        }
        add(&mut l, "", |_| ());
        add(&mut l, t("Ajustes", "Settings"), App::open_settings);
        add(&mut l, t("Buscar actualizaciones", "Check for updates"), App::open_updates);
        add(&mut l, t("Salir", "Exit"), |a| a.quit = true);
        l
    }) else { return };
    unsafe {
        let Ok(m) = CreatePopupMenu() else { return };
        for (i, x) in l.iter().enumerate() { let _ = if x.0.is_empty() { AppendMenuW(m, MF_SEPARATOR, 0, None) } else { AppendMenuW(m, MF_STRING, i + 1, PCWSTR(wide(&x.0).as_ptr())) }; }
        let (mut p, hub) = (POINT::default(), h(HUB.load(Relaxed)));
        let _ = GetCursorPos(&mut p);
        let _ = SetForegroundWindow(hub);
        let n = TrackPopupMenu(m, TPM_RETURNCMD | TPM_RIGHTBUTTON, p.x, p.y, 0, hub, None).0 as usize;
        let _ = PostMessageW(hub, WM_NULL, WPARAM(0), LPARAM(0));
        let _ = DestroyMenu(m);
        if let Some((_, f)) = n.checked_sub(1).and_then(|n| l.into_iter().nth(n)) { with(|a| { f(a); a.stale = true; }); }
    }
}
unsafe extern "system" fn hub(hwnd: HWND, m: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    thread_local! { static BORN: u32 = unsafe { RegisterWindowMessageW(w!("TaskbarCreated")) }; }
    match m {
        WAKE => { with(|a| a.wake()); }
        WM_TIMER => { spin(); }
        WM_HOTKEY => { with(small::quick); }
        TRAY if l.0 as u32 == WM_LBUTTONUP => { with(|a| a.reveal()); }
        TRAY if l.0 as u32 == WM_RBUTTONUP => menu(),
        REVEAL => if let Some((w, on)) = with(|a| (a.wins[MAIN].hwnd, a.s().on_top)) {
            let f = SWP_NOSIZE | SWP_NOMOVE;
            let _ = SetWindowPos(w, HWND_TOPMOST, 0, 0, 0, 0, f);
            if !on { let _ = SetWindowPos(w, HWND_NOTOPMOST, 0, 0, 0, 0, f); }
            let _ = SetForegroundWindow(w);
        },
        WM_QUERYENDSESSION => { with(|a| a.finish()); return LRESULT(1); }
        WM_ENDSESSION => { with(|a| a.finish()); }
        _ if m == BORN.with(|b| *b) => tray(true),
        _ => return DefWindowProcW(hwnd, m, w, l),
    }
    LRESULT(0)
}

unsafe extern "system" fn plain(h: HWND, m: u32, w: WPARAM, l: LPARAM) -> LRESULT { DefWindowProcW(h, m, w, l) }

// ---------- Arranque ----------
fn make(a: &mut App, i: usize) {
    let ex = WS_EX_LAYERED | WS_EX_TOOLWINDOW | if i == MAIN { WINDOW_EX_STYLE(0) } else { WS_EX_TOPMOST } | if i == TOAST { WS_EX_NOACTIVATE } else { WINDOW_EX_STYLE(0) };
    let n = [t("Enfoca", "Enfoca"), t("Aviso", "Alert"), t("Agregar tarea", "Add task"), t("Pausa", "Pause")][i];
    unsafe {
        let Ok(w) = CreateWindowExW(ex, w!("Enfoca"), PCWSTR(wide(n).as_ptr()), WS_POPUP, 0, 0, 10, 10, None, None, GetModuleHandleW(None).unwrap_or_default(), None) else { return };
        SetWindowLongPtrW(w, GWLP_USERDATA, i as isize);
        a.wins[i].hwnd = w;
        a.wins[i].v.hwnd = w;
        a.wins[i].size = (0, 0);
        a.wins[i].want = i == MAIN;
        a.stale = true;
    }
}
/// Una vuelta: hace lo que toca y dice cuánto dormir. None: hay que salir.
fn spin() -> Option<u32> {
    let w = with(|a| { let w = a.step(); (w.min(tip(a)), a.modal.take(), a.quit) });
    let (wait, modal, quit) = w.unwrap_or((50, None, false));
    if let Some(m) = modal { let f = m(); with(|a| { f(a); a.stale = true; }); return Some(0); }
    (!quit).then_some(wait)
}
pub fn main_loop(a: App) {
    unsafe {
        let hi = GetModuleHandleW(None).unwrap_or_default();
        let arrow = LoadCursorW(None, IDC_ARROW).unwrap_or_default();
        for (n, p, s) in [(w!("Enfoca"), proc as unsafe extern "system" fn(HWND, u32, WPARAM, LPARAM) -> LRESULT, CS_DBLCLKS), (w!("EnfocaCentro"), hub, Default::default()), (w!("EnfocaFondo"), plain, Default::default())] {
            RegisterClassW(&WNDCLASSW { lpfnWndProc: Some(p), hInstance: hi.into(), lpszClassName: n, style: s, hCursor: arrow, hIcon: LoadIconW(hi, PCWSTR(1 as _)).unwrap_or_default(), ..Default::default() });
        }
        let Ok(c) = CreateWindowExW(WS_EX_TOOLWINDOW, w!("EnfocaCentro"), w!("Enfoca"), WS_POPUP, 0, 0, 0, 0, None, None, hi, None) else { return };
        HUB.store(c.0 as isize, Relaxed);
        APP.with(|x| *x.borrow_mut() = Some(a));
        with(|a| {
            a.hot_ok = hot_key(&a.s().shortcut.clone());
            for i in 0..4 { make(a, i); }
            a.layer();
            crate::setup::opened(a);
        });
        tray(true);
        // En un menú o un diálogo el bucle es de Windows: con esto el reloj sigue.
        SetTimer(c, 1, 500, None);
        let mut m = MSG::default();
        'out: loop {
            while PeekMessageW(&mut m, None, 0, 0, PM_REMOVE).as_bool() { if m.message == WM_QUIT { break 'out; } let _ = TranslateMessage(&m); DispatchMessageW(&m); }
            let Some(w) = spin() else { break };
            MsgWaitForMultipleObjectsEx(None, w, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
        }
        with(|a| a.finish());
        let _ = UnregisterHotKey(c, 1);
        tray(false);
        // Ya está todo guardado. Salir de golpe: Direct3D falla si se libera junto con el hilo.
        let _ = windows::Win32::System::Threading::TerminateProcess(windows::Win32::System::Threading::GetCurrentProcess(), 0);
    }
}
