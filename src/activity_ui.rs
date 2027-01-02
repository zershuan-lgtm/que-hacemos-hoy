//! La sección Actividad: en qué se fue el tiempo y cuánto quieres darle a cada cosa.
use crate::activity::dur;
use crate::app::*;
use crate::data::Limit;
use crate::draw::R;
use crate::el::*;
use crate::lang::{self, t};
use crate::projects_ui::tip;
use crate::streaks::{flip_day, WEEK};
use crate::theme::C;
use crate::time::{now, Time};
use crate::today::total;

const KINDS: [&str; 3] = ["sirve", "", "distrae"];
fn kind_names() -> [&'static str; 3] { [t("Útil", "Useful"), "Neutral", t("Distrae", "Distracting")] }
const CAPS: [i32; 7] = [0, 15, 30, 45, 60, 120, -1];
fn cap_names() -> [&'static str; 7] { [t("Bloqueado", "Blocked"), "15 min", "30 min", "45 min", "1 h", "2 h", t("Sin límite", "No limit")] }
const MODES: [&str; 3] = ["aviso", "pausa", "firme"];
fn mode_help(m: &str) -> &'static str { match m {
    "aviso" => t("Un aviso al llegar al límite y otro cada 10 minutos. No tapa la ventana.", "An alert when you reach the limit, then one every 10 minutes. The window isn't covered."),
    "pausa" => t("Tapa la ventana. Puedes pedir 5 minutos más tras una espera corta.", "Covers the window. You can ask for 5 more minutes after a short wait."),
    _ => t("Tapa la ventana, sin minutos extra. Mientras está tapada, el límite no se puede cambiar.", "Covers the window, with no extra minutes. The limit can't be changed while the window is covered."),
} }

pub fn activity(a: &App) -> El {
    let (d, log) = (&a.b.d, &a.b.act.log);
    let mut v = vec![];
    if !d.track && log.days.is_empty() && d.limits.is_empty() {
        v.push(card(col(vec![big(t("Registro de actividad", "Activity log"), 21.0, C::Ink), wrap(t("Mide cuánto usas cada programa y página, y permite ponerles un límite.", "Measures how long you use each app and website, and lets you set limits."), 14.0, C::Ink).m(0.0, 7.0, 0.0, 12.0), act_btn(t("Activar registro", "Turn on tracking"), 42.0).left().on(track_on)])).m(0.0, 0.0, 2.0, 10.0));
        v.push(section(t("Qué guarda", "What it stores"), vec![tip("1", t("El nombre del programa o de la página y los minutos de uso.", "The name of the app or website and the minutes used.")), tip("2", t("No guarda títulos, direcciones completas ni lo que escribes.", "It doesn't store titles, full addresses or what you type.")), tip("3", t("Los datos quedan en esta PC y los puedes borrar.", "The data stays on this PC and you can delete it."))]));
    } else {
        if !d.track { v.push(card(cols("* auto", vec![wrap(t("El registro está desactivado y los límites no se aplican.", "Tracking is off, so limits don't apply."), 13.0, C::Ink), plain(t("Activar", "Turn on"), C::Act, C::OnAct, 34.0).m(8.0, 0.0, 0.0, 0.0).on(track_on)])).m(0.0, 0.0, 0.0, 8.0).wide()); }
        let from = if a.act_week { a.act_day.monday() } else { a.act_day.date() };
        let sum = a.b.act.sum(from, if a.act_week { 7 } else { 1 });
        v.push(heading(a, from));
        v.push(if a.act_week { week_card(a, from, &sum) } else { day_card(a, from, &sum) });
        if !sum.is_empty() { v.push(use_list(a, &sum)); }
        v.push(limits(a));
        if d.limits.iter().any(|l| l.in_work && l.mode != "aviso") { v.push(work(a)); }
        v.push(keep(a));
    }
    scroll("actividad", masonry(v))
}
fn track_on(a: &mut App) { a.b.d.track = true; if a.b.d.week_said.is_empty() { a.b.d.week_said = now().monday().key(); } a.b.touch(); a.b.save(); }

// ---------- Día y semana ----------
fn heading(a: &App, from: Time) -> El {
    let (n, week) = (now().date(), a.act_week);
    let step = if week { 7 } else { 1 };
    let last = from.add_days(step) > n;
    let first = !a.b.act.log.days.keys().any(|k| *k < from.key());
    let name = if week { if from == n.monday() { t("Esta semana", "This week").into() } else if from.add_days(7) == n.monday() { t("La pasada", "Last week").into() } else { format!("{}{}", t("Desde el ", "From "), lang::short(from)) } } else if from == n { t("Hoy", "Today").into() } else if from.add_days(1) == n { t("Ayer", "Yesterday").into() } else { short_day(from) };
    let arrow = |i: &'static str, s: &str, by: i64, on: bool| bare(icon(i, 15.0, C::Ink, 3.0), s, 28.0).enabled(on).op(if on { 1.0 } else { 0.3 }).on(move |a| { a.act_day = from.add_days(by * step); a.open_use.clear(); });
    let pick = |s: &str, w: bool| { let on = week == w; let mut b = plain(s, if on { C::Sel } else { C::Card }, if on { C::Ink } else { C::Soft }, 28.0).m(2.0, 0.0, 0.0, 0.0).name(format!("{}{}", if w { t("Ver semana", "View week") } else { t("Ver día", "View day") }, if on { t(", elegido", ", selected") } else { "" })).on(move |a| { a.act_week = w; if !w && a.act_day > now().date() { a.act_day = now().date(); } a.open_use.clear(); }); b = if on { b } else { b.edge(C::None, 0.0) }; b };
    let tabs = row(vec![pick(t("Día", "Day"), false), pick(t("Semana", "Week"), true)]);
    let line = vec![arrow("back", if week { t("Semana anterior", "Previous week") } else { t("Día anterior", "Previous day") }, -1, !first), fat(name, 16.0, C::Ink).m(4.0, 0.0, 0.0, 0.0), arrow("next", if week { t("Semana siguiente", "Next week") } else { t("Día siguiente", "Next day") }, 1, !last)];
    if a.s().win_w < 300.0 { col(vec![cols("auto * auto", line), tabs.left().m(-4.0, 5.0, 0.0, 0.0)]) } else { let mut l = line; l.push(tabs); cols("auto * auto auto", l) }.m(0.0, 0.0, 0.0, 7.0).wide()
}
/// El día hora por hora: cada barra es una hora, llena si la pasaste entera en pantalla.
fn hour_bars(hours: Vec<i32>, hot: i32) -> El {
    paint(sig((&hours, hot)), move |p, r, _| {
        let used = || (0..24usize).filter(|i| hours.get(*i).is_some_and(|h| *h >= 60));
        let (a, z) = (used().min().unwrap_or(7).min(7), used().max().unwrap_or(22).max(22));
        let n = z - a + 1;
        let step = r.w / n as f32;
        let (w, h) = ((step - 3.0).clamp(3.0, 16.0), 40.0);
        p.fill(R::new(r.x, r.y + h, r.w, 1.0), 0.0, C::Line, 1.0);
        for i in 0..n {
            let (x, v) = (r.x + i as f32 * step + (step - w) / 2.0, (hours.get(a + i).copied().unwrap_or(0) as f32 / 3600.0).min(1.0) * h);
            if v >= 1.0 { p.fill(R::new(x, r.y + h - v.max(2.0), w, v.max(2.0)), 0.0, if (a + i) as i32 == hot { C::Now } else { C::Plan }, 1.0); }
            if (a + i) % 3 == 0 { p.say(&(a + i).to_string(), 11.0, x + w / 2.0, r.y + h + 4.0, 0.5, (r.x, r.right()), C::Soft); }
        }
    }).h(58.0).tip(t("Cada barra es una hora.", "Each bar is one hour."))
}
type Sum = [(String, i32)];
fn day_card(a: &App, day: Time, sum: &Sum) -> El {
    let (d, avg, hoy) = (a.b.act.day(day), a.b.act.average(day), day == now().date());
    let (all, off) = (d.total(), d.total() - avg);
    // Un día a medias no se compara con uno entero.
    let say = if all < 60 { if hoy { t("Menos de 1 minuto registrado.", "Less than 1 minute tracked.").into() } else { t("Sin registro ese día.", "Nothing tracked that day.").into() } } else if avg == 0 { String::new() } else if hoy { format!("{}{}.", t("Promedio: ", "Average: "), dur(avg)) } else if off.abs() < 900 { t("Cerca del promedio.", "Close to average.").into() } else { format!("{}{}", dur(off.abs()), if off > 0 { t(" más que el promedio.", " above average.") } else { t(" menos que el promedio.", " below average.") }) };
    let mut c = vec![bubble(total(all), 38.0, C::Ink)];
    if !say.is_empty() { c.push(text(say, 13.0, C::Soft)); }
    if all >= 60 { c.push(hour_bars(d.hours, if hoy { now().hour() } else { -1 }).m(0.0, 9.0, 0.0, 0.0)); c.extend(split(a, sum)); }
    card(col(c)).m(0.0, 0.0, 0.0, 8.0)
}
fn week_card(a: &App, from: Time, sum: &Sum) -> El {
    let act = &a.b.act;
    let all: i32 = sum.iter().map(|x| x.1).sum();
    let days: Vec<(Time, i32, i32)> = (0..7).map(|i| { let d = from.add_days(i); (d, act.total(d), act.day(d).secs.iter().filter(|s| a.b.kind_of(s.0) == "distrae").map(|s| *s.1).sum()) }).collect();
    let used = days.iter().filter(|x| x.1 >= 60).count() as i32;
    let was: i32 = act.sum(from.add_days(-7), 7).iter().map(|x| x.1).sum();
    let mut say = if used == 0 { t("Sin registro esa semana.", "Nothing tracked that week.").into() } else { format!("{}{}", dur(all / used), t(" por día.", " per day.")) };
    if from.add_days(7) <= now().date() && was >= 3600 && (all - was).abs() >= 1800 { say += &format!(" {}{}", dur((all - was).abs()), if all > was { t(" más que la anterior.", " more than the week before.") } else { t(" menos que la anterior.", " less than the week before.") }); }
    let max = days.iter().map(|x| x.1).max().unwrap_or(0).max(3600) as f32;
    let bars = cols("* * * * * * *", days.into_iter().map(|(d, s, bad)| {
        let h = 62.0 * s as f32 / max;
        let bar = paint(sig((h.to_bits(), bad)), move |p, r, _| {
            let b = r.bottom();
            p.fill(R::new(r.x, b - 1.0, r.w, 1.0), 0.0, C::Line, 1.0);
            if s >= 60 { p.fill(R::new(r.x, b - h.max(4.0), r.w, h.max(4.0)), 0.0, C::Plan, 1.0); }
            if bad >= 60 { let k = (h * bad as f32 / s as f32).max(3.0); p.fill(R::new(r.x, b - k, r.w, k), 0.0, C::Act, 1.0); }
        }).sz(20.0, 62.0);
        let name = lang::letter(d.weekday());
        area(col(vec![bar, if d == now().date() { fat(name, 12.0, C::Ink) } else { text(name, 12.0, C::Ink) }.mid().m(0.0, 4.0, 0.0, 0.0)]), format!("{}{}", t("Ver ", "View "), lang::day(d))).enabled(s >= 60).tip(format!("{}: {}{}", cap(&lang::day(d)), total(s), if bad >= 60 { format!(", {}{}", dur(bad), t(" en distracciones", " distracting")) } else { String::new() })).on(move |a| { a.act_week = false; a.act_day = d; })
    }).collect()).h(92.0).m(0.0, 8.0, 0.0, 0.0);
    let mut c = vec![bubble(total(all), 38.0, C::Ink), wrap(say, 13.0, C::Soft), bars];
    c.extend(split(a, sum));
    card(col(c)).m(0.0, 0.0, 0.0, 8.0)
}
/// Cuánto sirvió y cuánto distrajo, solo si hay algo etiquetado.
fn split(a: &App, sum: &Sum) -> Option<El> {
    let of = |k: &str| sum.iter().filter(|x| a.b.kind_of(&x.0) == k).map(|x| x.1).sum::<i32>();
    let l: Vec<String> = [(of("sirve"), t(" útiles", " useful")), (of("distrae"), t(" en distracciones", " distracting"))].iter().filter(|x| x.0 >= 60).map(|x| format!("{}{}", dur(x.0), x.1)).collect();
    (!l.is_empty()).then(|| wrap(format!("{}.", cap(&l.join(", "))), 13.0, C::Ink).m(0.0, 6.0, 0.0, 0.0))
}

// ---------- En qué se fue ----------
fn use_list(a: &App, sum: &Sum) -> El {
    let mut l: Vec<&(String, i32)> = sum.iter().filter(|x| x.1 >= 60).collect();
    if l.is_empty() { l = sum.iter().take(3).collect(); }
    let max = l.iter().map(|x| x.1).max().unwrap_or(1).max(1) as f64;
    let mut c: Vec<El> = l.iter().take(if a.all_use { 200 } else { 6 }).map(|x| use_row(a, &x.0, x.1, max)).collect();
    if l.len() > 6 { c.push(plain(if a.all_use { t("Ver menos", "Show less").into() } else { format!("{}{}", t("Ver los ", "Show all "), l.len()) }, C::Card, C::Ink, 30.0).name("ver los").left().m(0.0, 5.0, 0.0, 0.0).on(|a| a.all_use = !a.all_use)); }
    section(t("Programas y páginas", "Apps and websites"), c)
}
fn use_row(a: &App, key: &str, secs: i32, max: f64) -> El {
    let (open, kind, name) = (a.open_use == key, a.b.kind_of(key), a.b.act.name_of(key));
    let tag = KINDS.iter().position(|k| *k == kind && !k.is_empty()).map_or(String::new(), |i| kind_names()[i].to_lowercase());
    let face = col(vec![cols("* auto", vec![flow(vec![text(&name, 14.0, C::Ink).max_w(170.0).tip(&key[4..]).m(0.0, 0.0, 6.0, 0.0), text(tag, 12.0, C::Soft).m(0.0, 1.0, 8.0, 0.0)]), text(dur(secs), 13.0, C::Ink)]), meter(secs as f64 / max, C::Well, match kind { "distrae" => C::Act, "sirve" => C::Plan, _ => C::Hint }, 3.0).m(0.0, 3.0, 0.0, 0.0)]);
    let k = key.to_string();
    let mut c = vec![area(face, format!("{}{name}", if open { t("Cerrar ", "Close ") } else { t("Abrir ", "Open ") })).on(move |a| a.open_use = if open { String::new() } else { k.clone() })];
    if open {
        let (k, k2) = (key.to_string(), key.to_string());
        c.push(chips(&kind_names(), |i| kind == KINDS[i], move |a, i| a.b.mark(&k, KINDS[i])).m(0.0, 8.0, 0.0, 0.0));
        c.push(plain(if a.b.d.limits.iter().any(|l| l.key == key) { t("Ver límite", "View limit") } else { t("Poner límite", "Set limit") }, C::Act, C::OnAct, 32.0).left().on(move |a| if limit_on(a, &k2) { a.open_use.clear(); a.view().show("limites", true); }));
    }
    col(c).m(0.0, 4.0, 0.0, 5.0)
}

// ---------- Límites ----------
fn limit_on(a: &mut App, key: &str) -> bool {
    a.limit_msg.clear();
    match a.b.add_limit(key) { Some(id) => { a.open_limit = id; true } None => { a.limit_msg = t("Windows necesita ese programa: no se puede limitar.", "Windows needs that app, so it can't be limited.").into(); false } }
}
pub fn limit_says(a: &App, l: &Limit) -> String {
    let u = a.b.act.used(l);
    if l.min > 0 { format!("{}{}{}", (u / 60).min(5999), t(" de ", " of "), dur(l.min * 60)) } else if l.min == 0 { t("Bloqueado", "Blocked").into() } else if u < 60 { t("Sin límite", "No limit").into() } else { format!("{}{}", dur(u), t(" hoy", " today")) }
}
fn limits(a: &App) -> El {
    fn add(a: &mut App) {
        let s = a.view().field("limitar");
        let k = a.b.act.resolve(&s);
        if k.is_empty() { a.limit_msg = t("No se reconoce ese nombre. Escribe la dirección de la página, o abre el programa una vez y prueba de nuevo.", "Name not recognized. Type the website address, or open the app once and try again.").into(); return; }
        if limit_on(a, &k) { a.view().fill("limitar", ""); a.view().focus.clear(); }
    }
    let d = &a.b.d;
    let mut c: Vec<El> = d.limits.iter().map(|l| limit_row(a, l)).collect();
    if c.is_empty() { c.push(wrap(t("Al llegar al límite se tapa la ventana del programa o de la página.", "When the limit is reached, the app or website window is covered."), 13.0, C::Soft).m(0.0, 0.0, 0.0, 6.0)); }
    c.push(cols("* auto", vec![entry(t("Página o programa", "Website or app"), "", 80).enter(|a, _| add(a)).boxed(38.0).name("limitar"), btn(icon("plus", 17.0, C::Ink, 2.2), C::Card, C::Ink, 13.0, 38.0, 40.0).name("agregar limite").tip(t("Agregar límite", "Add limit")).m(7.0, 0.0, 0.0, 0.0).on(add)]).m(0.0, 6.0, 0.0, 0.0));
    if !a.limit_msg.is_empty() { c.push(wrap(&a.limit_msg, 13.0, C::Ink).m(0.0, 6.0, 0.0, 0.0)); }
    // Sugerencias: lo que te distrae y todavía no tiene tope.
    let mut tips: Vec<String> = vec![];
    for k in a.b.act.sum(now().date().add_days(-6), 7).into_iter().filter(|x| x.1 >= 300 && a.b.kind_of(&x.0) == "distrae").map(|x| x.0).chain(["web:instagram.com", "web:tiktok.com", "web:youtube.com"].map(String::from)) { if tips.len() < 3 && !tips.contains(&k) && d.limits.iter().all(|l| l.key != k) { tips.push(k); } }
    if !tips.is_empty() { c.push(flow(tips.into_iter().map(|k| plain(a.b.act.name_of(&k), C::Card, C::Ink, 30.0).name(format!("limitar {k}")).m(0.0, 0.0, 6.0, 4.0).on(move |a| { limit_on(a, &k); })).collect()).m(0.0, 7.0, 0.0, 0.0)); }
    section(t("Límites", "Limits"), c).fx("limites")
}
fn limit_row(a: &App, l: &Limit) -> El {
    let (open, why, id) = (a.open_limit == l.id, a.b.closed(l), l.id.clone());
    let mut f = vec![cols("* auto auto", vec![fat(&l.name, 14.0, C::Ink).tip(&l.key[4..]), text(limit_says(a, l), 13.0, C::Soft).m(6.0, 0.0, 6.0, 0.0), icon(if open { "up" } else { "down" }, 13.0, C::Ink, 3.0)])];
    if l.min > 0 { f.push(meter(a.b.act.used(l) as f64 / (l.min as f64 * 60.0), C::Well, C::Act, 3.0).m(0.0, 3.0, 0.0, 0.0)); }
    if !why.is_empty() && l.min != 0 { f.push(wrap(why, 12.0, C::Soft).m(0.0, 3.0, 0.0, 0.0)); }
    let i = id.clone();
    let mut c = vec![area(col(f), format!("{}{}", if open { t("Cerrar límite de ", "Close limit for ") } else { t("Cambiar límite de ", "Change limit for ") }, l.name)).on(move |a| a.open_limit = if open { String::new() } else { i.clone() })];
    if open && a.b.locked(l) {
        c.push(wrap(if l.free_day.is_empty() { t("No se puede cambiar mientras está bloqueado. Puedes pasarlo a Pausa desde mañana.", "It can't be changed while blocked. You can switch it to Pause starting tomorrow.") } else { t("Mañana pasa a Pausa y se podrá cambiar.", "It switches to Pause tomorrow and can be changed then.") }, 13.0, C::Ink).m(0.0, 7.0, 0.0, 6.0));
        if l.free_day.is_empty() { c.push(plain(t("Pasar a Pausa mañana", "Switch to Pause tomorrow"), C::Card, C::Ink, 32.0).left().on(move |a| a.b.release(&id))); }
    } else if open {
        // Pudo bloquearse con esto abierto: se vuelve a mirar antes de tocar.
        fn set(a: &mut App, id: &str, f: impl FnOnce(&mut Limit)) { if a.b.limit(id).is_some_and(|l| a.b.locked(l)) { return; } if let Some(l) = a.b.limit_mut(id) { f(l); l.warned.clear(); } a.b.save(); }
        let soft = l.mode == "aviso";
        let label = |s: &str| text(s, 12.5, C::Soft).m(0.0, 8.0, 0.0, 4.0);
        let caps: Vec<usize> = (0..CAPS.len()).filter(|i| !soft || CAPS[*i] > 0).collect();
        let (i1, i2, i3, i4, i5) = (id.clone(), id.clone(), id.clone(), id.clone(), id.clone());
        c.push(label(t("Límite por día", "Daily limit")));
        c.push(chips(&caps.iter().map(|i| cap_names()[*i]).collect::<Vec<_>>(), |i| l.min == CAPS[caps[i]], { let caps = caps.clone(); move |a, i| set(a, &i1, |l| l.min = CAPS[caps[i]]) }));
        c.push(label(t("Al llegar al límite", "When the limit is reached")));
        c.push(chips(&[t("Aviso", "Alert"), t("Pausa", "Pause"), t("Firme", "Strict")], |i| l.mode == MODES[i], move |a, i| set(a, &i2, |l| { l.mode = MODES[i].into(); if i == 0 && l.min <= 0 { l.min = 30; } })));
        c.push(wrap(mode_help(&l.mode), 12.5, C::Soft));
        if !soft {
            c.push(toggle(t("Bloquear durante el foco", "Block during focus"), "", l.in_focus, move |a, v| set(a, &i3, |l| l.in_focus = v)).m(0.0, 9.0, 0.0, 3.0));
            c.push(toggle(t("Bloquear en el horario de trabajo", "Block during work hours"), "", l.in_work, move |a, v| set(a, &i4, |l| l.in_work = v)));
        }
        c.push(plain(t("Quitar límite", "Remove limit"), C::Card, C::Ink, 32.0).left().m(0.0, 6.0, 0.0, 0.0).on(move |a| { if a.b.limit(&i5).is_some_and(|l| a.b.locked(l)) { return; } a.b.d.limits.retain(|l| l.id != i5); a.open_limit.clear(); a.b.save(); }));
    }
    col(c).m(0.0, 3.0, 0.0, 8.0)
}
fn firm_says() -> El { wrap(t("No se puede cambiar mientras un límite firme está bloqueando. Abre ese límite para pasarlo a Pausa desde mañana.", "It can't be changed while a strict limit is blocking. Open that limit to switch it to Pause starting tomorrow."), 12.5, C::Soft).m(0.0, 3.0, 0.0, 0.0) }
fn work(a: &App) -> El {
    let d = &a.b.d;
    section(t("Horario de trabajo", "Work hours"), if a.b.firm_work() { vec![text(format!("{}:00{}{}:00", d.work_from, t(" a ", " to "), d.work_to), 14.0, C::Ink), firm_says()] } else {
        vec![chips(&lang::week(), |i| d.work_days.contains(&WEEK[i]), |a, i| { flip_day(&mut a.b.d.work_days, WEEK[i]); a.b.store(); }),
            stepper(t("Desde", "From"), ":00", d.work_from, 1, 0, 23, |a, v| { a.b.d.work_from = v.min(a.b.d.work_to - 1); a.b.store(); }), stepper(t("Hasta", "To"), ":00", d.work_to, 1, 1, 24, |a, v| { a.b.d.work_to = v.max(a.b.d.work_from + 1); a.b.store(); })]
    })
}
fn keep(a: &App) -> El {
    section(t("Registro", "Tracking"), if a.b.firm() { vec![text(t("Activado", "On"), 14.0, C::Ink), firm_says()] } else {
        let mut c = vec![toggle(t("Registrar actividad", "Track activity"), t("Sin registro, los límites no se aplican", "Limits don't apply while this is off"), a.b.d.track, |a, v| if v { track_on(a) } else if !a.b.firm() { a.b.d.track = false; a.b.act.now = None; a.b.act.save(); a.b.save(); }),
            wrap(t("Guarda los últimos 90 días, solo en esta PC. Reconoce páginas en Chrome, Edge, Firefox, Brave y Opera.", "Keeps the last 90 days, only on this PC. Recognizes websites in Chrome, Edge, Firefox, Brave and Opera."), 12.5, C::Soft).m(0.0, 5.0, 0.0, 7.0)];
        if !a.b.act.log.days.is_empty() { c.push(plain(if a.erase_ask { t("Sí, borrar todo", "Yes, delete everything") } else { t("Borrar registro", "Delete log") }, if a.erase_ask { C::Act } else { C::Card }, if a.erase_ask { C::OnAct } else { C::Ink }, 32.0).name("borrar registro").left().on(|a| if std::mem::replace(&mut a.erase_ask, true) { a.erase_ask = false; a.b.erase_activity(); } else { a.after(6000, |a| a.erase_ask = false); })); }
        c
    })
}
