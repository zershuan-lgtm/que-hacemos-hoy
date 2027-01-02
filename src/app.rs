//! La app: lo que se está mirando, lo que se pide y lo que pasa después.
use crate::brain::{ago, Brain, Out};
use crate::data::*;
use crate::el::*;
use crate::lang::{self, t};
use crate::theme::{self, C, N};
use crate::time::{mins, now, Time};
use crate::ics::Ev;
use crate::win::{self, Win};
use std::collections::HashSet;
use std::time::{Duration, Instant};

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Page { Today, Week, Streaks, Projects, Activity, Settings, Forecast, Solo, Mini }
pub const MAIN: usize = 0;
pub const TOAST: usize = 1;
pub const QUICK: usize = 2;
pub const COVER: usize = 3;
pub const PIPS: [Page; 5] = [Page::Today, Page::Week, Page::Streaks, Page::Projects, Page::Activity];

pub type Later = Box<dyn FnOnce(&mut App)>;
/// Una pregunta o un menú: corre suelto, con la app libre, y vuelve con la respuesta.
pub type Modal = Box<dyn FnOnce() -> Later>;

pub struct App {
    pub b: Brain, pub wins: [Win; 4], pub cur: usize, pub page: Page, pub stale: bool, ticked: bool,
    later: Vec<(Instant, u32, Later)>, serial: u32, pub modal: Option<Modal>, next_tick: Instant, pub quit: bool,
    /// Falso en las capturas de prueba.
    pub desk: bool,
    // Hoy
    pub open_task: String, pub renaming: String, pub party: HashSet<String>, pub undo: Option<(Task, usize)>, undo_n: u32, pub sure: Option<(String, Instant, u32)>,
    // Rachas
    pub edit: Option<Habit>, pub edit_msg: String, pub edit_sure: bool,
    // Proyectos
    pub proj_view: String, pub open_part: String, pub msg: String,
    // Actividad
    pub act_week: bool, pub act_day: Time, pub open_use: String, pub open_limit: String, pub limit_msg: String, pub all_use: bool, pub erase_ask: bool,
    // Ajustes y clima
    pub more: bool, pub cal_open: bool, pub cal_msg: String, pub cal_busy: bool, pub sky_msg: String, pub sky_busy: bool, pub cities: Vec<crate::weather::City>, pub hot_ok: bool, pub up: crate::updater::State, pub pick: crate::sound::Player,
    /// Se puede instalar desde acá: no es la copia instalada.
    pub installable: bool,
    // Vidrio
    pub glass: bool, pub left_at: Instant, pub peek: Instant, pub tint: Fade,
    // Ventanas chicas
    pub quick_done: String, pub cover: crate::small::Cover, pub toast_key: String, pub toast_level: i32, save_n: u32,
}

/// Los colores de la ventana yendo de unos a otros.
pub struct Fade { from: (theme::Pal, [f32; N], f32), to: (theme::Pal, [f32; N], f32), at: Instant, ms: f32 }
impl Fade {
    fn still() -> Fade { let t = theme::th(); let v = (t.pal, t.al, 0.0); Fade { from: v, to: v, at: Instant::now(), ms: 0.0 } }
    pub fn now(&self) -> (theme::Pal, [f32; N], f32) {
        let x = if self.ms <= 0.0 { 1.0 } else { (self.at.elapsed().as_secs_f32() * 1000.0 / self.ms).min(1.0) };
        let e = 1.0 - (1.0 - x).powi(3);
        let mix = |a: f32, b: f32, k: f32| a + (b - a) * k;
        (std::array::from_fn(|i| std::array::from_fn(|j| mix(self.from.0[i][j], self.to.0[i][j], x))), std::array::from_fn(|i| mix(self.from.1[i], self.to.1[i], e)), mix(self.from.2, self.to.2, x))
    }
    pub fn moving(&self) -> bool { self.ms > 0.0 && self.at.elapsed().as_secs_f32() * 1000.0 < self.ms + 20.0 }
}

pub fn cap(s: &str) -> String { let mut c = s.chars(); c.next().map_or(String::new(), |f| f.to_uppercase().collect::<String>() + c.as_str()) }
pub fn short_day(d: Time) -> String { format!("{} {}", cap(&lang::weekday(d).chars().take(3).collect::<String>()), lang::short(d)) }
pub fn mmss(left: f64) -> String { let s = (left - 0.001).ceil().max(0.0) as i32; format!("{:02}:{:02}", s / 60, s % 60) }
pub fn when(e: &Ev, n: Time) -> String {
    let m = mins(e.start - n);
    let d = (e.start.date() - n.date()) / crate::time::DAY;
    if d == 0 || m < 180.0 { format!("{}{}", t("En ", "In "), ago(m)) } else if d == 1 { t("Mañana", "Tomorrow").into() } else { cap(lang::weekday(e.start)) }
}

impl App {
    pub fn new(b: Brain, desk: bool) -> App {
        if desk { theme::follow(); }
        let page = Self::home_of(&b.d.s);
        let long_ago = Instant::now();
        App {
            tint: Fade::still(), b, wins: Default::default(), cur: MAIN, page, stale: true, ticked: false, later: vec![], serial: 0, modal: None, next_tick: long_ago, quit: false, desk, open_task: String::new(), renaming: String::new(), party: HashSet::new(), undo: None, undo_n: 0, sure: None,
            edit: None, edit_msg: String::new(), edit_sure: false, proj_view: String::new(), open_part: String::new(), msg: String::new(), act_week: false, act_day: now().date(), open_use: String::new(), open_limit: String::new(), limit_msg: String::new(), all_use: false, erase_ask: false,
            more: false, cal_open: false, cal_msg: String::new(), cal_busy: false, sky_msg: String::new(), sky_busy: false, cities: vec![], hot_ok: true, up: Default::default(), pick: Default::default(), installable: false,
            glass: false, left_at: long_ago, peek: long_ago, quick_done: String::new(), cover: Default::default(), toast_key: String::new(), toast_level: 0, save_n: 0,
        }
    }
    pub fn s(&self) -> &Settings { &self.b.d.s }
    pub fn view(&mut self) -> &mut View { &mut self.wins[self.cur].v }
    pub fn main(&mut self) -> &mut View { &mut self.wins[MAIN].v }
    /// Hace algo dentro de un rato. Devuelve un número para poder cancelarlo.
    pub fn after(&mut self, ms: u64, f: impl FnOnce(&mut App) + 'static) -> u32 { self.serial += 1; self.later.push((Instant::now() + Duration::from_millis(ms), self.serial, Box::new(f))); self.serial }
    pub fn drop_later(&mut self, n: u32) { self.later.retain(|l| l.1 != n); }
    pub fn sound(&mut self, what: &str) { self.sound_at(what, self.s().volume); }
    pub fn sound_at(&mut self, what: &str, volume: i32) { let tone = self.b.d.s.tone.clone(); self.pick.play(what, &tone, volume); }
    /// Guarda cuando se deja de tocar.
    pub fn save_soon(&mut self) { self.drop_later(self.save_n); self.save_n = self.after(500, |a| a.b.store()); }

    // ---------- Páginas ----------
    fn home_of(s: &Settings) -> Page { if s.compact { Page::Mini } else if s.solo { Page::Solo } else { Page::Today } }
    pub fn home(&self) -> Page { Self::home_of(self.s()) }
    pub fn compact(&self) -> bool { self.page == Page::Mini }
    /// El alto lo decide el contenido.
    pub fn auto(&self) -> bool { matches!(self.page, Page::Mini | Page::Solo) }
    pub fn go(&mut self, p: Page) { self.go_(p, true); }
    pub fn go_(&mut self, p: Page, anim: bool) {
        self.stale = true;
        if p == self.page { return; }
        let was = self.page;
        if was == Page::Streaks { self.edit = None; }
        let at = |p: Page| PIPS.iter().position(|x| *x == p);
        let dir = match (at(was), at(p)) { (Some(a), Some(b)) => if b < a { -1.0 } else { 1.0 }, _ => 0.0 };
        if matches!(p, Page::Today | Page::Solo | Page::Mini) {
            let (one, small) = (p == Page::Solo, p == Page::Mini);
            if self.s().solo != one || self.s().compact != small { self.b.d.s.solo = one; self.b.d.s.compact = small; if one { self.open_task.clear(); } self.b.store(); }
        }
        let jump = (p == Page::Mini) != (was == Page::Mini);
        if jump { self.keep_place(); }
        self.page = p;
        self.renaming.clear();
        self.msg.clear();
        if jump { self.wins[MAIN].jump = true; }
        let v = self.main();
        if dir == 0.0 { v.anims.forget("blob"); v.anims.forget("blobw"); }
        v.scrolls.clear();
        v.focus.clear();
        if anim { v.anims.slide("page", dir * 26.0, if dir == 0.0 { 12.0 } else { 0.0 }); }
    }
    /// Esc retrocede un paso: primero cierra lo abierto dentro de la página y después vuelve al inicio.
    pub fn back(&mut self) -> bool {
        self.stale = true;
        if self.page == Page::Streaks && self.edit.take().is_some() { return true; }
        if self.page == Page::Projects && !self.proj_view.is_empty() { self.show_proj(""); return true; }
        if self.page == self.home() || self.page == Page::Today && !self.open_task.is_empty() { return false; }
        self.go(self.home());
        true
    }
    pub fn open_today(&mut self) { self.reveal(); self.go(self.home()); if self.page == Page::Today { self.main().type_in("nueva", false); } }
    pub fn open_settings(&mut self) { self.reveal(); self.go(Page::Settings); }
    pub fn open_project(&mut self) {
        self.reveal();
        let end = self.b.active().is_some_and(|p| p.over() || p.parts.iter().all(|x| x.done));
        self.go(Page::Projects);
        self.proj_view = if end { "cerrar" } else { "" }.into();
    }
    pub fn open_activity(&mut self, week: bool, d: Time) { self.reveal(); self.go(Page::Activity); self.act_week = week; self.act_day = d; self.open_use.clear(); }
    pub fn open_updates(&mut self) { self.open_settings(); self.main().scrolls.insert("ajustes".into(), 1e6); crate::updater::check(self); }
    pub fn open_link(&mut self, u: &str) { if u.starts_with("https://") { win::open(u); } }

    // ---------- Pulsos ----------
    /// Festeja, deja ver el festejo y después hace lo suyo.
    pub fn cheer(&mut self, id: &str, last: bool, f: impl FnOnce(&mut App) + 'static) {
        if !self.party.insert(id.into()) { return; }
        self.sound("listo");
        let v = self.view();
        let (x, y) = v.hot.mid();
        v.anims.bump(&format!("c:{id}"), 1.35);
        if last { v.burst(x, y, 60, 1.4); }
        let id = id.to_string();
        self.stale = true;
        self.after(620, move |a| { a.party.remove(&id); f(a); });
    }
    /// Papelitos solo cuando se marca lo último que quedaba del día.
    pub fn last_one(&self) -> bool { let n = now(); self.b.visible().iter().filter(|t| !t.done).count() + self.b.due_today().iter().filter(|h| !h.full(n)).count() <= 1 }
    pub fn delete_task(&mut self, id: &str) {
        self.undo = self.b.delete(id);
        self.main().anims.slide("undo", 0.0, 30.0);
        self.drop_later(self.undo_n);
        self.undo_n = self.after(6000, |a| a.undo = None);
    }
    /// Lo que no se puede deshacer pide un segundo clic en el mismo lugar.
    pub fn twice(&self, size: f32, mark: f32, name: String, act: impl Fn(&mut App) + 'static) -> El {
        let sure = self.sure.as_ref().is_some_and(|s| s.0 == name);
        let key = name.clone();
        let b = if sure { bare(text(name.split(' ').next().unwrap_or(""), 12.0, C::Ink).m(8.0, 0.0, 8.0, 0.0), format!("{}{name}", t("Confirmar: ", "Confirm: ")), size).w(f32::NAN) } else { bare(icon("x", mark, C::Ink), name, size) };
        b.on(move |a| match a.sure.take() {
            Some((k, at, n)) if k == key => { if at.elapsed().as_millis() > 350 { a.drop_later(n); act(a); } else { a.sure = Some((k, at, n)); } }
            other => { if let Some(o) = other { a.drop_later(o.2); } let n = a.after(4000, |a| a.sure = None); a.sure = Some((key.clone(), Instant::now(), n)); }
        })
    }
    /// Cambió el modo o el color de Windows.
    pub fn recolor(&mut self) {
        if !theme::follow() { return; }
        self.tint = Fade::still();
        if self.glass { self.set_glass(true); }
        self.stale = true;
        for i in 0..self.wins.len() { self.wins[i].v.dirty = true; self.wins[i].dress(i); }
        self.wins[MAIN].back(!self.glass);
    }

    // ---------- Vidrio ----------
    pub fn set_glass(&mut self, on: bool) {
        use C::*;
        let was = std::mem::replace(&mut self.glass, on);
        let p = (self.s().glass_pct as f32 / 100.0).clamp(0.0, 1.0);
        let th = theme::th();
        let (mut pal, mut op) = (th.pal, th.al);
        let mut from = self.tint.now();
        if on {
            // Sobre un fondo de escritorio oscuro la letra va clara, y al revés, aunque el modo sea el otro.
            let mut light = th.light;
            if p < 0.75 { let l = self.wins[MAIN].behind(); if l < 0.4 { light = false; } else if l > 0.6 { light = true; } }
            let g = theme::make(light, th.accent);
            (pal, op) = (g.pal, g.al);
            pal[Water as usize] = g.pal[Solid as usize];
            op[Water as usize] = (p * p * 0.86).max(0.005);
            // Sin nada detrás que los empareje, los textos suaves van más firmes.
            for k in [Soft, Hint] { op[k as usize] = 0.8; }
            // El fondo de Windows se apaga de golpe: se arranca de un color parecido.
            if !was { from.0[Water as usize] = th.pal[Solid as usize]; from.1[Water as usize] = 0.86; }
        }
        self.wins[MAIN].back(!on);
        let ms = if self.main().anims.still { 0.0 } else if on { 650.0 } else { 170.0 };
        self.tint = Fade { from, to: (pal, op, if on { p * (1.0 - p) * 2.0 } else { 0.0 }), at: Instant::now(), ms };
        self.main().dirty = true;
        let frost = self.s().frost;
        if on && frost { self.wins[MAIN].frost(Some((pal[Water as usize], p * 0.5))); } else if on { self.wins[MAIN].frost(Option::None); } else { self.after(230, |a| if !a.glass { a.wins[MAIN].frost(Option::None); }); }
    }
    fn step_glass(&mut self) {
        if !self.s().glass { if self.glass { self.set_glass(false); } return; }
        if Instant::now() < self.peek || !self.desk { return; }
        let w = &self.wins[MAIN];
        if w.v.inside() || w.held() || w.active() && w.v.typing() { self.left_at = Instant::now(); if self.glass { self.set_glass(false); } } else if !self.glass && self.left_at.elapsed().as_millis() > 700 { self.set_glass(true); }
    }
    pub fn peek_for(&mut self, ms: u64) { self.peek = Instant::now() + Duration::from_millis(ms); self.set_glass(true); }

    // ---------- La vuelta ----------
    /// Hace lo que toca y dice cuánto se puede dormir, en milisegundos.
    pub fn step(&mut self) -> u32 {
        let n = Instant::now();
        while let Some(i) = self.later.iter().position(|l| l.0 <= n) { let (_, _, f) = self.later.remove(i); f(self); self.stale = true; }
        if n >= self.next_tick {
            win::look(self);
            self.b.tick();
            self.polls();
            self.next_tick = n + Duration::from_millis(if self.b.d.running { 500 } else { 1000 });
            self.ticked = true;
        }
        self.outs();
        self.step_glass();
        crate::small::sync(self);
        // En Actividad no se mueve nada bajo el cursor.
        if self.stale || self.ticked && !(self.page == Page::Activity && self.wins[MAIN].v.inside()) { self.stale = false; win::build(self); }
        self.ticked = false;
        let frame = win::paint(self);
        let mut wait = self.next_tick.saturating_duration_since(Instant::now()).as_millis() as u32 + 1;
        for l in &self.later { wait = wait.min(l.0.saturating_duration_since(n).as_millis() as u32 + 1); }
        if self.s().glass { wait = wait.min(250); }
        wait.min(frame)
    }
    pub fn wake(&mut self) { self.next_tick = Instant::now(); }
    fn polls(&mut self) {
        if let Some(r) = self.b.agenda.added(&mut self.b.d) {
            self.cal_busy = false;
            match r {
                Ok(()) => { self.b.store(); self.cal_open = false; self.cal_msg = t("Calendario conectado.", "Calendar connected.").into(); let v = self.main(); v.fill("ical", ""); let r = v.hot; v.burst(r.x + 50.0, r.y + 10.0, 40, 1.2); self.sound("listo"); }
                Err(e) => { self.cal_msg = e; self.main().anims.bump("calmsg", 1.05); }
            }
        }
        if let Some(r) = self.b.sky.found() {
            self.sky_busy = false;
            self.sky_msg = match &r { None => t("No se pudo buscar. Revisa tu internet y prueba de nuevo.", "Couldn't search. Check your internet and try again."), Some(l) if l.is_empty() => t("No se encontró esa ciudad. Prueba con otro nombre.", "City not found. Try another name."), _ => t("Elige una:", "Choose one:") }.into();
            self.cities = r.unwrap_or_default();
        }
        crate::updater::poll(self);
    }
    pub fn outs(&mut self) {
        while !self.b.out.is_empty() {
            for o in std::mem::take(&mut self.b.out) {
                match o {
                    Out::Changed => self.stale = true,
                    Out::Notice => crate::small::notice(self),
                    Out::Gained(n) => { if self.s().game { self.main().fly = n; self.main().anims.go("fly", 0.0, 1200.0, 1200.0, crate::view::Ease::Line); self.main().anims.bump("level", 1.2); } }
                    Out::Sound(s) => self.sound(s),
                    Out::Widget => self.open_today(),
                    Out::Settings => self.open_settings(),
                    Out::Projects => self.open_project(),
                    Out::AddNow => crate::small::quick(self),
                    Out::Link(u) => self.open_link(&u),
                    Out::Install => crate::setup::install(self),
                    Out::Activity(v, d) => self.open_activity(v == "semana", d),
                }
            }
        }
    }
}

// ---------- La cabecera y el marco ----------
pub const RAD: f32 = 8.0;
/// Aire a los lados, menos si la ventana es angosta.
fn side(w: f32) -> f32 { if w < 320.0 { 14.0 } else { 20.0 } }
pub fn section(title: &str, mut kids: Vec<El>) -> El { kids.insert(0, fat(title, 14.0, C::Ink).m(0.0, 0.0, 0.0, 8.0)); card(col(kids)).m(0.0, 0.0, 0.0, 6.0) }

fn head(a: &App, w: f32) -> El {
    let (n, wide, small, solo) = (now(), w >= 690.0, w < 310.0, a.page == Page::Solo);
    let date = text(if w < 350.0 || wide && w < 860.0 { short_day(n) } else { cap(&lang::long_day(n)) }, 14.0, C::Ink);
    let mut b = vec![];
    if !small && a.s().game {
        let (lv, part) = (format!("{}{}", t("Nivel ", "Level "), a.b.level()), a.b.level_part() as f32);
        let bar = paint(sig(part.to_bits()), move |p, r, v| { p.fill(r, 1.0, C::Well, 1.0); let k = v.anims.to("levelpart", part, 600.0); p.fill(crate::draw::R::new(r.x, r.y, r.w * k, r.h), 1.0, C::Act, 1.0); }).sz(44.0, 2.0).m(0.0, 3.0, 0.0, 0.0);
        b.push(btn(col(vec![text(lv.clone(), 12.0, C::Soft).mid(), bar]), C::Card, C::None, 32.0, 58.0).name("nivel").fx("level").tip(format!("{}. {}", lang::n(a.b.d.xp, "punto", "puntos", "point", "points"), a.b.points_left())).m(0.0, 0.0, 2.0, 0.0).on(|a| a.go(Page::Streaks)));
    }
    b.push(bare(icon("mini", 16.0, C::Ink), t("Modo compacto", "Compact mode"), 32.0).on(|a| a.go(Page::Mini)));
    let set = a.page == Page::Settings;
    b.push(bare(icon(if set { "x" } else { "tune" }, 16.0, C::Ink), t("Ajustes", "Settings"), 32.0).m(2.0, 0.0, 0.0, 0.0).on(move |a| a.go(if set { a.home() } else { Page::Settings })));
    let (b, s) = (row(b).va(Al::Mid), side(w));
    if solo { return cols("* auto", vec![date, b]).h(48.0).m(s, 0.0, s - 10.0, 0.0).fx("head"); }
    let names = [t("Hoy", "Today"), t("Semana", "Week"), t("Rachas", "Streaks"), t("Proyectos", "Projects"), t("Actividad", "Activity")];
    let size = if w < 290.0 { 12.0 } else { 14.0 };
    let on = PIPS.iter().position(|p| *p == a.page);
    let name = |i: usize| if on == Some(i) { fat(names[i], size, C::Ink) } else { text(names[i], size, C::Soft) };
    let wid: Vec<f32> = (0..5).map(|i| name(i).measure(1e4, 1e4).0).collect();
    // El texto de la primera arranca en el margen; el aire se reparte por igual a los dos lados de cada una.
    let gap = (((w - 2.0 * s).min(390.0) - wid.iter().sum::<f32>()) / 4.0 - 0.5).clamp(3.0, 20.0);
    let tabs = row((0..5).map(|i| stack(vec![name(i).m(gap / 2.0, 0.0, gap / 2.0, 0.0)]).look(Look::Tab).name(names[i]).on(move |a| {
        if a.page == Page::Streaks && i == 2 { a.edit = None; } else if a.page == Page::Projects && i == 3 && !a.proj_view.is_empty() { a.show_proj(""); } else { a.go(PIPS[i]); }
    })).collect());
    let mut under = vec![tabs.m(-gap / 2.0, 0.0, 0.0, 0.0).left()];
    if let Some(i) = on {
        let (x, w) = (wid[..i].iter().sum::<f32>() + gap * i as f32, wid[i]);
        under.push(paint(sig((x.to_bits(), w.to_bits())), move |p, r, v| { let x = v.anims.to("blob", x, 240.0); p.fill(crate::draw::R::new(r.x + x, r.y, w, r.h), 0.0, C::Act, 1.0); }).h(3.0).va(Al::End));
    }
    let tabs = stack(under);
    let line = paint(0, |p, r, _| p.fill(r, 0.0, C::Line, 1.0)).h(1.0).va(Al::End);
    let all = if wide { cols("* auto auto", vec![date, tabs.w(390.0).m(8.0, 0.0, 10.0, 0.0), b]).h(48.0).m(s, 0.0, s - 10.0, 0.0) } else { col(vec![cols("* auto", vec![date, b]).h(48.0).m(s, 0.0, s - 10.0, 0.0), tabs.h(37.0).m(s, 0.0, s, 0.0)]) };
    stack(vec![line, all]).fx("head")
}
/// El panel entero. El alto infinito es de las páginas que lo deciden solas.
pub fn root(a: &App, w: f32, h: f32) -> El {
    let (mini, auto, s) = (a.page == Page::Mini, a.auto(), side(w));
    let mut hd = head(a, w);
    let pad = if mini { [16.0, 12.0, 16.0, 12.0] } else { [s, if a.page == Page::Solo { 0.0 } else { 8.0 }, s, 16.0] };
    let (inner, hh) = (w - pad[0] - pad[2], if mini { 0.0 } else { hd.measure(w, 1e4).1 });
    let ph = if auto { INF } else { h - pad[1] - pad[3] - hh };
    let page = match a.page {
        Page::Today => crate::today::today(a, inner, ph), Page::Solo => crate::solo::solo(a), Page::Mini => crate::solo::mini(a), Page::Week => crate::pages::week(a), Page::Forecast => crate::pages::forecast(a),
        Page::Streaks => crate::streaks::streaks(a), Page::Projects => crate::projects_ui::projects(a), Page::Activity => crate::activity_ui::activity(a), Page::Settings => crate::settings::settings(a),
    }.fx("page");
    let page = stack(vec![page]).pad(pad[0], pad[1], pad[2], pad[3]);
    if mini { page } else if auto { col(vec![hd, page]) } else { rows(vec![(false, hd), (true, page)]) }.bg(C::Water, 0.0)
}
