//! Hoy: reloj, clima, próximo evento, pomodoro y tareas.
use crate::activity::dur;
use crate::app::*;
use crate::brain::*;
use crate::data::*;
use crate::draw::R;
use crate::el::*;
use crate::ics::Ev;
use crate::lang::{self, t};
use crate::theme::{th, C};
use crate::time::{mins, now, today as day_key, Time, HOUR};
use crate::{projects, weather};

pub const MODS: [&str; 6] = ["reloj", "clima", "agenda", "pomodoro", "tareas", "actividad"];
pub fn mod_name(id: &str) -> &'static str { match id { "reloj" => t("Reloj", "Clock"), "clima" => t("Clima", "Weather"), "agenda" => t("Próximo evento", "Next event"), "pomodoro" => "Pomodoro", "tareas" => t("Tareas", "Tasks"), _ => t("Actividad", "Activity") } }
/// Orden completo, prendidos o no; lo desconocido se descarta y lo nuevo va al final.
pub fn order(s: &Settings, mini: bool) -> Vec<&'static str> {
    let mut r: Vec<&'static str> = vec![];
    for x in if mini { &s.mini_order } else { &s.mod_order }.iter().map(String::as_str).chain(MODS) { if let Some(m) = MODS.iter().find(|m| **m == x) { if !r.contains(m) { r.push(m); } } }
    r
}
pub fn on(s: &Settings, mini: bool) -> Vec<&'static str> { let l = if mini { &s.mini_mods } else { &s.modules }; order(s, mini).into_iter().filter(|m| l.iter().any(|x| x == m)).collect() }

/// Dónde estás parado en tu día: momento y frase.
pub fn day_context(n: Time, from: i32, to: i32) -> (&'static str, String) {
    let h = n.hour();
    let part = match h { ..=4 => t("Madrugada", "Night"), 5..=11 => t("Mañana", "Morning"), 12 | 13 => t("Mediodía", "Midday"), 14..=19 => t("Tarde", "Afternoon"), _ => t("Noche", "Evening") };
    let m = mins(n.time_of_day());
    let left = (to * 60) as f64 - m;
    (part, if h < 5 || left <= 0.0 { t("Tu día terminó", "Your day is over").into() } else if m < (from * 60) as f64 { format!("{}{}", t("Tu día empieza en ", "Your day starts in "), ago((from * 60) as f64 - m)) } else if lang::en() { format!("{} left", ago(left)) } else { format!("{}{}", if left.ceil() as i32 / 60 == 1 { "Queda " } else { "Quedan " }, ago(left)) })
}
fn clock(a: &App, half: bool) -> El {
    let (n, f, to) = (now(), a.s().day_from, a.s().day_to);
    let (part, say) = day_context(n, f, to);
    let line = if half { say.clone() } else { format!("{part}. {say}{}.", if n.hour() >= f && n.hour() < to { format!("{}{}:00", t(" para las ", " until "), to % 24) } else { String::new() }) };
    let tip = format!("{part}. {say}{}{f}{}{}{}", t(". Tu día: de ", ". Your day: "), t(":00 a ", ":00 to "), to % 24, t(":00. Se cambia en Ajustes.", ":00. Change it in Settings."));
    col(vec![bubble(n.hm(), if half { 34.0 } else { 42.0 }, C::Ink).bounce(true).fx("hora"), wrap(line, 12.5, C::Soft)]).tip(tip)
}
pub fn sky_tip(a: &App) -> String { a.b.sky.now.as_ref().filter(|_| a.b.sky.ready()).map_or(String::new(), |n| format!("{}. {}.", a.s().city, weather::say(n.code))) }
fn sky(a: &App, half: bool, wear: usize) -> El {
    let s = &a.b.sky;
    let c = if a.s().city.is_empty() { cols("auto *", vec![art("parcial", 40.0), col(vec![fat(t("Clima", "Weather"), 15.0, C::Ink), wrap(t("Elige tu ciudad", "Choose your city"), 12.5, C::Soft)]).m(9.0, 0.0, 0.0, 0.0)]) }
    else if let Some(n) = s.now.as_ref().filter(|_| s.ready()) {
        let ad = s.advice();
        let many = if !half { wear } else if ad.items.contains(&"paraguas") && wear > 2 { 2 } else { 1 };
        let items = row(ad.items.iter().take(many).map(|i| art(i, if half { 29.0 } else { 42.0 })).collect());
        let top = row(vec![art(weather::icon(n.code, n.sun), if half { 31.0 } else { 42.0 }).tip(""), bubble(weather::deg(n.temp), if half { 24.0 } else { 30.0 }, C::Ink).m(7.0, 5.0, 0.0, 0.0).va(Al::Start)]);
        let line = if half { text(ad.title, 12.5, C::Soft) } else { wrap(format!("{}{}{}.", ad.title, t(". Sensación: ", ". Feels like "), weather::deg(n.feels)), 12.5, C::Soft) };
        let mut v = vec![cols("* auto", vec![top, items]), line.m(0.0, 2.0, 0.0, 0.0)];
        if let Some(l) = ad.later.first().filter(|_| !half) { v.push(wrap(l.clone(), 12.5, C::Soft)); }
        col(v)
    } else { cols("auto *", vec![art("nube", 40.0), wrap(if s.error.is_empty() { t("Cargando...", "Loading...").into() } else if half { t("Sin datos", "No data").into() } else { s.error.clone() }, 12.5, C::Soft).m(9.0, 0.0, 0.0, 0.0)]) };
    area(airy(c, 3.0, 3.0), "clima").tip(sky_tip(a)).on(|a| a.go(Page::Forecast))
}
/// Lo que está por empezar pesa más que lo que ya está en curso.
pub fn event(a: &App) -> Option<&Ev> { let n = now(); let (c, x) = (a.b.agenda.current(n), a.b.agenda.next(n)); match (c, x) { (Some(c), Some(x)) => Some(if mins(x.start - n) <= 15.0 { x } else { c }), (c, x) => c.or(x) } }
fn agenda(a: &App) -> El {
    let (ag, n) = (&a.b.agenda, now());
    let linked = !a.s().calendars.is_empty();
    if !linked && ag.events.is_empty() {
        return card(cols("* auto", vec![col(vec![fat(t("Próximo evento", "Next event"), 15.0, C::Ink), text(t("Conecta tu calendario", "Connect your calendar"), 13.0, C::Soft)]), text_btn(t("Conectar", "Connect"), C::Act, C::OnAct, 32.0, 13.0).m(8.0, 0.0, 0.0, 0.0).on(|a| a.go(Page::Settings))]));
    }
    let (big, what, tip, link) = match event(a) {
        None => (t("Sin eventos", "No events").into(), if !ag.error.is_empty() { ag.error.clone() } else if ag.last_sync.is_none() && linked { t("Cargando...", "Loading...").into() } else { t("No hay próximos eventos con hora.", "No upcoming timed events.").into() }, ag.error.clone(), None),
        Some(e) => (if e.start <= n { t("Ahora", "Now").into() } else { when(e, n) }, format!("{}{}{}  {}", e.start.hm(), t(" a ", " to "), e.end.hm(), e.title),
            format!("{}{}{}", e.title, if e.place.is_empty() { String::new() } else { format!("\n{}", e.place) }, if ag.error.is_empty() { String::new() } else { format!("\n{}", ag.error) }), (!e.link.is_empty() && mins(e.start - n) < 15.0).then(|| e.link.clone())),
    };
    let mut v = vec![col(vec![bubble(big, 21.0, C::Ink).bounce(true).fx("evento"), text(what, 13.0, C::Soft).m(0.0, 1.0, 6.0, 0.0).tip(tip)])];
    if let Some(l) = link { v.push(text_btn(t("Entrar", "Join"), C::Act, C::OnAct, 34.0, 13.0).on(move |a| a.open_link(&l))); }
    let mut c = vec![cols("* auto", v)];
    let evs: Vec<(Time, Time)> = ag.day(n).iter().filter(|e| !e.all_day).map(|e| (e.start, e.end)).collect();
    if !evs.is_empty() { c.push(ribbon(evs, n).m(0.0, 9.0, 0.0, 0.0)); }
    card(col(c))
}
/// El día en una regla: lo agendado encima y una aguja en la hora de ahora.
fn ribbon(evs: Vec<(Time, Time)>, n: Time) -> El {
    paint(sig((n.0 / crate::time::MIN, evs.iter().map(|e| (e.0 .0, e.1 .0)).collect::<Vec<_>>())), move |p, r, _| {
        let hr = |x: Time| (x - n.date()) as f32 / HOUR as f32;
        let h0 = evs.iter().map(|e| hr(e.0)).fold(8f32, f32::min).min(hr(n)).floor().max(0.0);
        let h1 = evs.iter().map(|e| hr(e.1)).fold(20f32, f32::max).max(hr(n)).ceil().min(24.0);
        let w = r.w - 2.0;
        let x = |h: f32| r.x + (1.0 + ((h - h0) / (h1 - h0)).clamp(0.0, 1.0) * w).round() - 0.5;
        let y = r.y + 18.0;
        for e in &evs { let (a, z) = (x(hr(e.0)), x(hr(e.1))); p.fill(R::new(a, y - 11.0, (z - 1.0 - a).max(3.0), 10.0), 0.0, C::Plan, if e.1 <= n { 0.38 } else { 1.0 }); }
        p.line((r.x + 0.5, y + 0.5), (r.x + w + 1.5, y + 0.5), 1.0, C::Hint);
        let step = if h1 - h0 > 16.0 { 4 } else { 3 };
        for h in h0 as i32..=h1 as i32 {
            let big = (h - h0 as i32) % step == 0;
            p.line((x(h as f32), y), (x(h as f32), y + if big { 7.0 } else { 4.0 }), 1.0, C::Hint);
            if big { p.say(&h.to_string(), 11.0, x(h as f32), y + 8.0, 0.5, (r.x, r.right()), C::Soft); }
        }
        let m = x(hr(n));
        p.fill(R::new((m - 0.5).min(r.right() - 2.0), r.y + 2.0, 2.0, 23.0), 0.0, C::Now, 1.0);
        p.poly(&[(m - 4.0, r.y), (m + 5.0, r.y), (m + 0.5, r.y + 6.0)], C::Now);
    }).h(40.0)
}

// ---------- Pomodoro ----------
/// Reloj de torta: lo que falta, sobre una hora, y una raya donde empieza el próximo evento.
pub fn pie(min: f64, ev: f64, rest: bool, size: f32) -> El {
    let (min, ev) = ((min * 12.0).ceil() / 12.0, (ev * 10.0).round() / 10.0);
    paint(sig((min.to_bits(), ev.to_bits(), rest)), move |p, b, _| {
        let big = b.w.min(b.h) / 2.0;
        let (c, r) = (b.mid(), big - 11.0);
        let on = |r: f32, m: f32| { let a = m / 60.0 * std::f32::consts::TAU; (c.0 + a.sin() * r, c.1 - a.cos() * r) };
        for i in (0..60).step_by(5) { let q = i % 15 == 0; p.line(on(big, i as f32), on(big - if q { 7.0 } else { 4.0 }, i as f32), if q { 2.0 } else { 1.0 }, C::OnPink); }
        p.dot(c.0, c.1, r, C::PinkEdge);
        let fill = if rest { C::Teal } else { C::Yellow };
        let m = min.min(60.0) as f32;
        if m >= 59.99 { p.dot(c.0, c.1, r, fill); } else if m > 0.02 { p.slice(c.0, c.1, r, m / 60.0, fill); }
        if ev > 0.0 && ev < 60.0 { p.line(on(big, ev as f32), on(r * 0.72, ev as f32), 3.0, C::OnPink); }
    }).sz(size, size)
}
pub fn next_in(a: &App) -> f64 { a.b.agenda.next(now()).map_or(f64::NAN, |e| mins(e.start - now())) }
pub fn small(s: &str, name: &str, f: impl Fn(&mut App) + 'static) -> El { btn(text(s, 13.0, C::OnPink), C::Card, C::OnPink, 12.0, 34.0, 38.0).name(name).tip(name).on(f) }
pub fn stop_btn(a: &App, icon_: f32, rad: f32, w: f32) -> El {
    let focus = a.b.d.phase == Phase::Focus;
    let stop = !focus || !a.b.d.running;
    let n = if !focus { t("Terminar descanso", "End break") } else if stop { t("Cancelar", "Cancel") } else { t("Ir al descanso", "Skip to break") };
    btn(icon(if stop { "stop" } else { "skip" }, icon_, C::OnPink, 2.0), C::Card, C::OnPink, rad, 34.0, w).name(n).tip(n).on(move |a| if stop { a.b.stop() } else { a.b.skip() })
}
pub fn start_at(a: &mut App, m: f64) {
    if let Some(p) = a.b.focus_part().map(|p| p.id.clone()) { a.b.start_part(&p, m); } else if let Some(h) = a.b.focus_habit().map(|h| h.id.clone()) { a.b.start_habit(&h, m); } else { a.b.start(Phase::Focus, m); }
}
fn pomodoro(a: &App, w: f32) -> El {
    let (d, n) = (&a.b.d, now());
    let idle = d.phase == Phase::Idle;
    let clock = mmss(a.b.seconds_left());
    let pomos = lang::n(d.pomos_today, "pomodoro hoy", "pomodoros hoy", "pomodoro today", "pomodoros today");
    let clash = a.b.clash().map(|c| {
        let (m, start) = ((mins(c.start - n) - 2.0).floor() as i32, c.start);
        let mut b = text_btn(format!("{}{m} min", if idle { t("Empezar ", "Start ") } else { t("Acortar a ", "Shorten to ") }), C::Card, if idle { C::Ink } else { C::OnPink }, 28.0, 12.0).left().name("acortar").fx("acortar");
        b.tip = format!("\"{}{}", c.title, t("\" empieza antes de que termine el foco. Así terminas 2 minutos antes.", "\" starts before the focus ends. This way you finish 2 minutes earlier."));
        b.on(move |a| a.b.fit_before(start))
    });
    if idle {
        let play = btn(icon("play", 15.0, C::OnAct, 2.0), C::Act, C::None, 12.0, 32.0, 38.0).name("empezar").tip(t("Empezar foco", "Start focus")).on(|a| a.b.play_pause());
        let tiny = |s: &str, n: &str, m: i32| btn(text(s, 13.0, C::Soft), C::Card, C::None, 10.0, 30.0, 30.0).name(n).tip(n).on(move |a| a.b.add_minutes(m));
        let mut r = vec![play, bubble(clock, 26.0, C::Ink).bounce(true).fx("foco").va(Al::Mid).m(10.0, 3.0, 0.0, 0.0).tip(pomos)];
        if w >= 285.0 { r.push(tiny("−5", t("Restar 5 minutos", "Remove 5 minutes"), -5)); r.push(tiny("+5", t("Sumar 5 minutos", "Add 5 minutes"), 5).m(5.0, 0.0, 0.0, 0.0)); }
        // Arrancar es lo que más cuesta: esta es una puerta chiquita.
        r.push(plain(t("Solo 5", "Just 5"), C::Card, C::Ink, 30.0).pad(10.0, 0.0, 10.0, 0.0).at(4).m(8.0, 0.0, 0.0, 0.0).tip(t("Empieza un foco de 5 minutos", "Starts a 5-minute focus")).on(|a| start_at(a, 5.0)));
        let mut c = vec![cols("auto * auto auto auto", r)];
        if let Some(b) = clash { c.push(b.m(0.0, 8.0, 0.0, 0.0)); }
        return card(col(c));
    }
    let phase = if !d.running { t("En pausa", "Paused") } else { match d.phase { Phase::Focus => t("Foco", "Focus"), Phase::Short => t("Descanso", "Break"), _ => t("Descanso largo", "Long break") } };
    let (every, done) = (d.s.long_every.max(1), d.cycle % d.s.long_every.max(1));
    let dots = paint(sig((every, done)), move |p, r, _| for i in 0..every.min(8) { p.fill(R::new(r.x + 3.0 + i as f32 * 12.0, r.y, 9.0, 3.0), 0.0, if i < done { C::Yellow } else { C::PinkEdge }, 1.0); }).sz(12.0 * every.min(8) as f32, 3.0).tip(pomos);
    let uh = if clash.is_some() { 34.0 } else { 28.0 };
    let under = match clash {
        Some(b) => b.m(0.0, 0.0, 0.0, 6.0),
        None => text(if d.phase != Phase::Focus { String::new() } else { focus_name(a, true) }, 13.0, C::OnPink),
    };
    let (run, l) = (d.running, if d.running { t("Pausar", "Pause") } else { t("Continuar", "Resume") });
    let ctl = row(vec![btn(icon(if run { "pause" } else { "play" }, 17.0, C::OnYellow, 2.6), C::Yellow, C::None, 13.0, 34.0, 46.0).name(l).tip(l).on(|a| a.b.play_pause()),
        small("+5", t("Sumar 5 minutos", "Add 5 minutes"), |a| a.b.add_minutes(5)).m(7.0, 0.0, 0.0, 0.0), stop_btn(a, 16.0, 12.0, 38.0).m(7.0, 0.0, 0.0, 0.0)]);
    let right = col(vec![cols("auto * auto", vec![text(phase, 13.0, C::OnPink), dots.at(2)]), bubble(clock.clone(), 42.0, C::OnPink).bounce(run && clock.ends_with("59")).fx("foco2"), rows(vec![(false, under)]).h(uh), ctl]);
    let rest = d.phase != Phase::Focus;
    let c = if w < 280.0 { right } else { cols("auto *", vec![pie(a.b.seconds_left() / 60.0, next_in(a), rest, 104.0), right.m(12.0, 0.0, 0.0, 0.0)]) };
    block(c, C::Pink, 20.0, [14.0, 12.0, 14.0, 12.0], 6.0)
}
/// En qué está puesto el foco.
pub fn focus_name(a: &App, step: bool) -> String {
    if let Some(p) = a.b.focus_part() { p.title.clone() } else if let Some(h) = a.b.focus_habit() { h.title.clone() } else if let Some(x) = a.b.focus_task() { x.next().filter(|_| step).map_or(x.title.clone(), |s| s.title.clone()) } else { String::new() }
}

// ---------- Tareas ----------
pub fn project_today(a: &App) -> bool { a.b.active().is_some_and(|p| p.over() || p.next().is_none() || p.due(now()) || a.b.focus_part().is_some()) }
/// La casilla de una tarea: festeja y después reordena.
pub fn task_check(a: &App, x: &Task, focus: bool) -> El {
    let on = x.done || a.party.contains(&x.id);
    let id = x.id.clone();
    bare(tick(20.0, 8.0, on, if focus { C::Now } else { C::Hint }, if focus { 2.2 } else { 1.6 }, 14.0).fx(format!("c:{id}")), format!("{}{}", if x.done { t("Desmarcar ", "Uncheck ") } else { t("Completar ", "Complete ") }, x.title), 32.0).tip("").on(move |a| {
        if a.b.task(&id).is_some_and(|x| x.done) { a.b.toggle(&id); return; }
        let (last, i) = (a.last_one(), id.clone());
        a.cheer(&id, last, move |a| if a.b.task(&i).is_some_and(|x| !x.done) { a.b.toggle(&i); });
    })
}
pub fn habit_check(a: &App, h: &Habit) -> El {
    let n = now();
    let (full, kept, id) = (h.full(n), h.kept(n), h.id.clone());
    let on = full || a.party.contains(&id);
    let mut b = tick(20.0, 10.0, on, if kept { C::Plan } else { C::Hint }, 1.6, 15.0);
    if kept && !on { b = b.plus(paint(0, |p, r, _| p.dot(r.x + 5.0, r.y + 5.0, 5.0, C::Plan)).sz(10.0, 10.0)); }
    bare(b.fx(format!("c:{id}")), format!("{}{}", if full { t("Desmarcar ", "Uncheck ") } else { t("Completar ", "Complete ") }, h.title), 32.0).tip(if !full && h.minutes > 0 { t("Completar", "Complete") } else { "" }).on(move |a| {
        if a.b.habit(&id).is_some_and(|h| h.full(now())) { a.b.toggle_habit(&id); return; }
        let (last, i) = (a.last_one(), id.clone());
        a.cheer(&id, last, move |a| if a.b.habit(&i).is_some_and(|h| !h.full(now())) { a.b.toggle_habit(&i); });
    })
}
pub fn goal(h: &Habit) -> String { let m = h.done(now()); if h.minutes == 0 { String::new() } else if m > 0 { format!("{m}{}{} min", t(" de ", " of "), h.minutes) } else { format!("{} min", h.minutes) } }
pub fn flame(h: &Habit, size: f32) -> El {
    let (s, done) = (h.streak(), h.kept(now()));
    let tip = if s == 0 { t("Sin racha.", "No streak.").to_string() } else { format!("{}{s}{}{}{}.", t("Racha: ", "Streak: "), if done { t(". Hecha hoy.", ". Done today.") } else { t(". Falta hoy.", ". Not done today.") }, t(" Mejor racha: ", " Best: "), h.best.max(s)) };
    row(vec![icon("flame", size, if s == 0 { C::Hint } else if done { C::Act } else { C::Soft }, 1.5), fat(s.to_string(), size * 0.85, if s == 0 { C::Hint } else { C::Ink }).m(2.0, 0.0, 0.0, 0.0)]).va(Al::Mid).tip(tip)
}
fn play(name: String, f: impl Fn(&mut App) + 'static) -> El { bare(icon("play", 15.0, C::Ink, 3.0), name, 32.0).on(f) }
fn habit_row(a: &App, h: &Habit) -> El {
    let full = h.full(now());
    let info = format!("{}{}", if h.at.is_empty() { String::new() } else { format!("{}  ", h.at) }, goal(h));
    let mut v = vec![habit_check(a, h), text(&h.title, 14.0, if full { C::Hint } else { C::Ink }).strike(full).m(4.0, 0.0, 0.0, 0.0), text(info, 12.0, C::Soft).m(6.0, 0.0, 7.0, 0.0), flame(h, 15.0).m(0.0, 0.0, 5.0, 0.0)];
    let id = h.id.clone();
    if h.minutes > 0 && !full && !(a.b.d.focus_habit == h.id && a.b.focusing()) { v.push(play(format!("{}{}", t("Empezar: ", "Start: "), h.title), move |a| a.b.start_habit(&id, 0.0))); }
    airy(cols("auto * auto auto auto", v), 1.0, 1.0).m(-6.0, 0.0, 0.0, 2.0).glide(format!("h:{}", h.id))
}
/// La parte que toca aparece entre las tareas, solo los días elegidos.
fn project_row(a: &App, p: &Project) -> El {
    let (x, n) = (a.b.next_part(), now());
    let (on, met, label) = (a.b.focus_part().is_some(), p.done(n) >= p.mins, crate::projects_ui::label(p));
    let end = p.over() || x.is_none();
    let name = text(x.filter(|_| !end).map_or_else(|| format!("{}{label}", t("Cerrar ", "Close ")), |x| x.title.clone()), 14.0, if met && !on && !end { C::Hint } else { C::Ink });
    let sub = if end { if p.over() { t("Se terminó el plazo", "The deadline has passed").into() } else { t("Todo hecho", "All done").into() } } else { format!("{}, {label}", projects::days_say(p)) };
    let flag = stack(vec![icon("flag", 16.0, C::Ink, 1.0)]).sz(26.0, 32.0).pad(2.0, 8.0, 8.0, 8.0).m(0.0, 0.0, 4.0, 0.0);
    let mut v = vec![area(cols("auto *", vec![flag, col(vec![name, text(sub, 11.5, C::Soft)]).va(Al::Mid)]), format!("{}{label}", t("Ver proyecto ", "View project "))).m(6.0, 0.0, 0.0, 0.0).on(App::open_project),
        text(if end { String::new() } else if met { t("Hecho", "Done").into() } else { format!("{} / {} min", p.done(n), p.mins) }, 12.0, C::Soft).m(6.0, 0.0, 5.0, 0.0)];
    if let Some(x) = x.filter(|_| !end && !(on && a.b.focusing())) { let id = x.id.clone(); v.push(play(format!("{}{}", t("Empezar: ", "Start: "), x.title), move |a| a.b.start_part(&id, 0.0))); }
    airy(cols("* auto auto", v), 2.0, 2.0).m(-6.0, 0.0, 0.0, 2.0).glide("proyecto")
}
fn task_row(a: &App, x: &Task) -> El {
    let focus = x.id == a.b.d.focus_task && !x.done;
    let (ink, open, id) = (if x.done { C::Hint } else { C::Ink }, a.open_task == x.id && !x.done, x.id.clone());
    let name = if a.renaming == x.id {
        let (i, j) = (id.clone(), id.clone());
        let mut e = entry(t("Editar tarea", "Edit task"), &with_at(x), 160).esc(|a| a.renaming.clear());
        e.c = ink;
        e.enter = Some(std::rc::Rc::new(move |a, s| { a.renaming.clear(); a.b.rename(&i, s); }));
        e.blur = Some(std::rc::Rc::new(move |a, s| if a.renaming == j { a.renaming.clear(); a.b.rename(&j, s); }));
        el(K::Input(Box::new(e)), vec![]).name("renombrar").h(24.0)
    } else {
        let i = id.clone();
        text(&x.title, 14.0, ink).bold(focus).strike(x.done || a.party.contains(&id)).m(4.0, 0.0, 4.0, 0.0).name(format!("n:{id}")).dbl(move |a| { a.renaming = i.clone(); a.view().type_in("renombrar", true); })
    };
    let mut info = vec![];
    if !x.at.is_empty() && !x.done { info.push(text(&x.at, 12.0, C::Soft).m(0.0, 0.0, 5.0, 0.0)); }
    let pomos = x.pomos.min(5);
    if pomos > 0 { info.push(paint(sig(pomos), move |p, r, _| for i in 0..pomos { p.fill(R::new(r.x + i as f32 * 11.0, r.y, 8.0, 3.0), 0.0, C::Soft, 1.0); }).sz(11.0 * pomos as f32, 3.0)); }
    if !x.steps.is_empty() && !x.done { info.push(text(format!("{}/{}", x.steps.iter().filter(|s| s.done).count(), x.steps.len()), 12.0, C::Soft).m(2.0, 0.0, 5.0, 0.0)); }
    if !x.done && !x.day.is_empty() && x.day < day_key() { info.push(text(if x.day == now().add_days(-1).key() { t("de ayer", "yesterday") } else { t("de antes", "earlier") }, 11.0, C::Soft).m(2.0, 0.0, 4.0, 0.0)); }
    let info = row(info).right().va(Al::Mid).tip(if x.pomos > 0 { lang::n(x.pomos, "pomodoro", "pomodoros", "pomodoro", "pomodoros") } else { String::new() });
    // Al pasar el cursor, las herramientas tapan los datos y la punta del nombre: en reposo el nombre usa todo el ancho.
    let mut tools = vec![];
    if !x.done { let i = id.clone(); tools.push(bare(icon("steps", 17.0, ink, 2.8), format!("{}{}", if open { t("Cerrar pasos de ", "Close steps of ") } else { t("Dividir en pasos: ", "Split into steps: ") }, x.title), 28.0).on(move |a| { a.open_task = if open { String::new() } else { a.view().type_in("paso", false); i.clone() }; })); }
    let i = id.clone();
    tools.push(bare(icon("x", 16.0, ink, 3.0), format!("{}{}", t("Borrar ", "Delete "), x.title), 28.0).on(move |a| a.delete_task(&i)));
    let over = stack(vec![row(tools)]).bg(C::Water, 0.0).right().at(1).span(2);
    let mut g = vec![task_check(a, x, focus), name];
    if a.renaming != x.id { g.push(if open { info.op(0.0) } else { info.show(Show::Rest) }); g.push(if open { over } else { over.show(Show::Hover) }); }
    if !x.done && !(focus && a.b.focusing()) { let i = id.clone(); g.push(play(format!("{}{}", t("Empezar: ", "Start: "), x.title), move |a| a.b.focus_on(&i, 0.0)).at(3)); }
    let mut v = vec![cols("auto * auto auto", g)];
    if open || !x.steps.is_empty() && !x.done { v.push(steps(x, ink, open)); }
    airy(col(v), 1.0, 1.0).m(-6.0, 0.0, 0.0, 2.0).group().glide(format!("t:{id}"))
}
fn steps(x: &Task, ink: C, open: bool) -> El {
    let mut v: Vec<El> = x.steps.iter().enumerate().map(|(i, s)| {
        let (id, done) = (x.id.clone(), s.done);
        let chk = bare(tick(18.0, 6.0, done, if ink == C::Ink { C::Hint } else { ink }, 1.6, 12.0), format!("{}{}", if done { t("Desmarcar paso ", "Uncheck step ") } else { t("Completar paso ", "Complete step ") }, s.title), 26.0).tip("").on(move |a| { if !done { a.sound_at("listo", a.s().volume * 6 / 10); } a.b.toggle_step(&id, i); });
        let mut g = vec![chk, text(&s.title, 13.0, ink).strike(done).op(if done { 0.65 } else { 1.0 }).m(5.0, 0.0, 4.0, 0.0)];
        if open { let id = x.id.clone(); g.push(bare(icon("x", 12.0, ink, 3.4), format!("{}{}", t("Quitar paso ", "Remove step "), s.title), 24.0).on(move |a| a.b.remove_step(&id, i))); }
        cols("auto * auto", g)
    }).collect();
    if open {
        let id = x.id.clone();
        // Vacío = terminé.
        let e = entry(if x.steps.is_empty() { t("Primer paso", "First step") } else { t("Siguiente paso", "Next step") }, "", 120).esc(|a| a.open_task.clear()).enter(move |a, s| { if a.b.add_step(&id, s) { a.view().fill("paso", ""); a.view().show("paso", false); } else { a.open_task.clear(); } });
        v.push(e.boxed(36.0).name("paso").m(0.0, 4.0, 2.0, 2.0));
    }
    col(v).m(9.0, 0.0, 4.0, 5.0)
}
fn add(a: &mut App) {
    let s = a.view().field("nueva");
    match a.b.add_task(&s) { Some(id) => { let v = a.view(); v.fill("nueva", ""); v.type_in("nueva", false); v.anims.pop(&format!("t:{id}"), 0.7); v.show(format!("t:{id}"), false); } None => a.view().anims.bump("nueva", 1.03) }
}
fn tasks_head(a: &App) -> El {
    let (all, n) = (a.b.visible(), now());
    let done = all.iter().filter(|x| x.done).count();
    let pending = a.b.due_today().iter().any(|h| !h.full(n)) || project_today(a) && a.b.active().is_some_and(|p| p.over() || p.next().is_none() || p.done(n) < p.mins);
    let count = if all.is_empty() { String::new() } else if done == all.len() && !pending { t("Todo hecho", "All done").into() } else { format!("{done}{}{}", t(" de ", " of "), all.len()) };
    let mut h = vec![fat(t("Tareas", "Tasks"), 15.0, C::Ink), text(count, 13.0, C::Soft).m(8.0, 1.0, 0.0, 0.0)];
    if all.len() - done > 1 { h.push(bare(icon("dice", 16.0, C::Soft, 2.0), t("Elegir una tarea al azar", "Pick a random task"), 30.0).on(|a| if let Some(id) = a.b.pick_one() { a.sound("aviso"); let k = format!("t:{id}"); a.view().anims.pop(&k, 0.6); a.view().show(k, false); })); }
    h.push(bare(icon("one", 16.0, C::Soft, 2.0), t("Ver una sola tarea", "Show one task only"), 30.0).at(3).on(|a| a.go(Page::Solo)));
    let mut e = entry(t("Nueva tarea (ej: llamar a Ana 18:30)", "New task (e.g. call Ana 18:30)"), "", 160).enter(|a, _| add(a));
    e.right = 38.0;
    col(vec![cols("auto * auto auto", h), stack(vec![e.boxed(38.0).name("nueva").fx("nueva"), bare(icon("plus", 17.0, C::Ink, 2.2), t("Agregar tarea", "Add task"), 30.0).right().m(0.0, 0.0, 4.0, 0.0).on(add)]).m(0.0, 4.0, 0.0, 7.0)])
}
fn task_list(a: &App) -> El {
    let (n, all, habits) = (now(), a.b.visible(), a.b.due_today());
    let p = a.b.active().filter(|_| project_today(a));
    let mut v = vec![];
    if all.is_empty() && a.b.d.habits.is_empty() && p.is_none() { v.push(wrap(t("Sin tareas para hoy.", "No tasks for today."), 14.0, C::Soft).m(4.0, 4.0, 4.0, 0.0)); }
    if let Some(p) = p.filter(|p| p.done(n) < p.mins) { v.push(project_row(a, p)); }
    v.extend(habits.iter().filter(|h| !h.full(n)).map(|h| habit_row(a, h)));
    v.extend(all.iter().map(|x| task_row(a, x)));
    v.extend(habits.iter().filter(|h| h.full(n)).map(|h| habit_row(a, h)));
    if let Some(p) = p.filter(|p| p.done(n) >= p.mins) { v.push(project_row(a, p)); }
    col(v)
}
fn undo(a: &App) -> El {
    let Some((x, _)) = &a.undo else { return gap() };
    card(cols("* auto", vec![text(format!("{}{}", t("Borrada: ", "Deleted: "), x.title), 13.0, C::Ink), text_btn(t("Deshacer", "Undo"), C::Card, C::Ink, 32.0, 12.0).m(8.0, 0.0, 0.0, 0.0).on(|a| if let Some((x, i)) = a.undo.take() { a.b.restore(x, i); })])).m(0.0, 4.0, 0.0, 0.0).fx("undo")
}

// ---------- Actividad ----------
pub fn total(secs: i32) -> String { if secs < 60 { "0 min".into() } else { dur(secs) } }
pub fn use_says(a: &App) -> String {
    if !a.b.d.track { return t("Registro desactivado", "Tracking is off").into(); }
    // El límite que más cerca está de cumplirse entre los que ya usaste.
    let part = |l: &Limit| a.b.act.used(l) as f64 / l.min as f64;
    if let Some(l) = a.b.d.limits.iter().filter(|l| l.min > 0 && a.b.act.used(l) >= 60).max_by(|x, y| part(x).total_cmp(&part(y))) { return format!("{}: {}", l.name, crate::activity_ui::limit_says(a, l)); }
    a.b.act.sum(now().date(), 1).first().filter(|x| x.1 >= 60).map_or(t("Sin datos todavía", "No data yet").into(), |x| format!("{}: {}", a.b.act.name_of(&x.0), dur(x.1)))
}
fn use_part(a: &App) -> El {
    let c = cols("* auto", vec![col(vec![fat(t("Actividad", "Activity"), 15.0, C::Ink), text(use_says(a), 12.5, C::Soft).m(0.0, 1.0, 8.0, 0.0)]), bubble(if a.b.d.track { total(a.b.act.total(now())) } else { String::new() }, 20.0, C::Ink).va(Al::Mid)]);
    area(card(c), t("Ver actividad", "View activity")).on(|a| { a.act_week = false; a.act_day = now().date(); a.go(Page::Activity); })
}

// ---------- Una o dos columnas, y si es bajo se desliza entero ----------
pub fn today(a: &App, w: f32, h: f32) -> El {
    let on = on(a.s(), false);
    let todo = on.contains(&"tareas");
    let wide = todo && on.len() > 1 && w >= 580.0;
    let side = if wide { (w - 28.0) * 0.46 } else { w };
    let wear = (((side - 150.0) / 46.0) as i32).clamp(1, 4) as usize;
    // Lo que hay prendido, en renglones: reloj y clima seguidos comparten uno.
    let l: Vec<&str> = on.iter().copied().filter(|x| !wide || *x != "tareas").collect();
    let mut lines: Vec<Vec<&str>> = vec![];
    let mut i = 0;
    while i < l.len() { let pair = side >= 270.0 && i + 1 < l.len() && matches!((l[i], l[i + 1]), ("reloj", "clima") | ("clima", "reloj")); lines.push(l[i..i + 1 + pair as usize].to_vec()); i += 1 + pair as usize; }
    let half = lines.iter().any(|r| r.len() == 2);
    let part = |x: &str, first: bool| -> El { match x { "reloj" => clock(a, half), "clima" => sky(a, half, wear), "agenda" => if first { agenda(a).top() } else { agenda(a) }, "pomodoro" => { let p = pomodoro(a, side); if first { p.top() } else { p } } "actividad" => { let mut u = use_part(a); if first { let k = u.kids.pop().unwrap(); u.kids.push(k.top()); } u } _ => gap() } };
    let (mut v, mut need, mut first) = (vec![], 0.0, true);
    let mut has_list = false;
    for r in &lines {
        let g = if first { 0.0 } else { 6.0 };
        let mut e = match r[..] {
            ["tareas"] => { has_list = true; tasks_head(a).m(0.0, if first { 0.0 } else { 10.0 }, 0.0, 0.0) }
            [x, y] => cols("* 16 *", vec![part(x, first).va(Al::Start), part(y, first).at(2)]).m(0.0, g, 0.0, 0.0),
            _ => part(r[0], first).m(0.0, g, 0.0, 0.0),
        };
        need += e.measure(side, INF).1 - if r[0] == "tareas" { if first { 0.0 } else { 10.0 } } else { g };
        v.push((false, e));
        if r[0] == "tareas" { v.push((true, gap())); v.push((false, undo(a))); }
        first = false;
    }
    if on.is_empty() { v.push((false, wrap(t("No hay secciones activas. Actívalas en Ajustes.", "No sections are on. Turn them on in Settings."), 14.0, C::Ink).m(4.0, 8.0, 4.0, 0.0))); }
    let flow = if wide || !todo { need > h + 1.0 } else { h - need < 110.0 };
    if has_list { let i = v.iter().position(|x| x.0).unwrap(); v[i] = if flow { (false, task_list(a)) } else { (true, scroll("tareas", task_list(a))) }; }
    let main = if flow { scroll("hoy", col(v.into_iter().map(|x| x.1).collect())) } else { if !has_list { v.push((true, gap())); } rows(v) };
    if !wide { return main; }
    cols("0.46* 28 0.54*", vec![main, rows(vec![(false, tasks_head(a)), (true, scroll("tareas", task_list(a))), (false, undo(a))]).at(2)])
}
