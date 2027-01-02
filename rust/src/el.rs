//! El conjunto de elementos de la interfaz: qué son, cómo se acomodan y cómo se pintan.
//! La pantalla se vuelve a armar entera cuando algo cambia; solo se pinta si salió distinta.
use crate::app::App;
use crate::draw::*;
use crate::lang::t;
use crate::theme::{th, C};
use std::collections::hash_map::DefaultHasher;
use std::collections::HashMap;
use std::hash::{Hash, Hasher};
use std::rc::Rc;
use windows::Foundation::Numerics::Matrix3x2;

pub use crate::view::View;
pub type Do = Rc<dyn Fn(&mut App)>;
pub type DoS = Rc<dyn Fn(&mut App, &str)>;
/// Arrastre: fracción a lo ancho y a lo alto, y si ya se soltó.
pub type Drag = Rc<dyn Fn(&mut App, f32, f32, bool)>;
pub const INF: f32 = f32::INFINITY;
const NO: f32 = f32::NAN;

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Len { Auto, Star(f32), Px(f32) }
#[derive(Clone, Copy, PartialEq, Hash)]
pub enum Al { Fill, Start, Mid, End }
/// Cómo responde un botón.
#[derive(Clone, Copy, PartialEq, Hash)]
pub enum Look { None, Solid, Bare, Tab, Plain }
/// Cuándo se ve: siempre, con el cursor en el renglón, sin él, o con el cursor en la ventana.
#[derive(Clone, Copy, PartialEq, Hash)]
pub enum Show { Always, Hover, Rest, Window }

#[derive(Clone)]
pub struct Entry { pub val: String, pub hint: String, pub max: usize, pub size: f32, pub right: f32, pub c: C, pub change: Option<DoS>, pub enter: Option<DoS>, pub esc: Option<Do>, pub blur: Option<DoS> }
pub enum K {
    Stack, Col, Row, Flow, Cols(Vec<Len>), Rows(Vec<Len>), Masonry(f32), Strip,
    Text(Txt, C), Bubble { s: String, size: f32, c: C, bounce: bool }, Icon { n: &'static str, size: f32, c: C, weight: f32 }, Art(&'static str, f32),
    Input(Box<Entry>),
    Scroll { full: f32, bar: bool },
    /// Dibujo a medida. El número cambia cuando hay que volver a pintarlo.
    Paint(u64, Rc<dyn Fn(&Pen, R, &View)>),
}
pub struct El {
    pub k: K, pub kids: Vec<El>, pub r: R, want: (f32, f32),
    m: [f32; 4], pub pad: [f32; 4], ha: Al, va: Al, w: f32, h: f32, min_w: f32, max_w: f32, max_h: f32, pub op: f32,
    bg: C, under: C, depth: f32, border: C, bw: f32, rad: f32, line: bool, line_off: bool,
    pub look: Look, pub show: Show, pub group: bool, pub on: bool, pub name: String, pub id: String, pub tip: String, pub fx: String, glide: bool, lead: bool,
    pub click: Option<Do>, pub dbl: Option<Do>, pub drag: Option<Drag>, wide: bool, col: Option<usize>, span: usize,
}

pub fn el(k: K, kids: Vec<El>) -> El {
    El { k, kids, r: R::default(), want: (0.0, 0.0), m: [0.0; 4], pad: [0.0; 4], ha: Al::Fill, va: Al::Fill, w: NO, h: NO, min_w: 0.0, max_w: INF, max_h: INF, op: 1.0, bg: C::None, under: C::None, depth: 0.0, border: C::None, bw: 0.0, rad: 0.0,
        line: false, line_off: false, look: Look::None, show: Show::Always, group: false, on: true, name: String::new(), id: String::new(), tip: String::new(), fx: String::new(), glide: false, lead: false, click: None, dbl: None, drag: None, wide: false, col: None, span: 1 }
}
pub fn stack(v: Vec<El>) -> El { el(K::Stack, v) }
pub fn col(v: Vec<El>) -> El { el(K::Col, v) }
pub fn row(v: Vec<El>) -> El { el(K::Row, v) }
pub fn flow(v: Vec<El>) -> El { el(K::Flow, v) }
pub fn strip(v: Vec<El>) -> El { el(K::Strip, v) }
pub fn masonry(v: Vec<El>) -> El { el(K::Masonry(24.0), v) }
pub fn gap() -> El { stack(vec![]) }
/// "auto * 16": ancho según contenido, lo que sobra, o fijo.
pub fn cols(spec: &str, v: Vec<El>) -> El { el(K::Cols(spec.split(' ').map(|s| match s { "auto" => Len::Auto, _ => match s.strip_suffix('*') { Some("") => Len::Star(1.0), Some(n) => Len::Star(n.parse().unwrap_or(1.0)), None => Len::Px(s.parse().unwrap_or(0.0)) } }).collect()), v) }
pub fn rows(v: Vec<(bool, El)>) -> El { let (l, e): (Vec<Len>, Vec<El>) = v.into_iter().map(|(star, e)| (if star { Len::Star(1.0) } else { Len::Auto }, e)).unzip(); el(K::Rows(l), e) }
fn txt(s: impl Into<String>, size: f32, c: C, f: impl FnOnce(&mut Txt)) -> El { let mut x = Txt { s: s.into(), size: (size * 100.0).round() as u32, fat: false, bold: false, strike: false, wrap: false, center: false }; f(&mut x); el(K::Text(x, c), vec![]).va(Al::Mid) }
pub fn text(s: impl Into<String>, size: f32, c: C) -> El { txt(s, size, c, |_| ()) }
pub fn fat(s: impl Into<String>, size: f32, c: C) -> El { txt(s, size, c, |t| t.fat = true) }
pub fn wrap(s: impl Into<String>, size: f32, c: C) -> El { txt(s, size, c, |t| t.wrap = true) }
/// Título que puede ocupar varios renglones.
pub fn big(s: impl Into<String>, size: f32, c: C) -> El { txt(s, size, c, |t| { t.fat = true; t.wrap = true; }) }
pub fn bubble(s: impl Into<String>, size: f32, c: C) -> El { el(K::Bubble { s: s.into(), size, c, bounce: false }, vec![]).ha(Al::Start) }
pub fn icon(n: &'static str, size: f32, c: C, weight: f32) -> El { el(K::Icon { n, size, c, weight }, vec![]).sz(size, size) }
pub fn art(n: &'static str, size: f32) -> El { el(K::Art(n, size), vec![]).sz(size, size).tip(wear_name(n)) }
pub fn paint(sig: u64, f: impl Fn(&Pen, R, &View) + 'static) -> El { el(K::Paint(sig, Rc::new(f)), vec![]) }
pub fn sig(v: impl Hash) -> u64 { let mut h = DefaultHasher::new(); v.hash(&mut h); h.finish() }

impl El {
    pub fn m(mut self, l: f32, t: f32, r: f32, b: f32) -> El { self.m = [l, t, r, b]; self }
    pub fn pad(mut self, l: f32, t: f32, r: f32, b: f32) -> El { self.pad = [l, t, r, b]; self }
    pub fn ha(mut self, a: Al) -> El { self.ha = a; self }
    pub fn va(mut self, a: Al) -> El { self.va = a; self }
    /// Llena el ancho, pero si tiene un máximo queda a la izquierda y no en el medio.
    pub fn left_fill(mut self) -> El { self.lead = true; self }
    pub fn left(self) -> El { self.ha(Al::Start) }
    pub fn mid(self) -> El { self.ha(Al::Mid) }
    pub fn right(self) -> El { self.ha(Al::End) }
    pub fn w(mut self, w: f32) -> El { self.w = w; self }
    pub fn h(mut self, h: f32) -> El { self.h = h; self }
    pub fn sz(self, w: f32, h: f32) -> El { self.w(w).h(h) }
    pub fn min_w(mut self, w: f32) -> El { self.min_w = w; self }
    pub fn max_w(mut self, w: f32) -> El { self.max_w = w; self }
    pub fn max_h(mut self, h: f32) -> El { self.max_h = h; self }
    pub fn op(mut self, o: f32) -> El { self.op = o; self }
    pub fn bg(mut self, c: C, rad: f32) -> El { self.bg = c; self.rad = rad; self }
    pub fn edge(mut self, c: C, w: f32) -> El { self.border = c; self.bw = w; self }
    pub fn tip(mut self, s: impl Into<String>) -> El { self.tip = s.into(); self }
    pub fn name(mut self, s: impl Into<String>) -> El { self.name = s.into(); self }
    pub fn fx(mut self, s: impl Into<String>) -> El { self.fx = s.into(); self }
    /// Si cambia de lugar en su lista, viaja desde donde estaba.
    pub fn glide(mut self, s: impl Into<String>) -> El { self.fx = s.into(); self.glide = true; self }
    pub fn on(mut self, f: impl Fn(&mut App) + 'static) -> El { self.click = Some(Rc::new(f)); self }
    pub fn dbl(mut self, f: impl Fn(&mut App) + 'static) -> El { self.dbl = Some(Rc::new(f)); self }
    pub fn drag(mut self, f: impl Fn(&mut App, f32, f32, bool) + 'static) -> El { self.drag = Some(Rc::new(f)); self }
    pub fn enabled(mut self, v: bool) -> El { self.on = v; self }
    pub fn show(mut self, s: Show) -> El { self.show = s; self }
    pub fn group(mut self) -> El { self.group = true; self }
    pub fn wide(mut self) -> El { self.wide = true; self }
    pub fn at(mut self, c: usize) -> El { self.col = Some(c); self }
    pub fn span(mut self, n: usize) -> El { self.span = n; self }
    pub fn look(mut self, l: Look) -> El { self.look = l; self }
    pub fn strike(mut self, v: bool) -> El { if let K::Text(t, _) = &mut self.k { t.strike = v; } self }
    pub fn bold(mut self, v: bool) -> El { if let K::Text(t, _) = &mut self.k { t.bold = v; } self }
    pub fn centered(mut self) -> El { if let K::Text(t, _) = &mut self.k { t.center = true; } self }
    pub fn bounce(mut self, v: bool) -> El { if let K::Bubble { bounce, .. } = &mut self.k { *bounce = v; } self }
    pub fn plus(mut self, e: El) -> El { self.kids.push(e); self }
    /// Sin la línea de arriba: es la primera de su página.
    pub fn top(mut self) -> El { self.line_off = true; self }
    pub fn wants(&self) -> (f32, f32) { self.want }

    // ---------- Medir ----------
    pub fn measure(&mut self, aw: f32, ah: f32) -> (f32, f32) {
        let (mx, my) = (self.m[0] + self.m[2], self.m[1] + self.m[3]);
        let (px, py) = (self.pad[0] + self.pad[2], self.pad[1] + self.pad[3] + self.depth + if self.line { 1.0 } else { 0.0 });
        let iw = if self.w.is_nan() { (aw - mx).min(self.max_w) } else { self.w };
        let ih = if self.h.is_nan() { (ah - my).min(self.max_h) } else { self.h };
        let (cw, ch) = self.content((iw - px).max(0.0), (ih - py).max(0.0));
        let w = if self.w.is_nan() { (cw + px).max(self.min_w).min(self.max_w).min((aw - mx).max(0.0)) } else { self.w };
        let h = if self.h.is_nan() { (ch + py).min(self.max_h) } else { self.h };
        self.want = (w + mx, h + my);
        self.want
    }
    fn lens(&self) -> &[Len] { match &self.k { K::Cols(l) | K::Rows(l) => l, _ => &[] } }
    /// Ancho de cada columna, sabiendo cuánto pide cada pieza.
    fn widths(&self, total: f32, vertical: bool) -> Vec<f32> {
        let l = self.lens();
        let mut w: Vec<f32> = l.iter().map(|x| if let Len::Px(p) = x { *p } else { 0.0 }).collect();
        for (i, k) in self.kids.iter().enumerate() {
            let c = k.col.unwrap_or(i);
            if k.span == 1 && c < l.len() && (l[c] == Len::Auto || total == INF && matches!(l[c], Len::Star(_))) { w[c] = w[c].max(if vertical { k.want.1 } else { k.want.0 }); }
        }
        if total < INF {
            let (free, sum) = ((total - w.iter().sum::<f32>()).max(0.0), l.iter().map(|x| if let Len::Star(s) = x { *s } else { 0.0 }).sum::<f32>());
            for (i, x) in l.iter().enumerate() { if let Len::Star(s) = x { w[i] = free * s / sum; } }
        }
        w
    }
    fn grid(&mut self, aw: f32, ah: f32, vertical: bool) -> (f32, f32) {
        let l = self.lens().to_vec();
        let total = if vertical { ah } else { aw };
        let star = |k: &El, i: usize| (k.col.unwrap_or(i)..k.col.unwrap_or(i) + k.span).any(|c| matches!(l.get(c), Some(Len::Star(_)) | Some(Len::Px(_)))) && total < INF;
        for (i, k) in self.kids.iter_mut().enumerate() { if !star(k, i) { if vertical { k.measure(aw, INF); } else { k.measure(INF, ah); } } }
        let w = self.widths(total, vertical);
        for (i, k) in self.kids.iter_mut().enumerate() { if star(k, i) { let c = k.col.unwrap_or(i); let s: f32 = w[c..(c + k.span).min(w.len())].iter().sum(); if vertical { k.measure(aw, s); } else { k.measure(s, ah); } } }
        // Lo que de verdad ocupa: una columna elástica no pide más que su contenido.
        let mut need: Vec<f32> = l.iter().map(|x| if let Len::Px(p) = x { *p } else { 0.0 }).collect();
        for (i, k) in self.kids.iter().enumerate() { let c = k.col.unwrap_or(i); if k.span == 1 && c < need.len() && !matches!(l[c], Len::Px(_)) { need[c] = need[c].max(if vertical { k.want.1 } else { k.want.0 }); } }
        let (along, cross) = (need.iter().sum(), self.kids.iter().map(|k| if vertical { k.want.0 } else { k.want.1 }).fold(0.0, f32::max));
        if vertical { (cross, along) } else { (along, cross) }
    }
    fn content(&mut self, aw: f32, ah: f32) -> (f32, f32) {
        let max_h = self.max_h;
        match &mut self.k {
            K::Cols(_) => return self.grid(aw, ah, false),
            K::Rows(_) => return self.grid(aw, ah, true),
            K::Masonry(g) => { let g = *g; return self.masonry_(0.0, 0.0, if aw == INF { 280.0 } else { aw }, g, false); }
            K::Strip => return self.strip_(0.0, 0.0, if aw == INF { 300.0 } else { aw }, false),
            K::Text(t, _) => { let l = crate::draw::text(t, if t.wrap && aw < INF { aw.max(1.0) } else { 1e5 }, if t.wrap && max_h < INF { max_h } else { 1e5 }); return (if t.wrap { l.w + 0.5 } else { l.w }, l.h); }
            K::Bubble { s, size, .. } => return (spread(s, *size).1, *size * 1.18),
            K::Input(e) => return (if aw == INF { 120.0 } else { aw }, e.size * 1.5),
            K::Scroll { full, bar } => {
                let k = &mut self.kids[0];
                let mut h = k.measure(aw, INF).1;
                *bar = h > ah + 0.5;
                if *bar { h = k.measure(aw - 10.0, INF).1; }
                *full = h;
                return (if aw == INF { k.want.0 } else { aw }, h.min(ah));
            }
            _ => {}
        }
        let (mut w, mut h) = (0f32, 0f32);
        match self.k {
            K::Col => for k in &mut self.kids { let s = k.measure(aw, INF); w = w.max(s.0); h += s.1; },
            K::Row => for k in &mut self.kids { let s = k.measure(INF, ah); w += s.0; h = h.max(s.1); },
            K::Flow => {
                let (mut x, mut line) = (0f32, 0f32);
                for k in &mut self.kids { let s = k.measure(aw, INF); if x > 0.0 && x + s.0 > aw + 0.01 { h += line; x = 0.0; line = 0.0; } x += s.0; line = line.max(s.1); w = w.max(x); }
                h += line;
            }
            _ => for k in &mut self.kids { let s = k.measure(aw, ah); w = w.max(s.0); h = h.max(s.1); },
        }
        (w, h)
    }
    /// En tantas columnas como entren; cada pieza va a la más corta. Las anchas ocupan todo el renglón.
    fn masonry_(&mut self, x0: f32, y0: f32, w: f32, gap: f32, place: bool) -> (f32, f32) {
        let n = (((w + gap) / (280.0 + gap)) as i32).clamp(1, 4) as usize;
        let cw = (w - gap * (n as f32 - 1.0)) / n as f32;
        let mut h = vec![0f32; n];
        let top = |h: &[f32]| h.iter().copied().fold(0.0, f32::max);
        for k in &mut self.kids {
            let wide = n == 1 || k.wide;
            if !place { k.measure(if wide { w } else { cw }, INF); }
            if wide {
                let y = top(&h);
                if place { k.line_off |= y < 1.0; k.arrange(R::new(x0, y0 + y, w, k.want.1)); }
                h.fill(y + k.want.1);
                continue;
            }
            let mut i = 0;
            for j in 1..n { if h[j] < h[i] - 0.5 { i = j; } }
            if place { k.line_off |= h[i] < 1.0; k.arrange(R::new(x0 + i as f32 * (cw + gap), y0 + h[i], cw, k.want.1)); }
            h[i] += k.want.1;
        }
        (w, top(&h))
    }
    /// En fila, bajando de renglón cuando no entran y estiradas para llenar el ancho.
    fn strip_(&mut self, x0: f32, y0: f32, w: f32, place: bool) -> (f32, f32) {
        const GAP: f32 = 16.0;
        let (mut y, mut i) = (0.0, 0);
        while i < self.kids.len() {
            let (mut j, mut sum) = (i + 1, self.kids[i].min_w);
            while j < self.kids.len() && sum + GAP * (j - i) as f32 + self.kids[j].min_w <= w { sum += self.kids[j].min_w; j += 1; }
            let k = (w - GAP * (j - i - 1) as f32) / sum.max(1.0);
            let line = &mut self.kids[i..j];
            if !place { for c in line.iter_mut() { let m = c.min_w; c.measure(m.max(m * k), INF); } }
            let h = line.iter().map(|c| c.want.1).fold(0.0, f32::max);
            if place { let mut x = x0; for c in line { let cw = c.min_w * k; c.arrange(R::new(x, y0 + y, cw, h)); x += cw + GAP; } }
            y += h + 10.0;
            i = j;
        }
        (w, (y - 10.0f32).max(0.0))
    }

    // ---------- Ubicar ----------
    pub fn arrange(&mut self, s: R) {
        let fit = |al: Al, at: f32, avail: f32, set: f32, want: f32, min: f32, max: f32| -> (f32, f32) {
            let size = if !set.is_nan() { set } else if al == Al::Fill { avail.min(max).max(min) } else { want };
            let free = (avail - size).max(0.0);
            (at + match al { Al::Start => 0.0, Al::End => free, _ => free / 2.0 }, size)
        };
        let (mx, my) = (self.m[0] + self.m[2], self.m[1] + self.m[3]);
        let (x, w) = fit(self.ha, s.x + self.m[0], s.w - mx, self.w, self.want.0 - mx, self.min_w, self.max_w);
        let x = if self.lead { s.x + self.m[0] } else { x };
        let (y, h) = fit(self.va, s.y + self.m[1], s.h - my, self.h, self.want.1 - my, 0.0, self.max_h);
        self.r = R::new(x, y, w, h);
        let line = if self.line { 1.0 } else { 0.0 };
        let i = R::new(x + self.pad[0], y + self.pad[1] + line, (w - self.pad[0] - self.pad[2]).max(0.0), (h - self.pad[1] - self.pad[3] - self.depth - line).max(0.0));
        match &self.k {
            K::Cols(l) => { let (w, n) = (self.widths(i.w, false), l.len()); for (j, k) in self.kids.iter_mut().enumerate() { let c = k.col.unwrap_or(j).min(n - 1); let x: f32 = w[..c].iter().sum(); k.arrange(R::new(i.x + x, i.y, w[c..(c + k.span).min(n)].iter().sum(), i.h)); } }
            K::Rows(_) => { let h = self.widths(i.h, true); let mut y = i.y; for (j, k) in self.kids.iter_mut().enumerate() { k.arrange(R::new(i.x, y, i.w, h[j])); y += h[j]; } }
            K::Masonry(g) => { let g = *g; self.masonry_(i.x, i.y, i.w, g, true); }
            K::Strip => { self.strip_(i.x, i.y, i.w, true); }
            K::Col => { let mut y = i.y; for k in &mut self.kids { let h = k.want.1; k.arrange(R::new(i.x, y, i.w, h)); y += h; } }
            K::Row => { let mut x = i.x; for k in &mut self.kids { let w = k.want.0; k.arrange(R::new(x, i.y, w, i.h)); x += w; } }
            K::Flow => {
                let (mut a, mut y) = (0, i.y);
                while a < self.kids.len() {
                    let (mut b, mut x) = (a + 1, self.kids[a].want.0);
                    while b < self.kids.len() && x + self.kids[b].want.0 <= i.w + 0.6 { x += self.kids[b].want.0; b += 1; }
                    let h = self.kids[a..b].iter().map(|k| k.want.1).fold(0.0, f32::max);
                    let mut x = i.x;
                    for k in &mut self.kids[a..b] { let w = k.want.0; k.arrange(R::new(x, y, w, h)); x += w; }
                    y += h;
                    a = b;
                }
            }
            K::Scroll { full, bar } => { let (full, bar) = (*full, *bar); self.kids[0].arrange(R::new(i.x, i.y, if bar { i.w - 10.0 } else { i.w }, full.max(i.h))); }
            _ => for k in &mut self.kids { k.arrange(i); },
        }
    }
    pub fn shift(&mut self, dy: f32) { self.r.y += dy; for k in &mut self.kids { k.shift(dy); } }

    /// Da a cada pieza un nombre único, aplica el desplazamiento de las listas y resume cómo quedó todo.
    pub fn finish(&mut self, v: &mut Finish, parent_y: f32) {
        if self.click.is_some() || self.drag.is_some() || matches!(self.k, K::Input(_)) { let n = v.seen.entry(self.name.clone()).or_insert(0); self.id = if *n == 0 { self.name.clone() } else { format!("{}#{n}", self.name) }; *n += 1; }
        else if self.group { self.id = format!("g:{}", self.fx); }
        if self.glide { v.places.insert(self.fx.clone(), self.r.y - parent_y); }
        if let K::Scroll { full, .. } = self.k {
            let max = (full - self.r.h).max(0.0);
            let at = v.scrolls.entry(self.name.clone()).or_insert(0.0);
            *at = at.clamp(0.0, max);
            let dy = -(*at * v.k).round() / v.k;
            self.kids[0].shift(dy);
        }
        let h = &mut v.h;
        for x in [self.r.x, self.r.y, self.r.w, self.r.h, self.op, self.rad, self.bw] { x.to_bits().hash(h); }
        (self.bg, self.under, self.border, self.look, self.show, self.on, self.line && !self.line_off, &self.fx, &self.name).hash(h);
        match &self.k {
            K::Text(t, c) => (t, c).hash(h), K::Bubble { s, c, .. } => (s, c).hash(h), K::Icon { n, c, weight, .. } => (n, c, weight.to_bits()).hash(h), K::Art(n, _) => n.hash(h), K::Paint(s, _) => s.hash(h),
            K::Input(e) => { (&e.hint, e.c).hash(h); v.inputs.push((self.id.clone(), e.val.clone())); }
            _ => {}
        }
        if let K::Bubble { s, bounce, .. } = &self.k { if !self.fx.is_empty() { v.bubbles.push((self.fx.clone(), s.clone(), *bounce)); } }
        let y = self.r.y;
        for k in &mut self.kids { k.finish(v, y); }
    }

    // ---------- Buscar ----------
    pub fn live(&self) -> bool { self.click.is_some() || self.dbl.is_some() || self.drag.is_some() || matches!(self.k, K::Input(_)) }
    /// Lo que responde en ese punto, lo de más arriba primero.
    pub fn hit(&self, x: f32, y: f32) -> Option<&El> {
        if matches!(self.k, K::Scroll { .. }) && !self.r.has(x, y) { return None; }
        self.kids.iter().rev().find_map(|k| k.hit(x, y)).or_else(|| (self.live() && self.r.has(x, y)).then_some(self))
    }
    pub fn group_at(&self, x: f32, y: f32) -> Option<&str> {
        if matches!(self.k, K::Scroll { .. }) && !self.r.has(x, y) { return None; }
        self.kids.iter().find_map(|k| k.group_at(x, y)).or_else(|| (self.group && self.r.has(x, y)).then_some(&self.id))
    }
    pub fn tip_at(&self, x: f32, y: f32) -> Option<String> {
        if matches!(self.k, K::Scroll { .. }) && !self.r.has(x, y) || self.op < 0.05 { return None; }
        if let Some(t) = self.kids.iter().rev().find_map(|k| k.tip_at(x, y)) { return Some(t); }
        if !self.r.has(x, y) { return None; }
        if !self.tip.is_empty() { return Some(self.tip.clone()); }
        // Un texto cortado se puede leer entero.
        if let K::Text(t, _) = &self.k { if !t.wrap && crate::draw::text(t, 1e5, 1e5).w > self.r.w + 0.6 { return Some(t.s.clone()); } }
        None
    }
    pub fn find(&self, f: &dyn Fn(&El) -> bool) -> Option<&El> { if f(self) { Some(self) } else { self.kids.iter().find_map(|k| k.find(f)) } }
    pub fn each<'a>(&'a self, f: &mut dyn FnMut(&'a El)) { f(self); for k in &self.kids { k.each(f); } }
    /// La lista con desplazamiento que lo contiene.
    pub fn scroll_of(&self, f: &dyn Fn(&El) -> bool) -> Option<(&El, R)> {
        for k in &self.kids { if let Some(x) = k.scroll_of(f) { return Some(x); } }
        if matches!(self.k, K::Scroll { .. }) { self.find(f).map(|e| (self, e.r)) } else { None }
    }

    // ---------- Pintar ----------
    pub fn draw(&self, p: &Pen, v: &View, clip: R, over: Option<C>) {
        let f = v.anims.fx(&self.fx);
        let op = self.op * f.3 * match self.show {
            Show::Always => 1.0,
            Show::Hover => if v.grouped(self) { 1.0 } else { 0.0 },
            Show::Rest => if v.grouped(self) { 0.0 } else { 1.0 },
            Show::Window => v.anims.to("window", if v.inside() { 1.0 } else { 0.0 }, 130.0),
        };
        if op <= 0.004 || self.r.h <= 0.0 && self.kids.is_empty() { return; }
        // Fuera de la parte visible de una lista no hace falta.
        if f.0 == 1.0 && f.1 == 0.0 && f.2 == 0.0 && (self.r.y > clip.bottom() + 8.0 || self.r.bottom() < clip.y - 8.0) { return; }
        let (cx, cy) = self.r.mid();
        let hot = self.on && !self.id.is_empty() && v.hover == self.id;
        let down = self.on && !self.id.is_empty() && v.press == self.id && hot;
        let (mut t, mut op) = (scale_at(f.0, cx, cy), op);
        if f.1 != 0.0 || f.2 != 0.0 { t = mul(t, Matrix3x2::translation(f.1, f.2)); }
        if !self.on && self.look == Look::Solid { op *= 0.5; }
        if self.look == Look::Plain && hot { op *= 0.8; }
        if f.0 == 1.0 && f.1 == 0.0 && f.2 == 0.0 && op == 1.0 && self.look != Look::Solid { self.draw_(p, v, clip, over, hot, down); } else {
            if self.look == Look::Solid && !self.id.is_empty() { t = mul(scale_at(1.0 - 0.02 * v.anims.to(&format!("p:{}", self.id), down as i32 as f32, if down { 50.0 } else { 150.0 }), cx, cy), t); }
            p.with(t, op, || self.draw_(p, v, clip, over, hot, down));
        }
    }
    fn draw_(&self, p: &Pen, v: &View, clip: R, over: Option<C>, hot: bool, down: bool) {
        let r = self.r;
        let face = R::new(r.x, r.y, r.w, r.h - self.depth);
        if self.depth > 0.0 { p.fill(r, self.rad, self.under, 1.0); }
        p.fill(face, self.rad, self.bg, 1.0);
        if self.line && !self.line_off { let s = p.snap(r); p.fill(R::new(s.x, s.y, s.w, (1f32 * p.k).round().max(1.0) / p.k), 0.0, C::Line, 1.0); }
        if self.bw > 0.0 { p.border(face, self.rad, self.bw, if matches!(self.k, K::Input(_)) && v.focus == self.id { C::Act } else { self.border }, if self.look == Look::Solid { 0.3 } else { 1.0 }); }
        let glow = |k: f32| v.anims.to(&format!("h:{}", self.id), if hot { k } else { 0.0 }, if hot { 100.0 } else { 160.0 });
        if self.look == Look::Bare { let a = glow(0.09); if a > 0.0 { p.fill(r, 5.0, C::Ink, a); } }
        let over = if self.look == Look::Tab && hot { Some(C::Ink) } else { over };
        let inner = || match &self.k {
            K::Text(t, c) => {
                let full = crate::draw::text(t, if t.wrap || t.center { r.w.max(1.0) } else { 1e5 }, if t.wrap && self.max_h < INF { self.max_h } else { 1e5 });
                let l = if !t.wrap && !t.center && full.w > r.w + 0.6 { crate::draw::text(t, r.w.max(1.0), 1e5) } else { full };
                p.text(&l, r.x, r.y, over.unwrap_or(*c), 1.0);
            }
            K::Bubble { s, size, c, .. } => for (i, (g, x)) in spread(s, *size).0.iter().enumerate() {
                let k = if self.fx.is_empty() { 1.0 } else { v.anims.get(&format!("b:{}:{i}", self.fx)).unwrap_or(1.0) };
                let to = Matrix3x2::translation(r.x + x, r.y);
                p.with(if k == 1.0 { to } else { mul(scale_at(k, g.w / 2.0, size * 0.6), to) }, 1.0, || p.glyph(g, *size, *c));
            },
            K::Icon { n, c, weight, .. } => p.icon(n, r, *c, *weight),
            K::Art(n, _) => p.art(n, r),
            K::Paint(_, f) => f(p, r, v),
            K::Input(e) => v.draw_input(self, e, p),
            K::Scroll { full, bar } => {
                p.clip(r, || self.kids[0].draw(p, v, r.cut(clip), over));
                if *bar {
                    let (at, len) = (v.scrolls.get(&self.name).copied().unwrap_or(0.0), (r.h * r.h / full).max(24.0));
                    p.fill(R::new(r.right() - 4.0, r.y + 2.0 + (r.h - len) * at / (full - r.h).max(1.0), 4.0, len - 4.0), 2.0, C::Hint, 0.45);
                }
            }
            _ => for k in &self.kids { k.draw(p, v, clip, over); },
        };
        let dy = if self.look == Look::Solid { v.anims.to(&format!("p:{}", self.id), down as i32 as f32, 50.0) } else { 0.0 };
        if dy > 0.0 { p.with(Matrix3x2::translation(0.0, dy), 1.0, inner); } else { inner(); }
        if self.look == Look::Solid { let a = glow(0.1); if a > 0.0 { p.fill(face, self.rad, C::Ink, a); } }
        if v.rings && !self.id.is_empty() && v.focus == self.id && self.look != Look::None {
            let (q, rad, w) = match self.look { Look::Solid => (r.grow(2.0), self.rad, 2.0), Look::Tab => (R::new(r.x - 2.0, r.y + 1.0, r.w + 4.0, r.h - 2.0), 5.0, 1.5), Look::Plain => (R::new(r.x - 6.0, r.y - 4.0, r.w + 12.0, r.h + 8.0), 6.0, 2.0), _ => (r, 5.0, 2.0) };
            p.border(q, rad, w, C::Ink, 1.0);
        }
    }
}
/// Lo que se junta al terminar de armar una pantalla.
pub struct Finish<'a> { pub h: DefaultHasher, pub seen: HashMap<String, i32>, pub scrolls: &'a mut HashMap<String, f32>, pub places: HashMap<String, f32>, pub bubbles: Vec<(String, String, bool)>, pub inputs: Vec<(String, String)>, pub k: f32 }

// ---------- Piezas con estilo ----------
/// Un bloque de contenido. Solo el fondo ("Water") y el foco en marcha ("Pink") llevan relleno; el resto va sobre la misma superficie, con una línea arriba o solo con aire.
pub fn block(kid: El, c: C, rad: f32, pad: [f32; 4], depth: f32) -> El {
    let t = th();
    let mut e = stack(vec![kid]).pad(pad[0], pad[1], pad[2], pad[3]);
    if c == C::Water || c == C::Pink { e.bg = c; e.under = if c == C::Water { C::WaterEdge } else { C::PinkEdge }; e.rad = rad * t.round; e.depth = depth * t.depth; } else { e.pad = [0.0, 12.0, 0.0, 10.0]; e.line = true; }
    e
}
pub fn card(kid: El) -> El { block(kid, C::Card, 0.0, [0.0; 4], 0.0) }
/// Sin línea, solo aire arriba y abajo.
pub fn airy(kid: El, top: f32, bottom: f32) -> El { stack(vec![kid]).pad(0.0, top, 0.0, bottom) }
pub fn edge_of(c: C) -> C { match c { C::Act => C::ActEdge, C::Yellow => C::YellowEdge, C::Pink => C::PinkEdge, C::Teal => C::TealEdge, _ => C::Line } }
/// Con color es la acción principal. Sin color ("Card"), un contorno fino de la tinta de su texto; `line` None lo saca.
pub fn btn(kid: El, c: C, line: C, rad: f32, h: f32, w: f32) -> El {
    let t = th();
    let side = if w.is_nan() { 14.0 } else { 0.0 };
    let mut e = stack(vec![kid.mid().va(Al::Mid)]).pad(side, 0.0, side, 0.0).sz(w, h).look(Look::Solid);
    e.rad = rad * t.round;
    e.depth = 4.0 * t.depth;
    if c == C::Card { e.border = line; e.bw = if line == C::None { 0.0 } else { 1.0 }; } else { e.bg = c; e.under = edge_of(c); }
    e
}
pub fn text_btn(s: impl Into<String>, c: C, ink: C, h: f32, size: f32) -> El { let s = s.into(); btn(text(s.clone(), size, ink), c, ink, 14.0, h, NO).name(s) }
/// La principal.
pub fn act_btn(s: impl Into<String>, h: f32) -> El { text_btn(s, C::Act, C::OnAct, h, 14.0) }
/// Chico, con menos aire a los lados.
pub fn plain(s: impl Into<String>, c: C, ink: C, h: f32) -> El { let mut e = text_btn(s, c, ink, h, 13.0); (e.pad[0], e.pad[2]) = (11.0, 11.0); e }
pub fn bare(kid: El, name: impl Into<String>, size: f32) -> El { let n = name.into(); stack(vec![kid.mid().va(Al::Mid)]).sz(size, size).look(Look::Bare).tip(n.clone()).name(n) }
/// Todo el contenido responde, sin dibujo propio.
pub fn area(kid: El, name: impl Into<String>) -> El { stack(vec![kid]).look(Look::Plain).name(name) }
/// Casilla para marcar.
pub fn tick(size: f32, rad: f32, done: bool, edge: C, bw: f32, mark: f32) -> El {
    let e = stack(if done { vec![icon("check", mark, C::OnEdge, 3.0)] } else { vec![] }).sz(size, size).bg(if done { C::Plan } else { C::Card }, rad * th().round);
    e.edge(if done { C::Plan } else { edge }, bw)
}
/// Barra llena en parte.
pub fn meter(part: f64, back: C, fill: C, h: f32) -> El {
    let v = part.clamp(0.0, 1.0) as f32;
    paint(sig((v.to_bits(), back, fill)), move |p, r, _| { p.fill(r, h / 2.0, back, 1.0); if v > 0.0 { p.fill(R::new(r.x, r.y, (r.w * v).max(h.min(r.w)), r.h), h / 2.0, fill, 1.0); } }).h(h).va(Al::Mid)
}
pub fn scroll(name: &str, kid: El) -> El {
    // Lo que se ve sobra 6 a cada lado y 4 arriba: así el borde no corta las casillas ni los recuadros pegados al margen.
    let mut e = el(K::Scroll { full: 0.0, bar: false }, vec![stack(vec![kid]).pad(6.0, 4.0, 6.0, 0.0)]).m(-6.0, -4.0, -6.0, 0.0);
    e.name = name.into();
    e
}
pub fn entry(name: &str, val: &str, max: usize) -> Entry { Entry { val: val.into(), hint: name.into(), max, size: 14.0, right: 10.0, c: C::Ink, change: None, enter: None, esc: None, blur: None } }
impl Entry {
    pub fn change(mut self, f: impl Fn(&mut App, &str) + 'static) -> Entry { self.change = Some(Rc::new(f)); self }
    pub fn enter(mut self, f: impl Fn(&mut App, &str) + 'static) -> Entry { self.enter = Some(Rc::new(f)); self }
    pub fn esc(mut self, f: impl Fn(&mut App) + 'static) -> Entry { self.esc = Some(Rc::new(f)); self }
    pub fn boxed(self, h: f32) -> El { let n = self.hint.clone(); el(K::Input(Box::new(self)), vec![]).bg(C::Card, 14.0 * th().round).edge(C::Hint, 1.0).h(h).name(n) }
}

pub fn toggle(label: &str, help: &str, on: bool, set: impl Fn(&mut App, bool) + 'static) -> El {
    let mut l = vec![text(label, 14.0, C::Ink)];
    if !help.is_empty() { l.push(wrap(help, 12.0, C::Soft)); }
    let key = format!("t:{label}");
    let knob = paint(sig(on), move |p, r, v| {
        let round = th().round;
        let x = v.anims.to(&key, if on { 22.0 } else { 4.0 }, 170.0);
        p.fill(r, 11.0 * round, if on { C::Act } else { C::Well }, 1.0);
        p.fill(R::new(r.x + x, r.y + 4.0, 14.0, 14.0), 7.0 * round, if on { C::OnAct } else { C::Soft }, 1.0);
    }).sz(40.0, 22.0);
    cols("* auto", vec![col(l).va(Al::Mid), bare(knob, label, 32.0).w(50.0).tip("").on(move |a| set(a, !on))]).m(0.0, 3.0, 0.0, 3.0)
}
pub fn stepper(label: &str, unit: &str, v: i32, step: i32, min: i32, max: i32, set: impl Fn(&mut App, i32) + 'static) -> El {
    let set = Rc::new(set);
    let fx = format!("s:{label}");
    let side = |n: &'static str, word: &str, d: i32| { let (set, fx) = (set.clone(), fx.clone()); bare(icon(n, 15.0, C::Ink, 2.4), format!("{word}{label}"), 32.0).on(move |a| { let to = (v + d).clamp(min, max); set(a, to); a.view().anims.bump(&fx, 1.25); }) };
    cols("* auto", vec![text(label, 14.0, C::Ink), row(vec![side("minus", t("Bajar ", "Decrease: "), -step), text(format!("{v}{unit}"), 14.0, C::Ink).centered().w(62.0).fx(fx.clone()), side("plus", t("Subir ", "Increase: "), step)])]).m(0.0, 3.0, 0.0, 3.0)
}
pub fn chips<S: AsRef<str>>(names: &[S], on: impl Fn(usize) -> bool, click: impl Fn(&mut App, usize) + 'static) -> El {
    let click = Rc::new(click);
    flow(names.iter().enumerate().map(|(i, n)| {
        let (n, sel, click) = (n.as_ref(), on(i), click.clone());
        let mut b = btn(text(n, 13.0, if sel { C::Ink } else { C::Soft }), C::Card, if sel { C::Ink } else { C::None }, 14.0, 30.0, NO);
        (b.pad[0], b.pad[2]) = (10.0, 10.0);
        if sel { b.bg = C::Sel; b.under = C::Line; }
        b.name(format!("{n}{}", if sel { t(", elegido", ", selected") } else { "" })).m(0.0, 0.0, 2.0, 4.0).on(move |a| click(a, i))
    }).collect())
}
pub fn slider(name: &str, v: f32, set: impl Fn(&mut App, f32, bool) + 'static) -> El {
    paint(sig(v.to_bits()), move |p, r, _| {
        let (y, x) = (r.y + r.h / 2.0, r.x + 7.0 + (r.w - 14.0) * v);
        p.fill(R::new(r.x, y - 2.0, r.w, 4.0), 2.0, C::Well, 1.0);
        p.fill(R::new(r.x, y - 2.0, x - r.x, 4.0), 2.0, C::Act, 1.0);
        p.fill(R::new(x - 7.0, y - 7.0, 14.0, 14.0), 7.0 * th().round, C::Act, 1.0);
    }).h(24.0).name(name).look(Look::Bare).drag(move |a, x, _, done| set(a, x, done))
}
