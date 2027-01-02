//! Lector de iCalendar: zonas horarias, repeticiones, excepciones y cambios puntuales.
use crate::lang::t;
use crate::time::{month_len, Time, DAY, HOUR, MIN, SEC};
use std::cell::RefCell;
use std::collections::{HashMap, HashSet};

#[derive(Clone, Debug, Default, PartialEq)]
pub struct Ev { pub uid: String, pub title: String, pub place: String, pub link: String, /** Hora local. */ pub start: Time, pub end: Time, pub all_day: bool, pub cal: usize }
impl Ev { pub fn key(&self) -> String { format!("{}|{}", if self.uid.is_empty() { &self.title } else { &self.uid }, self.start.0) } }

struct Prop { name: String, value: String, p: Vec<(String, String)> }
impl Prop { fn param(&self, k: &str) -> Option<&str> { self.p.iter().find(|x| x.0 == k).map(|x| x.1.as_str()) } }
#[derive(Default)]
struct Comp { name: String, props: Vec<Prop>, kids: Vec<Comp>, /** Zonas: cambios de hora ya calculados, por año: momento y desplazamiento. */ shifts: RefCell<HashMap<i32, Vec<(Time, i64)>>> }
impl Comp {
    fn get(&self, n: &str) -> Option<&Prop> { self.props.iter().find(|p| p.name == n) }
    fn val(&self, n: &str) -> &str { self.get(n).map_or("", |p| &p.value) }
}
/// Fecha de pared y cómo convertirla.
#[derive(Clone)]
struct Wall { t: Time, utc: bool, date: bool, tz: Option<String> }
type Zones<'a> = HashMap<&'a str, &'a Comp>;

pub fn calendar_name(s: &str) -> String { text(parse(s).val("X-WR-CALNAME")) }

/// None si no es un calendario.
pub fn read(s: &str, from: Time, to: Time) -> Option<Vec<Ev>> {
    let root = parse(s);
    if root.name != "VCALENDAR" { return None; }
    let mut zones = Zones::new();
    for k in root.kids.iter().filter(|k| k.name == "VTIMEZONE") { zones.entry(k.val("TZID")).or_insert(k); }
    let owner = text(root.val("X-WR-CALNAME")).to_lowercase();
    let events: Vec<&Comp> = root.kids.iter().filter(|k| k.name == "VEVENT" && k.get("DTSTART").is_some()).collect();
    // Instancias modificadas: reemplazan a la original de la serie.
    let moved: HashSet<(String, Time)> = events.iter().filter_map(|e| { let r = e.get("RECURRENCE-ID")?; Some((e.val("UID").to_string(), local(&wall(r, &r.value)?, &zones)?)) }).collect();
    let mut out = vec![];
    for e in events { expand(e, &zones, &moved, &owner, from, to, &mut out); } // un evento raro no tumba al resto
    out.sort_by(|a, b| (a.start, &a.title).cmp(&(b.start, &b.title)));
    Some(out)
}

fn expand(e: &Comp, zones: &Zones, moved: &HashSet<(String, Time)>, owner: &str, from: Time, to: Time, out: &mut Vec<Ev>) -> Option<()> {
    if e.val("STATUS") == "CANCELLED" { return None; }
    if owner.contains('@') && e.props.iter().any(|p| p.name == "ATTENDEE" && p.param("PARTSTAT") == Some("DECLINED") && p.value.to_lowercase().ends_with(owner)) { return None; }
    let sp = e.get("DTSTART")?;
    let start = wall(sp, &sp.value)?;
    let mut len = if start.date { DAY } else { 0 };
    if let Some(ep) = e.get("DTEND") {
        let end = wall(ep, &ep.value)?;
        len = if start.date { end.t - start.t } else { local(&end, zones)? - local(&start, zones)? };
    } else if e.get("DURATION").is_some() { len = duration(e.val("DURATION"))?; }
    let len = len.max(0);
    let (uid, rule, over) = (e.val("UID"), e.val("RRULE"), e.get("RECURRENCE-ID").is_some());
    let mut walls = vec![];
    if !rule.is_empty() && !over {
        let parts = rule_parts(rule);
        let until = match parts.get("UNTIL") {
            Some(u) => {
                let u = wall(sp, u)?;
                // UNTIL viene en UTC: se lleva a la hora de pared de la serie.
                Some(if u.date { u.t + DAY - SEC } else if u.utc && !start.utc { u.t + from_utc(u.t, &start, zones)? } else { u.t })
            }
            None => None,
        };
        occurrences(start.t, &parts, until, from.add_days(-2) - len, to.add_days(2), &mut walls)?;
    } else { walls.push(start.t); }
    for rd in e.props.iter().filter(|p| p.name == "RDATE" && !p.value.contains('/')) { for v in rd.value.split(',') { walls.push(wall(rd, v)?.t); } }
    let mut ex = HashSet::new();
    for xp in e.props.iter().filter(|p| p.name == "EXDATE") { for v in xp.value.split(',') { ex.insert(local(&wall(xp, v)?, zones)?); } }
    let mut seen = HashSet::new();
    for w in walls.into_iter().filter(|w| seen.insert(*w)) {
        let s = local(&Wall { t: w, ..start.clone() }, zones)?;
        if !over && (ex.contains(&s) || moved.contains(&(uid.to_string(), s))) { continue; }
        let f = s + len;
        if s >= to || (f <= from && !(len == 0 && s >= from)) { continue; }
        let title = text(e.val("SUMMARY"));
        out.push(Ev { uid: uid.into(), title: if title.trim().is_empty() { t("(Sin título)", "(No title)").into() } else { title.trim().into() }, place: text(e.val("LOCATION")), link: link(e), start: s, end: f, all_day: start.date, cal: 0 });
    }
    Some(())
}

/// "P1DT2H30M", "PT45M" o "P2W"
fn duration(s: &str) -> Option<i64> {
    let (neg, s) = s.strip_prefix('-').map_or((false, s), |s| (true, s));
    let (mut total, mut n, mut time) = (0, String::new(), false);
    for c in s.strip_prefix('+').unwrap_or(s).strip_prefix('P')?.chars() {
        if c.is_ascii_digit() { n.push(c); continue; }
        if c == 'T' { time = true; continue; }
        let v: i64 = n.parse().ok()?;
        n.clear();
        total += v.checked_mul(match (c, time) { ('W', _) => 7 * DAY, ('D', _) => DAY, ('H', true) => HOUR, ('M', true) => MIN, ('S', true) => SEC, _ => return None })?;
    }
    Some(if neg { -total } else { total })
}

/// Enlace de videollamada conocido: así no se ofrece "Entrar" a cualquier dirección.
fn link(e: &Comp) -> String {
    for n in ["X-GOOGLE-CONFERENCE", "LOCATION", "URL", "DESCRIPTION"] {
        let s = text(e.val(n));
        let low = s.to_ascii_lowercase();
        let mut i = 0;
        while let Some(p) = low[i..].find("https://") {
            let a = i + p;
            i = a + 8;
            let end = s[i..].find(|c: char| c.is_whitespace() || "\"'<>\\".contains(c)).map_or(s.len(), |x| i + x);
            let Some((host, rest)) = low[i..end].split_once('/') else { continue };
            let ok = |d: &str| host == d || host.ends_with(&format!(".{d}")) && host[..host.len() - d.len() - 1].bytes().all(|b| b.is_ascii_alphanumeric() || b == b'-' || b == b'_');
            if !rest.is_empty() && (["meet.google.com", "teams.microsoft.com", "teams.live.com"].contains(&host) || ok("zoom.us") || ok("webex.com")) { return s[a..end].replace("&amp;", "&"); }
        }
    }
    String::new()
}

// ---------- Repeticiones ----------
fn rule_parts(r: &str) -> HashMap<String, String> { let mut m = HashMap::new(); for (k, v) in r.split(';').filter_map(|x| x.split_once('=')) { m.entry(k.to_uppercase()).or_insert(v.to_uppercase()); } m }
fn weekday(s: &str) -> Option<i32> { ["SU", "MO", "TU", "WE", "TH", "FR", "SA"].iter().position(|d| *d == s).map(|i| i as i32) }

fn occurrences(start: Time, r: &HashMap<String, String>, until: Option<Time>, from: Time, to: Time, out: &mut Vec<Time>) -> Option<()> {
    let nums = |k: &str| -> Option<Vec<i32>> { r.get(k).map_or(Some(vec![]), |v| v.split(',').map(|x| x.parse().ok()).collect()) };
    let num = |k: &str, d: i64| r.get(k).map_or(Some(d), |v| v.parse::<i64>().ok());
    let freq = r.get("FREQ").map_or("", |s| s);
    let interval = num("INTERVAL", 1)?.clamp(1, 10_000);
    let count = num("COUNT", i64::MAX)?;
    let by_day: Vec<(i32, i32)> = r.get("BYDAY").map_or(Some(vec![]), |v| v.split(',').map(|x| { let (a, b) = x.split_at_checked(x.len().checked_sub(2)?)?; Some((if a.is_empty() { 0 } else { a.parse().ok()? }, weekday(b)?)) }).collect())?;
    let (by_mday, by_month, by_pos) = (nums("BYMONTHDAY")?, nums("BYMONTH")?, nums("BYSETPOS")?);
    let wkst = r.get("WKST").map_or(Some(1), |w| weekday(w))?;
    let (d0, tod) = (start.date(), start.time_of_day());
    let (y0, m0, day0) = d0.ymd();
    let on = |d: Time| by_day.iter().any(|b| b.1 == d.weekday());
    let month = |y: i32, m: i32| -> Vec<Time> {
        let dim = month_len(y, m);
        (1..=dim).filter(|d| {
            let wd = Time::new(y, m, *d, 0, 0).weekday();
            (by_mday.is_empty() || by_mday.contains(d) || by_mday.contains(&(d - dim - 1)))
                && (by_day.is_empty() || by_day.iter().any(|b| b.1 == wd && (b.0 == 0 || b.0 == (d - 1) / 7 + 1 || b.0 == -((dim - d) / 7 + 1))))
                && (!by_mday.is_empty() || !by_day.is_empty() || *d == day0)
        }).map(|d| Time::new(y, m, d, 0, 0)).collect()
    };
    // Sin COUNT no hace falta contar desde el principio: una serie de hace años arranca cerca de hoy.
    let days = match freq { "DAILY" => 1, "WEEKLY" => 7, "MONTHLY" => 31, _ => 366 };
    let first = if r.contains_key("COUNT") || from <= d0 { 0 } else { ((from - d0) / (DAY * days * interval) - 2).max(0) };
    let mut emitted = 0;
    for i in first..first + 40_000 {
        let (period, mut set);
        match freq {
            "DAILY" => { period = d0.add_days(i * interval); set = vec![period]; set.retain(|d| (by_day.is_empty() || on(*d)) && (by_mday.is_empty() || by_mday.contains(&d.ymd().2))); }
            "WEEKLY" => {
                period = d0.add_days(7 * i * interval - ((d0.weekday() - wkst + 7) % 7) as i64);
                set = (0..7).map(|k| period.add_days(k)).filter(|d| if by_day.is_empty() { d.weekday() == d0.weekday() } else { on(*d) }).collect();
            }
            "MONTHLY" => { let m = m0 as i64 - 1 + i * interval; let (y, m) = (y0 + (m / 12) as i32, (m % 12) as i32 + 1); if y > 9000 { return Some(()); } period = Time::new(y, m, 1, 0, 0); set = month(y, m); }
            "YEARLY" => {
                let y = y0 as i64 + i * interval;
                if y > 9000 { return Some(()); }
                period = Time::new(y as i32, 1, 1, 0, 0);
                set = if by_month.is_empty() { month(y as i32, m0) } else { by_month.iter().filter(|m| (1..=12).contains(*m)).flat_map(|m| month(y as i32, *m)).collect() };
            }
            _ => { out.push(start); return Some(()); }
        }
        if !by_month.is_empty() { set.retain(|d| by_month.contains(&d.ymd().1)); }
        set.sort();
        if !by_pos.is_empty() && !set.is_empty() {
            let n = set.len() as i32;
            let mut p: Vec<i32> = by_pos.iter().map(|p| if *p > 0 { p - 1 } else { n + p }).filter(|p| (0..n).contains(p)).collect();
            p.sort();
            p.dedup();
            set = p.into_iter().map(|p| set[p as usize]).collect();
        }
        for d in set {
            if d < d0 { continue; }
            let t = d + tod;
            emitted += 1;
            if until.is_some_and(|u| t > u) || emitted > count || t >= to { return Some(()); }
            if t >= from { out.push(t); }
        }
        if period >= to { return Some(()); }
    }
    Some(())
}

// ---------- Zonas horarias ----------
fn local(w: &Wall, zones: &Zones) -> Option<Time> {
    if w.date { return Some(w.t); }
    if w.utc { return Some(w.t.to_local()); }
    match w.tz.as_deref().and_then(|z| zones.get(z)) { Some(z) => Some((w.t - offset(w.t, z)?).to_local()), None => Some(w.t) }
}
fn from_utc(utc: Time, like: &Wall, zones: &Zones) -> Option<i64> {
    match like.tz.as_deref().and_then(|z| zones.get(z)) { Some(z) => { let o = offset(utc, z)?; offset(utc + o, z) } None => Some(utc.local_offset()) }
}
fn offset(wall_t: Time, zone: &Comp) -> Option<i64> {
    let y = wall_t.ymd().0;
    let of = |c: &Comp| -> Option<i64> { let v = c.val("TZOFFSETTO"); let n = v.get(1..3)?.parse::<i64>().ok()? * HOUR + v.get(3..5)?.parse::<i64>().ok()? * MIN; Some(if v.starts_with('-') { -n } else { n }) };
    if !zone.shifts.borrow().contains_key(&y) {
        let (mut v, a) = (vec![], Time::new(y, 1, 1, 0, 0));
        for c in &zone.kids {
            let (p, off) = (c.get("DTSTART")?, of(c)?);
            let on = wall(p, &p.value)?.t;
            v.push((on, off));
            if c.val("RRULE").is_empty() { continue; }
            let parts = rule_parts(c.val("RRULE"));
            let until = match parts.get("UNTIL") { Some(u) => Some(wall(p, u)?.t.add_days(1)), None => None };
            let mut o = vec![];
            occurrences(on, &parts, until, a.add_days(-800), a.add_days(367), &mut o)?;
            v.extend(o.into_iter().map(|t| (t, off)));
        }
        zone.shifts.borrow_mut().insert(y, v);
    }
    let s = zone.shifts.borrow();
    let mut best: Option<(Time, i64)> = None;
    for x in &s[&y] { if x.0 <= wall_t && best.is_none_or(|b| x.0 > b.0) { best = Some(*x); } }
    best.map(|b| b.1).or_else(|| zone.kids.iter().find(|k| k.name == "STANDARD").or(zone.kids.first()).and_then(of))
}

// ---------- Texto ----------
fn wall(p: &Prop, v: &str) -> Option<Wall> {
    let v = v.trim();
    let n = |a: usize, b: usize| -> Option<i32> { let s = v.get(a..b)?; if s.bytes().all(|c| c.is_ascii_digit()) { s.parse().ok() } else { None } };
    let tz = p.param("TZID").map(String::from);
    let date = v.len() == 8;
    let t = if date { Time::valid(n(0, 4)?, n(4, 6)?, n(6, 8)?, 0, 0, 0)? } else {
        if v.as_bytes().get(8) != Some(&b'T') || v.trim_end_matches('Z').len() != 15 { return None; }
        Time::valid(n(0, 4)?, n(4, 6)?, n(6, 8)?, n(9, 11)?, n(11, 13)?, n(13, 15)?)?
    };
    Some(Wall { t, utc: v.ends_with('Z'), date, tz })
}
fn text(s: &str) -> String {
    let (mut o, mut i) = (String::with_capacity(s.len()), s.chars().peekable());
    while let Some(c) = i.next() {
        match (c, i.peek()) { ('\\', Some('n' | 'N')) => { o.push('\n'); i.next(); } ('\\', Some(&x @ (',' | ';' | '\\'))) => { o.push(x); i.next(); } _ => o.push(c) }
    }
    o
}
fn parse(s: &str) -> Comp {
    let mut lines: Vec<String> = vec![];
    for raw in s.split('\n') {
        let raw = raw.strip_suffix('\r').unwrap_or(raw);
        match (raw.strip_prefix([' ', '\t']), lines.last_mut()) { (Some(r), Some(l)) => l.push_str(r), _ => lines.push(raw.into()) }
    }
    let mut stack = vec![Comp::default()];
    for l in &lines {
        // Separa nombre;PARAM="a:b":valor respetando comillas.
        let (mut q, mut colon, mut cuts) = (false, None, vec![]);
        for (i, c) in l.bytes().enumerate() { match c { b'"' => q = !q, b';' if !q => cuts.push(i), b':' if !q => { colon = Some(i); break; } _ => {} } }
        let Some(colon) = colon else { continue };
        cuts.push(colon);
        let (name, value) = (l[..cuts[0]].to_uppercase(), l[colon + 1..].to_string());
        match name.as_str() {
            "BEGIN" => stack.push(Comp { name: value.trim().to_uppercase(), ..Default::default() }),
            "END" => if stack.len() > 1 { let c = stack.pop().unwrap(); stack.last_mut().unwrap().kids.push(c); },
            _ => {
                let p = cuts.windows(2).filter_map(|w| l[w[0] + 1..w[1]].split_once('=')).map(|(k, v)| (k.to_uppercase(), v.trim_matches('"').into())).collect();
                stack.last_mut().unwrap().props.push(Prop { name, value, p });
            }
        }
    }
    while stack.len() > 1 { let c = stack.pop().unwrap(); stack.last_mut().unwrap().kids.push(c); }
    let mut top = stack.pop().unwrap();
    match top.kids.iter().position(|k| k.name == "VCALENDAR") { Some(i) => top.kids.swap_remove(i), None => top }
}
