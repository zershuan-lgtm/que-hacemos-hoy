//! Cuenta el tiempo de uso y decide cuándo toca parar. No mira Windows: eso lo hace `watch`.
use crate::brain::{Act, Brain, Kind, Notice};
use crate::data::*;
use crate::json::J;
use crate::lang::{self, t};
use crate::time::{now, secs, today, Time, MIN};
use std::collections::{BTreeMap, HashMap, HashSet};
use std::path::PathBuf;

/// Lo que está al frente. `app` es el exe en minúsculas; `host`, la página si es un navegador.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Seen { pub app: String, pub name: String, pub host: String, pub private: bool, pub hwnd: isize, /** Alto de las pestañas, que nunca se tapan. */ pub top: i32 }
impl Seen { pub fn key(&self) -> String { if self.host.is_empty() { format!("app:{}", self.app) } else { format!("web:{}", self.host) } } }

record!(/// Un día: segundos por programa o página, por hora, y el total de cada navegador.
UseDay { secs "Secs": BTreeMap<String, i32> = BTreeMap::new(), browsers "Browsers": BTreeMap<String, i32> = BTreeMap::new(), hours "Hours": Vec<i32> = vec![0; 24] });
impl UseDay { pub fn total(&self) -> i32 { self.secs.values().sum() } }
record!(UseLog { days "Days": BTreeMap<String, UseDay> = BTreeMap::new(), names "Names": BTreeMap<String, String> = BTreeMap::new() });

pub struct Activity {
    pub log: UseLog, pub now: Option<Seen>, pub idle: f64, pub block: Option<String>, pub why: String,
    dirty: bool, carry: f64, last: Time, saved: Time,
    // Una ventana privada cuenta para el límite, pero la página no queda escrita.
    hidden: HashMap<String, i32>, hidden_day: String,
}

const KEEP: i64 = 90;
const SITES: &[(&str, &str)] = &[("instagram.com", "Instagram"), ("tiktok.com", "TikTok"), ("facebook.com", "Facebook"), ("x.com", "X"), ("twitter.com", "Twitter"), ("reddit.com", "Reddit"), ("threads.net", "Threads"), ("threads.com", "Threads"),
    ("youtube.com", "YouTube"), ("netflix.com", "Netflix"), ("twitch.tv", "Twitch"), ("primevideo.com", "Prime Video"), ("disneyplus.com", "Disney+"), ("max.com", "Max"), ("pinterest.com", "Pinterest"), ("linkedin.com", "LinkedIn"),
    ("web.whatsapp.com", "WhatsApp"), ("mail.google.com", "Gmail"), ("docs.google.com", "Google Docs"), ("drive.google.com", "Google Drive"), ("calendar.google.com", "Google Calendar"), ("google.com", "Google"), ("github.com", "GitHub")];
const SOCIAL: &[&str] = &["instagram.com", "tiktok.com", "facebook.com", "x.com", "twitter.com", "reddit.com", "threads.net", "threads.com"];
const VIDEO: &[&str] = &["youtube.com", "netflix.com", "twitch.tv", "primevideo.com", "disneyplus.com", "max.com"];
/// Tapar esto dejaría la PC sin salida.
const NEVER: &[&str] = &["explorer.exe", "taskmgr.exe", "enfoca.exe", "que hacemos hoy.exe", "que.hacemos.hoy.exe"];

pub fn under(host: &str, site: &str) -> bool { host == site || host.strip_suffix(site).is_some_and(|h| h.ends_with('.')) }
pub fn fits(l: &Limit, s: &Seen) -> bool { match l.key.split_at_checked(4) { Some(("app:", a)) => a == s.app, Some(("web:", w)) => under(&s.host, w), _ => false } }

/// Sitio de una dirección, sin www ni m. "" si no es una página de internet.
pub fn host_of(url: &str) -> String {
    let u = url.trim();
    if u.is_empty() || u.contains(char::is_whitespace) || u.starts_with("about:") || u.starts_with("data:") { return String::new(); }
    let rest = match u.split_once("://") { Some((s, r)) if s.eq_ignore_ascii_case("http") || s.eq_ignore_ascii_case("https") => r, Some(_) => return String::new(), None => u };
    let host = rest.split(['/', '?', '#', '\\']).next().unwrap_or("");
    let host = host.rsplit('@').next().unwrap_or("");
    let (host, port) = host.split_once(':').unwrap_or((host, ""));
    let mut h = host.to_lowercase().trim_end_matches('.').to_string();
    let ip = h.split('.').all(|p| !p.is_empty() && p.bytes().all(|b| b.is_ascii_digit()));
    if ip || !port.bytes().all(|b| b.is_ascii_digit()) || h.find('.').unwrap_or(0) < 1 || h.contains("..") || !h.chars().all(|c| c.is_alphanumeric() || "-_.".contains(c)) { return String::new(); }
    for p in ["www.", "m."] { if let Some(r) = h.strip_prefix(p).filter(|r| r.find('.').is_some_and(|i| i > 0)) { h = r.to_string(); } }
    h
}
pub fn dur(secs: i32) -> String { let m = secs / 60; if m < 1 { t("menos de 1 min", "under 1 min").into() } else if m < 60 { format!("{m} min") } else if m % 60 == 0 { format!("{} h", m / 60) } else { format!("{} h {} min", m / 60, m % 60) } }
fn file() -> PathBuf { dir().join("actividad.json") }

impl Activity {
    pub fn load() -> Activity {
        let f = file();
        let mut log = UseLog::default();
        if f.exists() { match std::fs::read_to_string(&f).ok().and_then(|s| UseLog::read(&J::parse(&s)?)) { Some(l) => log = l, None => set_aside(&f) } }
        for d in log.days.values_mut() { d.hours.resize(24, 0); }
        Activity { log, now: None, idle: 0.0, block: None, why: String::new(), dirty: false, carry: 0.0, last: now(), saved: now(), hidden: HashMap::new(), hidden_day: String::new() }
    }
    pub fn save(&mut self) { self.saved = now(); if std::mem::take(&mut self.dirty) { let mut o = String::new(); self.log.write(&mut o); put(file(), o, false); } }
    pub fn name_of(&self, key: &str) -> String {
        let id = key.get(4..).unwrap_or(key);
        if key.starts_with("web:") { return SITES.iter().find(|s| s.0 == id).map_or(id, |s| s.1).into(); }
        self.log.names.get(key).filter(|n| !n.is_empty()).cloned().unwrap_or_else(|| id.strip_suffix(".exe").unwrap_or(id).into())
    }
    fn keys(d: &UseDay) -> impl Iterator<Item = String> + '_ { d.secs.keys().cloned().chain(d.browsers.keys().map(|b| format!("app:{b}"))) }
    /// De lo que escribiste a lo que es. "" si no se reconoce.
    pub fn resolve(&self, text: &str) -> String {
        let text = text.trim();
        let low = text.to_lowercase();
        if low.is_empty() { return low; }
        if low.ends_with(".exe") && !low.contains('/') { return if NEVER.contains(&low.as_str()) { String::new() } else { format!("app:{low}") }; }
        let h = host_of(text);
        if !h.is_empty() { return format!("web:{h}"); }
        let (mut all, mut seen) = (vec![], HashSet::new());
        for d in self.log.days.values() { for k in Self::keys(d) { if !NEVER.contains(&&k[4..]) && seen.insert(k.clone()) { all.push(k); } } }
        let name = |k: &String| self.name_of(k).to_lowercase();
        if let Some(k) = all.iter().find(|k| name(k) == low) { return k.clone(); }
        if let Some(s) = SITES.iter().find(|s| s.1.to_lowercase() == low) { return format!("web:{}", s.0); }
        if low.chars().count() < 3 { String::new() } else { all.iter().find(|k| name(k).contains(&low)).cloned().unwrap_or_default() }
    }

    // ---------- Resúmenes ----------
    pub fn day(&self, d: Time) -> UseDay { self.log.days.get(&d.key()).cloned().unwrap_or_default() }
    pub fn total(&self, d: Time) -> i32 { self.log.days.get(&d.key()).map_or(0, UseDay::total) }
    /// De más a menos usado.
    pub fn sum(&self, from: Time, days: i64) -> Vec<(String, i32)> {
        let mut r: BTreeMap<&str, i32> = BTreeMap::new();
        for i in 0..days { if let Some(d) = self.log.days.get(&from.add_days(i).key()) { for (k, v) in &d.secs { *r.entry(k).or_default() += v; } } }
        let mut v: Vec<(String, i32)> = r.into_iter().map(|(k, v)| (k.into(), v)).collect();
        v.sort_by_key(|x| -x.1);
        v
    }
    /// Promedio de los días con registro, sin contar el que se mira. 0 si todavía no hay con qué comparar.
    pub fn average(&self, d: Time) -> i32 { let l: Vec<i32> = (1..=14).map(|i| self.total(d.add_days(-i))).filter(|t| *t >= 600).collect(); if l.len() < 3 { 0 } else { l.iter().sum::<i32>() / l.len() as i32 } }
    fn tops(&self, l: &[(String, i32)]) -> String {
        let v: Vec<String> = l.iter().take(2).filter(|x| x.1 >= 60).map(|x| format!("{} ({})", self.name_of(&x.0), dur(x.1))).collect();
        if v.is_empty() { String::new() } else { format!("{}{}.", t(" Más usado: ", " Most used: "), v.join(t(" y ", " and "))) }
    }
    pub fn day_says(&self, d: Time) -> String { format!("{}.{}", dur(self.total(d)), self.tops(&self.sum(d, 1))) }
    pub fn week_says(&self, monday: Time) -> String {
        let l = self.sum(monday, 7);
        let days = (0..7).filter(|i| self.total(monday.add_days(*i)) >= 60).count() as i32;
        format!("{}{}{}.{}", dur(l.iter().map(|x| x.1).sum()), t(" en ", " in "), lang::n(days, "día", "días", "day", "days"), self.tops(&l))
    }
    pub fn used(&self, l: &Limit) -> i32 {
        let Some(d) = self.log.days.get(&today()) else { return if l.key.starts_with("web:") { self.unsaved(l) } else { 0 } };
        let id = &l.key[4..];
        if l.key.starts_with("web:") { return d.secs.iter().filter(|x| x.0.strip_prefix("web:").is_some_and(|h| under(h, id))).map(|x| x.1).sum::<i32>() + self.unsaved(l); }
        d.secs.get(&l.key).unwrap_or(&0) + d.browsers.get(id).unwrap_or(&0)
    }
    fn unsaved(&self, l: &Limit) -> i32 { if self.hidden_day == today() { self.hidden.iter().filter(|x| under(x.0, &l.key[4..])).map(|x| x.1).sum() } else { 0 } }

    fn count(&mut self, s: &Seen, n: i32) {
        let (k, hour) = (today(), now().hour() as usize);
        if !self.log.days.contains_key(&k) { self.trim(); }
        let d = self.log.days.entry(k.clone()).or_default();
        *d.secs.entry(if s.private { format!("app:{}", s.app) } else { s.key() }).or_default() += n;
        d.hours[hour] += n;
        if !s.host.is_empty() {
            if s.private { if self.hidden_day != k { self.hidden_day = k; self.hidden.clear(); } *self.hidden.entry(s.host.clone()).or_default() += n; } else { *d.browsers.entry(s.app.clone()).or_default() += n; }
        }
        if !s.name.is_empty() { self.log.names.insert(format!("app:{}", s.app), s.name.clone()); }
        self.dirty = true;
    }
    /// Al empezar un día: se va lo muy viejo y los pasos fugaces.
    fn trim(&mut self) {
        let old = now().add_days(-KEEP).key();
        self.log.days.retain(|k, _| *k >= old);
        for d in self.log.days.values_mut() { d.secs.retain(|_, v| *v >= 20); }
        let used: HashSet<String> = self.log.days.values().flat_map(Self::keys).collect();
        self.log.names.retain(|k, _| used.contains(k));
    }
}

impl Brain {
    /// Etiqueta: sirve, distrae o nada.
    pub fn kind_of(&self, key: &str) -> &str { self.d.marks.get(key).map_or_else(|| if key.strip_prefix("web:").is_some_and(|h| SOCIAL.iter().any(|s| under(h, s))) { "distrae" } else { "" }, |v| v) }
    pub fn mark(&mut self, key: &str, kind: &str) { self.d.marks.insert(key.into(), kind.into()); self.save(); }
    pub fn limit(&self, id: &str) -> Option<&Limit> { self.d.limits.iter().find(|l| l.id == id) }
    pub fn limit_mut(&mut self, id: &str) -> Option<&mut Limit> { self.d.limits.iter_mut().find(|l| l.id == id) }
    pub fn at_work(&self) -> bool { let n = now(); self.d.work_days.contains(&n.weekday()) && n.hour() >= self.d.work_from && n.hour() < self.d.work_to }
    /// "" si se puede usar; si no, por qué.
    pub fn closed(&self, l: &Limit) -> String {
        if l.mode == "aviso" || l.pass_until > now().0 { return String::new(); }
        if l.in_focus && self.focusing() { return format!("{}{}.", t("En foco hasta las ", "In focus until "), Time(self.d.end).hm()); }
        if l.in_work && self.at_work() { return format!("{}{}:00.", t("Horario de trabajo hasta las ", "Work hours until "), self.d.work_to % 24); }
        if l.min == 0 { return t("Bloqueado todo el día.", "Blocked all day.").into(); }
        if l.min > 0 && self.act.used(l) >= l.min * 60 { format!("{}{}.", t("Llegaste al límite de hoy: ", "You reached today's limit: "), dur(l.min * 60)) } else { String::new() }
    }
    fn judge(&mut self) {
        let hit = match &self.act.now { Some(s) if self.d.track => self.d.limits.iter().filter(|l| fits(l, s)).map(|l| (l.id.clone(), self.closed(l))).find(|x| !x.1.is_empty()), _ => None };
        (self.act.block, self.act.why) = hit.map_or((None, String::new()), |(i, w)| (Some(i), w));
    }
    pub fn add_limit(&mut self, key: &str) -> Option<String> {
        if let Some(l) = self.d.limits.iter().find(|l| l.key == key) { return Some(l.id.clone()); }
        if key.len() < 5 || NEVER.contains(&&key[4..]) { return None; }
        let l = Limit { key: key.into(), name: self.act.name_of(key), ..Default::default() };
        let id = l.id.clone();
        self.d.limits.push(l);
        self.touch();
        self.save();
        Some(id)
    }
    /// Uno firme no se afloja en el momento de la tentación: se suelta para mañana.
    pub fn locked(&self, l: &Limit) -> bool { l.mode == "firme" && !self.closed(l).is_empty() }
    /// Mientras uno firme está bloqueando tampoco vale rodearlo: apagar el registro, borrarlo o mover el horario.
    pub fn firm(&self) -> bool { self.d.track && self.d.limits.iter().any(|l| self.locked(l)) }
    pub fn firm_work(&self) -> bool { self.d.track && self.at_work() && self.d.limits.iter().any(|l| l.in_work && self.locked(l)) }
    pub fn release(&mut self, id: &str) { if let Some(l) = self.limit_mut(id) { l.free_day = today(); } self.save(); }
    /// Cada pedido de minutos extra en el día hace esperar un poco más.
    pub fn wait_secs(&self, l: &Limit) -> i32 { (10 + 10 * if l.pass_day == today() { l.passes } else { 0 }).min(60) }
    pub fn pass(&mut self, id: &str, minutes: i32) {
        let Some(l) = self.limit_mut(id).filter(|l| l.mode != "firme") else { return };
        let k = today();
        if l.pass_day != k { l.pass_day = k; l.passes = 0; }
        l.passes += 1;
        l.pass_until = now().add_min(minutes as f64).0;
        self.judge();
        self.save();
    }
    pub(crate) fn tick_activity(&mut self) {
        let n = now();
        let mut dt = secs(n - std::mem::replace(&mut self.act.last, n)).max(0.0);
        if dt > 5.0 { dt = 1.0; } // la PC dormía: ese rato no cuenta
        let k = today();
        for l in &mut self.d.limits { if !l.free_day.is_empty() && l.free_day != k { l.free_day.clear(); if l.mode == "firme" { l.mode = "pausa".into(); } } }
        self.judge();
        if !self.d.track { return; }
        if let (Some(s), None) = (self.act.now.clone(), &self.act.block) {
            if self.act.idle < 120.0 || self.full_screen || self.act.idle < 1800.0 && VIDEO.iter().any(|v| under(&s.host, v)) {
                self.act.carry += dt;
                let n = self.act.carry as i32;
                if n > 0 { self.act.carry -= n as f64; self.act.count(&s, n); self.warn(&s); self.judge(); }
            }
        }
        if self.act.dirty && n - self.act.saved >= MIN { self.act.save(); }
    }
    /// Avisa con tiempo de cerrar bien: guardar, terminar la partida, despedirse.
    fn warn(&mut self, s: &Seen) {
        let n = now();
        let l: Vec<Limit> = self.d.limits.iter().filter(|l| l.min > 0 && fits(l, s) && l.pass_until <= n.0).cloned().collect();
        for l in l {
            let used = self.act.used(&l);
            let left = l.min * 60 - used;
            let step = if left <= 0 { if l.mode == "aviso" { format!("0-{}", -left / 600) } else { continue } } else if left <= 60 { "1".into() } else if left <= 300 && l.min >= 15 { "5".into() } else { continue };
            let mark = format!("{}|{step}", today());
            if l.warned == mark { continue; }
            self.limit_mut(&l.id).unwrap().warned = mark;
            self.store();
            let title = if left <= 0 { t("Límite alcanzado", "Limit reached") } else if step == "1" { t("Queda 1 minuto", "1 minute left") } else { t("Quedan 5 minutos", "5 minutes left") };
            let body = if l.mode == "aviso" { format!("{}: {}{}{}.", l.name, dur(used), t(" de ", " of "), dur(l.min * 60)) } else { format!("{}{}", l.name, t(". Al llegar al límite se tapa la ventana.", ". The window is covered when the limit is reached.")) };
            self.show(Notice::new("limite", title, body).kind(Kind::Timer).level(0).close(if left <= 0 { 60 } else { 20 }).add(t("Entendido", "OK"), Act::Ok));
        }
    }
    pub(crate) fn summaries(&mut self) {
        if !self.d.track || self.away || !self.queue.is_empty() || self.calm() || self.d.running { return; }
        let (n, mon, to) = (now(), now().monday(), self.d.s.day_to);
        if self.d.week_said != mon.key() && n.hour() >= 8 {
            self.d.week_said = mon.key();
            self.store();
            let was = mon.add_days(-7);
            if (0..7).map(|i| self.act.total(was.add_days(i))).sum::<i32>() >= 3600 {
                let body = self.act.week_says(was);
                return self.show(Notice::new("resumen", t("Semana pasada en pantalla", "Last week on screen"), body).level(1).close(120).add(t("Ver semana", "View week"), Act::OpenActivity("semana", was)).add(t("Cerrar", "Close"), Act::Ok));
            }
        }
        if self.d.day_said != today() && n.hour() >= to - 2 && n.hour() < to && self.act.total(n) >= 1200 {
            self.d.day_said = today();
            self.store();
            let body = self.act.day_says(n);
            self.show(Notice::new("resumen", t("Hoy en pantalla", "Today on screen"), body).level(1).close(120).add(t("Ver día", "View day"), Act::OpenActivity("dia", n.date())).add(t("Cerrar", "Close"), Act::Ok));
        }
    }
    pub fn erase_activity(&mut self) { if self.firm() { return; } self.act.log = UseLog::default(); self.act.hidden.clear(); self.act.dirty = true; self.act.save(); self.save(); }
}
