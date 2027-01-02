//! Todo lo que decide: pomodoro, recordatorios, avisos y cuánto insisten. No dibuja nada: lo que la ventana tiene que hacer queda en `out`.
use crate::activity::Activity;
use crate::agenda::{Agenda, Ev};
use crate::data::*;
use crate::lang::{self, t};
use crate::time::{self, mins, now, secs, today, Time, HOUR, MIN};
use crate::weather::Weather;
use std::collections::HashSet;
use std::sync::atomic::Ordering::SeqCst;

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Debug, Default)]
pub enum Kind { #[default] Info, Timer, Meeting }

/// Lo que hace cada botón de un aviso.
#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    Ok, OpenWidget, OpenSettings, OpenProjects, AddNow, OpenLink(String), OpenActivity(&'static str, Time),
    Phase(Phase, f64), Extra, DropFocus, Resume { part: String, habit: String, task: String },
    Task(String, f64), Habit(String, f64), HabitDone(String), Part(String, f64), Snooze(String, i32), CutExtras(String), NotNow, Install,
}
/// Lo que se le pide a la ventana.
#[derive(Clone, Debug, PartialEq)]
pub enum Out { Changed, Notice, Gained(i32), Sound(&'static str), Widget, Settings, Projects, AddNow, Link(String), Activity(&'static str, Time), Install }

#[derive(Clone, Debug, Default)]
pub struct Notice {
    pub key: String, pub title: String, pub body: String, pub kind: Kind, pub actions: Vec<(String, Act)>,
    /// Hasta dónde insiste.
    pub max_level: i32,
    /// Segundos; 0 = espera respuesta.
    pub auto_close: i32,
    pub expires: Option<Time>, pub shown: Option<Time>, pub level: i32, pub rings: i32, pub last_ring: Time,
    /// Reuniones: a qué hora empieza.
    pub when: Time, pub ev: Option<Ev>, near: Option<bool>,
}
impl Notice {
    pub fn new(key: impl Into<String>, title: impl Into<String>, body: impl Into<String>) -> Notice { Notice { key: key.into(), title: title.into(), body: body.into(), max_level: 3, ..Default::default() } }
    pub fn kind(mut self, k: Kind) -> Notice { self.kind = k; self }
    pub fn level(mut self, n: i32) -> Notice { self.max_level = n; self }
    pub fn close(mut self, n: i32) -> Notice { self.auto_close = n; self }
    pub(crate) fn expires(mut self, t: Time) -> Notice { self.expires = Some(t); self }
    pub fn add(mut self, label: impl Into<String>, a: Act) -> Notice { self.actions.push((label.into(), a)); self }
}

pub struct Brain {
    pub d: Data, pub place: Place, pub agenda: Agenda, pub sky: Weather, pub act: Activity,
    pub queue: Vec<Notice>, pub out: Vec<Out>, pub last_touch: Time, pub quiet_until: Time,
    /// Los informa la ventana.
    pub away: bool, pub full_screen: bool,
    fired: HashSet<String>, nag_backoff: i32, break_warned: bool, pub day: String,
    /// Los "5 min más" de un foco ya contado.
    extra: bool, warned: bool, last_tick: Time,
}

/// "llamar a Ana 18:30" o "... a las 18:30" ya trae su recordatorio. "plano 1:50" es una escala: a la 1 hay que decirle "a la 1:50".
fn split_at(s: &str) -> Option<(String, String)> {
    let (rest, at) = s.rsplit_once(char::is_whitespace)?;
    let (h, m) = at.split_once(':')?;
    let num = |x: &str, n: &[usize]| n.contains(&x.len()) && x.bytes().all(|b| b.is_ascii_digit());
    if !num(h, &[1, 2]) || !num(m, &[2]) || h.parse::<i32>().ok()? > 23 || m.parse::<i32>().ok()? > 59 { return None; }
    let rest = rest.trim_end();
    let low = rest.to_lowercase();
    // "a la", "a las" o "at" antes de la hora
    let words: Vec<&str> = low.split_whitespace().collect();
    let drop = match words.as_slice() { [.., "a", "la" | "las"] if words.len() > 2 => 2, [.., "at"] if words.len() > 1 => 1, _ => 0 };
    let mut name = rest;
    for _ in 0..drop { name = name.rsplit_once(char::is_whitespace)?.0.trim_end(); }
    if name.is_empty() || (h == "1" && drop == 0) { return None; }
    Some((name.to_string(), format!("{h:0>2}:{m}")))
}
/// Una hora que hoy ya pasó avisa desde mañana.
fn set_at(t: &mut Task, at: &str) {
    t.at = at.into();
    t.reminded = if time::clock(at).is_some_and(|h| now().time_of_day() - h >= MIN) { today() } else { String::new() };
}
pub fn with_at(x: &Task) -> String { if x.at.is_empty() { x.title.clone() } else { format!("{}{}{}", x.title, if x.at.starts_with("01") { t(" a la ", " at ") } else { " " }, x.at) } }
pub(crate) fn hit(at: &str, n: Time, window: i64) -> bool { time::clock(at).is_some_and(|c| (0..window * MIN).contains(&(n.time_of_day() - c))) }
pub fn ago(min: f64) -> String { let m = min.ceil() as i32; if m < 60 { format!("{m} min") } else if m % 60 == 0 { format!("{} h", m / 60) } else { format!("{} h {} min", m / 60, m % 60) } }
/// Con pasos, nombra el que toca: es más fácil arrancar por ahí.
fn say(x: &Task) -> String { match x.next() { Some(s) => format!("{}{}{}", x.title, t(". Primer paso pendiente: ", ". Next step: "), s.title), None => x.title.clone() } }
pub fn xp_for(level: i32) -> i32 { (level - 1) * 60 + 15 * (level - 1) * (level - 2) }

impl Brain {
    pub fn new(d: Data, place: Place) -> Brain {
        let n = now();
        let mut b = Brain { d, place, agenda: Agenda::default(), sky: Weather::default(), act: Activity::load(), queue: vec![], out: vec![], last_touch: n, quiet_until: Time(0), away: false, full_screen: false,
            fired: HashSet::new(), nag_backoff: 1, break_warned: false, day: today(), extra: false, warned: false, last_tick: n };
        b.roll_day();
        b
    }
    pub fn store(&self) { save(&self.d, &self.place); }
    pub fn save(&mut self) { self.store(); self.out.push(Out::Changed); }
    fn done(&mut self) { self.touch(); self.save(); }
    pub fn touch(&mut self) { self.last_touch = now(); }
    pub fn quiet(&self) -> bool { now() < self.quiet_until }
    pub fn current(&self) -> Option<&Notice> { self.queue.first() }
    fn current_key(&self) -> Option<(String, Option<Time>)> { self.current().map(|n| (n.key.clone(), n.shown)) }

    // ---------- Tareas ----------
    /// Pendientes con la del foco primero, y al final las hechas.
    pub fn visible(&self) -> Vec<&Task> {
        let f = |t: &&Task| t.id == self.d.focus_task;
        let p = || self.d.tasks.iter().filter(|t| !t.done);
        p().filter(f).chain(p().filter(|t| !f(t))).chain(self.d.tasks.iter().filter(|t| t.done)).collect()
    }
    pub fn task(&self, id: &str) -> Option<&Task> { self.d.tasks.iter().find(|t| t.id == id) }
    fn task_mut(&mut self, id: &str) -> Option<&mut Task> { self.d.tasks.iter_mut().find(|t| t.id == id) }
    pub fn focus_task(&self) -> Option<&Task> { self.task(&self.d.focus_task).filter(|t| !t.done) }
    pub fn top_task(&self) -> Option<&Task> { self.visible().into_iter().find(|t| !t.done) }
    pub fn add_task(&mut self, title: &str) -> Option<String> {
        let title = title.trim();
        if title.is_empty() { return None; }
        let mut x = Task { title: title.into(), day: today(), ..Default::default() };
        if let Some((name, at)) = split_at(title) { x.title = name; set_at(&mut x, &at); }
        let id = x.id.clone();
        self.d.tasks.push(x);
        self.done();
        Some(id)
    }
    pub fn toggle(&mut self, id: &str) {
        let focus = self.d.focus_task == id;
        let Some(x) = self.task_mut(id) else { return };
        x.done = !x.done;
        x.done_day = if x.done { today() } else { String::new() };
        let (done, gain) = if x.done { x.xp = 10 + 5 * x.pomos.min(4); (true, x.xp) } else { (false, -std::mem::take(&mut x.xp)) };
        if done && focus { self.d.focus_task.clear(); }
        self.touch();
        self.win(if done { 1 } else { -1 });
        self.gain(gain);
        self.dismiss(&format!("t:{id}"));
        if done && self.d.tasks.len() > 1 && self.d.tasks.iter().all(|x| x.done) {
            self.show(Notice::new("todo", t("Lista completa", "List complete"), t("No quedan tareas para hoy.", "No tasks left for today.")).level(0).close(15));
        }
        self.save();
    }
    pub fn add_step(&mut self, id: &str, s: &str) -> bool {
        if s.trim().is_empty() { return false; }
        let Some(x) = self.task_mut(id) else { return false };
        x.steps.push(Step { title: s.trim().into(), done: false });
        self.done();
        true
    }
    pub fn toggle_step(&mut self, id: &str, i: usize) { if let Some(s) = self.task_mut(id).and_then(|x| x.steps.get_mut(i)) { s.done = !s.done; } self.done(); }
    pub fn remove_step(&mut self, id: &str, i: usize) { if let Some(x) = self.task_mut(id) { if i < x.steps.len() { x.steps.remove(i); } } self.done(); }
    /// Devuelve la tarea y su lugar, para poder deshacer.
    pub fn delete(&mut self, id: &str) -> Option<(Task, usize)> {
        let i = self.d.tasks.iter().position(|x| x.id == id)?;
        let x = self.d.tasks.remove(i);
        if self.d.focus_task == id { self.d.focus_task.clear(); }
        self.dismiss(&format!("t:{id}"));
        self.done();
        Some((x, i))
    }
    pub fn restore(&mut self, x: Task, i: usize) { let i = i.min(self.d.tasks.len()); self.d.tasks.insert(i, x); self.save(); }
    /// Lo escrito manda: con otra hora cambia el aviso, sin hora lo quita.
    pub fn rename(&mut self, id: &str, s: &str) {
        let s = s.trim();
        let mut changed = false;
        if let Some(x) = self.task_mut(id).filter(|x| !s.is_empty() && s != with_at(x)) {
            let (name, at) = split_at(s).unwrap_or_else(|| (s.into(), String::new()));
            x.title = name;
            if at != x.at { set_at(x, &at); changed = true; }
        }
        if changed { let k = format!("t:{id}"); self.d.snoozes.remove(&k); self.dismiss(&k); }
        self.done();
    }
    pub fn focus_on(&mut self, id: &str, minutes: f64) {
        self.credit();
        self.d.focus_habit.clear();
        self.d.focus_part.clear();
        self.d.focus_task = id.into();
        self.touch();
        if self.focusing() && minutes <= 0.0 { self.save(); } else { self.start(Phase::Focus, minutes); }
    }
    /// Cuando elegir es lo que traba: una al azar.
    pub fn pick_one(&mut self) -> Option<String> {
        let mut l: Vec<&Task> = self.d.tasks.iter().filter(|x| !x.done && x.id != self.d.focus_task).collect();
        if l.is_empty() { l = self.d.tasks.iter().filter(|x| !x.done).collect(); }
        if l.is_empty() { return None; }
        let id = l[crate::dice(l.len())].id.clone();
        if !self.focusing() { self.d.focus_habit.clear(); self.d.focus_part.clear(); self.d.focus_task = id.clone(); }
        self.done();
        Some(id)
    }

    // ---------- Rutinas y rachas ----------
    pub fn due_today(&self) -> Vec<&Habit> { let n = now(); self.d.habits.iter().filter(|h| h.due(n)).collect() }
    pub fn habit(&self, id: &str) -> Option<&Habit> { self.d.habits.iter().find(|h| h.id == id) }
    fn habit_mut(&mut self, id: &str) -> Option<&mut Habit> { self.d.habits.iter_mut().find(|h| h.id == id) }
    pub fn focus_habit(&self) -> Option<&Habit> { self.habit(&self.d.focus_habit) }
    /// Nueva o editada.
    pub fn save_habit(&mut self, mut h: Habit) {
        if let Some(x) = self.habit_mut(&h.id) { *x = h; } else { h.created = today(); h.checked_to = now().add_days(-1).key(); self.d.habits.push(h); }
        self.done();
    }
    pub fn delete_habit(&mut self, id: &str) {
        self.d.habits.retain(|h| h.id != id);
        if self.d.focus_habit == id { self.d.focus_habit.clear(); self.d.focus_part.clear(); }
        self.dismiss(&format!("h:{id}"));
        self.done();
    }
    pub fn start_habit(&mut self, id: &str, minutes: f64) {
        self.credit();
        self.d.phase = Phase::Idle; // lo hecho para otra cosa no se suma a la rutina
        let Some(left) = self.habit(id).map(|h| (h.minutes - h.done(now())).max(0)) else { return };
        self.d.focus_habit = id.into();
        self.d.focus_part.clear();
        self.d.focus_task.clear();
        self.start(Phase::Focus, if minutes > 0.0 { minutes } else { self.d.s.focus_min.min(left) as f64 });
    }
    /// Marcar a mano: completa lo que falte de hoy; otra vez, lo deshace.
    pub fn toggle_habit(&mut self, id: &str) {
        let n = now();
        let Some(add) = self.habit(id).map(|h| if h.full(n) { -h.done(n) } else { h.minutes.max(1) - h.done(n) }) else { return };
        self.log_habit(id, add);
        self.done();
    }
    fn log_habit(&mut self, id: &str, amount: i32) {
        let (n, key) = (now(), today());
        let Some(h) = self.habit_mut(id) else { return };
        let kept = h.kept(n);
        let v = (h.done(n) + amount).max(0);
        if v == 0 { h.log.remove(&key); } else { h.log.insert(key.clone(), v); }
        if h.xp_day != key { h.xp_day = key.clone(); h.xp_today = 0; }
        let streak = h.streak();
        h.best = h.best.max(streak);
        let keeps = h.kept(n);
        // Mini suma algo; completa suma más, y un poco extra por racha.
        let want = if h.full(n) { 15 + streak.min(10) } else if keeps { 8 } else { 0 };
        let diff = want - std::mem::replace(&mut h.xp_today, want);
        let mut won = None;
        if !kept && keeps {
            if streak % 7 == 0 && h.shields < 2 { h.shields += 1; h.shield_day = key.clone(); }
            if streak == 3 || streak % 7 == 0 { won = Some((h.title.clone(), h.shield_day == key)); }
        } else if kept && !keeps && h.shield_day == key { h.shield_day.clear(); h.shields = (h.shields - 1).max(0); }
        if keeps != kept { self.win(if kept { -1 } else { 1 }); }
        self.gain(diff);
        if !kept && keeps {
            self.dismiss(&format!("h:{id}"));
            if let Some((title, shield)) = won {
                let more = if shield { t(". Ganaste un escudo: cubre un día sin hacerla.", ". You earned a shield: it covers one missed day.") } else { "." };
                self.show(Notice::new("racha", format!("{streak}{}", t(" seguidas", " in a row")), title + more).level(0).close(20));
            }
        } else if kept && !keeps { self.dismiss("racha"); }
    }
    /// Suma a la rutina o al proyecto los minutos de foco ya hechos, aunque cortes antes.
    pub(crate) fn credit(&mut self) {
        if self.d.phase != Phase::Focus { return; }
        let part = self.focus_part().map(|p| p.id.clone());
        let habit = self.focus_habit().filter(|h| h.minutes > 0).map(|h| h.id.clone());
        if part.is_none() && habit.is_none() { return; }
        let m = ((self.d.total - self.left_now()) / 60.0 + 0.02).floor() as i32;
        if m <= 0 { return; }
        self.d.total -= m as f64 * 60.0;
        if let Some(p) = part { self.log_part(&p, m); } else if let Some(h) = habit { self.log_habit(&h, m); }
    }
    /// Los días que faltaron gastan escudo, si alcanza para cubrirlos todos.
    fn use_shields(&mut self) {
        let y = now().date().add_days(-1);
        for h in &mut self.d.habits {
            let Some(from) = Time::from_key(&h.checked_to) else { h.checked_to = y.key(); continue };
            let before = h.streak_at(from);
            let miss: Vec<String> = (1..=((y - from) / time::DAY)).map(|i| from.add_days(i)).filter(|d| h.due(*d) && !h.kept(*d)).map(Time::key).collect();
            if y > from { h.checked_to = y.key(); }
            if miss.is_empty() || miss.len() as i32 > h.shields || before == 0 { continue; }
            h.shields -= miss.len() as i32;
            h.shielded.extend(miss);
        }
    }

    // ---------- Puntos y niveles ----------
    pub fn level(&self) -> i32 { let mut l = 1; while self.d.xp >= xp_for(l + 1) { l += 1; } l }
    pub fn level_part(&self) -> f64 { let l = self.level(); (self.d.xp - xp_for(l)) as f64 / (xp_for(l + 1) - xp_for(l)) as f64 }
    pub fn points_left(&self) -> String {
        let l = self.level() + 1;
        let n = xp_for(l) - self.d.xp;
        if lang::en() { format!("{n} point{} to level {l}.", if n == 1 { "" } else { "s" }) } else if n == 1 { format!("Falta 1 punto para el nivel {l}.") } else { format!("Faltan {n} puntos para el nivel {l}.") }
    }
    pub(crate) fn win(&mut self, n: i32) {
        let k = today();
        if self.d.wins_day != k { self.d.wins_day = k; self.d.wins_today = 0; }
        self.d.wins_today = (self.d.wins_today + n).max(0);
    }
    pub(crate) fn gain(&mut self, n: i32) {
        if n == 0 { return; }
        let was = self.level();
        self.d.xp = (self.d.xp + n).max(0);
        if n > 0 && self.d.s.game { self.out.push(Out::Gained(n)); }
        let l = self.level();
        if l > was && self.d.s.game { self.show(Notice::new("nivel", format!("{}{l}", t("Nivel ", "Level ")), self.points_left()).level(1).close(60).add(t("Entendido", "OK"), Act::Ok)); }
    }
    fn roll_day(&mut self) {
        let day = today();
        self.d.tasks.retain(|x| !x.done || x.done_day == day); // lo hecho se despide; lo pendiente sigue
        if self.d.pomo_day != day { self.d.pomo_day = day.clone(); self.d.pomos_today = 0; if self.d.phase == Phase::Idle { self.d.cycle = 0; } }
        self.day = day;
        self.use_shields();
        self.nag_backoff = 1;
    }

    // ---------- Pomodoro ----------
    pub fn minutes(&self, p: Phase) -> i32 { match p { Phase::Short => self.d.s.short_min, Phase::Long => self.d.s.long_min, _ => self.d.s.focus_min } }
    fn left_now(&self) -> f64 { (if self.d.running { secs(Time(self.d.end) - now()) } else { self.d.left }).max(0.0) }
    pub fn seconds_left(&self) -> f64 { if self.d.phase == Phase::Idle { self.d.s.focus_min as f64 * 60.0 } else { self.left_now() } }
    pub fn focusing(&self) -> bool { self.d.phase == Phase::Focus && self.d.running }
    pub fn resting(&self) -> bool { matches!(self.d.phase, Phase::Short | Phase::Long) && self.d.running }
    pub fn start(&mut self, p: Phase, minutes: f64) {
        self.extra = false;
        self.credit();
        let m = if minutes <= 0.0 { self.minutes(p) as f64 } else { minutes };
        self.d.phase = p;
        self.d.running = true;
        self.d.total = (m * 60.0).round();
        self.d.end = now().add_min(m).0;
        self.break_warned = m <= 2.0;
        self.dismiss("timer");
        self.dismiss("nag");
        self.done();
    }
    pub fn play_pause(&mut self) {
        if self.d.phase == Phase::Idle { return self.start(Phase::Focus, 0.0); }
        if self.d.running { self.d.left = self.seconds_left(); self.d.running = false; } else { self.d.end = now().add_min(self.d.left / 60.0).0; self.d.running = true; }
        self.done();
    }
    pub fn add_minutes(&mut self, m: i32) {
        if self.d.phase == Phase::Idle { self.d.s.focus_min = (self.d.s.focus_min + m).clamp(5, 120); } else {
            self.d.total += m as f64 * 60.0;
            if self.d.running { self.d.end += m as i64 * MIN; } else { self.d.left += m as f64 * 60.0; }
        }
        self.done();
    }
    /// Saltar no cuenta como pomodoro hecho.
    pub fn skip(&mut self) { if self.d.phase == Phase::Focus { self.start(Phase::Short, 0.0); } else { self.stop(); } }
    pub fn stop(&mut self) {
        self.credit();
        self.idle();
        self.dismiss("timer");
        self.done();
    }
    fn idle(&mut self) { self.d.focus_habit.clear(); self.d.focus_part.clear(); self.d.phase = Phase::Idle; self.d.running = false; }

    /// Evento que cae antes de que termine el foco (o el que empezaría ahora).
    pub fn clash(&self) -> Option<&Ev> {
        if !matches!(self.d.phase, Phase::Idle | Phase::Focus) { return None; }
        let n = self.agenda.next(now())?;
        let m = mins(n.start - now());
        (m >= 6.0 && m * 60.0 < self.seconds_left() - 30.0).then_some(n)
    }
    /// Acorta el foco para que termine 2 minutos antes de la reunión.
    pub fn fit_before(&mut self, start: Time) { let m = (mins(start - now()) - 2.0).floor(); if m >= 3.0 { self.start(Phase::Focus, m); } }

    fn count_pomo(&mut self) {
        self.d.cycle += 1;
        self.d.pomos_today += 1;
        if self.focus_habit().is_none() { self.gain(10); }
        if let Some(id) = self.focus_task().map(|x| x.id.clone()) { self.task_mut(&id).unwrap().pomos += 1; }
    }
    /// Terminó con la PC suspendida o la app cerrada: no tiene sentido avisarlo horas después.
    fn ended_away(&mut self, end: Time) {
        if self.d.phase == Phase::Focus && end.key() == today() { self.credit(); if !self.extra { self.count_pomo(); } }
        self.idle();
        self.d.left = 0.0;
        self.save();
    }
    fn phase_ended(&mut self) {
        let was = self.d.phase;
        let again = std::mem::take(&mut self.extra);
        let chain = self.d.s.auto_start && self.act.idle < 7200.0; // sin nadie hace dos horas, no sigue solo
        let tiny = !again && was == Phase::Focus && self.d.total <= 330.0 && self.d.s.focus_min > 5; // antes de credit, que descuenta
        self.d.running = false;
        self.d.left = 0.0;
        self.credit();
        let part = self.focus_part().cloned();
        let mut hb = self.focus_habit().cloned();
        if was == Phase::Focus && hb.as_ref().is_some_and(|h| h.full(now())) { self.d.focus_habit.clear(); self.d.focus_part.clear(); hb = None; }
        if tiny {
            // Lo difícil era arrancar: ofrece seguir en vez de cortar.
            self.d.phase = Phase::Idle;
            if self.focus_task().is_some() || part.is_some() { self.gain(5); }
            let mut more = (self.d.s.focus_min - 5).max(5);
            if let Some(h) = &hb { more = more.min(h.minutes - h.done(now())).max(1); }
            let body = part.map(|p| p.title).or(hb.map(|h| h.title)).or(self.focus_task().map(|x| x.title.clone())).unwrap_or_else(|| t("Foco", "Focus").into());
            self.show(Notice::new("timer", t("Se terminó el tiempo", "Time's up"), body).kind(Kind::Timer).add(format!("{}{more} min", t("Seguir ", "Continue ")), Act::Phase(Phase::Focus, more as f64)).add(t("Terminar", "Stop"), Act::DropFocus));
            return self.save();
        }
        if was == Phase::Focus {
            if !again { self.count_pomo(); }
            let next = if self.d.cycle % self.d.s.long_every.max(1) == 0 { Phase::Long } else { Phase::Short };
            self.d.phase = Phase::Idle;
            if chain { self.start(next, 0.0); }
            let body = format!("{}{} min.", if next == Phase::Long { t("Descanso largo: ", "Long break: ") } else { t("Descanso: ", "Break: ") }, self.minutes(next));
            let n = Notice::new("timer", t("Fin del foco", "Focus finished"), body).kind(Kind::Timer);
            self.show(if chain { n.add(t("Entendido", "OK"), Act::Ok) } else { n.add(t("Descansar", "Start break"), Act::Phase(next, 0.0)).add(t("5 min más", "5 more min"), Act::Extra) });
        } else {
            self.d.phase = Phase::Idle;
            let task = if hb.is_some() || part.is_some() { None } else { self.top_task().cloned() };
            if chain { if let Some(x) = &task { self.d.focus_task = x.id.clone(); } self.start(Phase::Focus, 0.0); }
            let what = part.as_ref().map(|p| p.title.clone()).or(hb.as_ref().map(|h| h.title.clone())).or(task.as_ref().map(say));
            let body = what.map_or(t("No quedan tareas pendientes.", "No pending tasks.").to_string(), |w| format!("{}{w}", t("Sigue: ", "Next: ")));
            let n = Notice::new("timer", t("Fin del descanso", "Break finished"), body).kind(Kind::Timer);
            let id = |x: Option<String>| x.unwrap_or_default();
            self.show(if chain { n.add(t("Entendido", "OK"), Act::Ok) } else {
                n.add(t("Empezar", "Start"), Act::Resume { part: id(part.map(|p| p.id)), habit: id(hb.map(|h| h.id)), task: id(task.map(|x| x.id)) }).add(t("5 min más", "5 more min"), Act::Phase(Phase::Short, 5.0))
            });
        }
        self.save();
    }

    // ---------- Avisos ----------
    pub fn show(&mut self, n: Notice) {
        let top = self.current_key(); // antes de sacar el repetido: si era el que se veía, hay que mostrar otro
        self.queue.retain(|q| q.key != n.key);
        self.queue.push(n);
        self.sort();
        if self.current_key() != top { self.present(); }
    }
    fn sort(&mut self) {
        // Entre reuniones, primero la próxima; las que ya empezaron ceden el lugar.
        let n = now();
        self.queue.sort_by_key(|q| (std::cmp::Reverse(q.kind), q.when != Time(0) && q.when < n, q.when));
    }
    fn present(&mut self) {
        let (n, quiet) = (now(), self.quiet());
        if let Some(q) = self.queue.first_mut() {
            (q.shown, q.level, q.rings, q.last_ring) = (Some(n), 0, 1, n);
            let s = if q.kind == Kind::Info { "aviso" } else { "alarma" };
            if !quiet { self.out.push(Out::Sound(s)); }
        }
        self.out.push(Out::Notice);
    }
    pub fn dismiss(&mut self, key: &str) {
        let top = self.current().is_some_and(|n| n.key == key);
        self.queue.retain(|q| q.key != key);
        if top { self.present(); }
    }
    /// `i` es el botón; None, cerrar.
    pub fn answer(&mut self, key: &str, i: Option<usize>) {
        let a = self.queue.iter().find(|q| q.key == key).and_then(|q| Some(q.actions.get(i?)?.1.clone()));
        self.touch();
        self.dismiss(key);
        if let Some(a) = a { self.run(a); }
    }
    fn run(&mut self, a: Act) {
        match a {
            Act::Ok => {}
            Act::OpenWidget => self.out.push(Out::Widget), Act::OpenSettings => self.out.push(Out::Settings), Act::OpenProjects => self.out.push(Out::Projects), Act::AddNow => self.out.push(Out::AddNow),
            Act::OpenLink(l) => self.out.push(Out::Link(l)), Act::OpenActivity(v, d) => self.out.push(Out::Activity(v, d)),
            Act::Phase(p, m) => self.start(p, m),
            Act::Extra => { self.start(Phase::Focus, 5.0); self.extra = true; }
            Act::DropFocus => { self.d.focus_habit.clear(); self.d.focus_part.clear(); self.save(); }
            Act::Resume { part, habit, task } => {
                if self.active().is_some_and(|p| p.parts.iter().any(|x| x.id == part && !x.done)) { return self.start_part(&part, 0.0); }
                if self.habit(&habit).is_some() { return self.start_habit(&habit, 0.0); }
                if self.task(&task).is_some_and(|x| !x.done) { self.d.focus_task = task; }
                self.start(Phase::Focus, 0.0);
            }
            Act::Task(id, m) => if self.task(&id).is_some() { self.focus_on(&id, m) },
            Act::Habit(id, m) => self.start_habit(&id, m),
            Act::HabitDone(id) => if self.habit(&id).is_some_and(|h| !h.kept(now())) { self.toggle_habit(&id) },
            Act::Part(id, m) => self.start_part(&id, m),
            Act::Snooze(k, m) => { self.d.snoozes.insert(k, now().add_min(m as f64).0); self.store(); }
            Act::CutExtras(id) => self.cut_extras(&id),
            Act::NotNow => self.nag_backoff = (self.nag_backoff * 2).min(4),
            Act::Install => self.out.push(Out::Install),
        }
    }
    pub fn hush(&mut self, minutes: i32) { self.quiet_until = if minutes > 0 { now().add_min(minutes as f64) } else { Time(0) }; self.touch(); self.out.push(Out::Notice); }

    fn waiting_calendar(&self) -> bool { !self.d.s.calendars.is_empty() && self.agenda.last_sync.is_none() && self.agenda.error.is_empty() }
    /// Lo pospuesto vuelve a su hora, aunque en el medio se haya cerrado la app.
    fn wake(&mut self) {
        let n = now();
        let due: Vec<String> = self.d.snoozes.iter().filter(|x| *x.1 <= n.0).map(|x| x.0.clone()).collect();
        for k in due {
            // Espera al calendario, o a que vuelvas.
            if if k.starts_with("ev:") { self.waiting_calendar() } else { self.away } { continue; }
            self.d.snoozes.remove(&k);
            self.store();
            let Some((kind, id)) = k.split_once(':') else { continue };
            match kind {
                "ev" => if let Some(e) = self.agenda.events.iter().find(|e| e.key() == id && n < e.start + 5 * MIN).cloned() { self.show_meeting(e); },
                "t" => if let Some(x) = self.task(id).filter(|x| !x.done && !(x.id == self.d.focus_task && self.focusing())).cloned() { self.show_task(&x); },
                "p" => if self.active().is_some_and(|p| p.id == id && !p.over()) && self.focus_part().is_none() { self.show_project(); },
                "h" => if let Some(h) = self.habit(id).filter(|h| h.due(n) && !h.kept(n) && h.id != self.d.focus_habit).cloned() { self.show_habit(&h); },
                _ => {}
            }
        }
    }

    fn intensity(&self) -> usize { self.d.s.intensity.clamp(0, 2) as usize }
    pub fn nag_after(&self) -> i32 { [50, 25, 12][self.intensity()] }
    /// 0 = recién le hiciste caso, 1 = toca preguntarte en qué andás.
    pub fn boredom(&self) -> f64 { (mins(now() - self.last_touch) / (self.nag_after() * self.nag_backoff) as f64).clamp(0.0, 1.0) }
    pub fn calm(&self) -> bool { self.focusing() || self.quiet() || self.full_screen || self.agenda.current(now()).is_some() }

    fn escalate(&mut self) {
        const STEPS: [[f64; 3]; 3] = [[60.0, 150.0, 300.0], [20.0, 50.0, 100.0], [8.0, 22.0, 50.0]];
        let Some(key) = self.current().map(|n| n.key.clone()) else { return };
        // La que ya empezó cede el lugar a la próxima.
        if self.queue.len() > 1 { self.sort(); if self.queue[0].key != key { return self.present(); } }
        let (n, quiet, full, steps) = (now(), self.quiet(), self.full_screen, STEPS[self.intensity()]);
        let q = &mut self.queue[0];
        if fill(q) { self.out.push(Out::Notice); }
        let age = secs(n - q.shown.unwrap_or(n));
        if (q.auto_close > 0 && age > q.auto_close as f64) || q.expires.is_some_and(|e| n > e) {
            if key == "nag" { self.nag_backoff = (self.nag_backoff * 2).min(4); self.last_touch = n; }
            return self.dismiss(&key);
        }
        let lvl = (steps.iter().filter(|s| age >= **s).count() as i32).min(q.max_level).min(if quiet || full { 0 } else { 3 });
        let up = lvl > q.level;
        if lvl != q.level { q.level = lvl; self.out.push(Out::Notice); }
        if !quiet && q.max_level > 0 && q.kind != Kind::Info && q.rings < 6 && (up || secs(n - q.last_ring) > 60.0) { q.rings += 1; q.last_ring = n; self.out.push(Out::Sound("alarma")); }
    }

    fn remind(&mut self) {
        let n = now();
        let mut due = vec![];
        for e in &self.agenda.events {
            if e.all_day || n >= e.start + 5 * MIN { continue; }
            // El recordatorio más cercano que ya toca; los anteriores se dan por hechos.
            let mut l: Vec<i32> = self.d.s.leads.iter().copied().filter(|l| e.start - *l as i64 * MIN <= n).collect();
            l.sort();
            let k = |l: &i32| format!("{}{l}", e.key());
            if l.is_empty() || self.fired.contains(&k(&l[0])) { continue; }
            let fresh = !self.d.s.leads.iter().any(|l| self.fired.contains(&k(l)));
            self.fired.extend(l.iter().map(k));
            if fresh && self.d.snoozes.contains_key(&format!("ev:{}", e.key())) { continue; } // recién abierta y ya estaba pospuesto
            due.push(e.clone());
        }
        for e in due { self.show_meeting(e); }
    }
    fn show_meeting(&mut self, e: Ev) {
        let mut n = Notice::new(format!("ev:{}", e.key()), "", format!("{} · {}", e.title, e.start.hm())).kind(Kind::Meeting).expires(e.start + 10 * MIN);
        n.when = e.start;
        n.ev = Some(e);
        fill(&mut n);
        self.show(n);
    }
    /// Tareas con hora, rutinas con hora y el rescate de rachas al final del día.
    fn remind_mine(&mut self) {
        if self.away { return; } // si no estás, espera a que vuelvas
        let (n, day) = (now(), self.day.clone());
        let l: Vec<Task> = self.d.tasks.iter().filter(|x| !x.done && x.reminded != day && hit(&x.at, n, 120)).cloned().collect();
        for x in l {
            self.task_mut(&x.id).unwrap().reminded = day.clone();
            self.store();
            if !(x.id == self.d.focus_task && self.focusing()) { self.show_task(&x); }
        }
        let l: Vec<Habit> = self.due_today().into_iter().filter(|h| !h.kept(n) && h.id != self.d.focus_habit).cloned().collect();
        let to = self.d.s.day_to;
        for h in l {
            let s = h.streak();
            if h.reminded != day && hit(&h.at, n, 180) {
                self.habit_mut(&h.id).unwrap().reminded = day.clone();
                self.store();
                self.show_habit(&h);
            } else if s >= 2 && h.rescued != day && n.hour() >= (to - 2).min(20) && n.hour() < to.min(23) && self.queue.is_empty() && !self.calm() && !self.d.running {
                self.habit_mut(&h.id).unwrap().rescued = day.clone();
                self.store();
                let more = if h.shields > 0 { t(". Puedes hacerla hoy o dejar que la cubra un escudo.", ". Do it today or let a shield cover it.") } else if h.minutes > 5 { t(". Con 5 min se mantiene.", ". 5 min keeps it going.") } else { t(". Falta hacerla hoy.", ". Not done yet today.") };
                let q = Notice::new(format!("h:{}", h.id), format!("{}{s}", t("Racha: ", "Streak: ")), h.title.clone() + more).level(1).close(180);
                let q = if h.minutes == 0 { q.add(t("Hecha", "Done"), Act::HabitDone(h.id.clone())) } else { q.add(format!("{}{} min", t("Solo ", "Just "), h.mini()), Act::Habit(h.id.clone(), h.mini() as f64)) };
                self.show(q.add(t("Hoy no", "Not today"), Act::Ok));
            }
        }
    }
    fn show_task(&mut self, x: &Task) {
        let n = now();
        let k = format!("t:{}", x.id);
        self.show(Notice::new(k.clone(), format!("{}{}", if n.hour() == 1 { t("Es la ", "It's ") } else { t("Son las ", "It's ") }, n.hm()), say(x)).kind(Kind::Timer).expires(n + 2 * HOUR)
            .add(t("Empezar", "Start"), Act::Task(x.id.clone(), 0.0)).add(t("Avisar en 10 min", "Remind in 10 min"), Act::Snooze(k, 10)));
    }
    fn show_habit(&mut self, h: &Habit) {
        let (s, k) = (h.streak(), format!("h:{}", h.id));
        let mut body = if s > 0 { format!("{}{s}. ", t("Racha: ", "Streak: ")) } else { String::new() };
        if h.minutes > 5 { body += t("Con 5 min cuenta.", "5 min is enough to count."); } else if s == 0 { body += &format!("{}{}.", t("Recordatorio de las ", "Reminder set for "), h.at); }
        let mut q = Notice::new(k.clone(), h.title.clone(), body).kind(Kind::Timer).expires(now() + 3 * HOUR);
        if h.minutes == 0 { q = q.add(t("Hecha", "Done"), Act::HabitDone(h.id.clone())); } else { q = q.add(t("Empezar", "Start"), Act::Habit(h.id.clone(), 0.0)); if h.minutes > 5 { q = q.add(t("Solo 5", "Just 5"), Act::Habit(h.id.clone(), 5.0)); } }
        self.show(q.add(t("Avisar en 10 min", "Remind in 10 min"), Act::Snooze(k, 10)));
    }
    fn greet(&mut self) {
        let (n, day) = (now(), self.day.clone());
        if !self.d.welcomed {
            self.d.welcomed = true;
            self.d.greeted_day = day;
            self.show(Notice::new("hola", "Enfoca", t("Conecta tu calendario para recibir un aviso antes de cada evento.", "Connect your calendar to get an alert before each event.")).level(1).add(t("Conectar", "Connect"), Act::OpenSettings).add(t("Ahora no", "Not now"), Act::Ok));
            return self.store();
        }
        // Espera a la primera lectura del calendario para no saludar con datos incompletos.
        if self.waiting_calendar() { return; }
        let connected = !self.d.s.calendars.is_empty();
        if self.d.greeted_day != day && n.hour() >= 5 && !self.away {
            self.d.greeted_day = day.clone();
            self.store();
            let evs: Vec<Time> = self.agenda.day(n).into_iter().filter(|e| !e.all_day && e.start > n).map(|e| e.start).collect();
            let pend = self.d.tasks.iter().filter(|x| !x.done).count() as i32;
            let mut says = vec![self.sky.line()];
            if let Some(f) = evs.first() { says.push(format!("{}{}{}.", lang::n(evs.len() as i32, "evento", "eventos", "event", "events"), if evs.len() == 1 { t(", a las ", ", at ") } else { t(", el primero a las ", ", the first at ") }, f.hm())); }
            else if connected && self.agenda.error.is_empty() { says.push(t("Hoy no quedan eventos.", "No more events today.").into()); }
            says.push(if pend == 0 { t("Sin tareas pendientes.", "No pending tasks.").into() } else { lang::n(pend, "tarea pendiente", "tareas pendientes", "pending task", "pending tasks") + "." });
            says.retain(|s| !s.is_empty());
            self.show(Notice::new("hola", t("Tu día", "Your day"), says.join(" ")).level(1).close(120).add(t("Abrir", "Open"), Act::OpenWidget));
        }
        let to = self.d.s.day_to;
        if self.d.tomorrow_day != day && n.hour() >= (to - 2).min(18) && n.hour() < to.min(23) && !self.away && self.queue.is_empty() && !self.calm() {
            self.d.tomorrow_day = day;
            self.store();
            let tm = self.agenda.day(n.date().add_days(1));
            let Some(f) = tm.iter().find(|e| !e.all_day).or(tm.first()) else { return };
            let body = if f.all_day { format!("{}{}", f.title, t(" (todo el día)", " (all day)")) } else { format!("{} · {}", f.title, f.start.hm()) };
            let q = Notice::new("manana", format!("{}{}", t("Mañana: ", "Tomorrow: "), lang::n(tm.len() as i32, "evento", "eventos", "event", "events")), body).level(1).close(120).add(t("Abrir", "Open"), Act::OpenWidget);
            self.show(q);
        }
    }
    /// Una hora antes de que termine "Tu día" ya no se propone empezar nada.
    pub(crate) fn night_from(&self) -> i32 { (self.d.s.day_to - 1).min(22) }
    fn nag(&mut self) {
        let h = now().hour();
        if !self.queue.is_empty() || self.calm() || self.away || self.d.running || h < self.d.s.day_from || h >= self.night_from() || self.boredom() < 1.0 { return; }
        let q = match self.top_task() {
            Some(x) => Notice::new("nag", t("Siguiente tarea", "Next task"), say(x)).add(t("Empezar 5 min", "Start 5 min"), Act::Task(x.id.clone(), 5.0)),
            None => Notice::new("nag", t("Sin tareas para hoy", "No tasks for today"), "").add(t("Agregar tarea", "Add task"), Act::AddNow),
        };
        self.show(q.close(180).add(t("Ahora no", "Not now"), Act::NotNow));
    }

    /// Una o dos veces por segundo.
    pub fn tick(&mut self) {
        let n = now();
        let gone = n - std::mem::replace(&mut self.last_tick, n);
        if FAILED.load(SeqCst) {
            if !self.warned { self.warned = true; self.show(Notice::new("disco", t("No se pudo guardar", "Couldn't save"), t("Se reintenta automáticamente. Revisa que haya espacio en el disco.", "Retrying automatically. Check that the disk has free space.")).level(1).add(t("Entendido", "OK"), Act::Ok)); }
            self.store();
        } else { self.warned = false; }
        if today() != self.day { self.roll_day(); self.save(); }
        if self.away && self.queue.is_empty() || gone > 2 * MIN { self.last_touch = self.last_touch + gone; } // si no estás, o la PC dormía, no se aburre
        if self.d.running && self.d.phase != Phase::Idle {
            if self.resting() && !self.break_warned && self.seconds_left() <= 60.0 {
                self.break_warned = true;
                self.show(Notice::new("timer", t("Queda 1 minuto", "1 minute left"), t("Descanso", "Break")).level(0).close(15));
            }
            if self.seconds_left() <= 0.0 { let end = Time(self.d.end); if n - end > 10 * MIN { self.ended_away(end); } else { self.phase_ended(); } }
        }
        self.remind();
        self.remind_mine();
        self.remind_project();
        self.wake();
        self.tick_activity();
        self.greet();
        self.summaries();
        self.nag();
        self.escalate();
        self.agenda.poll(&self.d);
        self.sky.poll(&self.d);
    }
}

/// Pone al día un aviso de reunión: el texto envejece ("En 15 min") y cerca de la hora cambian los botones.
fn fill(n: &mut Notice) -> bool {
    let Some(e) = n.ev.clone() else { return false };
    let m = mins(e.start - now());
    let title = if m > 0.7 { format!("{}{}", t("En ", "In "), ago(m - 0.3)) } else if m > -1.0 { t("Empieza ahora", "Starting now").into() } else { t("Ya empezó", "Already started").into() };
    let near = m <= 6.0;
    if n.title == title && n.near == Some(near) { return false; }
    n.title = title;
    if n.near.replace(near) != Some(near) {
        n.actions.clear();
        let ok = (t("Entendido", "OK").to_string(), Act::Ok);
        if near && !e.link.is_empty() { n.actions.push((t("Entrar", "Join").into(), Act::OpenLink(e.link.clone()))); n.actions.push(ok); } else { n.actions.push(ok); if !near { n.actions.push((t("Avisar en 5 min", "Remind in 5 min").into(), Act::Snooze(n.key.clone(), 5))); } }
    }
    true
}
