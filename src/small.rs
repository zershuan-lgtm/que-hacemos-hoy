//! Las ventanas chicas: el aviso, agregar una tarea desde cualquier lado y la pausa que tapa un programa.
use crate::activity::Seen;
use crate::app::*;
use crate::brain::Kind;
use crate::data::Limit;
use crate::el::*;
use crate::lang::t;
use crate::theme::C;
use crate::time::{now, secs, Time};
use crate::win;

// ---------- Aviso ----------
/// Cambió la cola: muestra el aviso actual, si hay. Cuando insiste, la tarjeta da un saltito.
pub fn notice(a: &mut App) {
    let Some(n) = a.b.current() else { a.toast_key.clear(); a.wins[TOAST].hide(); return };
    let (key, level) = (format!("{}{:?}", n.key, n.shown), n.level);
    let v = &mut a.wins[TOAST].v;
    if key != a.toast_key { a.toast_key = key; v.anims.pop("aviso", 0.8); } else if level > a.toast_level { v.anims.bump("aviso", 1.05); }
    a.toast_level = level;
    a.stale = true;
}
pub fn toast(a: &App) -> Option<El> {
    let n = a.b.current()?;
    // Reunión y temporizador piden atención: van con relleno. El resto usa el fondo del panel.
    let loud = matches!(n.kind, Kind::Meeting | Kind::Timer);
    let on = if loud { C::OnPink } else { C::Ink };
    let mut c = vec![big(&n.title, 20.0, on).m(0.0, 0.0, 26.0, 2.0)];
    if !n.body.is_empty() { c.push(wrap(&n.body, 14.0, on).max_h(76.0).tip(&n.body)); }
    if !n.actions.is_empty() {
        c.push(flow(n.actions.iter().enumerate().map(|(i, x)| { let k = n.key.clone(); text_btn(&x.0, if i > 0 { C::Card } else if loud { C::Yellow } else { C::Act }, if i > 0 { on } else if loud { C::OnYellow } else { C::OnAct }, 34.0, 13.0).m(0.0, 0.0, 7.0, 7.0).on(move |a| a.b.answer(&k, Some(i))) }).collect()).m(0.0, 10.0, 0.0, 0.0));
    }
    let k = n.key.clone();
    let x = bare(icon("x", 14.0, on, 3.4), t("Cerrar aviso", "Close alert"), 26.0).right().va(Al::Start).m(0.0, 8.0, 9.0, 0.0).on(move |a| a.b.answer(&k, None));
    Some(stack(vec![stack(vec![block(col(c), if loud { C::Pink } else { C::Water }, 20.0, [18.0, 12.0, 16.0, if n.actions.is_empty() { 13.0 } else { 6.0 }], 6.0), x]).fx("aviso")]).pad(10.0, 10.0, 10.0, 10.0).w(340.0))
}

// ---------- Agregar ----------
pub fn quick(a: &mut App) { if !a.wins[QUICK].open() { a.quick_done.clear(); let v = &mut a.wins[QUICK].v; v.fields.clear(); v.focus.clear(); } a.wins[QUICK].v.type_in("idea", false); a.wins[QUICK].want = true; a.wins[QUICK].front = true; a.stale = true; }
fn leave(a: &mut App) { a.quick_done.clear(); a.wins[QUICK].hide(); }
pub fn quick_key(a: &mut App) { leave(a); }
pub fn quick_box(a: &App) -> El {
    let done = !a.quick_done.is_empty();
    let help = if done { text(&a.quick_done, 12.0, C::Ink) } else { text(t("Enter guarda, Esc cierra. Con una hora (18:30) recibes un aviso.", "Enter saves, Esc closes. Include a time (18:30) to get an alert."), 12.0, C::Soft) };
    let e = entry(t("Ej: llamar a Ana 18:30", "E.g. call Ana 18:30"), "", 160).enter(|a, s| {
        if !a.quick_done.is_empty() { return; }
        let Some(id) = a.b.add_task(s) else { return leave(a) };
        let Some(x) = a.b.task(&id) else { return };
        a.quick_done = if x.at.is_empty() { t("Guardada.", "Saved.").into() } else { format!("{}{}.", if x.reminded.is_empty() { t("Guardada. Aviso a las ", "Saved. Alert at ") } else { t("Guardada. Aviso mañana a las ", "Saved. Alert tomorrow at ") }, x.at) };
        a.after(750, |a| if !a.quick_done.is_empty() { leave(a); });
    });
    stack(vec![block(col(vec![fat(t("Agregar tarea", "Add task"), 18.0, C::Ink).m(2.0, 0.0, 0.0, 7.0), e.boxed(46.0).name("idea").enabled(!done), help.m(3.0, 7.0, 0.0, 0.0)]), C::Water, 22.0, [16.0, 12.0, 16.0, 13.0], 6.0)]).pad(10.0, 10.0, 10.0, 10.0).w(480.0)
}

// ---------- Pausa ----------
/// Tapa la ventana que llegó a su límite. No la cierra, así no se pierde nada, y las pestañas quedan a la vista.
#[derive(Default)]
pub struct Cover { pub key: String, pub target: Option<Seen>, limit: String, since: Time, pub at: (i32, i32, i32, i32), why: String }
fn lift(a: &mut App) { if a.cover.key.is_empty() { return; } a.cover = Cover::default(); a.wins[COVER].hide(); }
/// En cada vuelta, y más seguido mientras está puesta para acompañar a la ventana.
pub fn sync(a: &mut App) {
    // Agregar se cierra solo al cambiar de programa; con algo escrito espera, para no perderlo.
    let q = &a.wins[QUICK];
    if q.open() && q.was_active && !q.active() && a.quick_done.is_empty() && q.v.field("idea").trim().is_empty() { leave(a); }
    if a.cover.key.is_empty() && a.b.act.block.is_none() { return; }
    let (mut l, mut s) = (a.b.act.block.clone(), a.b.act.now.clone());
    if let (None, Some(c), true) = (&l, &a.cover.target, a.desk) {
        // Pasaste a otra ventana: sigue tapada mientras no le estorbe a la que usas.
        let still = a.b.limit(&a.cover.limit).is_some_and(|l| crate::activity::fits(l, c) && !a.b.closed(l).is_empty());
        if still && win::on_screen(c.hwnd) && !win::overlaps(win::front(), a.cover.at, a.wins[COVER].id()) { l = Some(a.cover.limit.clone()); s = Some(c.clone()); }
    }
    let (Some(id), Some(s)) = (l, s) else { return lift(a) };
    let Some(lim) = a.b.limit(&id).cloned() else { return lift(a) };
    let why = a.b.closed(&lim);
    let key = format!("{id}{why}{}", s.hwnd);
    let fresh = key != a.cover.key;
    if fresh { a.cover = Cover { key, target: Some(s.clone()), limit: id, since: now(), at: a.cover.at, why }; a.stale = true; a.wins[COVER].v.anims.pop("pausa", 0.95); }
    a.cover.target = Some(s.clone());
    if !a.desk { return; }
    let (x, mut y, w, mut h) = win::edges(s.hwnd);
    let top = if s.host.is_empty() { 0 } else { s.top.min(h - 120).max(0) };
    y += top;
    h -= top;
    if w < 60 || h < 60 { return lift(a); }
    let c = &mut a.wins[COVER];
    // Sobre una página no roba el teclado: puedes cambiar de pestaña.
    if !c.open() { c.want = true; c.front = s.host.is_empty(); a.stale = true; }
    if a.cover.at != (x, y, w, h) { a.cover.at = (x, y, w, h); a.stale = true; }
    if fresh { c.to_top(); }
}
pub fn cover(a: &App) -> Option<El> {
    let (l, s) = (a.b.limit(&a.cover.limit)?, a.cover.target.as_ref()?);
    let next = a.b.top_task().filter(|_| !a.b.focusing());
    let mut c = vec![big(format!("{}{}", l.name, t(" está en pausa", " is paused")), 28.0, C::Ink), wrap(&a.cover.why, 15.0, C::Ink).m(0.0, 8.0, 0.0, 0.0)];
    if let Some(x) = next { c.push(wrap(format!("{}{}", t("Siguiente tarea: ", "Next task: "), x.next().map_or(&x.title, |s| &s.title)), 15.0, C::Soft).m(0.0, 4.0, 0.0, 0.0)); }
    let h = s.hwnd;
    let away = move |a: &mut App| { win::minimize(h); a.b.act.now = None; a.b.act.block = None; a.b.touch(); lift(a); };
    let mut r = vec![];
    if let Some(x) = next { let id = x.id.clone(); r.push(text_btn(t("Empezar 5 min", "Start 5 min"), C::Act, C::OnAct, 42.0, 14.0).on(move |a| { away(a); a.b.focus_on(&id, 5.0); })); r.push(text_btn(t("Minimizar", "Minimize"), C::Card, C::Ink, 42.0, 14.0).on(away)); } else { r.push(act_btn(t("Minimizar", "Minimize"), 42.0).on(away)); }
    if l.mode != "firme" {
        let left = wait(a, l);
        let id = l.id.clone();
        r.push(text_btn(if left <= 0 { t("5 min más", "5 more min").into() } else { format!("{}{left} s", t("5 min más, en ", "5 more min, in ")) }, C::Card, C::Ink, 42.0, 14.0).name("mas").min_w(160.0).enabled(left <= 0).on(move |a| a.b.pass(&id, 5)));
    }
    c.push(flow(r.into_iter().map(|b| b.m(0.0, 0.0, 8.0, 8.0)).collect()).m(0.0, 18.0, 0.0, 0.0));
    c.push(wrap(if s.host.is_empty() { t("Minimizar no cierra el programa.", "Minimizing doesn't close the app.") } else { t("Minimiza todo el navegador. También puedes cambiar de pestaña.", "This minimizes the whole browser. You can also switch tabs.") }, 13.0, C::Soft).m(0.0, 4.0, 0.0, 0.0));
    Some(stack(vec![scroll("pausa", col(c).max_w(430.0).m(24.0, 24.0, 24.0, 24.0).va(Al::Mid).fx("pausa")).va(Al::Mid).mid()]).bg(C::Water, 0.0))
}
fn wait(a: &App, l: &Limit) -> i32 { a.b.wait_secs(l) - secs(now() - a.cover.since) as i32 }
