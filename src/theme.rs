//! Los colores salen de Windows: claro u oscuro y el de énfasis. Casi todo es la tinta con más o menos fuerza, para que el fondo se vea a través.
use std::cell::RefCell;
use std::rc::Rc;

/// Solid es el fondo cuando no puede haber nada detrás; Card, un botón; Panel, un recuadro; Well, el hueco de una barra; Now, el naranja del ícono.
#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug)]
#[repr(usize)]
pub enum C { Water, Solid, Panel, Card, Line, Well, Soft, Hint, Ink, Act, OnAct, Rest, Now, None }
pub const N: usize = C::None as usize;
pub type Rgb = [f32; 3];
pub type Pal = [Rgb; N];

pub fn rgb(n: u32) -> Rgb { [(n >> 16 & 255) as f32 / 255.0, (n >> 8 & 255) as f32 / 255.0, (n & 255) as f32 / 255.0] }
fn lum(c: Rgb) -> f32 { let f = |v: f32| if v <= 0.03928 { v / 12.92 } else { ((v + 0.055) / 1.055).powf(2.4) }; 0.2126 * f(c[0]) + 0.7152 * f(c[1]) + 0.0722 * f(c[2]) }
pub fn contrast(a: Rgb, b: Rgb) -> f32 { let (x, y) = (lum(a), lum(b)); (x.max(y) + 0.05) / (x.min(y) + 0.05) }
const BLACK: Rgb = [0.0; 3];
const WHITE: Rgb = [1.0; 3];

/// Cada color y cuánto tapa.
#[derive(Clone)]
pub struct Theme { pub light: bool, pub accent: u32, pub pal: Pal, pub al: [f32; N] }
pub fn make(light: bool, accent: u32) -> Theme {
    let (ink, act) = (if light { BLACK } else { WHITE }, rgb(accent));
    let pick = |l: u32, d: u32| rgb(if light { l } else { d });
    let full = if light { 0.9 } else { 1.0 };
    let (mut pal, mut al) = ([BLACK; N], [1.0; N]);
    for (c, v, a) in [(C::Water, if light { WHITE } else { BLACK }, if light { 0.75 } else { 0.35 }), (C::Solid, pick(0xF3F4F7, 0x202226), 1.0), (C::Panel, ink, 0.06), (C::Card, ink, 0.08), (C::Line, ink, 0.08), (C::Well, ink, 0.12),
        (C::Soft, ink, 0.62), (C::Hint, ink, 0.6), (C::Ink, ink, full), (C::Act, act, 1.0), (C::OnAct, if contrast(WHITE, act) >= 4.5 { WHITE } else { BLACK }, 1.0), (C::Rest, pick(0x0F7B0F, 0x6CCB5F), 1.0), (C::Now, pick(0xC5411D, 0xFF7A5C), 1.0)] {
        (pal[c as usize], al[c as usize]) = (v, a);
    }
    Theme { light, accent, pal, al }
}
thread_local! { static NOW: RefCell<Rc<Theme>> = RefCell::new(Rc::new(make(false, 0x60CDFF))); }
pub fn set(light: bool, accent: u32) { NOW.with(|n| *n.borrow_mut() = Rc::new(make(light, accent))); }
pub fn th() -> Rc<Theme> { NOW.with(|n| n.borrow().clone()) }
/// Toma lo que tenga Windows ahora. Dice si cambió.
pub fn follow() -> bool { let (light, accent) = base::theme::theme(base::theme::Follow::Apps); let was = th(); if (was.light, was.accent) == (light, accent) { return false; } set(light, accent); true }

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn todo_se_lee() {
        let over = |t: &Theme, c: C, b: Rgb| -> Rgb { std::array::from_fn(|i| b[i] + (t.pal[c as usize][i] - b[i]) * t.al[c as usize]) };
        for (light, accent) in [(true, 0x005FB8), (false, 0x60CDFF), (true, 0x8E562E), (false, 0xFFB900), (true, 0x107C10), (false, 0xE8A2B8)] {
            let t = make(light, accent);
            let bg = t.pal[C::Solid as usize];
            let panel = over(&t, C::Panel, bg);
            let card = over(&t, C::Card, panel);
            for (x, y, min) in [(C::Ink, card, 4.5), (C::Ink, bg, 7.0), (C::Soft, bg, 4.5), (C::Soft, panel, 4.5), (C::Hint, panel, 3.0), (C::OnAct, t.pal[C::Act as usize], 4.5), (C::Act, bg, 3.0), (C::Now, bg, 4.5), (C::Rest, panel, 3.0)] {
                let v = contrast(over(&t, x, y), y);
                assert!(v >= min, "{light} {accent:X}: {x:?} da {v}");
            }
        }
    }
}
