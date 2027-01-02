//! Clima de Open-Meteo.com (sin cuenta ni clave). Solo se le manda la ubicación aproximada de la ciudad elegida.
use crate::data::*;
use crate::json::J;
use crate::lang::{self, t};
use crate::net;
use crate::time::{now, Time, HOUR, MIN};
use std::sync::mpsc::{channel, Receiver, TryRecvError};

#[derive(Clone, Debug, Default)]
pub struct Hour { pub t: Time, pub temp: f64, pub feels: f64, pub rain: f64, pub uv: f64, pub gust: f64, pub code: i32, pub sun: bool }
#[derive(Clone, Debug, Default)]
pub struct DayCast { pub date: Time, pub min: f64, pub max: f64, pub rain: f64, pub code: i32 }
#[derive(Clone, Debug, Default)]
pub struct City { pub name: String, pub lat: f64, pub lon: f64 }
/// Qué ponerse: prendas para ahora y lo que cambia más tarde.
#[derive(Clone, Debug, Default)]
pub struct Outfit { pub level: usize, pub title: &'static str, pub items: Vec<&'static str>, pub later: Vec<String> }

#[derive(Default)]
pub struct Weather { pub now: Option<Hour>, pub hours: Vec<Hour>, pub days: Vec<DayCast>, pub last_sync: Option<Time>, pub error: String, next_try: Time, busy: Option<Receiver<Option<String>>>, finding: Option<Receiver<Option<Vec<City>>>> }

pub fn icon(code: i32, sun: bool) -> &'static str {
    match code { 0 if sun => "sol", 0 => "luna", 1 | 2 if sun => "parcial", 1 | 2 => "parcialnoche", 3 => "nube", ..=48 => "niebla", 95.. => "tormenta", 71..=77 | 85 | 86 => "nieve", _ => "lluvia" }
}
pub fn say(code: i32) -> &'static str {
    match icon(code, true) { "sol" => t("Despejado", "Clear"), "parcial" => t("Algo nublado", "Partly cloudy"), "nube" => t("Nublado", "Cloudy"), "niebla" => t("Niebla", "Fog"), "tormenta" => t("Tormenta", "Storm"), "nieve" => t("Nieve", "Snow"), _ if code < 60 => t("Llovizna", "Drizzle"), _ => t("Lluvia", "Rain") }
}
fn level(f: f64) -> usize { if f >= 26.0 { 0 } else if f >= 20.0 { 1 } else if f >= 15.0 { 2 } else if f >= 9.0 { 3 } else if f >= 3.0 { 4 } else { 5 } }
pub fn deg(v: f64) -> String { format!("{}°", v.round() as i32) }
fn title(l: usize) -> &'static str { [t("Ropa fresca", "Light clothes"), t("Camiseta", "T-shirt"), t("Suéter liviano", "Light sweater"), t("Chaqueta", "Jacket"), t("Abrigo y bufanda", "Coat and scarf"), t("Abrigo y guantes", "Coat and gloves")][l] }
const WEAR: [&[&str]; 6] = [&["camiseta", "shorts"], &["camiseta"], &["sueter"], &["chaqueta", "sueter"], &["abrigo", "bufanda", "sueter"], &["abrigo", "gorro", "bufanda", "guantes"]];
fn extra(l: usize) -> &'static str { ["", t("una camiseta", "a T-shirt"), t("un suéter", "a sweater"), t("una chaqueta", "a jacket"), t("un abrigo", "a coat"), t("abrigo, gorro y guantes", "a coat, hat and gloves")][l] }

impl Weather {
    pub fn ready(&self) -> bool { self.now.is_some() && self.last_sync.is_some_and(|l| now() - l < 3 * HOUR) }
    /// Recoge lo que haya llegado y pide de nuevo cuando toca. Dice si cambió algo.
    pub fn poll(&mut self, d: &Data) -> bool {
        let mut changed = false;
        if let Some(r) = &self.busy {
            let got = match r.try_recv() { Ok(g) => Some(g), Err(TryRecvError::Disconnected) => Some(None), _ => None };
            if let Some(g) = got {
                self.busy = None;
                changed = true;
                if g.and_then(|s| self.read(&s)).is_some() { self.error.clear(); } else { self.error = t("Clima no disponible. Se reintenta en unos minutos.", "Weather unavailable. Retrying in a few minutes.").into(); self.next_try = now() + 5 * MIN; }
            }
        }
        let s = &d.s;
        let used = s.modules.iter().any(|m| m == "clima") || s.compact && s.mini_mods.iter().any(|m| m == "clima");
        if !s.city.is_empty() && self.busy.is_none() && used && now() >= self.next_try {
            let (tx, rx) = channel();
            let url = format!("https://api.open-meteo.com/v1/forecast?latitude={:.2}&longitude={:.2}&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_gusts_10m&hourly=temperature_2m,apparent_temperature,precipitation_probability,weather_code,uv_index,is_day,wind_gusts_10m&daily=temperature_2m_min,temperature_2m_max,precipitation_probability_max,weather_code&forecast_days=4&timezone=auto", s.lat, s.lon);
            std::thread::spawn(move || { let _ = tx.send(net::text(&url, 2 << 20).ok()); crate::wake(); });
            self.busy = Some(rx);
        }
        changed
    }
    pub fn read(&mut self, s: &str) -> Option<()> {
        let j = J::parse(s)?;
        let (c, h, d) = (j.get("current")?, j.get("hourly")?, j.get("daily")?);
        let at = |t: &J, k: &str, i: usize| if let Some(J::Arr(a)) = t.get(k) { if let Some(J::Num(n)) = a.get(i) { *n } else { 0.0 } } else { 0.0 };
        let times = |t: &J| -> Option<Vec<Time>> { if let J::Arr(a) = t.get("time")? { a.iter().map(|x| if let J::Str(s) = x { Time::from_iso(s) } else { None }).collect() } else { None } };
        let n = |k: &str| c.num(k).unwrap_or(0.0);
        let current = Hour { t: Time::from_iso(c.str("time")?)?, temp: c.num("temperature_2m")?, feels: n("apparent_temperature"), code: n("weather_code") as i32, sun: n("is_day") > 0.0, gust: n("wind_gusts_10m"), ..Default::default() };
        let hours = times(h)?.into_iter().enumerate().map(|(i, t)| Hour { t, temp: at(h, "temperature_2m", i), feels: at(h, "apparent_temperature", i), rain: at(h, "precipitation_probability", i), code: at(h, "weather_code", i) as i32, uv: at(h, "uv_index", i), sun: at(h, "is_day", i) > 0.0, gust: at(h, "wind_gusts_10m", i) }).collect();
        let days = times(d)?.into_iter().enumerate().map(|(i, date)| DayCast { date, min: at(d, "temperature_2m_min", i), max: at(d, "temperature_2m_max", i), rain: at(d, "precipitation_probability_max", i), code: at(d, "weather_code", i) as i32 }).collect();
        (self.now, self.hours, self.days, self.last_sync, self.next_try) = (Some(current), hours, days, Some(now()), now() + 30 * MIN);
        Some(())
    }
    /// Busca una ciudad; el resultado llega con `found`: None adentro es que no se pudo.
    pub fn find(&mut self, q: &str) {
        let (tx, rx) = channel();
        let url = format!("https://geocoding-api.open-meteo.com/v1/search?count=5&language={}&name={}", lang::id(), net::escape(q.trim()));
        std::thread::spawn(move || { let _ = tx.send(net::text(&url, 1 << 20).ok().and_then(|s| cities(&s))); crate::wake(); });
        self.finding = Some(rx);
    }
    pub fn found(&mut self) -> Option<Option<Vec<City>>> { let r = self.finding.as_ref()?.try_recv().ok()?; self.finding = None; Some(r) }
    pub fn choose(&mut self, d: &mut Data, c: &City) {
        d.s.city = c.name.clone();
        d.s.lat = (c.lat * 100.0).round() / 100.0;
        d.s.lon = (c.lon * 100.0).round() / 100.0;
        *self = Weather::default(); // lo que estuviera en camino era de la otra ciudad
    }

    /// Mira ahora y las próximas 10 horas: te vestís para salir y también para volver.
    pub fn advice(&self) -> Outfit {
        let Some(c) = &self.now else { return Outfit::default() };
        let next: Vec<&Hour> = self.hours.iter().filter(|h| h.t > c.t && h.t <= c.t + 10 * HOUR).collect();
        let l = level(c.feels);
        let mut o = Outfit { level: l, title: title(l), items: WEAR[l].to_vec(), later: vec![] };
        let first = |better: fn(f64, f64) -> bool| next.iter().copied().reduce(|a, b| if better(b.feels, a.feels) { b } else { a });
        let feels = |h: &Hour| format!("{}{}:00: {}", t("Sensación a las ", "Feels like at "), h.t.hour(), deg(h.feels));
        match (first(|a, b| a < b), first(|a, b| a > b)) {
            (Some(h), _) if level(h.feels) > l => o.later.push(format!("{}{}{}.", feels(h), t(". Lleva ", ". Bring "), extra(level(h.feels)))),
            (_, Some(h)) if l >= level(h.feels) + 2 => o.later.push(feels(h) + t(". Mejor en capas.", ". Dress in layers.")),
            _ => {}
        }
        let ic = icon(c.code, true);
        let wet = ic == "lluvia" || ic == "tormenta";
        let snow = ic == "nieve" || next.iter().any(|h| icon(h.code, true) == "nieve" && h.rain >= 40.0);
        let rain = next.iter().find(|h| h.rain >= 40.0);
        if snow { o.items.insert(1, "botas"); } else if wet || rain.is_some() { o.items.insert(1, "paraguas"); }
        if snow { if ic != "nieve" { o.later.push(t("Puede nevar.", "Snow possible.").into()); } } else if let (false, Some(r)) = (wet, rain) { o.later.push(format!("{}{}:00 ({}).", t("Puede llover desde las ", "Rain possible from "), r.t.hour(), lang::pct(r.rain))); }
        if next.iter().take(5).any(|h| h.uv >= 5.0) { o.items.push("lentes"); o.later.push(t("Sol fuerte: usa protector.", "Strong sun: wear sunscreen.").into()); }
        if c.gust >= 45.0 || next.iter().take(5).any(|h| h.gust >= 45.0) { o.later.push(format!("{}{}", t("Mucho viento", "Strong wind"), if o.items.contains(&"paraguas") { t(": mejor capucha que paraguas.", ": a hood works better than an umbrella.") } else { "." })); }
        o
    }
    /// Una línea para el saludo de la mañana.
    pub fn line(&self) -> String {
        let Some(c) = self.now.as_ref().filter(|_| self.ready()) else { return String::new() };
        let a = self.advice();
        format!("{}. {}{}", deg(c.temp), a.title, if a.items.contains(&"paraguas") { t(", con paraguas.", ", with an umbrella.") } else { "." })
    }
}
fn cities(s: &str) -> Option<Vec<City>> {
    let j = J::parse(s)?;
    let Some(J::Arr(a)) = j.get("results") else { return Some(vec![]) };
    Some(a.iter().filter_map(|x| {
        let mut parts: Vec<&str> = vec![];
        for k in ["name", "admin1", "country"] { if let Some(s) = x.str(k).filter(|s| !s.is_empty()) { if !parts.contains(&s) { parts.push(s); } } }
        Some(City { name: parts.join(", "), lat: x.num("latitude")?, lon: x.num("longitude")? })
    }).collect())
}
#[cfg(test)]
mod tests {
    /// Con internet: cargo test red -- --ignored
    #[test]
    #[ignore]
    fn red() {
        let u = "https://api.open-meteo.com/v1/forecast?latitude=48.85&longitude=2.35&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_gusts_10m&hourly=temperature_2m,apparent_temperature,precipitation_probability,weather_code,uv_index,is_day,wind_gusts_10m&daily=temperature_2m_min,temperature_2m_max,precipitation_probability_max,weather_code&forecast_days=4&timezone=auto";
        let s = crate::net::text(u, 2 << 20).unwrap();
        println!("{}", &s[..900]);
        let mut w = super::Weather::default();
        w.read(&s).unwrap();
        assert!(w.hours.len() == 96 && w.days.len() == 4 && w.hours.iter().any(|h| h.uv > 0.0));
    }
}
