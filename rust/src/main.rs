#![cfg_attr(not(test), windows_subsystem = "windows")]
//! Enfoca: agenda, tareas del día, pomodoro, rachas y avisos.
#[macro_use]
mod data;
mod activity;
mod activity_ui;
mod agenda;
mod app;
mod brain;
mod draw;
mod el;
mod ics;
mod json;
mod lang;
mod net;
mod pages;
mod projects;
mod projects_ui;
mod settings;
mod setup;
mod small;
#[cfg(test)]
mod shots;
mod solo;
mod sound;
mod streaks;
#[cfg(test)]
mod tests;
mod theme;
mod time;
mod today;
mod updater;
mod view;
mod watch;
mod weather;
mod win;

pub fn wide(s: &str) -> Vec<u16> { s.encode_utf16().chain(Some(0)).collect() }
/// Un número al azar menor que `n`.
pub fn dice(n: usize) -> usize { (windows::core::GUID::new().map_or(0, |g| g.to_u128()) % n.max(1) as u128) as usize }
/// Llegó algo de otro hilo: que la ventana mire.
pub fn wake() { let h = win::HUB.load(std::sync::atomic::Ordering::Relaxed); if h != 0 { unsafe { let _ = windows::Win32::UI::WindowsAndMessaging::PostMessageW(windows::Win32::Foundation::HWND(h as _), win::WAKE, windows::Win32::Foundation::WPARAM(0), windows::Win32::Foundation::LPARAM(0)); } } }

fn main() {
    std::panic::set_hook(Box::new(|p| setup::log(&p.to_string())));
    unsafe { let _ = windows::Win32::System::Com::CoInitializeEx(None, windows::Win32::System::Com::COINIT_APARTMENTTHREADED); }
    if !setup::begin() { return; }
    let (mut d, place) = match data::load() {
        Ok(d) => d,
        Err(e) => { setup::log(&e.to_string()); win::message(&format!("{}{}", lang::t("Otro programa está usando el archivo de tus tareas. La app no se abrió para no dañarlo. Prueba de nuevo en un momento.\n\n", "Another program is using your tasks file. The app didn't open, to avoid damaging it. Try again in a moment.\n\n"), data::dir().display()), false); return; }
    };
    if d.s.lang.is_empty() && d.welcomed { d.s.lang = "es".into(); } // ya la usabas en español: no cambia sola
    lang::set(&d.s.lang);
    win::main_loop(app::App::new(brain::Brain::new(d, place), true));
}
