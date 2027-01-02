//! Idioma: cada texto se escribe una vez, con sus dos versiones juntas, así no puede faltar una traducción.
use crate::time::Time;
use std::sync::atomic::{AtomicBool, Ordering::Relaxed};
use windows::Win32::Globalization::GetUserDefaultUILanguage;

static EN: AtomicBool = AtomicBool::new(false);
pub fn en() -> bool { EN.load(Relaxed) }
pub fn t(es: &'static str, english: &'static str) -> &'static str { if en() { english } else { es } }
/// "" sigue el idioma de Windows; los que no son español ven inglés.
pub fn set(id: &str) { EN.store(if id.is_empty() { (unsafe { GetUserDefaultUILanguage() } & 0x3FF) != 0x0A } else { id == "en" }, Relaxed); }
/// El idioma guardado, para los mensajes de antes de abrir los datos.
pub fn peek(dir: &std::path::Path) { let s = std::fs::read_to_string(dir.join("datos.json")).unwrap_or_default(); set(crate::json::J::parse(&s).as_ref().and_then(|j| j.get("D")).and_then(|d| d.get("S")).and_then(|s| s.str("Lang")).unwrap_or("")); }
pub fn id() -> &'static str { if en() { "en" } else { "es" } }

/// Cantidad con su palabra: "1 día", "3 días".
pub fn n(n: i32, es1: &str, es: &str, en1: &str, english: &str) -> String { format!("{n} {}", if en() { if n == 1 { en1 } else { english } } else if n == 1 { es1 } else { es }) }
pub fn pct(v: f64) -> String { format!("{}{}", v.round_ties_even(), if en() { "%" } else { " %" }) }

const DAYS: [[&str; 7]; 2] = [["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"], ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"]];
const MONTHS: [[&str; 12]; 2] = [["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"],
    ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"]];
pub fn weekday(d: Time) -> &'static str { DAYS[en() as usize][d.weekday() as usize] }
fn month(d: Time) -> &'static str { MONTHS[en() as usize][d.ymd().1 as usize - 1] }
fn month3(d: Time) -> &'static str { if !en() && d.ymd().1 == 9 { "sept" } else { &month(d)[..3] } }
/// "29 dic" o "Dec 29"
pub fn short(d: Time) -> String { let n = d.ymd().2; if en() { format!("{} {n}", month3(d)) } else { format!("{n} {}", month3(d)) } }
/// "lunes 5" o "Mon, Jan 5"
pub fn day(d: Time) -> String { let n = d.ymd().2; if en() { format!("{}, {} {n}", &weekday(d)[..3], month3(d)) } else { format!("{} {n}", weekday(d)) } }
pub fn long_day(d: Time) -> String { let n = d.ymd().2; if en() { format!("{}, {} {n}", weekday(d), month(d)) } else { format!("{} {n} de {}", weekday(d), month(d)) } }
pub fn date(d: Time) -> String { let n = d.ymd().2; if en() { format!("{} {n}", month(d)) } else { format!("{n} de {}", month(d)) } }
/// De lunes a domingo, para elegir días.
pub fn week() -> [&'static str; 7] { if en() { ["M", "T", "W", "T", "F", "S", "S"] } else { ["L", "M", "X", "J", "V", "S", "D"] } }
pub fn letter(d: i32) -> &'static str { let d = d as usize; &t("DLMXJVS", "SMTWTFS")[d..d + 1] }

/// Lo que se guarda en datos.json no cambia con el idioma; solo cambia cómo se muestra.
pub fn show(id: &str) -> &str {
    let (es, e) = match id {
        "Bosque" => ("Bosque", "Forest"), "Lavanda" => ("Lavanda", "Lavender"), "Papel" => ("Papel", "Paper"), "Propio" => ("Propio", "Custom"),
        "Inflada" => ("Inflada", "Puffy"), "Minimalista" => ("Minimalista", "Minimal"), "Fina" => ("Fina", "Thin"), "Técnica" => ("Técnica", "Technical"), "A mano" => ("A mano", "Handwritten"),
        "Juguete" => ("Juguete", "Toy"), "Suave" => ("Suave", "Soft"), "Recta" => ("Recta", "Square"),
        "Arpa" => ("Arpa", "Harp"), "Vibráfono" => ("Vibráfono", "Vibraphone"), "Campanas de mano" => ("Campanas de mano", "Handbells"),
        "Ctrl + Alt + Espacio" => ("Ctrl + Alt + Espacio", "Ctrl + Alt + Space"), "Ctrl + Shift + Espacio" => ("Ctrl + Shift + Espacio", "Ctrl + Shift + Space"), "Apagado" => ("Ninguno", "None"),
        _ => return id,
    };
    t(es, e)
}
