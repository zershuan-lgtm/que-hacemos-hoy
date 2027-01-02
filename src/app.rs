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
    pub more: bool, pub role: String, pub cal_open: bool, pub cal_msg: String, pub cal_busy: bool, pub sky_msg: String, pub sky_busy: bool, pub cities: Vec<crate::weather::City>, pub hot_ok: bool, pub up: crate::updater::State, pub pick: crate::sound::Player,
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
    fn still(p: theme::Pal) -> Fade { Fade { from: (p, [1.0; N], 0.0), to: (p, [1.0; N], 0.0), at: Instant::now(), ms: 0.0 } }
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
        theme::apply(&b.d.s);
        let page = Self::home_of(&b.d.s);
        let long_ago = Instant::now();
        App {
            tint: Fade::still(theme::th().pal), b, wins: Default::default(), cur: MAIN, page, stale: true, ticked: false, later: vec![], serial: 0, modal: None, next_tick: long_ago, quit: false, desk, open_task: String::new(), renaming: String::new(), party: HashSet::new(), undo: None, undo_n: 0, sure: None,
            edit: None, edit_msg: String::new(), edit_sure: false, proj_view: String::new(), open_part: String::new(), msg: String::new(), act_week: false, act_day: now().date(), open_use: String::new(), open_limit: String::new(), limit_msg: String::new(), all_use: false, erase_ask: false,
            more: false, role: String::new(), cal_open: false, cal_msg: String::new(), cal_busy: false, sky_msg: String::new(), sky_busy: false, cities: vec![], hot_ok: true, up: Default::default(), pick: Default::default(), installable: false,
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
        let b = if sure { bare(text(name.split(' ').next().unwrap_or(""), 12.5, C::Ink).m(8.0, 0.0, 8.0, 0.0), format!("{}{name}", t("Confirmar: ", "Confirm: ")), size).w(f32::NAN) } else { bare(icon("x", mark, C::Ink, 3.0), name, size) };
        b.on(move |a| match a.sure.take() {
            Some((k, at, n)) if k == key => { if at.elapsed().as_millis() > 350 { a.drop_later(n); act(a); } else { a.sure = Some((k, at, n)); } }
            other => { if let Some(o) = other { a.drop_later(o.2); } let n = a.after(4000, |a| a.sure = None); a.sure = Some((key.clone(), Instant::now(), n)); }
        })
    }
    pub fn restyle(&mut self) { self.b.store(); self.repaint(); crate::draw::forget(); }
    pub fn repaint(&mut self) { theme::apply(&self.b.d.s); self.tint = Fade::still(theme::th().pal); if self.glass { self.set_glass(true); } self.stale = true; for w in &mut self.wins { w.v.dirty = true; } }
    pub fn flip_theme(&mut self) {
        let old = self.wins[MAIN].pixels();
        let (x, y) = self.main().hot.mid();
        self.b.d.s.dark = !self.b.d.s.dark;
        self.b.store();
        self.repaint();
        if let Some(o) = old { self.main().flip(o, x, y); }
        self.main().anims.bump("theme", 1.5);
    }

    // ---------- Vidrio ----------
    pub fn set_glass(&mut self, on: bool) {
        use C::*;
        self.glass = on;
        let p = (self.s().glass_pct as f32 / 100.0).clamp(0.0, 1.0);
        let mut op = [1.0; N];
        let all = theme::all(self.s(), self.s().dark);
        let mut pal = all;
        if on {
            // Todo baja junto hasta casi cero, y los bordes más rápido que las caras: son lo que más marca.
            op[Water as usize] = (p * p).max(0.005);
            op[Card as usize] = 0.03 + 0.97 * p;
            op[White as usize] = 0.06 + 0.94 * p;
            for k in [Well, Sel, Line, Hint] { op[k as usize] = 0.4 + 0.6 * p; }
            for k in [WaterEdge, CardEdge] { op[k as usize] = p * p * p; }
            for (k, e) in [(Pink, PinkEdge), (Yellow, YellowEdge), (Teal, TealEdge)] { op[k as usize] = 0.1 + 0.9 * p; op[e as usize] = 0.04 + 0.96 * p * p * p; }
            // Sobre un fondo de escritorio oscuro la letra va clara, y al revés, aunque el modo sea el otro.
            let mut dark = self.s().dark;
            if p < 0.75 { let l = self.wins[MAIN].behind(); if l < 0.4 { dark = true; } else if l > 0.6 { dark = false; } }
            let g = theme::all(self.s(), dark);
            for k in [Water, WaterEdge, Card, CardEdge, Well, Sel, Line, Ink, Act, ActEdge, OnAct, Plan, OnEdge, Now, Soft, Hint] { pal[k as usize] = g[k as usize]; }
            // Sobre un relleno a medio desvanecer, la letra que mejor se lea de las dos.
            for (k, o) in [(Pink, OnPink), (Yellow, OnYellow), (Teal, OnTeal)] { let under = theme::blend(g[Water as usize], all[k as usize], 0.1 + 0.9 * p); if theme::contrast(g[Ink as usize], under) > theme::contrast(all[o as usize], under) { pal[o as usize] = g[Ink as usize]; } }
            pal[White as usize] = g[Card as usize];
        }
        let ms = if self.main().anims.still { 0.0 } else if on { 650.0 } else { 170.0 };
        self.tint = Fade { from: self.tint.now(), to: (pal, op, if on { p * (1.0 - p) * 2.0 } else { 0.0 }), at: Instant::now(), ms };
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
pub const RAD: f32 = 26.0;
pub fn section(title: &str, mut kids: Vec<El>) -> El { kids.insert(0, fat(title, 15.0, C::Ink).m(0.0, 0.0, 0.0, 7.0)); card(col(kids)).m(0.0, 0.0, 0.0, 6.0) }

fn head(a: &App, w: f32) -> El {
    let (n, wide, small, solo) = (now(), w >= 690.0, w < 310.0, a.page == Page::Solo);
    let date = text(if w < 350.0 || wide && w < 860.0 { short_day(n) } else { cap(&lang::long_day(n)) }, 14.0, C::Ink);
    let mut b = vec![];
    if !small && a.s().game {
        let (lv, part) = (format!("{}{}", t("Nivel ", "Level "), a.b.level()), a.b.level_part() as f32);
        let bar = paint(sig(part.to_bits()), move |p, r, v| { p.fill(r, 1.0, C::Well, 1.0); let k = v.anims.to("levelpart", part, 600.0); p.fill(crate::draw::R::new(r.x, r.y, r.w * k, r.h), 1.0, C::Act, 1.0); }).sz(44.0, 2.0).m(0.0, 3.0, 0.0, 0.0);
        b.push(btn(col(vec![text(lv.clone(), 12.0, C::Soft).mid(), bar]), C::Card, C::None, 10.0, 30.0, 58.0).name("nivel").fx("level").tip(format!("{}. {}", lang::n(a.b.d.xp, "punto", "puntos", "point", "points"), a.b.points_left())).m(0.0, 0.0, 4.0, 0.0).on(|a| a.go(Page::Streaks)));
    }
    if !small { b.push(bare(icon(if a.s().dark { "sun" } else { "moon" }, 18.0, C::Ink, 2.2).fx("theme"), t("Modo claro u oscuro", "Light or dark mode"), 30.0).on(App::flip_theme)); }
    b.push(bare(icon("mini", 18.0, C::Ink, 2.4), t("Modo compacto", "Compact mode"), 30.0).on(|a| a.go(Page::Mini)));
    let set = a.page == Page::Settings;
    b.push(bare(icon(if set { "x" } else { "tune" }, 18.0, C::Ink, 2.6), t("Ajustes", "Settings"), 30.0).on(move |a| a.go(if set { a.home() } else { Page::Settings })));
    let b = row(b).m(0.0, 0.0, -5.0, 0.0);
    if solo { return cols("* auto", vec![date, b]).m(0.0, 0.0, 0.0, 14.0).fx("head"); }
    // El texto de la primera arranca en el margen; el aire se reparte por igual a los dos lados de cada una.
    let names = [t("Hoy", "Today"), t("Semana", "Week"), t("Rachas", "Streaks"), t("Proyectos", "Projects"), t("Actividad", "Activity")];
    let size = if w < 290.0 { 11.0 } else { 13.0 };
    let wid: Vec<f32> = names.iter().map(|s| text(*s, size, C::Ink).measure(1e4, 1e4).0).collect();
    let gap = (((w - 30.0).min(390.0) - wid.iter().sum::<f32>()) / 4.0 - 0.5).clamp(3.0, 20.0);
    let on = PIPS.iter().position(|p| *p == a.page);
    let tabs = row(names.iter().enumerate().map(|(i, s)| stack(vec![text(*s, size, if on == Some(i) { C::Ink } else { C::Soft }).m(gap / 2.0, 0.0, gap / 2.0, 0.0)]).h(29.0).va(Al::Start).look(Look::Tab).name(*s).on(move |a| {
        if a.page == Page::Streaks && i == 2 { a.edit = None; } else if a.page == Page::Projects && i == 3 && !a.proj_view.is_empty() { a.show_proj(""); } else { a.go(PIPS[i]); }
    })).collect());
    let mut under = vec![paint(0, |p, r, _| p.fill(r, 0.0, C::Line, 1.0)).h(1.0).va(Al::End), tabs.m(-gap / 2.0, 0.0, 0.0, 0.0).left()];
    if let Some(i) = on {
        let (x, w) = (wid[..i].iter().sum::<f32>() + gap * i as f32, wid[i]);
        under.push(paint(sig((x.to_bits(), w.to_bits())), move |p, r, v| { let x = v.anims.to("blob", x, 240.0); p.fill(crate::draw::R::new(r.x + x, r.y, w, r.h), 0.0, C::Ink, 1.0); }).h(2.0).va(Al::End));
    }
    let tabs = stack(under).h(34.0);
    if wide { cols("* auto auto", vec![date, tabs.w(390.0).m(8.0, 0.0, 10.0, 0.0), b]) } else { col(vec![cols("* auto", vec![date, b]), tabs.m(0.0, 7.0, 0.0, 0.0)]) }.m(0.0, 0.0, 0.0, 14.0).fx("head")
}
/// El panel entero. El alto infinito es de las páginas que lo deciden solas.
pub fn root(a: &App, w: f32, h: f32) -> El {
    let (mini, auto) = (a.page == Page::Mini, a.auto());
    let depth = 8.0 * theme::th().depth;
    let mut hd = head(a, w);
    let inner = w - 30.0;
    let hh = if mini { 0.0 } else { hd.measure(inner, 1e4).1 };
    let ph = if auto { INF } else { h - 24.0 - depth - hh };
    let page = match a.page {
        Page::Today => crate::today::today(a, inner, ph), Page::Solo => crate::solo::solo(a), Page::Mini => crate::solo::mini(a), Page::Week => crate::pages::week(a), Page::Forecast => crate::pages::forecast(a),
        Page::Streaks => crate::streaks::streaks(a), Page::Projects => crate::projects_ui::projects(a), Page::Activity => crate::activity_ui::activity(a), Page::Settings => crate::settings::settings(a),
    }.fx("page");
    let body = if mini { page } else if auto { col(vec![hd, page]) } else { rows(vec![(false, hd), (true, page)]) };
    block(body, C::Water, RAD, if mini { [15.0, 11.0, 15.0, 12.0] } else { [15.0, 10.0, 15.0, 14.0] }, 8.0)
}
