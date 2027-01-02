//! Rachas: nivel y rutinas.
use crate::app::*;
use crate::data::Habit;
use crate::el::*;
use crate::lang::{self, t};
use crate::theme::{th, C};
use crate::time::{clock, now, today as day_key, HOUR};
use crate::today::{flame, goal, habit_check};

pub fn streaks(a: &App) -> El {
    if let Some(h) = &a.edit { return scroll("rutina", masonry(vec![editor(a, h)])); }
    let d = &a.b.d;
    let mut v = vec![];
    if d.s.game {
        let wins = if d.wins_day == day_key() { d.wins_today } else { 0 };
        v.push(card(col(vec![cols("* auto", vec![bubble(format!("{}{}", t("Nivel ", "Level "), a.b.level()), 27.0, C::Ink), text(if lang::en() { format!("{wins} completed today") } else if wins == 1 { "1 completada hoy".into() } else { format!("{wins} completadas hoy") }, 13.0, C::Soft)]), meter(a.b.level_part().max(0.01), C::Well, C::Act, 4.0).m(0.0, 8.0, 0.0, 7.0), text(a.b.points_left(), 13.0, C::Soft)])).m(0.0, 0.0, 2.0, 0.0));
    }
    v.extend(d.habits.iter().map(|h| habit_card(a, h)));
    if d.habits.is_empty() { v.push(wrap(t("Una rutina es algo que repites en los días que elijas. Puedes empezar con una de estas:", "A routine is something you repeat on the days you choose. You can start with one of these:"), 14.0, C::Ink).m(4.0, 6.0, 4.0, 8.0).wide()); }
    if d.habits.len() < 3 {
        let l: Vec<(&str, i32)> = [(t("Dibujar", "Draw"), 30), (t("Hacer ejercicio", "Exercise"), 20), (t("Ordenar", "Tidy up"), 10), (t("Tomar agua", "Drink water"), 0)].into_iter().filter(|x| d.habits.iter().all(|h| h.title != x.0)).collect();
        let names: Vec<String> = l.iter().map(|x| if x.1 > 0 { format!("{} {} min", x.0, x.1) } else { x.0.into() }).collect();
        v.push(chips(&names, |_| false, move |a, i| edit(a, Habit { title: l[i].0.into(), minutes: l[i].1, ..Default::default() })).wide());
    }
    v.push(act_btn(t("Nueva rutina", "New routine"), 34.0).left().m(0.0, 8.0, 0.0, 0.0).wide().on(|a| { edit(a, Habit { minutes: 15, ..Default::default() }); a.view().type_in("rutina", false); }));
    v.push(wrap(t("5 minutos alcanzan para mantener la racha. Cada 7 seguidas ganas un escudo, que cubre un día sin hacerla.", "5 minutes are enough to keep a streak. Every 7 in a row earns a shield, which covers one missed day."), 12.0, C::Soft).m(0.0, 10.0, 4.0, 6.0).wide());
    scroll("rachas", masonry(v))
}
fn edit(a: &mut App, h: Habit) { a.edit = Some(h); a.edit_msg.clear(); a.edit_sure = false; a.view().anims.slide("page", 0.0, 40.0); }
fn close(a: &mut App) { a.edit = None; }

fn habit_card(a: &App, h: &Habit) -> El {
    let n = now().date();
    let on = a.b.d.focus_habit == h.id && a.b.focusing();
    let me = h.clone();
    let top = cols("auto * auto auto", vec![habit_check(a, h), text(&h.title, 15.0, C::Ink).m(4.0, 0.0, 6.0, 0.0), flame(h, 18.0), bare(icon("pencil", 17.0, C::Soft, 2.4), format!("{}{}", t("Editar ", "Edit "), h.title), 32.0).m(4.0, 0.0, 0.0, 0.0).on(move |a| edit(a, me.clone()))]).m(-6.0, 0.0, 0.0, 0.0);
    // Los últimos siete días; el anillo es hoy.
    let dots = row((0..7).rev().map(|i| {
        let d = n.add_days(-i);
        let (k, sh) = (h.kept(d), h.shielded.contains(&d.key()));
        let mark = if k && h.full(d) { vec![icon("check", 13.0, C::OnEdge, 3.0)] } else if k { vec![paint(0, |p, r, _| p.dot(r.x + 4.0, r.y + 4.0, 4.0, C::OnEdge)).sz(8.0, 8.0)] } else if sh { vec![icon("shield", 12.0, C::Ink, 1.0)] } else { vec![] };
        let mut dot = stack(mark).sz(20.0, 20.0).bg(if k { C::Plan } else { C::Well }, 10.0 * th().round);
        if i == 0 { dot = dot.edge(C::Now, 1.6); }
        if !h.due(d) && !k { dot = dot.op(0.35); }
        let say = if k { if h.full(d) { t("hecha", "done") } else { t("hecha en parte, cuenta", "partly done, counts") } } else if sh { t("cubierta por un escudo", "covered by a shield") } else if !h.due(d) { t("no tocaba", "not scheduled") } else if i == 0 { t("pendiente", "pending") } else { t("sin hacer", "not done") };
        col(vec![dot, text(lang::letter(d.weekday()), 11.0, C::Soft).mid().m(0.0, 1.0, 0.0, 0.0)]).m(0.0, 0.0, 5.0, 0.0).tip(format!("{}: {say}", cap(lang::weekday(d))))
    }).collect());
    let id = h.id.clone();
    let act = if h.minutes > 0 && !h.full(n) && !on { text_btn(t("Empezar", "Start"), C::Card, C::Ink, 30.0, 13.0).name(format!("e:{id}")).on(move |a| { a.b.start_habit(&id, 0.0); a.go(a.home()); }) } else { text(if on { t("En curso", "In progress") } else { "" }, 13.0, C::Soft) };
    let extra: Vec<String> = [if h.due(n) { String::new() } else { t("hoy no toca", "not scheduled today").into() }, goal(h), h.at.clone(), if h.shields == 0 { String::new() } else { lang::n(h.shields, "escudo", "escudos", "shield", "shields") }].into_iter().filter(|x| !x.is_empty()).collect();
    let mut c = vec![top, cols("* auto", vec![dots, act]).m(0.0, 7.0, 0.0, 0.0)];
    if !extra.is_empty() { c.push(text(extra.join(", "), 12.0, C::Soft).m(0.0, 6.0, 0.0, 0.0)); }
    card(col(c)).m(0.0, 0.0, 2.0, 0.0)
}

/// "19", "19.00" o "19:00" a "19:00"; None si no es una hora.
pub fn hour_of(s: &str) -> Option<String> {
    let mut s = s.trim().replace('.', ":");
    if s.is_empty() { return Some(s); }
    if !s.contains(':') { s += ":00"; }
    let h = clock(&s).filter(|h| (0..24 * HOUR).contains(h))?;
    Some(crate::time::Time(h).hm())
}
pub const WEEK: [i32; 7] = [1, 2, 3, 4, 5, 6, 0];
pub fn flip_day(l: &mut Vec<i32>, d: i32) { if l.contains(&d) { l.retain(|x| *x != d); } else { l.push(d); } }
fn save(a: &mut App) {
    let (name, hour) = (a.view().field("rutina"), a.view().field("hora"));
    let bad = |a: &mut App, m: &str, k: &str| { a.edit_msg = m.into(); if !k.is_empty() { a.view().type_in(k, false); a.view().anims.bump(k, 1.03); } };
    if name.trim().is_empty() { return bad(a, t("Escribe un nombre.", "Enter a name."), "rutina"); }
    let Some(at) = hour_of(&hour) else { return bad(a, t("Escribe la hora como 19:00 o déjala vacía.", "Enter the time as 19:00 or leave it empty."), "hora") };
    if a.edit.as_ref().is_some_and(|h| h.days.is_empty()) { return bad(a, t("Elige al menos un día.", "Choose at least one day."), ""); }
    let Some(e) = a.edit.take() else { return };
    // Lo guardado pudo cambiar mientras tanto: solo se pisa lo que se editó.
    let mut h = a.b.habit(&e.id).cloned().unwrap_or_else(|| e.clone());
    if at != h.at { h.reminded.clear(); }
    h.title = name.trim().into();
    h.set_minutes(e.minutes);
    h.at = at;
    h.days = e.days;
    a.b.save_habit(h);
    a.sound("listo");
}
fn editor(a: &App, h: &Habit) -> El {
    const MINS: [i32; 9] = [0, 5, 10, 15, 20, 30, 45, 60, 90];
    let new = a.b.habit(&h.id).is_none();
    let id = h.id.clone();
    let mut b = vec![act_btn(t("Guardar", "Save"), 42.0).on(save), text_btn(t("Cancelar", "Cancel"), C::Card, C::Ink, 42.0, 14.0).m(8.0, 0.0, 0.0, 0.0).on(close)];
    if !new { b.push(text_btn(if a.edit_sure { t("Sí, borrar", "Yes, delete") } else { t("Borrar", "Delete") }, C::Card, C::Ink, 42.0, 14.0).name("borrar").fx("borrar").m(8.0, 0.0, 0.0, 0.0).on(move |a| {
        if a.edit_sure { a.edit = None; a.b.delete_habit(&id); return; }
        a.edit_sure = true;
        a.edit_msg = t("Se borran la rutina y su historial. No se puede deshacer.", "The routine and its history will be deleted. This can't be undone.").into();
        a.view().anims.bump("borrar", 1.25);
    })); }
    let label = |s: &str, top: f32| text(s, 14.0, C::Ink).m(0.0, top, 0.0, 5.0);
    let days = h.days.clone();
    section(if new { t("Nueva rutina", "New routine") } else { t("Editar rutina", "Edit routine") }, vec![
        entry(t("Nombre de la rutina", "Routine name"), &h.title, 40).enter(|a, _| save(a)).esc(close).boxed(42.0).name("rutina").fx("rutina"),
        label(t("Duración", "Duration"), 10.0), chips(&[t("Sin duración", "No duration"), "5 min", "10", "15", "20", "30", "45", "60", "90"], |i| h.minutes == MINS[i], |a, i| if let Some(h) = &mut a.edit { h.minutes = MINS[i]; }),
        label(t("Días", "Days"), 6.0), chips(&lang::week(), move |i| days.contains(&WEEK[i]), |a, i| if let Some(h) = &mut a.edit { flip_day(&mut h.days, WEEK[i]); }),
        label(t("Recordatorio (opcional)", "Reminder (optional)"), 6.0), entry(t("Hora (ej: 19:00)", "Time (e.g. 19:00)"), &h.at, 5).enter(|a, _| save(a)).esc(close).boxed(42.0).name("hora").fx("hora"),
        wrap(&a.edit_msg, 13.0, C::Ink).m(0.0, 6.0, 0.0, 0.0), row(b).m(0.0, 10.0, 0.0, 0.0)])
}
