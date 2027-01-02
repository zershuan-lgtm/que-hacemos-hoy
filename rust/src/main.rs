#![cfg_attr(not(test), windows_subsystem = "windows")]
//! Enfoca: agenda, tareas del día, pomodoro, rachas y avisos.
#[macro_use]
mod data;
mod activity;
mod agenda;
mod brain;
mod ics;
mod json;
mod lang;
mod net;
mod projects;
#[cfg(test)]
mod tests;
mod time;
mod weather;

pub fn wide(s: &str) -> Vec<u16> { s.encode_utf16().chain(Some(0)).collect() }
/// Un número al azar menor que `n`.
pub fn dice(n: usize) -> usize { (windows::core::GUID::new().map_or(0, |g| g.to_u128()) % n.max(1) as u128) as usize }
/// Llegó algo de la red: que la ventana mire.
pub fn wake() {}

fn main() {}
