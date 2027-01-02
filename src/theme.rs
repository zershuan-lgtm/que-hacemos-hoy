//! Seis colores por modo; el resto (cantos, textos suaves, letras sobre color) se calcula para que siempre se lea.
use crate::data::Settings;
use crate::lang::t;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
#[repr(usize)]
pub enum C { Water, WaterEdge, Card, CardEdge, Line, Well, Sel, Soft, Hint, Ink, Pink, PinkEdge, OnPink, Yellow, YellowEdge, OnYellow, Teal, TealEdge, OnTeal, Act, ActEdge, OnAct, Plan, Now, OnEdge, White, None }
pub const N: usize = C::None as usize;
pub type Rgb = [f32; 3];
pub type Pal = [Rgb; N];

pub const ROLES: [&str; 6] = ["Water", "Card", "Ink", "Pink", "Yellow", "Teal"];
const AT: [C; 6] = [C::Water, C::Card, C::Ink, C::Pink, C::Yellow, C::Teal];
pub fn role_name(i: usize) -> &'static str { [t("Fondo", "Background"), t("Campos", "Fields"), t("Texto", "Text"), t("Principal", "Primary"), t("Destacado", "Highlight"), t("Agenda", "Calendar")][i] }
pub const PALETTES: [&str; 6] = ["Trajinera", "Sakura", "Bosque", "Lavanda", "Papel", "Propio"];
pub const SHAPES: [&str; 3] = ["Juguete", "Suave", "Recta"];
/// Nombre, letra de los títulos y su grosor, letra del texto y su grosor, letras infladas.
pub const FONTS: [(&str, &str, i32, &str, i32, bool); 5] = [
    ("Inflada", "Segoe UI", 900, "Segoe UI", 600, true), ("Minimalista", "Segoe UI", 600, "Segoe UI", 400, false), ("Fina", "Segoe UI", 300, "Segoe UI", 400, false),
    ("Técnica", "Bahnschrift", 600, "Bahnschrift", 400, false), ("A mano", "Segoe Print", 700, "Segoe Print", 400, false)];
const P: [[[u32; 6]; 2]; 5] = [
    [[0xC9EEF2, 0xFFFFFF, 0x14284B, 0xE32662, 0xFFCB2E, 0x2CCBB4], [0x13233F, 0x223A61, 0xF2F8FF, 0xE32B66, 0xFFC933, 0x27BFA9]],
    [[0xFFE1EA, 0xFFFFFF, 0x4A2138, 0xD6457F, 0xFFC2D4, 0xB9A5F0], [0x2B1626, 0x45263C, 0xFFEFF5, 0xC93E78, 0xFFB3CB, 0xA18BE6]],
    [[0xDDEBD6, 0xFCFFF8, 0x1F3A2C, 0x2F7D55, 0xF2C14E, 0xA8D08D], [0x14241C, 0x23392D, 0xEDF7EC, 0x2F8258, 0xE9B949, 0x86B56C]],
    [[0xE6E2FA, 0xFFFFFF, 0x2B2450, 0x6B54D3, 0xFFD66B, 0x9BD3F5], [0x1C1836, 0x2E2852, 0xF3F0FF, 0x7A62E6, 0xFFCF5C, 0x7DBCE8]],
    [[0xF1F0EC, 0xFFFFFF, 0x22252A, 0x30343B, 0xE9E4D6, 0xD9DDE1], [0x17181A, 0x26282B, 0xF1F1EE, 0x4A4F57, 0xD8D2C2, 0xAEB6BE]]];

pub fn rgb(n: u32) -> Rgb { [(n >> 16 & 255) as f32 / 255.0, (n >> 8 & 255) as f32 / 255.0, (n & 255) as f32 / 255.0] }
pub fn hex(c: Rgb) -> String { let b = |v: f32| (v * 255.0).round().clamp(0.0, 255.0) as u8; format!("#{:02X}{:02X}{:02X}", b(c[0]), b(c[1]), b(c[2])) }
pub fn parse(s: &str) -> Option<Rgb> { let s = s.trim().trim_start_matches('#'); if s.len() == 6 && s.bytes().all(|b| b.is_ascii_hexdigit()) { u32::from_str_radix(s, 16).ok().map(rgb) } else { None } }
/// Como la cuenta original: cada canal queda en un número entero.
pub fn blend(a: Rgb, b: Rgb, t: f32) -> Rgb { std::array::from_fn(|i| ((a[i] * 255.0 + (b[i] - a[i]) * 255.0 * t) + 0.001).floor() / 255.0) }
fn lum(c: Rgb) -> f32 { let f = |v: f32| if v <= 0.03928 { v / 12.92 } else { ((v + 0.055) / 1.055).powf(2.4) }; 0.2126 * f(c[0]) + 0.7152 * f(c[1]) + 0.0722 * f(c[2]) }
pub fn contrast(a: Rgb, b: Rgb) -> f32 { let (x, y) = (lum(a), lum(b)); (x.max(y) + 0.05) / (x.min(y) + 0.05) }
const BLACK: Rgb = [0.0; 3];
const WHITE: Rgb = [1.0; 3];
/// Letra clara u oscura, la que mejor se lea encima.
fn on(bg: Rgb, night: Rgb) -> Rgb { let w = contrast(WHITE, bg); if w >= 4.0 || w > contrast(night, bg) { WHITE } else { night } }

pub fn base(s: &Settings, dark: bool) -> [Rgb; 6] {
    let i = PALETTES.iter().position(|p| *p == s.palette).filter(|i| *i < 5).unwrap_or(0);
    let mut r = P[i][dark as usize].map(rgb);
    if s.palette == "Propio" { let m = if dark { &s.custom.dark } else { &s.custom.light }; for (i, k) in ROLES.iter().enumerate() { if let Some(c) = m.get(*k).and_then(|h| parse(h)) { r[i] = c; } } }
    r
}
pub fn to_map(b: [Rgb; 6]) -> BTreeMap<String, String> { ROLES.iter().zip(b).map(|(k, c)| (k.to_string(), hex(c))).collect() }

pub fn all(s: &Settings, dark: bool) -> Pal {
    let mut r = [BLACK; N];
    for (i, c) in base(s, dark).into_iter().enumerate() { r[AT[i] as usize] = c; }
    let g = |r: &Pal, c: C| r[c as usize];
    let (ink, card, water) = (g(&r, C::Ink), g(&r, C::Card), g(&r, C::Water));
    let mut night = base(s, false)[2];
    if contrast(night, WHITE) < 9.0 { night = blend(night, BLACK, 0.6); }
    let deep = if dark { BLACK } else { ink };
    r[C::WaterEdge as usize] = blend(water, deep, if dark { 0.55 } else { 0.27 });
    r[C::CardEdge as usize] = blend(blend(card, water, 0.6), deep, if dark { 0.45 } else { 0.17 });
    // Line separa, Sel marca lo elegido y Well es el fondo de una barra: los tres salen de la tinta.
    for (c, k) in [(C::Line, 0.16), (C::Well, 0.13), (C::Sel, 0.15)] { r[c as usize] = blend(water, ink, k); }
    for (c, k) in [(C::Soft, 0.19), (C::Hint, 0.27)] { r[c as usize] = blend(ink, water, k); }
    for (c, e, o) in [(C::Pink, C::PinkEdge, C::OnPink), (C::Yellow, C::YellowEdge, C::OnYellow), (C::Teal, C::TealEdge, C::OnTeal)] { let v = g(&r, c); r[e as usize] = blend(v, BLACK, 0.32); r[o as usize] = on(v, night); }
    // Act es la acción principal, Plan lo agendado y Now el momento actual. Siempre se distinguen del fondo.
    let seen = |c: Rgb| contrast(c, water) >= 2.6;
    let (pink, yellow, teal, te) = (g(&r, C::Pink), g(&r, C::Yellow), g(&r, C::Teal), g(&r, C::TealEdge));
    let mut act = if seen(yellow) { yellow } else if seen(pink) { pink } else { ink };
    while contrast(act, on(act, night)) < 4.5 { act = blend(act, BLACK, 0.04); }
    r[C::Act as usize] = act;
    r[C::ActEdge as usize] = blend(act, BLACK, 0.32);
    r[C::OnAct as usize] = on(act, night);
    let plan = if seen(teal) { teal } else if seen(te) { te } else { blend(te, ink, 0.45) };
    r[C::Plan as usize] = plan;
    r[C::Now as usize] = if s.palette == "Papel" { rgb(if dark { 0xE8694A } else { 0xC0412A }) } else if seen(pink) { pink } else { act };
    r[C::OnEdge as usize] = on(plan, night);
    r[C::White as usize] = WHITE;
    r
}

/// Cómo se ve todo: colores, cuánto canto (`depth`) y cuánta curva (`round`), y las dos letras.
#[derive(Clone)]
pub struct Theme { pub pal: Pal, pub depth: f32, pub round: f32, pub fat: (String, i32), pub body: (String, i32), pub puff: bool }
thread_local! { static NOW: RefCell<Rc<Theme>> = RefCell::new(Rc::new(make(&Settings::default()))); }
fn make(s: &Settings) -> Theme {
    let (fat, body, puff) = FONTS.iter().find(|f| f.0 == s.font).map(|f| ((f.1.to_string(), f.2), (f.3.to_string(), f.4), f.5)).unwrap_or_else(|| ((s.font.clone(), 700), (s.font.clone(), 400), false));
    Theme { pal: all(s, s.dark), depth: if s.shape == "Juguete" { 1.0 } else { 0.0 }, round: if s.shape == "Recta" { 0.3 } else { 1.0 }, fat, body, puff }
}
pub fn apply(s: &Settings) { NOW.with(|n| *n.borrow_mut() = Rc::new(make(s))); }
pub fn th() -> Rc<Theme> { NOW.with(|n| n.borrow().clone()) }

pub fn from_hsv(h: f32, s: f32, v: f32) -> Rgb { let f = |n: f32| { let k = (n + h / 60.0) % 6.0; v - v * s * k.min(4.0 - k).clamp(0.0, 1.0) }; [f(5.0), f(3.0), f(1.0)] }
pub fn to_hsv(c: Rgb) -> (f32, f32, f32) {
    let [r, g, b] = c;
    let m = r.max(g).max(b);
    let d = m - r.min(g).min(b);
    (if d == 0.0 { 0.0 } else if m == r { 60.0 * (((g - b) / d + 6.0) % 6.0) } else if m == g { 60.0 * ((b - r) / d + 2.0) } else { 60.0 * ((r - g) / d + 4.0) }, if m == 0.0 { 0.0 } else { d / m }, m)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn todo_se_lee() {
        for p in PALETTES { for dark in [false, true] {
            let a = all(&Settings { palette: p.into(), ..Default::default() }, dark);
            let c = |x: C, y: C| contrast(a[x as usize], a[y as usize]);
            for (x, y, min) in [(C::Ink, C::Card, 4.5), (C::Ink, C::Water, 4.5), (C::Soft, C::Card, 4.5), (C::Hint, C::Card, 4.5), (C::OnPink, C::Pink, 4.0), (C::OnYellow, C::Yellow, 4.5), (C::OnTeal, C::Teal, 4.5),
                (C::Soft, C::Water, 4.5), (C::Hint, C::Water, 4.5), (C::OnAct, C::Act, 4.5), (C::Ink, C::Sel, 4.5), (C::Act, C::Water, 2.55), (C::Plan, C::Water, 2.55), (C::Now, C::Water, 2.55)] {
                assert!(c(x, y) >= min, "{p} {dark}: {x:?} sobre {y:?} da {}", c(x, y));
            }
        } }
        for h in [0xE32662, 0x2CCBB4, 0x22252A, 0xFFFFFF] { let (a, b, c) = to_hsv(rgb(h)); assert_eq!(hex(from_hsv(a, b, c)), hex(rgb(h))); }
    }
}
