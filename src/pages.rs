//! La semana y el pronóstico.
use crate::app::*;
use crate::draw::R;
use crate::el::*;
use crate::ics::Ev;
use crate::lang::{self, t};
use crate::theme::C;
use crate::time::{now, Time, HOUR};
use crate::weather;

/// Horas ocupadas; lo que se pisa cuenta una sola vez.
pub fn busy(evs: &[&Ev], day: Time) -> f64 {
    let mut l: Vec<(Time, Time)> = evs.iter().filter(|e| !e.all_day).map(|e| (e.start, e.end)).collect();
    l.sort();
    let (mut h, mut till) = (0.0, day);
    for (a, b) in l { let (a, b) = (a.max(till), b.min(day.add_days(1))); if b > a { h += (b - a) as f64 / HOUR as f64; till = b; } }
    h
}
pub fn week(a: &App) -> El {
    let (n, ag) = (now(), &a.b.agenda);
    if a.s().calendars.is_empty() && ag.events.is_empty() && a.b.active().is_none() {
        return card(col(vec![fat(t("Próximos 7 días", "Next 7 days"), 20.0, C::Ink), wrap(t("Conecta tu calendario para ver aquí tus eventos.", "Connect your calendar to see your events here."), 14.0, C::Ink).m(0.0, 4.0, 0.0, 10.0), act_btn(t("Conectar calendario", "Connect calendar"), 32.0).m(0.0, 0.0, 70.0, 0.0).on(|a| a.go(Page::Settings))])).va(Al::Start);
    }
    let days = (0..7).map(|i| {
        let day = n.date().add_days(i);
        let evs = ag.day(day);
        let hours = busy(&evs, day);
        let left = col(vec![bubble(day.ymd().2.to_string(), 20.0, if i == 0 { C::Now } else { C::Ink }), text(match i { 0 => t("Hoy", "Today").into(), 1 => t("Mañana", "Tomorrow").into(), _ => cap(lang::weekday(day)) }, 12.0, C::Soft)]).w(78.0);
        let mut r = vec![];
        if let Some(p) = a.b.active().filter(|p| p.to() == day) { r.push(cols("50 *", vec![icon("flag", 14.0, C::Now).left(), text(format!("{}{}", t("Termina ", "Ends: "), crate::projects_ui::label(p)), 14.0, C::Ink)]).m(0.0, 0.0, 0.0, 1.0)); } else if evs.is_empty() { r.push(text(t("Libre", "Free"), 14.0, C::Soft)); }
        for e in evs.iter().take(5) {
            let tip = if e.place.is_empty() { e.title.clone() } else { format!("{}\n{}", e.title, e.place) };
            r.push(cols("50 *", vec![text(if e.all_day { t("día", "all day").into() } else if e.start < day { t("sigue", "cont.").into() } else { e.start.hm() }, 12.0, C::Soft), text(&e.title, 14.0, C::Ink).tip(tip)]).m(0.0, 0.0, 0.0, 4.0).op(if !e.all_day && e.end <= n { 0.55 } else { 1.0 }));
        }
        if evs.len() > 5 { r.push(text(if lang::en() { format!("{} more", evs.len() - 5) } else { format!("y {} más", evs.len() - 5) }, 12.0, C::Soft).m(50.0, 0.0, 0.0, 0.0)); }
        // La línea que separa los días también mide: el tramo grueso es lo ocupado (8 h = toda).
        let k = (hours / 8.0).min(1.0) as f32;
        let load = paint(sig((k.to_bits(), i == 0)), move |p, r, _| { if i > 0 { p.fill(R::new(r.x, r.y, r.w, 1.0), 0.0, C::Line, 1.0); } p.fill(R::new(r.x, r.y, r.w * k, r.h), 0.0, C::Act, 1.0); }).h(3.0).tip(format!("{}{}", crate::brain::ago(hours * 60.0), t(" ocupadas", " busy")));
        col(vec![load, cols("auto *", vec![left, col(r).va(Al::Start).m(0.0, 3.0, 0.0, 0.0)]).m(0.0, 7.0, 0.0, if evs.len() > 1 { 8.0 } else { 12.0 })])
    }).collect();
    scroll("semana", el(K::Masonry(8.0), days))
}

pub fn back_to(title: &str, f: impl Fn(&mut App) + 'static) -> El { cols("auto *", vec![bare(icon("back", 14.0, C::Ink), t("Volver", "Back"), 28.0).m(-7.0, 0.0, 0.0, 0.0).on(f), fat(title, 14.0, C::Ink).m(4.0, 0.0, 0.0, 0.0)]).wide() }
pub fn lower(s: &str) -> String { let mut c = s.chars(); c.next().map_or(String::new(), |f| f.to_lowercase().collect::<String>() + c.as_str()) }
pub fn forecast(a: &App) -> El {
    let (s, city) = (&a.b.sky, &a.s().city);
    let mut v = vec![back_to(if city.is_empty() { t("Clima", "Weather") } else { city }, |a| a.go(a.home())).m(0.0, 0.0, 0.0, 8.0)];
    if !city.is_empty() && !s.ready() { v.push(wrap(if s.error.is_empty() { t("Cargando...", "Loading...") } else { &s.error }, 14.0, C::Ink).m(4.0, 4.0, 4.0, 10.0)); }
    if let Some(n) = s.now.as_ref().filter(|_| s.ready()) {
        let ad = s.advice();
        v.push(card(cols("auto *", vec![art(weather::icon(n.code, n.sun), 56.0).tip(""), col(vec![bubble(weather::deg(n.temp), 34.0, C::Ink), text(weather::say(n.code), 14.0, C::Ink), text(format!("{}{}", t("Sensación: ", "Feels like "), weather::deg(n.feels)), 12.0, C::Soft)]).m(14.0, 0.0, 0.0, 0.0)])).m(0.0, 0.0, 2.0, 9.0));
        let wear = flow(ad.items.iter().map(|i| col(vec![art(i, 44.0).tip(""), text(crate::draw::wear_name(i), 14.0, C::Ink).mid()]).m(0.0, 0.0, 12.0, 4.0)).collect());
        let level = ad.level;
        let pips = row(vec![text(t("Abrigo", "Warmth"), 12.0, C::Soft).m(0.0, 0.0, 8.0, 0.0), paint(level as u64, move |p, r, _| for i in 0..5 { p.fill(R::new(r.x + i as f32 * 30.0, r.y, 26.0, 4.0), 2.0, if i < level { C::Act } else { C::Well }, 1.0); }).sz(150.0, 4.0).va(Al::Mid)]).tip(format!("{level}{}", t(" de 5", " of 5")));
        let mut k = vec![wear, pips.m(0.0, 4.0, 0.0, 0.0)];
        k.extend(ad.later.iter().map(|l| wrap(l, 14.0, C::Ink).m(0.0, 6.0, 0.0, 0.0)));
        v.push(section(&format!("{}{}", t("Qué ponerte: ", "What to wear: "), lower(ad.title)), k));
        let hs: Vec<El> = s.hours.iter().filter(|h| h.t > n.t).step_by(2).take(6).map(|h| col(vec![text(format!("{}:00", h.t.hour()), 12.0, C::Soft).mid(), art(weather::icon(h.code, h.sun), 28.0).tip("").m(0.0, 4.0, 0.0, 3.0).mid(), text(weather::deg(h.temp), 14.0, C::Ink).mid(), text(if h.rain >= 15.0 { lang::pct(h.rain) } else { String::new() }, 12.0, C::Soft).mid()])).collect();
        if !hs.is_empty() { let w = vec!["*"; hs.len()].join(" "); v.push(section(t("Próximas horas", "Next hours"), vec![cols(&w, hs)])); }
        v.push(section(t("Próximos días", "Next days"), s.days.iter().skip(1).map(|d| cols("* auto 58 auto", vec![text(cap(lang::weekday(d.date)), 14.0, C::Ink), art(weather::icon(d.code, true), 26.0).tip(""), text(if d.rain >= 15.0 { lang::pct(d.rain) } else { String::new() }, 12.0, C::Soft).m(6.0, 0.0, 0.0, 0.0), text(format!("{}{}{}", weather::deg(d.min), t(" a ", " to "), weather::deg(d.max)), 14.0, C::Ink)])).collect()));
    }
    fn find(a: &mut App) { let q = a.view().field("ciudad"); if q.trim().is_empty() || a.sky_busy { return; } a.sky_busy = true; a.cities.clear(); a.sky_msg = t("Buscando...", "Searching...").into(); a.b.sky.find(&q); }
    let mut k = vec![cols("* auto", vec![entry(t("Ciudad", "City"), "", 60).enter(|a, _| find(a)).boxed(36.0).name("ciudad"), act_btn(t("Buscar", "Search"), 32.0).enabled(!a.sky_busy).m(8.0, 0.0, 0.0, 0.0).on(find)]), wrap(&a.sky_msg, 14.0, C::Ink).m(0.0, 6.0, 0.0, 0.0)];
    k.extend(a.cities.iter().enumerate().map(|(i, c)| text_btn(&c.name, C::Card, C::Ink, 32.0, 14.0).m(0.0, 5.0, 0.0, 0.0).on(move |a| { if let Some(c) = a.cities.get(i).cloned() { a.b.sky.choose(&mut a.b.d, &c); a.b.save(); a.cities.clear(); a.sky_msg.clear(); a.view().fill("ciudad", ""); } })));
    k.push(wrap(t("Datos de Open-Meteo.com (CC BY 4.0). Recibe solo el nombre que buscas y la ubicación aproximada de la ciudad.", "Data from Open-Meteo.com (CC BY 4.0). It only receives the name you search and the city's approximate location."), 12.0, C::Soft).m(0.0, 8.0, 0.0, 0.0));
    v.push(section(if city.is_empty() { t("Elegir ciudad", "Choose city") } else { t("Cambiar ciudad", "Change city") }, k));
    scroll("clima", masonry(v))
}
