//! Fechas y horas locales, contadas como en la versión anterior: pasos de 100 ns desde el año 1. Así los datos guardados siguen valiendo.
use std::cell::Cell;
use windows::Win32::Foundation::{FILETIME, SYSTEMTIME};
use windows::Win32::System::SystemInformation::GetLocalTime;
use windows::Win32::System::Time::*;

pub const SEC: i64 = 10_000_000;
pub const MIN: i64 = 60 * SEC;
pub const HOUR: i64 = 60 * MIN;
pub const DAY: i64 = 24 * HOUR;
/// Diferencia con el origen de los FILETIME de Windows, el año 1601.
const FT: i64 = 504_911_232_000_000_000;

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
pub struct Time(pub i64);

thread_local! { static FAKE: Cell<Option<Time>> = const { Cell::new(None) }; }
/// Reloj de mentira, para probar sin esperar.
#[cfg(test)]
pub fn set_now(t: Time) { FAKE.with(|f| f.set(Some(t))); }
pub fn now() -> Time {
    FAKE.with(|f| f.get()).unwrap_or_else(|| {
        let s = unsafe { GetLocalTime() };
        Time::new(s.wYear as i32, s.wMonth as i32, s.wDay as i32, s.wHour as i32, s.wMinute as i32) + s.wSecond as i64 * SEC + s.wMilliseconds as i64 * SEC / 1000
    })
}
pub fn today() -> String { now().key() }

/// Días desde el 1/1/1 (calendario gregoriano).
fn days(y: i32, m: i32, d: i32) -> i64 {
    let y = (if m <= 2 { y - 1 } else { y }) as i64;
    let era = y.div_euclid(400);
    let yoe = y - era * 400;
    let doy = (153 * (if m > 2 { m - 3 } else { m + 9 }) as i64 + 2) / 5 + d as i64 - 1;
    era * 146_097 + yoe * 365 + yoe / 4 - yoe / 100 + doy - 306
}
pub fn month_len(y: i32, m: i32) -> i32 { match m { 2 if y % 4 == 0 && (y % 100 != 0 || y % 400 == 0) => 29, 2 => 28, 4 | 6 | 9 | 11 => 30, _ => 31 } }

impl std::ops::Add<i64> for Time { type Output = Time; fn add(self, n: i64) -> Time { Time(self.0 + n) } }
impl std::ops::Sub<i64> for Time { type Output = Time; fn sub(self, n: i64) -> Time { Time(self.0 - n) } }
impl std::ops::Sub for Time { type Output = i64; fn sub(self, n: Time) -> i64 { self.0 - n.0 } }

impl Time {
    pub fn new(y: i32, mo: i32, d: i32, h: i32, mi: i32) -> Time { Time(days(y, mo, d) * DAY + h as i64 * HOUR + mi as i64 * MIN) }
    /// Solo si la fecha existe.
    pub fn valid(y: i32, mo: i32, d: i32, h: i32, mi: i32, s: i32) -> Option<Time> {
        ((1..=9999).contains(&y) && (1..=12).contains(&mo) && (1..=month_len(y, mo)).contains(&d) && (0..24).contains(&h) && (0..60).contains(&mi) && (0..61).contains(&s)).then(|| Time::new(y, mo, d, h, mi) + s as i64 * SEC)
    }
    pub fn date(self) -> Time { Time(self.0.div_euclid(DAY) * DAY) }
    pub fn add_days(self, n: i64) -> Time { self + n * DAY }
    pub fn add_min(self, n: f64) -> Time { self + (n * MIN as f64).round() as i64 }
    pub fn ymd(self) -> (i32, i32, i32) {
        let z = self.0.div_euclid(DAY) + 306;
        let era = z.div_euclid(146_097);
        let doe = z - era * 146_097;
        let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
        let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        let mp = (5 * doy + 2) / 153;
        let m = if mp < 10 { mp + 3 } else { mp - 9 };
        ((yoe + era * 400 + (m <= 2) as i64) as i32, m as i32, (doy - (153 * mp + 2) / 5 + 1) as i32)
    }
    /// 0 = domingo.
    pub fn weekday(self) -> i32 { (self.0.div_euclid(DAY) + 1).rem_euclid(7) as i32 }
    pub fn monday(self) -> Time { self.date().add_days(-((self.weekday() as i64 + 6) % 7)) }
    pub fn time_of_day(self) -> i64 { self.0.rem_euclid(DAY) }
    pub fn hour(self) -> i32 { (self.time_of_day() / HOUR) as i32 }
    pub fn minute(self) -> i32 { (self.time_of_day() / MIN % 60) as i32 }
    pub fn hm(self) -> String { format!("{:02}:{:02}", self.hour(), self.minute()) }
    /// "2026-12-29"
    pub fn key(self) -> String { let (y, m, d) = self.ymd(); format!("{y:04}-{m:02}-{d:02}") }
    pub fn from_key(s: &str) -> Option<Time> {
        let v: Vec<&str> = s.split('-').collect();
        if s.len() != 10 || v.len() != 3 { return None; }
        Time::valid(v[0].parse().ok()?, v[1].parse().ok()?, v[2].parse().ok()?, 0, 0, 0)
    }
    /// "2026-12-29T14:30" o solo la fecha.
    pub fn from_iso(s: &str) -> Option<Time> { let (d, t) = s.split_once('T').unwrap_or((s, "00:00")); Some(Time::from_key(d)? + clock(t)?) }

    pub fn to_local(self) -> Time {
        unsafe {
            let (u, mut l) = (self.sys(), SYSTEMTIME::default());
            if SystemTimeToTzSpecificLocalTimeEx(None, &u, &mut l).is_err() { return self; }
            Time::from_sys(&l).unwrap_or(self)
        }
    }
    /// Cuánto se aparta la hora local de la UTC en ese momento (UTC).
    pub fn local_offset(self) -> i64 { self.to_local() - self }
    fn sys(self) -> SYSTEMTIME {
        let v = (self.0 - FT).max(0) as u64;
        let mut s = SYSTEMTIME::default();
        unsafe { let _ = FileTimeToSystemTime(&FILETIME { dwLowDateTime: v as u32, dwHighDateTime: (v >> 32) as u32 }, &mut s); }
        s
    }
    fn from_sys(s: &SYSTEMTIME) -> Option<Time> { Time::valid(s.wYear as i32, s.wMonth as i32, s.wDay as i32, s.wHour as i32, s.wMinute as i32, s.wSecond as i32) }
}

/// "18:30" como tiempo desde la medianoche.
pub fn clock(s: &str) -> Option<i64> {
    let (h, m) = s.split_once(':')?;
    let (h, m): (i64, i64) = (h.parse().ok()?, m.get(..2)?.parse().ok()?);
    ((0..24).contains(&h) && (0..60).contains(&m)).then_some(h * HOUR + m * MIN)
}
pub fn mins(t: i64) -> f64 { t as f64 / MIN as f64 }
pub fn secs(t: i64) -> f64 { t as f64 / SEC as f64 }

#[test]
fn fechas() {
    assert_eq!(Time::new(1970, 1, 1, 0, 0).0, 621_355_968_000_000_000); // el valor que da .NET
    assert_eq!(Time::new(2026, 12, 29, 10, 5).weekday(), 2);
    let mut t = Time::new(1999, 12, 30, 0, 0);
    for _ in 0..12000 { let (y, m, d) = t.ymd(); assert_eq!(Time::new(y, m, d, 0, 0), t); assert_eq!(Time::from_key(&t.key()), Some(t)); t = t.add_days(1); }
    assert_eq!(Time::from_key("2026-02-29"), None);
    assert_eq!(Time::from_iso("2026-12-29T14:30").unwrap().hm(), "14:30");
}
