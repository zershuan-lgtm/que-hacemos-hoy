//! Trae los calendarios y guarda en memoria los próximos días.
use crate::data::*;
pub use crate::ics::Ev;
use crate::ics;
use crate::lang::t;
use crate::net::{self, Fail};
use crate::time::{now, Time, DAY, MIN};
use std::collections::{HashMap, HashSet};
use std::sync::mpsc::{channel, Receiver, TryRecvError};

/// Lo que trae una vuelta: por calendario, sus eventos o el error.
type Round = Vec<(String, Result<Vec<Ev>, String>)>;
#[derive(Default)]
pub struct Agenda {
    pub events: Vec<Ev>, pub last_sync: Option<Time>, pub error: String,
    per_link: HashMap<String, Vec<Ev>>, next_try: Time, busy: Option<Receiver<Round>>, adding: Option<Receiver<Result<(CalLink, Vec<Ev>), String>>>,
}

/// La dirección lista para usar, o qué tiene de malo.
pub fn clean_url(s: &str) -> Result<String, String> {
    let s = s.trim();
    let s = if s.get(..9).is_some_and(|p| p.eq_ignore_ascii_case("webcal://")) { format!("https://{}", &s[9..]) } else { s.to_string() };
    let bad = || t("Eso no es un enlace. Copia la dirección completa, que empieza con https://", "That isn't a link. Copy the full address, which starts with https://").to_string();
    let (scheme, rest) = s.split_once("://").ok_or_else(bad)?;
    let host = rest.split(['/', '?', '#']).next().unwrap_or("").to_ascii_lowercase();
    if host.is_empty() || s.contains(char::is_whitespace) || host.contains(['@', '\\']) { return Err(bad()); }
    if !scheme.eq_ignore_ascii_case("https") { return Err(t("El enlace debe empezar con https://", "The link must start with https://").into()); }
    if host == "calendar.google.com" && !rest.split(['?', '#']).next().unwrap().ends_with(".ics") {
        return Err(t("Ese es otro enlace de Google. El correcto es \"Dirección secreta en formato iCal\" y termina en .ics", "That's a different Google link. The right one is \"Secret address in iCal format\" and ends in .ics").into());
    }
    Ok(format!("https://{rest}"))
}
fn explain(e: Fail, again: bool) -> String {
    match e {
        Fail::Code(400..=499) => t("El calendario no reconoce ese enlace. Vuelve a copiar la dirección secreta.", "The calendar doesn't recognize that link. Copy the secret address again."),
        Fail::Big => t("El calendario es demasiado grande.", "The calendar is too large."),
        _ if again => t("Sin conexión con el calendario. Se reintenta en un minuto.", "Can't reach the calendar. Retrying in a minute."),
        _ => t("Sin conexión con el calendario. Revisa tu internet y prueba de nuevo.", "Can't reach the calendar. Check your internet and try again."),
    }.into()
}
fn fetch(url: &str, from: Time, again: bool) -> Result<(String, Vec<Ev>), String> {
    let s = net::text(url, 60_000_000).map_err(|e| explain(e, again))?;
    let l = ics::read(&s, from, from.add_days(10)).ok_or_else(|| t("Ese enlace no lleva a un calendario. Debe terminar en .ics", "That link doesn't lead to a calendar. It must end in .ics").to_string())?;
    Ok((s, l))
}

impl Agenda {
    /// Los de ese día, primero los de todo el día.
    pub fn day(&self, d: Time) -> Vec<&Ev> {
        let (a, b) = (d.date(), d.date() + DAY);
        let mut v: Vec<&Ev> = self.events.iter().filter(|e| e.start < b && (e.end > a || e.start >= a)).collect();
        v.sort_by_key(|e| (!e.all_day, e.start));
        v
    }
    /// Evento con hora que está pasando ahora.
    pub fn current(&self, n: Time) -> Option<&Ev> { self.events.iter().filter(|e| !e.all_day && e.start <= n && e.end > n).max_by_key(|e| e.start) }
    pub fn next(&self, n: Time) -> Option<&Ev> { self.events.iter().filter(|e| !e.all_day && e.start > n).min_by_key(|e| e.start) }
    pub fn busy(&self) -> bool { self.busy.is_some() || self.adding.is_some() }
    pub fn sync_now(&mut self) { self.next_try = Time(0); }

    /// Recoge lo que haya llegado y pide de nuevo cuando toca. Dice si cambió algo.
    pub fn poll(&mut self, d: &Data) -> bool {
        let mut changed = false;
        if let Some(r) = &self.busy {
            match r.try_recv() {
                Ok(round) => {
                    self.busy = None;
                    self.error.clear();
                    for (k, r) in round {
                        match r { Ok(l) => { if d.s.calendars.iter().any(|c| c.secret == k) { self.per_link.insert(k, l); } self.last_sync = Some(now()); } Err(e) => { self.error = e; self.next_try = now() + MIN; } } // se conserva lo último que se vio
                    }
                    self.merge(d);
                    changed = true;
                }
                Err(TryRecvError::Disconnected) => self.busy = None,
                _ => {}
            }
        }
        if !d.s.calendars.is_empty() && self.busy.is_none() && now() >= self.next_try {
            self.next_try = now() + 5 * MIN;
            let (tx, rx) = channel();
            let (l, from): (Vec<String>, Time) = (d.s.calendars.iter().map(|c| c.secret.clone()).collect(), now().date().add_days(-1));
            std::thread::spawn(move || {
                let r = l.into_iter().map(|k| {
                    let r = unprotect(&k).ok_or_else(|| t("El enlace se guardó con otra cuenta de Windows. Desconecta el calendario y vuelve a conectarlo.", "The link was saved with another Windows account. Disconnect the calendar and connect it again.").to_string()).and_then(|u| fetch(&u, from, true)).map(|x| x.1);
                    (k, r)
                }).collect();
                let _ = tx.send(r);
                crate::wake();
            });
            self.busy = Some(rx);
        }
        changed
    }
    /// Prueba un enlace nuevo antes de guardarlo. El resultado llega con `added`.
    pub fn add(&mut self, d: &Data, raw: &str) -> Result<(), String> {
        let url = clean_url(raw)?;
        if d.s.calendars.iter().any(|c| unprotect(&c.secret).as_deref() == Some(&url)) { return Err(t("Ese calendario ya está conectado.", "That calendar is already connected.").into()); }
        let (tx, rx) = channel();
        let from = now().date().add_days(-1);
        std::thread::spawn(move || {
            let r = fetch(&url, from, false).and_then(|(s, l)| {
                let name = ics::calendar_name(&s);
                let secret = protect(&url).ok_or_else(|| t("No se pudo guardar el enlace.", "Couldn't save the link.").to_string())?;
                Ok((CalLink { name: if name.is_empty() { t("Mi calendario", "My calendar").into() } else { name }, secret }, l))
            });
            let _ = tx.send(r);
            crate::wake();
        });
        self.adding = Some(rx);
        Ok(())
    }
    pub fn added(&mut self, d: &mut Data) -> Option<Result<(), String>> {
        let r = self.adding.as_ref()?.try_recv().ok()?;
        self.adding = None;
        Some(r.map(|(c, l)| { self.per_link.insert(c.secret.clone(), l); d.s.calendars.push(c); self.last_sync = Some(now()); self.error.clear(); self.merge(d); }))
    }
    pub fn remove(&mut self, d: &mut Data, secret: &str) { d.s.calendars.retain(|c| c.secret != secret); self.per_link.remove(secret); self.merge(d); }
    fn merge(&mut self, d: &Data) {
        let mut seen = HashSet::new();
        self.events = d.s.calendars.iter().enumerate().flat_map(|(i, c)| self.per_link.get(&c.secret).into_iter().flatten().map(move |e| Ev { cal: i, ..e.clone() })).filter(|e| seen.insert(e.key())).collect(); // la misma reunión puede estar en dos calendarios
        self.events.sort_by_key(|e| e.start);
    }
}
