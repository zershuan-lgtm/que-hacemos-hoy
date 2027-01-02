//! Una sola cosa a la vez, y el modo compacto.
use crate::app::*;
use crate::data::*;
use crate::el::*;
use crate::lang::{self, t};
use crate::theme::{th, C};
use crate::time::{mins, now};
use crate::today::*;
use crate::{projects, weather};

#[derive(Clone)]
enum What { Part(String), Habit(String), Task(String) }

pub fn solo(a: &App) -> El {
    let (d, n) = (&a.b.d, now());
    let free = a.b.focus_task().is_none() && a.b.top_task().is_none();
    let mut h = a.b.focus_habit();
    let mut fp = a.b.focus_part();
    if fp.is_none() && h.is_none() && free && project_today(a) && a.b.active().is_some_and(|p| !p.over()) { fp = a.b.next_part(); }
    // Sin tareas, siguen las rutinas.
    if fp.is_none() && h.is_none() && free { h = a.b.due_today().into_iter().find(|h| !h.full(n)); }
    let x = if h.is_some() || fp.is_some() { None } else { a.b.focus_task().or_else(|| a.b.top_task()) };
    let mut c = vec![];
    // La hora no se pierde de vista: solo aparece lo que está cerca.
    if let Some(e) = a.b.agenda.next(n).filter(|e| mins(e.start - n) <= 60.0) { c.push(stack(vec![text(format!("{}{}: {}", t("En ", "In "), crate::brain::ago(mins(e.start - n)), e.title), 14.0, C::Ink)]).bg(C::Sel, 12.0 * th().round).pad(12.0, 6.0, 12.0, 7.0).m(0.0, 0.0, 0.0, 9.0)); }
    let what = if let Some(p) = fp { Some((What::Part(p.id.clone()), &p.title)) } else if let Some(h) = h { Some((What::Habit(h.id.clone()), &h.title)) } else { x.map(|x| (What::Task(x.id.clone()), &x.title)) };
    if let Some((w, title)) = what {
        c.push(big(title, 21.0, C::Ink).centered().max_h(84.0).tip(title).m(4.0, 2.0, 4.0, 8.0));
        if let Some(p) = a.b.active().filter(|_| fp.is_some()) { c.push(text(format!("{}, {}", crate::projects_ui::label(p), projects::days_say(p).to_lowercase()), 13.0, C::Soft).mid().m(4.0, -4.0, 4.0, 9.0)); }
        // Solo el paso que toca: los demás distraen.
        if let Some((x, i)) = x.and_then(|x| x.steps.iter().position(|s| !s.done).map(|i| (x, i))) {
            let id = x.id.clone();
            let chk = bare(tick(26.0, 9.0, false, C::Hint, 1.6, 12.0), format!("{}{}", t("Completar paso ", "Complete step "), x.steps[i].title), 34.0).on(move |a| { a.sound_at("listo", a.s().volume * 6 / 10); a.b.toggle_step(&id, i); });
            c.push(card(cols("auto *", vec![chk, col(vec![text(format!("{}{}{}{}", t("Paso ", "Step "), i + 1, t(" de ", " of "), x.steps.len()), 12.0, C::Soft), wrap(&x.steps[i].title, 15.0, C::Ink)]).m(8.0, 0.0, 0.0, 0.0)])).m(0.0, 0.0, 0.0, 10.0));
        }
        let (idle, run) = (d.phase == Phase::Idle, d.running);
        fn begin(a: &mut App, w: &What, m: f64) { match w { What::Part(i) => a.b.start_part(i, m), What::Habit(i) => a.b.start_habit(i, m), What::Task(i) => a.b.focus_on(i, m) } }
        let (w1, w2, w3) = (w.clone(), w.clone(), w.clone());
        let mut r = vec![btn(icon(if run { "pause" } else { "play" }, 24.0, C::OnYellow, 2.6), C::Yellow, C::None, 15.0, 38.0, 60.0).name("marcha").tip(if run { t("Pausar", "Pause") } else if idle { t("Empezar", "Start") } else { t("Continuar", "Resume") }).on(move |a| if a.b.d.phase != Phase::Idle { a.b.play_pause() } else { begin(a, &w1, 0.0) })];
        if idle && h.is_none_or(|h| h.minutes > 0) { r.push(text_btn(t("Solo 5", "Just 5"), C::Card, C::OnPink, 38.0, 14.0).m(8.0, 0.0, 0.0, 0.0).on(move |a| begin(a, &w2, 5.0))); }
        else if !idle {
            r.push(small("+5", t("Sumar 5 minutos", "Add 5 minutes"), |a| a.b.add_minutes(5)).m(8.0, 0.0, 0.0, 0.0));
            if d.phase != Phase::Focus || !run { let n = if d.phase == Phase::Focus { t("Cancelar", "Cancel") } else { t("Terminar descanso", "End break") }; r.push(btn(icon("stop", 18.0, C::OnPink, 3.0), C::Card, C::OnPink, 14.0, 34.0, 40.0).name(n).tip(n).m(8.0, 0.0, 0.0, 0.0).on(|a| a.b.stop())); }
        }
        r.push(text_btn(t("Hecho", "Done"), C::Card, C::OnPink, 38.0, 14.0).m(8.0, 0.0, 0.0, 0.0).on(move |a| {
            let w = w3.clone();
            a.cheer("solo", a.last_one(), move |a| match w {
                What::Part(i) => a.b.toggle_part(&i),
                What::Habit(i) => if a.b.habit(&i).is_some_and(|h| !h.full(now())) { a.b.stop(); a.b.toggle_habit(&i); },
                What::Task(i) => if a.b.task(&i).is_some_and(|x| !x.done) { a.b.toggle(&i); },
            });
        }));
        let rest = matches!(d.phase, Phase::Short | Phase::Long);
        c.push(block(col(vec![pie(a.b.seconds_left() / 60.0, next_in(a), rest, 178.0).mid(), bubble(mmss(a.b.seconds_left()), 50.0, C::OnPink).mid().m(0.0, 6.0, 0.0, 8.0), row(r).mid()]), C::Pink, 24.0, [14.0; 4], 6.0));
    } else {
        c.push(wrap(if d.tasks.len() + a.b.due_today().len() > 0 { t("Todo hecho", "All done") } else { t("Sin tareas para hoy", "No tasks for today") }, 19.0, C::Ink).m(2.0, 8.0, 2.0, 12.0));
        c.push(entry(t("Nueva tarea", "New task"), "", 160).enter(|a, s| { a.b.add_task(s); }).boxed(42.0));
    }
    let mut foot = vec![];
    if !a.b.focusing() && d.tasks.iter().filter(|x| !x.done).count() > 1 { foot.push(text_btn(t("Otra tarea", "Another task"), C::Card, C::Ink, 36.0, 13.0).m(0.0, 0.0, 8.0, 0.0).on(|a| { a.b.pick_one(); })); }
    foot.push(text_btn(t("Ver todo", "Show all"), C::Card, C::Ink, 36.0, 13.0).on(|a| a.go(Page::Today)));
    c.push(row(foot).mid().m(0.0, 12.0, 0.0, 0.0));
    col(c)
}

// ---------- Compacto ----------
pub fn mini(a: &App) -> El {
    let (on, n, d) = (on(a.s(), true), now(), &a.b.d);
    let mut v: Vec<El> = on.iter().map(|id| match *id {
        "reloj" => col(vec![bubble(n.hm(), 38.0, C::Ink).bounce(true).fx("minihora"), text(short_day(n), 12.5, C::Soft).m(1.0, -2.0, 0.0, 0.0)]).tip(day_context(n, a.s().day_from, a.s().day_to).1).min_w(108.0),
        "clima" => {
            let s = &a.b.sky;
            let c = if let Some(w) = s.now.as_ref().filter(|_| s.ready()) {
                let ad = s.advice();
                let mut r = vec![art(weather::icon(w.code, w.sun), 36.0).tip(""), bubble(weather::deg(w.temp), 26.0, C::Ink).m(4.0, 4.0, 0.0, 0.0).va(Al::Start)];
                if let Some(i) = ad.items.first() { r.push(art(i, 25.0).m(3.0, 6.0, 0.0, 0.0)); }
                col(vec![row(r), text(ad.title, 12.5, C::Soft).m(1.0, 3.0, 0.0, 0.0)])
            } else { cols("auto *", vec![art("parcial", 36.0), wrap(if a.s().city.is_empty() { t("Elige tu ciudad", "Choose your city") } else if !s.error.is_empty() { t("Sin datos", "No data") } else { t("Cargando...", "Loading...") }, 12.5, C::Soft).m(7.0, 0.0, 0.0, 0.0)]) };
            area(c, "clima").tip(sky_tip(a)).on(|a| a.go(Page::Forecast)).min_w(108.0)
        }
        "agenda" => {
            let (ev, linked) = (event(a), !a.s().calendars.is_empty());
            let (x, y) = match ev {
                None => (if linked || !a.b.agenda.events.is_empty() { t("Sin eventos", "No events") } else { t("Sin calendario", "No calendar") }.to_string(), if linked { t("No hay próximos eventos con hora", "No upcoming timed events") } else { t("Conéctalo en Ajustes", "Connect it in Settings") }.to_string()),
                Some(e) => (if e.start <= n { t("Ahora", "Now").into() } else { when(e, n) }, format!("{}  {}", e.start.hm(), e.title)),
            };
            let mut e = col(vec![fat(x, 17.0, C::Ink), text(y, 12.5, C::Soft).m(0.0, 1.0, 0.0, 0.0)]).tip(ev.map_or("", |e| &e.title)).min_w(150.0);
            if let Some(l) = ev.filter(|e| !e.link.is_empty() && mins(e.start - n) < 15.0).map(|e| e.link.clone()) { e = e.name("evento").look(Look::Plain).on(move |a| a.open_link(&l)); }
            e
        }
        "pomodoro" => {
            let (idle, run, left) = (d.phase == Phase::Idle, d.running, a.b.seconds_left());
            let f = focus_name(a, false);
            let say = if idle { String::new() } else if d.phase != Phase::Focus { t("Descanso", "Break").into() } else if !f.is_empty() { f } else if run { t("Foco", "Focus").into() } else { t("En pausa", "Paused").into() };
            let mut r = vec![cols("auto *", vec![bubble(mmss(left), 25.0, C::Ink).va(Al::Mid).m(0.0, 3.0, 0.0, 0.0), text(say, 12.0, C::Soft).m(8.0, 3.0, 0.0, 0.0)])];
            if !idle && d.total > 0.0 { r.push(meter((1.0 - left / d.total).max(0.0), C::Well, C::Act, 3.0).m(1.0, 3.0, 0.0, 0.0)); }
            cols("auto *", vec![btn(icon(if run { "pause" } else { "play" }, 15.0, C::OnAct, 2.4), C::Act, C::None, 13.0, 34.0, 40.0).name("marcha").tip(if run { t("Pausar", "Pause") } else if idle { t("Empezar foco", "Start focus") } else { t("Continuar", "Resume") }).on(|a| a.b.play_pause()), col(r).m(10.0, 0.0, 0.0, 0.0)]).min_w(180.0)
        }
        "actividad" => area(col(vec![bubble(if d.track { total(a.b.act.total(n)) } else { t("Apagado", "Off").into() }, 25.0, C::Ink), text(use_says(a), 12.5, C::Soft).m(1.0, 0.0, 0.0, 0.0)]), "actividad").on(|a| a.go(Page::Activity)).min_w(130.0),
        _ => mini_tasks(a).min_w(200.0),
    }.va(Al::Mid)).collect();
    if v.is_empty() { v.push(wrap(t("Elige qué mostrar en Ajustes.", "Choose what to show in Settings."), 13.0, C::Ink)); }
    let tool = |i: &'static str, n: &'static str| bare(icon(i, 16.0, C::Ink, 2.6), n, 26.0);
    let tools = row(vec![tool("plus", t("Agregar tarea", "Add task")).on(crate::small::quick), tool("tune", t("Elegir qué mostrar", "Choose what to show")).on(|a| { a.go(Page::Settings); a.view().show("compacto", true); }), tool("grow", t("Panel completo", "Full panel")).on(|a| a.go(Page::Today))]);
    stack(vec![strip(v), stack(vec![tools]).bg(C::Water, 10.0 * th().round).right().va(Al::Start).m(0.0, -6.0, -8.0, 0.0).show(Show::Window)])
}
fn mini_tasks(a: &App) -> El {
    let n = now();
    let (tasks, habits): (Vec<&Task>, Vec<&Habit>) = (a.b.visible().into_iter().filter(|x| !x.done).collect(), a.b.due_today().into_iter().filter(|h| !h.full(n)).collect());
    let max = a.s().mini_tasks.max(1) as usize;
    let mut v: Vec<El> = tasks.iter().take(max).map(|x| cols("auto * auto", vec![task_check(a, x, false), text(x.next().map_or(&x.title, |s| &s.title), 14.0, C::Ink).bold(x.id == a.b.d.focus_task).strike(a.party.contains(&x.id)).tip(&x.title).m(4.0, 0.0, 4.0, 0.0), text(&x.at, 12.0, C::Soft)])).collect();
    v.extend(habits.iter().take(max - v.len()).map(|h| cols("auto * auto", vec![habit_check(a, h), text(&h.title, 14.0, C::Ink).m(4.0, 0.0, 4.0, 0.0), text(goal(h), 12.0, C::Soft)])));
    let left = tasks.len() + habits.len() - v.len();
    if v.is_empty() { v.push(text(if a.b.d.tasks.is_empty() && a.b.d.habits.is_empty() { t("Sin tareas para hoy", "No tasks for today") } else { t("Todo hecho", "All done") }, 14.0, C::Ink)); }
    if left > 0 { v.push(text(if lang::en() { format!("{left} more") } else { format!("y {left} más") }, 12.0, C::Soft).m(38.0, 1.0, 0.0, 0.0)); }
    col(v)
}
