//! Los datos y cómo se guardan. El archivo es el mismo de siempre: %APPDATA%\Enfoca\datos.json.
use crate::json::J;
use crate::time::{self, Time};
use std::collections::BTreeMap;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering::SeqCst};
use std::sync::{Condvar, Mutex};
use std::time::Duration;

/// Algo que se guarda en JSON. Lo que falta o no se entiende queda con su valor inicial.
pub trait Js: Sized { fn read(j: &J) -> Option<Self>; fn write(&self, o: &mut String); }
impl Js for bool { fn read(j: &J) -> Option<bool> { if let J::Bool(b) = j { Some(*b) } else { None } } fn write(&self, o: &mut String) { o.push_str(if *self { "true" } else { "false" }); } }
impl Js for f64 { fn read(j: &J) -> Option<f64> { if let J::Num(n) = j { Some(*n) } else { None } } fn write(&self, o: &mut String) { if self.is_finite() { o.push_str(&self.to_string()); } else { o.push('0'); } } }
impl Js for i32 { fn read(j: &J) -> Option<i32> { f64::read(j).map(|n| n as i32) } fn write(&self, o: &mut String) { o.push_str(&self.to_string()); } }
impl Js for i64 { fn read(j: &J) -> Option<i64> { f64::read(j).map(|n| n as i64) } fn write(&self, o: &mut String) { o.push_str(&self.to_string()); } }
impl Js for String {
    fn read(j: &J) -> Option<String> { if let J::Str(s) = j { Some(s.clone()) } else { None } }
    fn write(&self, o: &mut String) {
        o.push('"');
        for c in self.chars() {
            match c { '"' => o.push_str("\\\""), '\\' => o.push_str("\\\\"), '\n' => o.push_str("\\n"), '\r' => o.push_str("\\r"), '\t' => o.push_str("\\t"), c if c < ' ' => o.push_str(&format!("\\u{:04x}", c as u32)), c => o.push(c) }
        }
        o.push('"');
    }
}
impl<T: Js> Js for Option<T> { fn read(j: &J) -> Option<Self> { Some(if *j == J::Null { None } else { T::read(j) }) } fn write(&self, o: &mut String) { match self { Some(v) => v.write(o), None => o.push_str("null") } } }
impl<T: Js> Js for Vec<T> {
    fn read(j: &J) -> Option<Self> { if let J::Arr(a) = j { Some(a.iter().filter_map(T::read).collect()) } else { None } }
    fn write(&self, o: &mut String) { o.push('['); for (i, v) in self.iter().enumerate() { if i > 0 { o.push(','); } v.write(o); } o.push(']'); }
}
impl<T: Js> Js for BTreeMap<String, T> {
    fn read(j: &J) -> Option<Self> { if let J::Obj(a) = j { Some(a.iter().filter_map(|(k, v)| Some((k.clone(), T::read(v)?))).collect()) } else { None } }
    fn write(&self, o: &mut String) { o.push('{'); for (i, (k, v)) in self.iter().enumerate() { if i > 0 { o.push(','); } k.write(o); o.push(':'); v.write(o); } o.push('}'); }
}

/// Declara un tipo guardable: campo "NombreEnElArchivo": tipo = valor inicial.
macro_rules! record { ($(#[$m:meta])* $n:ident { $($f:ident $k:literal : $t:ty = $d:expr),* $(,)? }) => {
    $(#[$m])* #[derive(Clone, Debug, PartialEq)] pub struct $n { $(pub $f: $t),* }
    impl Default for $n { fn default() -> Self { $n { $($f: $d),* } } }
    impl crate::data::Js for $n {
        fn read(j: &crate::json::J) -> Option<Self> {
            if !matches!(j, crate::json::J::Obj(_)) { return None; }
            let mut r = Self::default();
            $(if let Some(v) = j.get($k).and_then(<$t as crate::data::Js>::read) { r.$f = v; })*
            Some(r)
        }
        fn write(&self, o: &mut String) {
            let mut sep = '{';
            $(o.push(sep); o.push_str(concat!("\"", $k, "\":")); crate::data::Js::write(&self.$f, o); sep = ',';)*
            let _ = sep;
            o.push('}');
        }
    }
} }

/// Identificador al azar, como los que ya hay.
pub fn new_id() -> String { let g = windows::core::GUID::new().unwrap_or_default(); format!("{:032x}", g.to_u128()) }
fn strs(v: &[&str]) -> Vec<String> { v.iter().map(|s| s.to_string()).collect() }

record!(Step { title "Title": String = String::new(), done "Done": bool = false });
record!(Task {
    id "Id": String = new_id(), title "Title": String = String::new(), done "Done": bool = false, day "Day": String = String::new(), done_day "DoneDay": String = String::new(),
    pomos "Pomos": i32 = 0, xp "Xp": i32 = 0,
    // Hora opcional "HH:mm" y día en que ya avisó.
    at "At": String = String::new(), reminded "Reminded": String = String::new(), steps "Steps": Vec<Step> = vec![],
});
impl Task { pub fn next(&self) -> Option<&Step> { self.steps.iter().find(|s| !s.done) } }

record!(/// Rutina que se repite. `log` guarda minutos por día (o 1 si es solo marcar).
Habit {
    id "Id": String = new_id(), title "Title": String = String::new(), at "At": String = String::new(), reminded "Reminded": String = String::new(), rescued "Rescued": String = String::new(),
    created "Created": String = String::new(), checked_to "CheckedTo": String = String::new(), xp_day "XpDay": String = String::new(), shield_day "ShieldDay": String = String::new(),
    minutes "Minutes": i32 = 0, best "Best": i32 = 0, shields "Shields": i32 = 0, xp_today "XpToday": i32 = 0,
    days "Days": Vec<i32> = (0..7).collect(), log "Log": BTreeMap<String, i32> = BTreeMap::new(), shielded "Shielded": Vec<String> = vec![],
});
impl Habit {
    /// Versión mini: con 5 minutos la racha sigue viva.
    pub fn mini(&self) -> i32 { if self.minutes == 0 { 1 } else { self.minutes.min(5) } }
    pub fn done(&self, d: Time) -> i32 { self.log.get(&d.key()).copied().unwrap_or(0) }
    pub fn kept(&self, d: Time) -> bool { self.done(d) >= self.mini() }
    pub fn full(&self, d: Time) -> bool { self.done(d) >= self.minutes.max(1) }
    /// Cambia la meta sin borrar los días ya ganados.
    pub fn set_minutes(&mut self, m: i32) {
        if m == self.minutes { return; }
        let (full, mini, nm, today) = (self.minutes.max(1), self.mini(), if m == 0 { 1 } else { m.min(5) }, time::today());
        for (k, v) in self.log.iter_mut() { if *k != today || *v >= mini { *v = if *v >= full { m.max(1) } else if *v >= mini { nm } else { 0 }; } }
        self.minutes = m;
    }
    pub fn due(&self, d: Time) -> bool { self.days.contains(&d.weekday()) }
    pub fn streak_at(&self, d: Time) -> i32 {
        let (mut n, mut d) = (0, d.date());
        for _ in 0..3660 {
            let k = d.key();
            if k < self.created { break; }
            if self.kept(d) { n += 1; } else if self.due(d) && !self.shielded.contains(&k) { break; }
            d = d.add_days(-1);
        }
        n
    }
    /// Hoy sin hacer todavía no rompe nada.
    pub fn streak(&self) -> i32 { let t = time::now().date(); if self.kept(t) { self.streak_at(t) } else { self.streak_at(t.add_days(-1)) } }
}

record!(/// Un pedazo de proyecto. `extra`: solo si sobra tiempo.
Part { id "Id": String = new_id(), title "Title": String = String::new(), done_day "DoneDay": String = String::new(), size "Size": i32 = 60, xp "Xp": i32 = 0, spent "Spent": f64 = 0.0, extra "Extra": bool = false, done "Done": bool = false });
impl Part {
    /// Lo que falta. Si ya se pasó de lo calculado, todavía queda un resto.
    pub fn left(&self) -> f64 { if self.done { 0.0 } else { (self.size as f64 * 0.2).max(self.size as f64 - self.spent) } }
}
record!(/// El tiempo está fijo; lo que se achica es el proyecto.
Project {
    id "Id": String = new_id(), title "Title": String = String::new(), goal "Goal": String = String::new(), at "At": String = String::new(),
    // borrador, espera, activo, listo, chico, dejado
    state "State": String = "borrador".into(),
    start "Start": String = String::new(), end "End": String = String::new(), closed "Closed": String = String::new(), reminded "Reminded": String = String::new(), review "Review": String = String::new(), end_day "EndDay": String = String::new(),
    limit "Limit": i32 = 14, mins "Mins": i32 = 45, version "Version": i32 = 1, crunched "Crunched": bool = false,
    days "Days": Vec<i32> = vec![1, 2, 3, 4, 5], parts "Parts": Vec<Part> = vec![], later "Later": Vec<Part> = vec![], log "Log": BTreeMap<String, i32> = BTreeMap::new(),
});
impl Project {
    fn date(s: &str) -> Time { Time::from_key(s).unwrap_or_else(|| time::now().date()) }
    pub fn reviewed(&self) -> Time { Self::date(&self.review) }
    pub fn from(&self) -> Time { Self::date(&self.start) }
    pub fn to(&self) -> Time { if self.end.is_empty() { self.from().add_days(self.limit as i64 - 1) } else { Self::date(&self.end) } }
    pub fn done(&self, d: Time) -> i32 { self.log.get(&d.key()).copied().unwrap_or(0) }
    pub fn due(&self, d: Time) -> bool { self.days.contains(&d.weekday()) }
    fn days_between(&self, a: Time) -> impl Iterator<Item = Time> + '_ { let to = self.to(); std::iter::successors(Some(a), |d| Some(d.add_days(1))).take_while(move |d| *d <= to).filter(|d| self.due(*d)) }
    /// Todos los minutos que le diste, de punta a punta.
    pub fn budget(&self) -> i32 { self.days_between(self.from()).count() as i32 * self.mins }
    /// Los que quedan desde hoy.
    pub fn time_left(&self) -> i32 { let t = time::now().date(); self.days_between(t.max(self.from())).map(|d| if d == t { (self.mins - self.done(d)).max(0) } else { self.mins }).sum() }
    /// Hoy cuenta.
    pub fn days_left(&self) -> i32 { ((self.to() - time::now().date()) / time::DAY) as i32 + 1 }
    pub fn over(&self) -> bool { self.state == "activo" && self.days_left() <= 0 }
    pub fn time_used(&self) -> f64 { let b = self.budget(); if b == 0 { 0.0 } else { 1.0 - self.time_left() as f64 / b as f64 } }
    pub fn work_done(&self) -> f64 { let all: i32 = self.parts.iter().map(|p| p.size).sum(); if all == 0 { 0.0 } else { self.parts.iter().map(|p| p.size as f64 - p.left()).sum::<f64>() / all as f64 } }
    pub fn need(&self, extras: bool) -> f64 { self.parts.iter().filter(|p| extras || !p.extra).map(Part::left).sum() }
    /// La que toca: primero lo imprescindible.
    pub fn next(&self) -> Option<&Part> { self.parts.iter().find(|p| !p.done && !p.extra).or_else(|| self.parts.iter().find(|p| !p.done)) }
    pub fn spent(&self) -> i32 { self.log.values().sum() }
    pub fn complete(&self) -> bool { !self.parts.is_empty() && self.parts.iter().all(|p| p.extra || p.done) }
}

record!(/// Tope de un programa o de una página.
Limit {
    id "Id": String = new_id(), key "Key": String = String::new(), name "Name": String = String::new(),
    // aviso, pausa o firme
    mode "Mode": String = "pausa".into(),
    // Por día; 0 = cerrado siempre, -1 = sin tope.
    min "Min": i32 = 30, in_focus "InFocus": bool = true, in_work "InWork": bool = false,
    pass_until "PassUntil": i64 = 0, pass_day "PassDay": String = String::new(), free_day "FreeDay": String = String::new(), warned "Warned": String = String::new(), passes "Passes": i32 = 0,
});
record!(/// Colores propios: nombre del color -> #RRGGBB, uno para claro y otro para oscuro.
Scheme { light "Light": BTreeMap<String, String> = BTreeMap::new(), dark "Dark": BTreeMap<String, String> = BTreeMap::new() });
record!(CalLink { name "Name": String = String::new(), secret "Secret": String = String::new() });
record!(Settings {
    dark "Dark": bool = true, focus_min "FocusMin": i32 = 25, short_min "ShortMin": i32 = 5, long_min "LongMin": i32 = 15, long_every "LongEvery": i32 = 4, auto_start "AutoStart": bool = false,
    leads "Leads": Vec<i32> = vec![15, 5, 0], lang "Lang": String = String::new(), tone "Tone": String = "Arpa".into(),
    modules "Modules": Vec<String> = strs(&["reloj", "clima", "agenda", "pomodoro", "tareas"]), mod_order "ModOrder": Vec<String> = vec![],
    day_from "DayFrom": i32 = 8, day_to "DayTo": i32 = 23, city "City": String = String::new(), lat "Lat": f64 = 0.0, lon "Lon": f64 = 0.0, game "Game": bool = true,
    palette "Palette": String = "Papel".into(), font "Font": String = "Técnica".into(), shape "Shape": String = "Recta".into(), custom "Custom": Scheme = Scheme::default(),
    // Qué tan sólido queda sin el cursor: 0 es vidrio limpio. `frost`: desenfocar lo de atrás.
    glass "Glass": bool = true, glass_pct "GlassPct": i32 = 10, frost "Frost": bool = false, volume "Volume": i32 = 60,
    // 0 tranqui, 1 normal, 2 intenso
    intensity "Intensity": i32 = 1, on_top "OnTop": bool = false, solo "Solo": bool = false,
    win_w "WinW": f64 = 340.0, win_h "WinH": f64 = 620.0, scale "Scale": i32 = 100,
    compact "Compact": bool = false, mini_w "MiniW": f64 = 268.0, mini_scale "MiniScale": i32 = 100, mini_tasks "MiniTasks": i32 = 3, mini_x "MiniX": Option<f64> = None, mini_y "MiniY": Option<f64> = None,
    mini_mods "MiniMods": Vec<String> = strs(&["reloj", "clima"]), mini_order "MiniOrder": Vec<String> = vec![],
    shortcut "Shortcut": String = "Ctrl + Alt + Espacio".into(), calendars "Calendars": Vec<CalLink> = vec![],
});

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Phase { Idle, Focus, Short, Long }
impl Js for Phase {
    fn read(j: &J) -> Option<Phase> { Some(match i32::read(j)? { 1 => Phase::Focus, 2 => Phase::Short, 3 => Phase::Long, _ => Phase::Idle }) }
    fn write(&self, o: &mut String) { (*self as i32).write(o); }
}
record!(Data {
    s "S": Settings = Settings::default(), tasks "Tasks": Vec<Task> = vec![], habits "Habits": Vec<Habit> = vec![], projects "Projects": Vec<Project> = vec![],
    // El borrador no se pierde al cerrar.
    draft "Draft": Option<Project> = None,
    // Avisos pospuestos: clave -> cuándo vuelven.
    snoozes "Snoozes": BTreeMap<String, i64> = BTreeMap::new(),
    // Registrar el uso: apagado hasta que lo prendas.
    track "Track": bool = false, limits "Limits": Vec<Limit> = vec![], marks "Marks": BTreeMap<String, String> = BTreeMap::new(),
    work_from "WorkFrom": i32 = 9, work_to "WorkTo": i32 = 18, work_days "WorkDays": Vec<i32> = vec![1, 2, 3, 4, 5], day_said "DaySaid": String = String::new(), week_said "WeekSaid": String = String::new(),
    focus_task "FocusTask": String = String::new(), focus_habit "FocusHabit": String = String::new(), focus_part "FocusPart": String = String::new(),
    xp "Xp": i32 = 0, wins_today "WinsToday": i32 = 0, wins_day "WinsDay": String = String::new(), tip_day "TipDay": String = String::new(), welcomed "Welcomed": bool = false,
    greeted_day "GreetedDay": String = String::new(), tomorrow_day "TomorrowDay": String = String::new(), pomo_day "PomoDay": String = String::new(),
    pomos_today "PomosToday": i32 = 0, cycle "Cycle": i32 = 0, phase "Phase": Phase = Phase::Idle, running "Running": bool = false,
    // Hora local a la que termina, si corre; lo que falta, si está en pausa.
    end "EndTicks": i64 = 0, left "LeftSec": f64 = 0.0, total "TotalSec": f64 = 0.0,
});
/// El archivo entero. La posición va aparte, como texto.
#[derive(Default)]
pub struct Place { pub x: Option<f64>, pub y: Option<f64> }

// ---------- Disco ----------
thread_local! { static DIR: std::cell::RefCell<PathBuf> = std::cell::RefCell::new(
    std::env::var_os("ENFOCA_DATOS").map(PathBuf::from).unwrap_or_else(|| PathBuf::from(std::env::var_os("APPDATA").unwrap_or_default()).join("Enfoca"))); }
pub fn dir() -> PathBuf { DIR.with(|d| d.borrow().clone()) }
pub fn set_dir(p: PathBuf) { DIR.with(|d| *d.borrow_mut() = p); }
fn file() -> PathBuf { dir().join("datos.json") }
/// El último guardado no pudo: se reintenta.
pub static FAILED: AtomicBool = AtomicBool::new(false);

/// Un antivirus o una copia de seguridad pueden tener el archivo tomado un instante.
fn read_file(f: &Path) -> std::io::Result<String> {
    for i in 0.. { match std::fs::read(f) { Ok(b) => return Ok(String::from_utf8_lossy(&b).into_owned()), Err(e) if i == 20 => return Err(e), _ => std::thread::sleep(Duration::from_millis(100)) } }
    unreachable!()
}
pub fn set_aside(f: &Path) { let _ = std::fs::copy(f, dir().join(format!("danado-{}-{}", time::now().0, f.file_name().unwrap_or_default().to_string_lossy()))); }

/// Error si los datos existen pero no se dejan leer: es mejor no abrir que pisarlos.
pub fn load() -> std::io::Result<(Data, Place)> {
    for f in [file(), file().with_extension("json.bak")] {
        if !f.exists() { continue; }
        // Si no se deja leer tampoco vale la copia: es más vieja y terminaría pisando al original.
        let text = read_file(&f)?;
        let j = J::parse(&text);
        if let Some(d) = j.as_ref().and_then(|j| j.get("D")).and_then(Data::read) {
            let p = |k| j.as_ref().and_then(|j| j.str(k)).and_then(|s| s.parse().ok()).filter(|v: &f64| v.is_finite());
            return Ok((d, Place { x: p("X"), y: p("Y") }));
        }
        set_aside(&f); // archivo roto: queda aparte y se prueba la copia
    }
    Ok((Data::default(), Place::default()))
}
pub fn to_json(d: &Data, p: &Place) -> String {
    let n = |v: Option<f64>| v.map_or(String::new(), |v| v.to_string());
    let mut o = String::from("{\"D\":");
    d.write(&mut o);
    o.push_str(&format!(",\"X\":\"{}\",\"Y\":\"{}\"}}", n(p.x), n(p.y)));
    o
}
pub fn save(d: &Data, p: &Place) { put(file(), to_json(d, p), true); }

// Se guarda en otro hilo: un clic no espera al disco. Si llegan varios seguidos, vale el último.
static WAITING: Mutex<(Vec<(PathBuf, String, bool)>, bool)> = Mutex::new((Vec::new(), false));
static IDLE: Condvar = Condvar::new();
pub fn put(f: PathBuf, text: String, bak: bool) {
    let mut w = WAITING.lock().unwrap();
    w.0.retain(|x| x.0 != f);
    w.0.push((f, text, bak));
    if w.1 { return; }
    w.1 = true;
    std::thread::spawn(|| loop {
        let (f, t, bak) = { let mut w = WAITING.lock().unwrap(); if w.0.is_empty() { w.1 = false; IDLE.notify_all(); return; } w.0.remove(0) };
        let ok = write(&f, &t, bak);
        if bak { FAILED.store(!ok, SeqCst); }
    });
}
/// Antes de cerrar: espera a que todo esté en el disco.
pub fn flush() { let w = WAITING.lock().unwrap(); let _ = IDLE.wait_timeout_while(w, Duration::from_secs(5), |w| w.1); }

/// Escribe entero o no escribe: nunca deja un archivo por la mitad.
fn write(f: &Path, text: &str, bak: bool) -> bool {
    use std::io::Write;
    let ext = |e: &str| { let mut s = f.as_os_str().to_owned(); s.push(e); PathBuf::from(s) };
    for i in 0..4 {
        if i > 0 { std::thread::sleep(Duration::from_millis(40)); }
        let go = || -> std::io::Result<()> {
            if let Some(d) = f.parent() { std::fs::create_dir_all(d)?; }
            let tmp = ext(".tmp");
            let mut o = std::fs::File::create(&tmp)?;
            o.write_all(text.as_bytes())?;
            o.sync_all()?; // en el disco, no solo en memoria
            drop(o);
            // La copia se hace aparte, así en ningún momento falta el archivo.
            if bak && f.exists() { std::fs::copy(f, ext(".bak.tmp"))?; std::fs::rename(ext(".bak.tmp"), ext(".bak"))?; }
            std::fs::rename(&tmp, f)
        };
        if go().is_ok() { return true; }
    }
    false
}

// La dirección secreta del calendario se guarda cifrada con la cuenta de Windows.
use windows::Win32::Foundation::{LocalFree, HLOCAL};
use windows::Win32::Security::Cryptography::*;
fn dpapi(d: &[u8], lock: bool) -> Option<Vec<u8>> {
    unsafe {
        let i = CRYPT_INTEGER_BLOB { cbData: d.len() as u32, pbData: d.as_ptr() as _ };
        let mut o = CRYPT_INTEGER_BLOB::default();
        if lock { CryptProtectData(&i, None, None, None, None, CRYPTPROTECT_UI_FORBIDDEN, &mut o).ok()?; } else { CryptUnprotectData(&i, None, None, None, None, CRYPTPROTECT_UI_FORBIDDEN, &mut o).ok()?; }
        let v = std::slice::from_raw_parts(o.pbData, o.cbData as usize).to_vec();
        let _ = LocalFree(HLOCAL(o.pbData as _));
        Some(v)
    }
}
const B64: &[u8] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
pub fn protect(s: &str) -> Option<String> {
    let d = dpapi(s.as_bytes(), true)?;
    Some(d.chunks(3).flat_map(|c| {
        let n = (c[0] as u32) << 16 | (*c.get(1).unwrap_or(&0) as u32) << 8 | *c.get(2).unwrap_or(&0) as u32;
        (0..4).map(move |i| if i <= c.len() { B64[(n >> (18 - 6 * i) & 63) as usize] as char } else { '=' })
    }).collect())
}
pub fn unprotect(s: &str) -> Option<String> {
    let (mut v, mut n, mut bits) = (Vec::new(), 0u32, 0);
    for c in s.bytes().filter(|c| *c != b'=') {
        n = n << 6 | B64.iter().position(|b| *b == c)? as u32;
        bits += 6;
        if bits >= 8 { bits -= 8; v.push((n >> bits) as u8); n &= (1 << bits) - 1; }
    }
    String::from_utf8(dpapi(&v, false)?).ok()
}
