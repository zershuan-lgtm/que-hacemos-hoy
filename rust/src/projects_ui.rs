//! La sección Proyectos: planear con límite, seguir y cerrar.
use crate::app::*;
use crate::brain::ago;
use crate::data::*;
use crate::draw::R;
use crate::el::*;
use crate::lang::{self, t};
use crate::projects::*;
use crate::streaks::{flip_day, hour_of, WEEK};
use crate::theme::{th, C};
use crate::time::{now, Time, DAY};

const LIMITS: [i32; 4] = [3, 7, 14, 21];
fn limit_names() -> [&'static str; 4] { [t("3 días", "3 days"), t("1 semana", "1 week"), t("2 semanas", "2 weeks"), t("3 semanas", "3 weeks")] }
fn size_name(m: i32) -> &'static str { if m >= 240 { t("Grande", "Large") } else if m >= 120 { t("Mediana", "Medium") } else { t("Chica", "Small") } }
pub fn label(p: &Project) -> String { if p.version > 1 { format!("{} {}", p.title, p.version) } else { p.title.clone() } }
fn or_untitled(p: &Project) -> String { if p.title.is_empty() { t("Sin nombre", "Untitled").into() } else { label(p) } }
fn pct(v: f64) -> String { lang::pct((100.0 * v.clamp(0.0, 1.0)).round_ties_even()) }
fn times(k: f64) -> String { let s = format!("{}", (k * 10.0).round() / 10.0); format!("{}{}", if lang::en() { s } else { s.replace('.', ",") }, t(" veces lo calculado", " times your estimate")) }
fn n1(s: &str) -> El { wrap(s, 13.0, C::Soft) }

impl App {
    pub fn show_proj(&mut self, v: &str) { self.proj_view = v.into(); self.open_part.clear(); self.msg.clear(); let m = self.main(); m.scrolls.clear(); m.fields.clear(); m.focus.clear(); m.anims.slide("page", 0.0, 34.0); }
}
fn new_plan(a: &mut App) { if a.b.d.draft.is_none() { a.b.d.draft = Some(Project::default()); a.b.store(); } a.show_proj("1"); a.view().type_in("p.nombre", false); }
fn draft(a: &mut App, f: impl FnOnce(&mut Project)) { if let Some(p) = &mut a.b.d.draft { f(p); } }

pub fn projects(a: &App) -> El {
    let (v, act) = (a.proj_view.as_str(), a.b.active());
    // Un formulario muy ancho cuesta leerlo.
    let form = |mut l: Vec<El>| { let f = l.remove(0).top(); l.insert(0, f); scroll(&format!("proyecto{}", a.proj_view), col(l).max_w(520.0)) };
    if let ("1" | "2" | "3", Some(d)) = (v, &a.b.d.draft) { return form(match v { "1" => plan1(a, d), "2" => plan2(a, d), _ => plan3(a, d) }); }
    if let Some(p) = act {
        if v == "cerrar" { return form(closing(a, p)); }
        if let Some(i) = v.strip_prefix("cambio").and_then(|id| p.later.iter().find(|x| x.id == id)) { return form(swapping(p, i)); }
    }
    scroll("proyectos", masonry(overview(a, act)))
}

// ---------- Seguir ----------
fn overview(a: &App, p: Option<&Project>) -> Vec<El> {
    let (d, mut v) = (&a.b.d, vec![]);
    if let Some(p) = p {
        v.push(hero(a, p));
        v.push(if p.over() { end_card(t("Se terminó el plazo", "The deadline has passed"), 19.0, t("Al cerrarlo, lo que falta queda guardado para otra versión.", "When you close it, unfinished parts are saved for another version.")) }
            else if let Some(x) = a.b.next_part() { now_card(a, p, x) } else { end_card(t("Todas las partes hechas", "All parts done"), 20.0, t("Falta cerrar el proyecto.", "The project still needs closing.")) });
        parts(a, p, &mut v);
    } else if d.draft.is_none() && d.projects.is_empty() {
        v.push(card(col(vec![big(t("Un proyecto con fecha límite", "A project with a deadline"), 21.0, C::Ink), wrap(t("Elige el plazo, hasta tres semanas. La fecha no cambia: si algo no entra, se achica el proyecto.", "Choose the time frame, up to three weeks. The date doesn't move: if something doesn't fit, the project gets smaller."), 14.0, C::Ink).m(0.0, 7.0, 0.0, 12.0), act_btn(t("Planear proyecto", "Plan a project"), 42.0).left().on(new_plan)])).m(0.0, 0.0, 2.0, 10.0));
        v.push(section(t("Cómo funciona", "How it works"), vec![tip("1", t("Eliges el plazo y ves cuántas horas hay disponibles.", "Choose the time frame and see how many hours are available.")), tip("2", t("Lo divides en partes y ves si entran antes de empezar.", "Split it into parts and see whether they fit before you start.")), tip("3", t("Las ideas nuevas van a una lista. Para sumar una, tiene que salir otra parte.", "New ideas go to a list. To add one, another part has to come out.")), tip("4", t("Cada día ves si alcanza el tiempo. Al final, lo cierras.", "Each day you see whether there's enough time. At the end, you close it."))]));
    }
    // El borrador y los que esperan.
    if let Some(x) = &d.draft {
        let id = x.id.clone();
        v.push(card(cols("* auto auto", vec![col(vec![text(t("Borrador", "Draft"), 12.0, C::Soft), fat(or_untitled(x), 15.0, C::Ink)]), plain(t("Continuar", "Continue"), C::Act, C::OnAct, 34.0).on(|a| a.show_proj("1")), a.twice(30.0, 15.0, t("Descartar borrador", "Discard draft").into(), move |a| a.b.discard(&id)).m(4.0, 0.0, 0.0, 0.0)])).m(0.0, 0.0, 2.0, 9.0));
    }
    let wait: Vec<&Project> = d.projects.iter().filter(|x| x.state == "espera").collect();
    if !wait.is_empty() {
        v.push(section(t("En espera", "On hold"), wait.iter().map(|x| {
            let (i, j) = (x.id.clone(), x.id.clone());
            let lim = limit_names()[LIMITS.iter().position(|l| *l == x.limit).unwrap_or(0)];
            let go = plain(t("Empezar", "Start"), C::Act, C::OnAct, 34.0).name(format!("e:{i}")).enabled(p.is_none()).tip(if p.is_none() { "" } else { t("Cierra antes el proyecto en curso.", "Close the current project first.") }).on(move |a| { let bad = a.b.project(&i).is_none_or(|w| !a.b.plan_problem(w).is_empty()); if bad { a.b.replan(&i); a.show_proj("3"); } else { a.b.launch(&i); } });
            cols("* auto auto", vec![col(vec![text(or_untitled(x), 14.0, C::Ink), text(format!("{lim}, {}", lang::n(x.parts.len() as i32, "parte", "partes", "part", "parts")), 12.0, C::Soft)]), go, a.twice(30.0, 14.0, format!("{}{}", t("Quitar ", "Remove "), label(x)), move |a| a.b.discard(&j)).m(4.0, 0.0, 0.0, 0.0)]).m(0.0, 0.0, 0.0, 5.0)
        }).collect()));
    }
    if (p.is_some() || !wait.is_empty() || d.projects.iter().any(|x| !x.closed.is_empty())) && d.draft.is_none() { v.push(if p.is_none() { act_btn(t("Planear proyecto", "Plan a project"), 42.0) } else { plain(t("Planear otro", "Plan another"), C::Card, C::Ink, 38.0) }.left().m(0.0, 0.0, 0.0, 10.0).on(new_plan)); }
    history(a, &mut v);
    v
}
pub fn tip(n: &str, s: &str) -> El { cols("auto *", vec![stack(vec![text(n, 13.0, C::Soft).mid()]).sz(16.0, 22.0).va(Al::Start), wrap(s, 13.5, C::Ink).m(10.0, 2.0, 0.0, 0.0)]).m(0.0, 3.0, 0.0, 5.0) }

/// Todo el plazo en una mirada: un punto por día, el de hoy con anillo y la meta al final.
fn road(p: &Project) -> El {
    let (from, to, hoy, mins) = (p.from(), p.to(), now().date(), p.mins.max(1));
    let days: Vec<(i32, bool)> = (0..=(to - from) / DAY).map(|i| { let d = from.add_days(i); (p.done(d), p.due(d)) }).collect();
    paint(sig((&days, from.0, hoy.0)), move |q, r, _| {
        let n = days.len();
        let step = if n < 2 { 0.0 } else { (r.w - 18.0) / (n - 1) as f32 };
        let y = r.y + 12.0;
        q.line((r.x + 9.0, y), (r.x + 9.0 + step * (n as f32 - 1.0), y), 1.0, C::Line);
        let max = (step * 0.42).max(4.5).min(8.0);
        for (i, (done, due)) in days.iter().enumerate() {
            let (d, x) = (from.add_days(i as i64), r.x + 9.0 + step * i as f32);
            if d == hoy { q.ring(x, y, max + 2.5, 2.0, C::Now); }
            let dull = if d < hoy { C::Well } else { C::Hint };
            if *done > 0 { q.dot(x, y, max * (0.55 + 0.45 * *done as f32 / mins as f32).min(1.0), C::Plan); } else if d == hoy { q.dot(x, y, max * 0.4, C::Now); } else { q.dot(x, y, if *due { max * 0.72 } else { 2.0 }, dull); }
        }
        q.say(&lang::short(from), 11.0, r.x, r.y + 21.0, 0.0, (r.x, r.right()), C::Soft);
        q.say(&lang::short(to), 11.0, r.right(), r.y + 21.0, 1.0, (r.x, r.right()), C::Soft);
    }).h(34.0).tip(t("Cada punto es un día. El más grande es hoy.", "Each dot is a day. The largest is today."))
}
fn hero(a: &App, p: &Project) -> El {
    let (pace, left) = (a.b.pace(p), p.days_left());
    let line = |s: &str, v: f64, c: C| cols("58 * 50", vec![text(s, 13.0, C::Ink), meter(v, C::Well, c, 4.0), text(pct(v), 13.0, C::Ink).right()]).m(0.0, 3.0, 0.0, 3.0);
    let cut = pace == Pace::Cut;
    let mut say = stack(vec![big(a.b.pace_text(p), 14.0, if cut { C::OnAct } else { C::Ink })]);
    if cut { say = say.bg(C::Act, 11.0 * th().round).pad(11.0, 5.0, 11.0, 6.0); }
    let mut c = vec![big(label(p), 20.0, C::Ink).max_h(54.0).tip(label(p)), wrap(&p.goal, 13.0, C::Ink).max_h(38.0).tip(&p.goal).m(0.0, 1.0, 0.0, 6.0),
        cols("auto *", vec![bubble(if left <= 0 { t("Terminó", "Ended").into() } else if left == 1 { t("Último día", "Last day").into() } else { format!("{left}{}", t(" días", " days")) }, 32.0, C::Ink), text(format!("{}{}", if left <= 0 { t("el ", "on ") } else { t("hasta el ", "until ") }, lang::day(p.to())), 13.0, C::Ink).right().m(0.0, 12.0, 0.0, 0.0)]),
        road(p).m(0.0, 7.0, 0.0, 5.0), line(t("Tiempo", "Time"), p.time_used(), C::Hint), line(t("Trabajo", "Work"), p.work_done(), C::Plan), say.m(0.0, 7.0, 0.0, 0.0)];
    if !p.over() && !p.complete() {
        let f = a.b.factor();
        c.push(wrap(format!("{}{}{}{}.{}", t("Imprescindible: ", "Essentials: "), ago(p.need(false) * f), t(". Disponible: ", ". Available: "), ago(p.time_left() as f64), if f > 1.1 { format!("{}{}.", t(" Cuenta que sueles tardar ", " Assumes you usually take "), times(a.b.habitual())) } else { String::new() }), 12.5, C::Ink).m(0.0, 4.0, 0.0, 0.0));
    }
    card(col(c)).m(0.0, 0.0, 2.0, 9.0)
}
/// Festeja y marca la parte.
fn part_done(a: &mut App, id: &str) {
    let find = |a: &App, id: &str| a.b.d.projects.iter().flat_map(|p| &p.parts).find(|x| x.id == id).map(|x| x.done);
    if find(a, id) != Some(false) { a.b.toggle_part(id); return; }
    let i = id.to_string();
    a.cheer(id, true, move |a| if find(a, &i) == Some(false) { a.b.toggle_part(&i); });
}
fn now_card(a: &App, p: &Project, x: &Part) -> El {
    let d = &a.b.d;
    let on = a.b.focus_part().is_some_and(|f| f.id == x.id) && d.phase == Phase::Focus;
    let (ink, done, id) = (if on { C::OnPink } else { C::Ink }, p.done(now()), x.id.clone());
    let say = if x.spent < 1.0 { format!("{}{}", t("Calculado: ", "Estimate: "), ago(x.size as f64)) } else { format!("{}{}{}{}", ago(x.spent), t(" de ", " of "), ago(x.size as f64), if x.spent > x.size as f64 { t(". Se pasó de lo calculado", ". Over the estimate") } else { "" }) };
    let mut r = vec![];
    if on {
        r.push(btn(icon(if d.running { "pause" } else { "play" }, 17.0, C::OnYellow, 2.6), C::Yellow, C::None, 13.0, 38.0, 48.0).name("marcha").tip(if d.running { t("Pausar", "Pause") } else { t("Continuar", "Resume") }).m(0.0, 0.0, 9.0, 0.0).on(|a| a.b.play_pause()));
        r.push(fat(format!("{}  {}", if d.running { t("En curso", "Running") } else { t("En pausa", "Paused") }, mmss(a.b.seconds_left())), 15.0, ink).m(0.0, 0.0, 11.0, 0.0));
    } else {
        let (i, j) = (id.clone(), id.clone());
        r.push(text_btn(t("Empezar", "Start"), C::Act, C::OnAct, 38.0, 14.0).m(0.0, 0.0, 7.0, 0.0).on(move |a| a.b.start_part(&i, 0.0)));
        r.push(plain(t("Solo 5", "Just 5"), C::Card, ink, 38.0).m(0.0, 0.0, 7.0, 0.0).on(move |a| a.b.start_part(&j, 5.0)));
    }
    let i = id.clone();
    r.push(text_btn(t("Completar", "Complete"), C::Card, ink, 38.0, 14.0).on(move |a| part_done(a, &i)));
    let plus = |m: i32| { let i = id.clone(); text_btn(format!("+{m}"), C::Card, ink, 28.0, 12.0).pad(8.0, 0.0, 8.0, 0.0).m(0.0, 0.0, 5.0, 0.0).on(move |a| a.b.add_time(&i, m)) };
    let hoy = if !p.due(now()) && done == 0 { t("Hoy no toca", "Not scheduled today").into() } else { format!("{}{done}{}{} min", t("Hoy ", "Today "), t(" de ", " of "), p.mins) };
    let c = col(vec![cols("* auto", vec![text(if on { t("Ahora", "Now") } else { t("Sigue", "Next") }, 13.0, ink), text(hoy, 13.0, ink)]), big(&x.title, 18.0, ink).m(0.0, 1.0, 0.0, 2.0), text(say, 13.0, ink), flow(r).m(0.0, 9.0, 0.0, 0.0), row(vec![text(t("Sumar minutos", "Add minutes"), 12.5, ink).m(0.0, 0.0, 8.0, 0.0), plus(15), plus(30), plus(60)]).m(0.0, 10.0, 0.0, 0.0)]);
    block(c, if on { C::Pink } else { C::Card }, 20.0, [16.0, 11.0, 14.0, 11.0], 6.0).m(0.0, 0.0, 2.0, 9.0)
}
fn end_card(title: &str, size: f32, say: &str) -> El { card(col(vec![big(title, size, C::Ink), wrap(say, 14.0, C::Ink).m(0.0, 3.0, 0.0, 10.0), act_btn(t("Cerrar proyecto", "Close project"), 40.0).left().on(|a| a.show_proj("cerrar"))])).m(0.0, 0.0, 2.0, 9.0) }

fn parts(a: &App, p: &Project, v: &mut Vec<El>) {
    let mut c = vec![];
    if !p.over() && a.b.pace(p) == Pace::Cut { c.push(wrap(t("Abre una parte para achicarla o quitarla.", "Open a part to shrink or remove it."), 13.0, C::Ink).m(0.0, 0.0, 0.0, 5.0)); }
    c.extend(p.parts.iter().filter(|x| !x.extra).map(|x| part_row(a, p, x)));
    if p.parts.iter().any(|x| x.extra) { c.push(fat(t("Opcional", "Optional"), 13.0, C::Soft).m(2.0, 7.0, 0.0, 3.0)); c.extend(p.parts.iter().filter(|x| x.extra).map(|x| part_row(a, p, x))); }
    v.push(section(t("Partes", "Parts"), c));
    if p.over() { return; }
    // Las ideas no se pierden, pero tampoco entran solas.
    fn add(a: &mut App) { let s = a.view().field("idea"); let Some(id) = a.b.active().map(|p| p.id.clone()) else { return }; if s.trim().is_empty() { return; } a.b.add_idea(&id, &s); a.view().fill("idea", ""); a.view().type_in("idea", false); }
    let mut l = vec![n1(t("Para usar una idea en este proyecto, tiene que salir otra parte.", "To use an idea in this project, another part has to come out.")).m(0.0, 0.0, 0.0, 7.0)];
    l.extend(p.later.iter().map(|i| {
        let (x, y, pid) = (i.id.clone(), i.id.clone(), p.id.clone());
        cols("* auto auto", vec![text(&i.title, 14.0, C::Ink), plain(t("Intercambiar", "Swap"), C::Card, C::Ink, 28.0).m(6.0, 0.0, 0.0, 0.0).on(move |a| a.show_proj(&format!("cambio{x}"))), a.twice(26.0, 13.0, format!("{}{}", t("Borrar idea ", "Delete idea "), i.title), move |a| { if let Some(p) = a.b.project_mut(&pid) { p.later.retain(|q| q.id != y); } a.b.save(); }).m(3.0, 0.0, 0.0, 0.0)]).m(2.0, 0.0, 0.0, 5.0)
    }));
    l.push(add_row(t("Idea nueva", "New idea"), "idea", 90, add, t("Guardar idea", "Save idea")));
    v.push(section(t("Para la próxima versión", "For the next version"), l));
    v.push(plain(t("Cerrar proyecto", "Close project"), C::Card, C::Ink, 38.0).left().m(0.0, 0.0, 0.0, 10.0).on(|a| a.show_proj("cerrar")));
}
fn add_row(hint: &str, key: &str, max: usize, f: fn(&mut App), name: &str) -> El { cols("* auto", vec![entry(hint, "", max).enter(move |a, _| f(a)).boxed(42.0).name(key), btn(icon("plus", 20.0, C::OnAct, 4.0), C::Act, C::None, 13.0, 42.0, 42.0).name(name).tip(name).m(8.0, 0.0, 0.0, 0.0).on(f)]) }
fn part_row(a: &App, p: &Project, x: &Part) -> El {
    let (open, next) = (a.open_part == x.id && !p.over() && !x.done, a.b.next_part().is_some_and(|n| n.id == x.id));
    let here = !x.done && next && !p.over();
    let (i, j) = (x.id.clone(), x.id.clone());
    let on = x.done || a.party.contains(&x.id);
    let chk = bare(tick(20.0, 8.0, on, if here { C::Now } else { C::Hint }, if here { 2.2 } else { 1.6 }, 14.0).fx(format!("c:{i}")), format!("{}{}", if x.done { t("Desmarcar parte ", "Uncheck part ") } else { t("Completar parte ", "Complete part ") }, x.title), 32.0).tip("").on(move |a| part_done(a, &i));
    let info = if x.done { if x.spent < 1.0 { String::new() } else { ago(x.spent) } } else if x.spent < 1.0 { ago(x.size as f64) } else { format!("{} / {}", ago(x.spent), ago(x.size as f64)) };
    let mut g = vec![chk, text(&x.title, 14.0, if x.done { C::Hint } else { C::Ink }).strike(on).m(4.0, 0.0, 6.0, 0.0), text(info, 12.0, C::Soft)];
    if !x.done && !p.over() { g.push(bare(icon(if open { "up" } else { "down" }, 14.0, C::Soft, 3.4), format!("{}{}", if open { t("Cerrar ", "Close ") } else { t("Abrir ", "Open ") }, x.title), 28.0).m(3.0, 0.0, 0.0, 0.0).on(move |a| a.open_part = if open { String::new() } else { j.clone() })); }
    let mut c = vec![cols("auto * auto auto", g)];
    if !x.done && x.spent >= 1.0 { c.push(meter(x.spent / x.size.max(1) as f64, C::Well, C::Act, 3.0).m(36.0, 0.0, 0.0, 4.0)); }
    if open {
        let (s, mut r) = (simpler(x), vec![]);
        let id = || x.id.clone();
        if !next { let i = id(); r.push(plain(t("Empezar", "Start"), C::Act, C::OnAct, 34.0).m(0.0, 0.0, 6.0, 6.0).on(move |a| { a.open_part.clear(); a.b.start_part(&i, 0.0); a.view().scrolls.clear(); })); }
        if s > 0 { let i = id(); r.push(plain(format!("{}{}", t("Achicar a ", "Shrink to "), ago(s as f64)), C::Well, C::Ink, 34.0).tip(t("Baja el tiempo calculado de esta parte.", "Lowers this part's time estimate.")).m(0.0, 0.0, 6.0, 6.0).on(move |a| a.b.simplify(&i))); }
        if p.parts.len() > 1 { let i = id(); r.push(plain(t("Quitar", "Remove"), C::Well, C::Ink, 34.0).tip(t("Queda guardada para la próxima versión.", "It's saved for the next version.")).m(0.0, 0.0, 6.0, 6.0).on(move |a| { a.open_part.clear(); a.b.cut(&i); })); }
        let (i, pid) = (id(), p.id.clone());
        let e = entry(t("Nombre de la parte", "Part name"), &x.title, 60).enter(move |a, s| { a.open_part.clear(); if !s.trim().is_empty() { if let Some(x) = a.b.project_mut(&pid).and_then(|p| p.parts.iter_mut().find(|x| x.id == i)) { x.title = s.trim().into(); } } a.b.save(); });
        c.push(col(vec![e.boxed(36.0).name("parte"), flow(r).m(0.0, 7.0, 0.0, 0.0)]).m(34.0, 3.0, 0.0, 4.0));
    }
    col(c).m(0.0, 0.0, 0.0, 2.0)
}
/// Entra una, sale otra del mismo tamaño o más.
fn swapping(p: &Project, i: &Part) -> Vec<El> {
    let size = if SIZES.contains(&i.size) { i.size } else { *SIZES.iter().min_by_key(|s| (*s - i.size).abs()).unwrap() };
    let (pid, iid) = (p.id.clone(), i.id.clone());
    let names = SIZES.map(|s| format!("{}, {}", size_name(s), ago(s as f64)));
    let (p2, i2) = (pid.clone(), iid.clone());
    let mut c = vec![text(t("Tamaño", "Size"), 13.0, C::Soft).m(0.0, 0.0, 0.0, 5.0), chips(&names, |k| size == SIZES[k], move |a, k| if let Some(x) = a.b.project_mut(&p2).and_then(|p| p.later.iter_mut().find(|x| x.id == i2)) { x.size = SIZES[k]; }), fat(t("Parte que sale", "Part to remove"), 15.0, C::Ink).m(0.0, 6.0, 0.0, 7.0)];
    let can = crate::brain::Brain::swappable(p, size);
    if can.is_empty() { c.push(wrap(t("Ninguna parte es tan grande. Elige un tamaño menor o déjala para la próxima versión.", "No part is that large. Choose a smaller size or leave it for the next version."), 13.5, C::Ink)); }
    for g in can {
        let (pid, iid, gid) = (pid.clone(), iid.clone(), g.id.clone());
        c.push(cols("* auto", vec![col(vec![text(&g.title, 14.0, C::Ink), text(format!("{}{}{}", t("Faltan ", "Left: "), ago(g.left()), if g.extra { t(", opcional", ", optional") } else { "" }), 12.0, C::Soft)]), plain(t("Quitar", "Remove"), C::Act, C::OnAct, 34.0).on(move |a| { if let Some(x) = a.b.project_mut(&pid).and_then(|p| p.later.iter_mut().find(|x| x.id == iid)) { x.size = size; } a.b.swap(&pid, &iid, &gid); a.show_proj(""); })]).m(0.0, 0.0, 0.0, 6.0));
    }
    vec![back(t("Intercambiar una parte", "Swap a part")), section(&i.title, c)]
}
fn back(s: &str) -> El { cols("auto *", vec![bare(icon("back", 16.0, C::Ink, 2.2), t("Volver", "Back"), 30.0).on(|a| a.show_proj("")), fat(s, 16.0, C::Ink).m(4.0, 0.0, 0.0, 0.0)]).m(0.0, 0.0, 0.0, 9.0) }

// ---------- Planear ----------
fn steps(n: usize) -> El {
    let bars = paint(n as u64, move |p, r, _| for i in 0..3 { p.fill(R::new(r.x + i as f32 * 27.0, r.y, 22.0, 3.0), 0.0, if i < n { C::Ink } else { C::Well }, 1.0); }).sz(81.0, 3.0).va(Al::Mid);
    cols("auto * auto", vec![bars, fat([t("Resultado", "Result"), t("Tiempo", "Time"), t("Partes", "Parts")][n - 1], 17.0, C::Ink).m(8.0, 0.0, 0.0, 0.0), bare(icon("x", 18.0, C::Ink, 3.0), t("Cerrar y guardar el borrador", "Close and keep the draft"), 32.0).on(|a| a.show_proj(""))]).m(4.0, 0.0, 0.0, 7.0)
}
fn msg(a: &App, v: &mut Vec<El>, top: f32) { if !a.msg.is_empty() { v.push(wrap(&a.msg, 13.0, C::Ink).m(0.0, top, 0.0, 0.0).fx("aviso")); } }
fn plan1(a: &App, p: &Project) -> Vec<El> {
    fn next(a: &mut App) {
        let (name, goal) = (a.view().field("p.nombre"), a.view().field("p.meta"));
        if name.trim().is_empty() || goal.trim().is_empty() {
            let no = name.trim().is_empty();
            a.msg = if no { t("Escribe un nombre.", "Enter a name.") } else { t("Describe el resultado final.", "Describe the final result.") }.into();
            a.view().anims.bump("aviso", 1.04);
            a.view().type_in(if no { "p.nombre" } else { "p.meta" }, false);
            return;
        }
        draft(a, |p| { p.title = name.trim().into(); p.goal = goal.trim().into(); });
        a.b.store();
        a.show_proj("2");
    }
    let mut c = vec![entry(t("Nombre del proyecto", "Project name"), &p.title, 60).change(|a, s| { draft(a, |p| p.title = s.into()); a.save_soon(); }).enter(|a, _| a.view().type_in("p.meta", false)).boxed(42.0).name("p.nombre"),
        fat(t("Resultado final", "Final result"), 15.0, C::Ink).m(0.0, 13.0, 0.0, 2.0), n1(t("Algo que puedas comprobar a simple vista.", "Something you can check at a glance.")).m(0.0, 0.0, 0.0, 7.0),
        entry(t("Ej: retrato de 40x50, colgado", "E.g. a 40x50 portrait, on the wall"), &p.goal, 120).change(|a, s| { draft(a, |p| p.goal = s.into()); a.save_soon(); }).enter(|a, _| next(a)).boxed(42.0).name("p.meta")];
    msg(a, &mut c, 7.0);
    vec![steps(1), section(t("Proyecto", "Project"), c), act_btn(t("Siguiente", "Next"), 42.0).left().on(next)]
}
/// El mismo plan, empezando hoy.
fn fresh(p: &Project) -> Project { Project { limit: p.limit, mins: p.mins, days: p.days.clone(), ..Default::default() } }
fn plan2(a: &App, p: &Project) -> Vec<El> {
    const MINS: [i32; 6] = [15, 30, 45, 60, 90, 120];
    fn next(a: &mut App) { if a.msg.is_empty() { a.show_proj("3"); } }
    let (q, label) = (fresh(p), |s: &str, top: f32| text(s, 14.0, C::Ink).m(0.0, top, 0.0, 5.0));
    let b = q.budget();
    let mut c = vec![chips(&limit_names(), |i| p.limit == LIMITS[i], |a, i| { draft(a, |p| { p.limit = LIMITS[i]; if p.limit == 3 { p.days = (0..7).collect(); } }); a.b.store(); }), wrap(t("Tres semanas es el máximo. Un proyecto más largo se divide en versiones.", "Three weeks is the maximum. Longer projects are split into versions."), 12.5, C::Soft),
        label(t("Días", "Days"), 9.0), chips(&lang::week(), |i| p.days.contains(&WEEK[i]), |a, i| { draft(a, |p| flip_day(&mut p.days, WEEK[i])); a.b.store(); }),
        label(t("Tiempo por día", "Time per day"), 4.0), chips(&MINS.map(|m| ago(m as f64)), |i| p.mins == MINS[i], |a, i| { draft(a, |p| p.mins = MINS[i]); a.b.store(); }),
        label(t("Recordatorio (opcional)", "Reminder (optional)"), 4.0), entry(t("Hora (ej: 19:00)", "Time (e.g. 19:00)"), &p.at, 5).change(|a, s| match hour_of(s) { Some(h) => { a.msg.clear(); draft(a, |p| p.at = h); a.save_soon(); } None => a.msg = t("Escribe la hora como 19:00.", "Enter the time as 19:00.").into() }).enter(|a, _| next(a)).boxed(42.0).name("p.hora")];
    msg(a, &mut c, 5.0);
    vec![steps(2), section(t("Plazo", "Time frame"), c),
        card(col(vec![text(t("Tiempo disponible", "Available time"), 13.0, C::Ink), bubble(ago(b as f64), 36.0, C::Ink).bounce(true).fx("presupuesto"), wrap(if b == 0 { t("Elige al menos un día que caiga en el plazo.", "Choose at least one day within the time frame.").into() } else { format!("{}{}.", t("Si empiezas hoy, termina el ", "If you start today, it ends on "), lang::long_day(q.to())) }, 13.5, C::Ink).m(0.0, 3.0, 0.0, 0.0)])).m(0.0, 0.0, 2.0, 10.0),
        row(vec![act_btn(t("Siguiente", "Next"), 42.0).on(next), text_btn(t("Atrás", "Back"), C::Card, C::Ink, 42.0, 14.0).m(8.0, 0.0, 0.0, 0.0).on(|a| a.show_proj("1"))])]
}
fn plan3(a: &App, p: &Project) -> Vec<El> {
    fn add(a: &mut App) { let s = a.view().field("p.parte"); if s.trim().is_empty() { return; } draft(a, |p| if p.parts.len() < MAX_PARTS { p.parts.push(Part { title: s.trim().into(), ..Default::default() }); }); a.b.store(); a.view().fill("p.parte", ""); a.view().type_in("p.parte", false); }
    fn change(a: &mut App, i: usize, f: impl FnOnce(&mut Part)) { draft(a, |p| if let Some(x) = p.parts.get_mut(i) { f(x); }); a.b.store(); }
    let (q, f, bad) = (fresh(p), a.b.factor(), a.b.plan_problem(p));
    let have = q.budget().max(1) as f64;
    let must = p.parts.iter().filter(|x| !x.extra).map(|x| x.size).sum::<i32>() as f64 * f;
    let all = p.parts.iter().map(|x| x.size).sum::<i32>() as f64 * f;
    let (over, k) = (must > q.budget() as f64, all.max(have));
    let (x, y, z) = ((all / k) as f32, (must / k) as f32, (have / k) as f32);
    let bar = paint(sig((x.to_bits(), y.to_bits(), z.to_bits(), over)), move |p, r, _| {
        let m = r.y + 7.0;
        p.fill(R::new(r.x, m, r.w, 10.0), 5.0, C::Well, 1.0);
        for (v, c) in [(x, C::Hint), (y, if over { C::Now } else { C::Plan })] { if v > 0.0 { p.fill(R::new(r.x, m, (r.w * v).max(10.0), 10.0), 5.0, c, 1.0); } }
        p.fill(R::new(r.x + r.w * z - 4.0, r.y, 4.0, 24.0), 2.0, C::Ink, 1.0);
    }).h(24.0).tip(t("La marca es el tiempo disponible.", "The mark is the available time."));
    let free = ago(q.budget() as f64);
    let mut c = vec![bar.m(0.0, 5.0, 0.0, 9.0), big(if p.parts.is_empty() { format!("{}{free}.", t("Disponible: ", "Available: ")) } else { format!("{}{}{free}{}", ago(all), t(" de ", " of "), t(" disponibles.", " available.")) }, 15.0, C::Ink)];
    let sub = if p.parts.is_empty() { String::new() } else if !bad.is_empty() { format!("{bad}{}", if over { t(" Achica una parte, hazla opcional o quítala.", " Shrink a part, make it optional or remove it.") } else { "" }) } else if all > q.budget() as f64 { t("Entra lo imprescindible. Lo opcional, solo si sobra tiempo.", "The essentials fit. Optional parts, only if there's time left.").into() } else { t("Entra todo.", "Everything fits.").into() };
    if !sub.is_empty() { c.push(wrap(sub, 13.5, C::Ink).m(0.0, 2.0, 0.0, 0.0)); }
    if f > 1.1 { c.push(wrap(format!("{}{}.", t("La suma cuenta que sueles tardar ", "The total assumes you usually take "), times(a.b.habitual())), 12.5, C::Soft).m(0.0, 4.0, 0.0, 0.0)); }
    let mut l = vec![n1(t("De 2 a 7 partes. Pon primero algo que puedas mostrar en la primera semana.", "2 to 7 parts. Start with something you can show in the first week.")).m(0.0, 0.0, 0.0, 8.0)];
    l.extend(p.parts.iter().enumerate().map(|(i, x)| {
        let mut g = vec![text(&x.title, 14.5, C::Ink)];
        if i > 0 { g.push(bare(icon("up", 13.0, C::Soft, 3.4), format!("{}{}", t("Subir ", "Move up: "), x.title), 26.0).on(move |a| { draft(a, |p| p.parts.swap(i, i - 1)); a.b.store(); })); }
        g.push(bare(icon("x", 13.0, C::Ink, 3.0), format!("{}{}", t("Quitar ", "Remove "), x.title), 26.0).at(2).on(move |a| { draft(a, |p| { p.parts.remove(i); }); a.b.store(); }));
        let size = plain(format!("{}, {}", size_name(x.size), ago(x.size as f64)), C::Card, C::Ink, 28.0).name(format!("{}{}", t("Tamaño de ", "Size of "), x.title)).tip(t("Cambiar tamaño", "Change size")).on(move |a| change(a, i, |x| x.size = SIZES[(SIZES.iter().position(|s| *s == x.size).unwrap_or(0) + 1) % 3]));
        let kind = plain(if x.extra { t("Opcional", "Optional") } else { t("Imprescindible", "Essential") }, if x.extra { C::Card } else { C::Sel }, C::Ink, 28.0).name(format!("opcional {}", x.title)).on(move |a| change(a, i, |x| x.extra = !x.extra));
        let line = paint(0, |p, r, _| p.fill(r, 0.0, C::Line, 1.0)).h(1.0);
        col(vec![line, col(vec![cols("* auto auto", g), row(vec![size, kind.m(6.0, 0.0, 0.0, 0.0)]).m(0.0, 3.0, 0.0, 0.0)]).pad(0.0, 7.0, 0.0, 11.0)])
    }));
    l.push(if p.parts.len() >= MAX_PARTS { wrap(t("Llegaste al máximo de 7 partes.", "You've reached the maximum of 7 parts."), 13.0, C::Ink) } else { add_row(t("Parte (ej: boceto)", "Part (e.g. sketch)"), "p.parte", 60, add, t("Agregar parte", "Add part")) });
    let id = p.id.clone();
    let go = act_btn(if a.b.active().is_some() { t("Guardar en espera", "Save on hold") } else { t("Empezar hoy", "Start today") }, 42.0).enabled(bad.is_empty()).on(move |a| {
        if !a.b.launch(&id) { return; }
        a.show_proj("");
        if a.b.active().is_some_and(|p| p.id == id) { a.sound("listo"); a.view().burst(192.0, 330.0, 70, 1.6); }
    });
    vec![steps(3), section(t("Tiempo", "Time"), c), section(t("Partes", "Parts"), l), row(vec![go, text_btn(t("Atrás", "Back"), C::Card, C::Ink, 42.0, 14.0).m(8.0, 0.0, 0.0, 0.0).on(|a| a.show_proj("2"))])]
}

// ---------- Cerrar ----------
fn closing(_: &App, p: &Project) -> Vec<El> {
    let done = p.parts.iter().filter(|x| x.done).count();
    let fact = |x: String, y: &str| col(vec![fat(x, 17.0, C::Ink), text(y, 12.5, C::Ink)]);
    let mut v = vec![];
    if !p.over() { v.push(back(t("Cerrar proyecto", "Close project"))); }
    v.push(card(col(vec![big(label(p), 21.0, C::Ink), wrap(format!("{}{}", t("Resultado: ", "Result: "), p.goal), 14.0, C::Ink).m(0.0, 3.0, 0.0, 9.0), cols("* * *", vec![fact(format!("{done}{}{}", t(" de ", " of "), p.parts.len()), t("partes", "parts")), fact(ago(p.spent() as f64), t("de trabajo", "of work")), fact(p.log.len().to_string(), if p.log.len() == 1 { t("día", "day") } else { t("días", "days") })])])).m(0.0, 0.0, 2.0, 10.0));
    let way = |how: &'static str, x: &str, sub: &str| {
        let id = p.id.clone();
        area(card(cols("* auto", vec![col(vec![big(x, 16.0, C::Ink), wrap(sub, 13.5, C::Soft).m(0.0, 2.0, 0.0, 0.0)]), icon("next", 15.0, C::Soft, 2.2)])), x).m(0.0, 0.0, 2.0, 0.0).on(move |a| { a.b.close(&id, how); a.show_proj(""); if how != "dejado" { a.sound("listo"); a.view().burst(110.0, 330.0, 60, 1.6); a.view().burst(270.0, 330.0, 60, 1.6); } })
    };
    if p.complete() { v.push(way("listo", t("Terminado", "Finished"), t("Lo imprescindible está hecho.", "The essentials are done."))); }
    else if done > 0 { v.push(way("chico", t("Terminado en parte", "Partly finished"), t("Lo que falta queda guardado para la próxima versión.", "Unfinished parts are saved for the next version."))); }
    v.push(way("dejado", t("Abandonar", "Abandon"), t("Se cierra sin terminar y queda en el historial.", "It closes unfinished and stays in the history.")));
    v
}
fn history(a: &App, v: &mut Vec<El>) {
    let d = &a.b.d;
    let k = a.b.habitual();
    let mut c = vec![];
    if k > 0.0 { c.push(wrap(if k > 1.1 { format!("{}{}{}", t("Sueles tardar ", "You usually take "), times(k), t(". Los planes nuevos ya lo tienen en cuenta.", ". New plans already account for it.")) } else if k < 0.9 { t("Sueles tardar menos de lo calculado.", "You usually take less time than you estimate.").into() } else { t("Sueles tardar lo calculado.", "You usually take the time you estimate.").into() }, 13.5, C::Ink).m(0.0, 0.0, 0.0, 8.0)); }
    let old: Vec<&Project> = d.projects.iter().filter(|x| !x.closed.is_empty()).rev().collect();
    if old.is_empty() { return; }
    for p in old {
        let ok = p.state != "dejado";
        let ds: Vec<&Part> = p.parts.iter().filter(|x| x.done && x.spent >= 1.0).collect();
        let mark = stack(vec![icon(if ok { "check" } else { "minus" }, 17.0, if ok { C::OnEdge } else { C::Card }, 4.0)]).sz(28.0, 28.0).bg(if ok { C::Plan } else { C::Hint }, 14.0 * th().round).va(Al::Start).m(0.0, 2.0, 10.0, 0.0);
        let mut s = format!("{}{}{}.", match p.state.as_str() { "listo" => t("Terminado", "Finished"), "chico" => t("Terminado en parte", "Partly finished"), _ => t("Abandonado", "Abandoned") }, t(" el ", " on "), lang::date(Time::from_key(&p.closed).unwrap_or_else(now)));
        if !ds.is_empty() { s += &format!(" {}{}{}{}.", t("Calculado: ", "Estimate: "), ago(ds.iter().map(|x| x.size).sum::<i32>() as f64), t(". Real: ", ". Actual: "), ago(ds.iter().map(|x| x.spent).sum())); }
        let mut r = vec![fat(label(p), 14.5, C::Ink), wrap(s, 12.5, C::Soft)];
        if !p.later.is_empty() && d.draft.is_none() && !d.projects.iter().any(|x| x.title == p.title && x.version > p.version) { let id = p.id.clone(); r.push(plain(format!("{}{}", t("Planear versión ", "Plan version "), p.version + 1), C::Card, C::Ink, 30.0).left().m(0.0, 5.0, 0.0, 0.0).on(move |a| { a.b.next_version(&id); a.show_proj("1"); })); }
        c.push(cols("auto *", vec![mark, col(r)]).m(0.0, 0.0, 0.0, 9.0));
    }
    v.push(section(t("Proyectos cerrados", "Closed projects"), c));
}
