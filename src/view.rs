//! Una pantalla armada: dónde quedó cada pieza, qué tiene el cursor y el teclado, y las animaciones.
use crate::app::App;
use crate::draw::*;
use crate::el::*;
use crate::theme::{th, Pal, C, N};
use std::cell::{Cell, RefCell};
use std::collections::hash_map::DefaultHasher;
use std::collections::HashMap;
use std::hash::Hasher;
use std::time::Instant;
use windows::Foundation::Numerics::Matrix3x2;
use windows::Win32::Foundation::{BOOL, HWND};
use windows::Win32::Graphics::DirectWrite::*;
use windows::Win32::UI::Input::KeyboardAndMouse::*;

// ---------- Animaciones ----------
#[derive(Clone, Copy)]
pub enum Ease { Line, Out, Back }
#[derive(Clone, Copy)]
struct Move { from: f32, to: f32, at: Instant, ms: f32, ease: Ease }
impl Move {
    fn part(&self) -> f32 { (self.at.elapsed().as_secs_f32() * 1000.0 / self.ms.max(1.0)).min(1.0) }
    fn now(&self) -> f32 {
        let t = self.part();
        let u = 1.0 - t;
        let e = match self.ease { Ease::Line => t, Ease::Out => 1.0 - u * u * u, Ease::Back => 1.0 - (u * u * u - u * 0.45 * (u * std::f32::consts::PI).sin()) };
        self.from + (self.to - self.from) * e
    }
}
#[derive(Default)]
pub struct Anims { m: RefCell<HashMap<String, Move>>, /** Lo que sigue a un valor guarda el último. */ last: RefCell<HashMap<String, f32>>, pub still: bool }
impl Anims {
    pub fn go(&self, k: impl Into<String>, from: f32, to: f32, ms: f32, ease: Ease) { if !self.still { self.m.borrow_mut().insert(k.into(), Move { from, to, at: Instant::now(), ms, ease }); } }
    pub fn get(&self, k: &str) -> Option<f32> { self.m.borrow().get(k).map(Move::now) }
    /// El valor de ahora, yendo de a poco hacia el que se pide.
    pub fn to(&self, k: &str, v: f32, ms: f32) -> f32 {
        let was = self.last.borrow().get(k).copied();
        if was != Some(v) {
            if let Some(w) = was { let from = self.get(k).unwrap_or(w); self.go(k, from, v, ms, Ease::Out); }
            self.last.borrow_mut().insert(k.into(), v);
        }
        self.get(k).unwrap_or(v)
    }
    pub fn forget(&self, k: &str) { self.last.borrow_mut().remove(k); self.m.borrow_mut().remove(k); }
    /// Escala, corrimiento y opacidad de una pieza.
    pub fn fx(&self, k: &str) -> (f32, f32, f32, f32) {
        if k.is_empty() || self.m.borrow().is_empty() { return (1.0, 0.0, 0.0, 1.0); }
        let g = |p: &str, d: f32| self.get(&format!("{p}:{k}")).unwrap_or(d);
        (g("k", 1.0), g("x", 0.0), g("y", 0.0), g("o", 1.0))
    }
    /// Aparece creciendo apenas.
    pub fn pop(&self, k: &str, from: f32) { self.go(format!("k:{k}"), from.max(0.86), 1.0, 230.0, Ease::Back); self.go(format!("o:{k}"), 0.0, 1.0, 120.0, Ease::Line); }
    /// Latido en el lugar.
    pub fn bump(&self, k: &str, by: f32) { self.go(format!("k:{k}"), 1.0 + (by - 1.0) * 0.6, 1.0, 280.0, Ease::Back); }
    pub fn slide(&self, k: &str, dx: f32, dy: f32) {
        if dx != 0.0 { self.go(format!("x:{k}"), dx.clamp(-26.0, 26.0), 0.0, 210.0, Ease::Out); }
        if dy != 0.0 { self.go(format!("y:{k}"), dy.clamp(-14.0, 14.0), 0.0, 210.0, Ease::Out); }
        self.go(format!("o:{k}"), 0.0, 1.0, 150.0, Ease::Line);
    }
    pub fn glide(&self, k: &str, dy: f32) { self.go(format!("y:{k}"), dy, 0.0, 260.0, Ease::Out); }
    /// Saca lo terminado y dice si queda algo en marcha.
    fn alive(&self) -> bool { let mut m = self.m.borrow_mut(); m.retain(|_, x| x.part() < 1.0); !m.is_empty() }
}

// ---------- Cajas de texto ----------
#[derive(Default, Clone)]
pub struct Field { t: Vec<u16>, at: usize, from: usize, x: Cell<f32>, undo: Vec<(Vec<u16>, usize)> }
impl Field {
    pub fn new(s: &str) -> Field { let t: Vec<u16> = s.encode_utf16().collect(); Field { at: t.len(), from: t.len(), t, ..Default::default() } }
    pub fn text(&self) -> String { String::from_utf16_lossy(&self.t) }
    fn sel(&self) -> (usize, usize) { (self.at.min(self.from), self.at.max(self.from)) }
    fn put(&mut self, s: &str, max: usize) {
        let (a, b) = self.sel();
        let mut u: Vec<u16> = s.chars().filter(|c| !c.is_control()).collect::<String>().encode_utf16().collect();
        u.truncate((max + b - a).saturating_sub(self.t.len()));
        if u.last().is_some_and(|c| (0xD800..0xDC00).contains(c)) { u.pop(); }
        if u.is_empty() && a == b { return; }
        if self.undo.len() > 60 { self.undo.remove(0); }
        self.undo.push((self.t.clone(), self.at));
        let n = u.len();
        self.t.splice(a..b, u);
        (self.at, self.from) = (a + n, a + n);
    }
    /// Un paso a la izquierda o a la derecha, sin partir un emoji; `word` salta la palabra.
    fn step(&self, back: bool, word: bool) -> usize {
        let low = |i: usize| self.t.get(i).is_some_and(|c| (0xDC00..0xE000).contains(c));
        let blank = |i: usize| self.t.get(i).is_none_or(|c| *c == 32);
        let mut i = self.at;
        if back {
            if word { while i > 0 && blank(i - 1) { i -= 1; } while i > 0 && !blank(i - 1) { i -= 1; } } else if i > 0 { i -= 1; if i > 0 && low(i) { i -= 1; } }
        } else if word { while i < self.t.len() && !blank(i) { i += 1; } while i < self.t.len() && blank(i) { i += 1; } } else if i < self.t.len() { i += 1; if low(i) { i += 1; } }
        i
    }
    fn laid(&self, size: f32) -> Laid { crate::draw::text(&Txt { s: self.text(), size: (size * 100.0) as u32, fat: false, bold: false, strike: false, wrap: false, center: false }, 1e5, 1e5) }
    fn x_of(&self, l: &Laid, i: usize) -> f32 { let (mut x, mut y, mut m) = (0.0, 0.0, DWRITE_HIT_TEST_METRICS::default()); unsafe { let _ = l.l.HitTestTextPosition(i as u32, false, &mut x, &mut y, &mut m); } x }
    fn at_x(&self, l: &Laid, x: f32) -> usize { let (mut a, mut b, mut m) = (BOOL(0), BOOL(0), DWRITE_HIT_TEST_METRICS::default()); unsafe { let _ = l.l.HitTestPoint(x, 1.0, &mut a, &mut b, &mut m); } ((m.textPosition + if a.as_bool() { m.length } else { 0 }) as usize).min(self.t.len()) }
}

/// Papelitos.
struct Bit { x: f32, y: f32, vx: f32, vy: f32, r: f32, vr: f32, life: f32, s: f32, round: bool, c: C }
/// Lo que hay que hacer en respuesta a un toque o una tecla.
pub type Call = Box<dyn FnOnce(&mut App)>;

pub struct View {
    pub root: Option<El>, pub w: f32, pub h: f32, pub k: f32, pub hwnd: HWND,
    pub scrolls: HashMap<String, f32>, pub fields: HashMap<String, Field>, pub anims: Anims,
    mouse: Option<(f32, f32)>, pub hover: String, group: String, pub press: String, pub focus: String, pub rings: bool, /** Puntos recién ganados. */ pub fly: i32,
    /// Dónde está lo último que se apretó.
    pub hot: R,
    places: HashMap<String, f32>, bubbles: HashMap<String, String>, sig: u64, reveal: Option<(String, bool)>, pulling: bool,
    bits: RefCell<Vec<Bit>>, last: Cell<Option<Instant>>, blink: Instant, pub dirty: bool,
    /// El cambio entre claro y oscuro: la imagen anterior se va abriendo en círculo.
    flip: Option<(Vec<u32>, f32, f32, Instant)>,
}
impl Default for View {
    fn default() -> View {
        View { root: None, w: 0.0, h: 0.0, k: 1.0, hwnd: HWND::default(), scrolls: HashMap::new(), fields: HashMap::new(), anims: Anims::default(), mouse: None, hover: String::new(), group: String::new(), press: String::new(), focus: String::new(), rings: false, fly: 0, hot: R::default(),
            places: HashMap::new(), bubbles: HashMap::new(), sig: 0, reveal: None, pulling: false, bits: RefCell::new(vec![]), last: Cell::new(None), blink: Instant::now(), dirty: true, flip: None }
    }
}
impl View {
    /// Recibe la pantalla recién armada. Marca si hay que pintar.
    pub fn set(&mut self, mut e: El, w: f32, h: f32) {
        e.measure(w, h);
        e.arrange(R::new(0.0, 0.0, w, h));
        let mut f = Finish { h: DefaultHasher::new(), seen: HashMap::new(), scrolls: &mut self.scrolls, places: HashMap::new(), bubbles: vec![], inputs: vec![], k: self.k };
        e.finish(&mut f, 0.0);
        let (s, places, bubbles, inputs) = (f.h.finish(), f.places, f.bubbles, f.inputs);
        for (k, y) in &places { if let Some(was) = self.places.get(k) { let d = was - y; if d.abs() > 1.0 && d.abs() < 900.0 && (self.w, self.h) == (w, h) { self.anims.glide(k, d); } } }
        self.places = places;
        for (k, s, bounce) in bubbles {
            let was = self.bubbles.insert(k.clone(), s.clone()).unwrap_or_default();
            if bounce && was.chars().count() == s.chars().count() { for (i, (a, b)) in was.chars().zip(s.chars()).enumerate() { if a != b { self.anims.go(format!("b:{k}:{i}"), if th().puff { 1.18 } else { 1.07 }, 1.0, 280.0, Ease::Back); } } }
        }
        self.fields.retain(|k, _| inputs.iter().any(|i| i.0 == *k));
        for (k, v) in inputs { self.fields.entry(k).or_insert_with(|| Field::new(&v)); }
        self.root = Some(e);
        (self.w, self.h) = (w, h);
        if s != self.sig { self.sig = s; self.dirty = true; }
        if let Some((k, top)) = self.reveal.take() { self.reveal_now(&k, top); }
        self.point();
    }
    fn reveal_now(&mut self, k: &str, top: bool) {
        let Some(root) = &mut self.root else { return };
        let Some((name, view, r)) = root.scroll_of(&|e| e.id == k || e.fx == k).map(|(s, r)| (s.name.clone(), s.r, r)) else { return };
        let d = if top || r.y < view.y { r.y - view.y - if top { 2.0 } else { 6.0 } } else if r.bottom() > view.bottom() { r.bottom() - view.bottom() + 6.0 } else { return };
        self.scroll_by(&name, d);
    }
    /// En la próxima vuelta, que se vea. `top`: arriba de todo.
    pub fn show(&mut self, k: impl Into<String>, top: bool) { self.reveal = Some((k.into(), top)); }
    fn scroll_by(&mut self, name: &str, d: f32) -> bool {
        let Some(root) = &mut self.root else { return false };
        fn go(e: &mut El, name: &str, d: f32, k: f32, at: &mut f32) -> bool {
            if let K::Scroll { full, .. } = e.k { if e.name == name { let to = (*at + d).clamp(0.0, (full - e.r.h).max(0.0)); let px = |v: f32| (v * k).round() / k; e.kids[0].shift(px(*at) - px(to)); let moved = to != *at; *at = to; return moved; } }
            e.kids.iter_mut().any(|x| go(x, name, d, k, at))
        }
        let moved = go(root, name, d, self.k, self.scrolls.entry(name.into()).or_insert(0.0));
        if moved { self.dirty = true; }
        moved
    }
    pub fn rect(&self, k: &str) -> Option<R> { self.root.as_ref()?.find(&|e| e.id == k || e.fx == k).map(|e| e.r) }
    pub fn field(&self, k: &str) -> String { self.fields.get(k).map(Field::text).unwrap_or_default() }
    pub fn fill(&mut self, k: &str, s: &str) { self.fields.insert(k.into(), Field::new(s)); self.dirty = true; }

    // ---------- Cursor ----------
    pub fn inside(&self) -> bool { self.mouse.is_some() }
    /// El cursor o el teclado están en el renglón de esa pieza.
    pub fn grouped(&self, e: &El) -> bool {
        let (x, y) = e.r.mid();
        let g = self.root.as_ref().and_then(|r| r.group_at(x, y)).unwrap_or("");
        !g.is_empty() && (g == self.group || self.rings && self.root.as_ref().and_then(|r| r.find(&|q| q.id == self.focus && q.look != Look::None)).is_some_and(|f| { let (x, y) = f.r.mid(); self.root.as_ref().and_then(|r| r.group_at(x, y)) == Some(g) }))
    }
    fn point(&mut self) {
        let (h, g) = match (self.mouse, &self.root) { (Some((x, y)), Some(r)) => (r.hit(x, y).map(|e| e.id.clone()).unwrap_or_default(), r.group_at(x, y).unwrap_or("").to_string()), _ => Default::default() };
        if h != self.hover || g != self.group { (self.hover, self.group) = (h, g); self.dirty = true; }
    }
    pub fn moved(&mut self, at: Option<(f32, f32)>) -> Vec<Call> {
        if self.mouse.is_some() != at.is_some() { self.dirty = true; }
        self.mouse = at;
        if self.pulling { return self.pull(false); }
        self.point();
        vec![]
    }
    fn pull(&mut self, done: bool) -> Vec<Call> {
        let (Some((x, y)), Some(e)) = (self.mouse, self.root.as_ref().and_then(|r| r.find(&|e| e.id == self.press && !e.id.is_empty()))) else { return vec![] };
        if matches!(e.k, K::Input(_)) { let (id, size, x) = (e.id.clone(), if let K::Input(i) = &e.k { i.size } else { 14.0 }, x - e.r.x - 12.0); if let Some(f) = self.fields.get_mut(&id) { let l = f.laid(size); f.at = f.at_x(&l, x + f.x.get()); self.dirty = true; } return vec![]; }
        let Some(d) = e.drag.clone() else { return vec![] };
        let (fx, fy) = (((x - e.r.x) / e.r.w).clamp(0.0, 1.0), ((y - e.r.y) / e.r.h).clamp(0.0, 1.0));
        vec![Box::new(move |a| d(a, fx, fy, done))]
    }
    /// Qué cursor corresponde: 0 flecha, 1 mano, 2 texto, 3 cruz.
    pub fn cursor(&self) -> i32 { let (Some((x, y)), Some(r)) = (self.mouse, &self.root) else { return 0 }; r.hit(x, y).map_or(0, |e| if matches!(e.k, K::Input(_)) { 2 } else if e.drag.is_some() && e.look == Look::None { 3 } else if e.click.is_some() && e.on || e.drag.is_some() { 1 } else { 0 }) }
    pub fn tip(&self) -> String { let (Some((x, y)), Some(r)) = (self.mouse, &self.root) else { return String::new() }; r.tip_at(x, y).unwrap_or_default() }
    /// Dice además si se apretó algo; si no, la ventana se puede arrastrar de ahí.
    pub fn down(&mut self, x: f32, y: f32, double: bool) -> (bool, Vec<Call>) {
        self.mouse = Some((x, y));
        self.point();
        if self.rings { self.rings = false; self.dirty = true; }
        let Some(e) = self.root.as_ref().and_then(|r| r.hit(x, y)) else { return (false, self.set_focus("")) };
        let (id, r, input, drag, dbl) = (e.id.clone(), e.r, matches!(e.k, K::Input(_)), e.drag.is_some(), e.dbl.clone());
        if double { if let Some(d) = dbl { return (true, vec![Box::new(move |a| d(a))]); } }
        let mut out = self.set_focus(&id);
        self.press = id.clone();
        self.hot = r;
        self.pulling = input || drag;
        self.dirty = true;
        out.extend(self.pull(false));
        if input { if let Some(f) = self.fields.get_mut(&id) { f.from = f.at; if double { f.from = 0; f.at = f.t.len(); self.pulling = false; } } }
        (true, out)
    }
    pub fn up(&mut self) -> Vec<Call> {
        let out = if self.pulling { self.pull(true) } else if !self.press.is_empty() && self.press == self.hover { self.click(&self.press.clone()) } else { vec![] };
        self.pulling = false;
        self.press.clear();
        self.point();
        self.dirty = true;
        out
    }
    pub fn lost(&mut self) { self.pulling = false; self.press.clear(); self.dirty = true; }
    pub fn click(&mut self, id: &str) -> Vec<Call> {
        let Some(e) = self.root.as_ref().and_then(|r| r.find(&|e| e.id == id && e.click.is_some())).filter(|e| e.on) else { return vec![] };
        self.hot = e.r;
        let c = e.click.clone().unwrap();
        vec![Box::new(move |a| c(a))]
    }
    pub fn wheel(&mut self, d: f32) -> bool {
        let (Some((x, y)), Some(r)) = (self.mouse, &self.root) else { return false };
        let mut l = vec![];
        r.each(&mut |e| if matches!(e.k, K::Scroll { .. }) && e.r.has(x, y) { l.push(e.name.clone()); });
        let moved = l.iter().rev().any(|n| self.scroll_by(n, -d * 48.0 * 1.5));
        self.point();
        moved
    }

    // ---------- Teclado ----------
    pub fn typing(&self) -> bool { self.fields.contains_key(&self.focus) }
    fn input(&self) -> Option<&Entry> { self.root.as_ref()?.find(&|e| e.id == self.focus && matches!(e.k, K::Input(_))).and_then(|e| if let K::Input(i) = &e.k { Some(&**i) } else { None }) }
    /// Cambia el foco; si se sale de una caja que esperaba eso, avisa.
    pub fn set_focus(&mut self, id: &str) -> Vec<Call> {
        if self.focus == id { return vec![]; }
        let out: Vec<Call> = self.input().and_then(|i| i.blur.clone()).map(|b| { let s = self.field(&self.focus); Box::new(move |a: &mut App| b(a, &s)) as Call }).into_iter().collect();
        self.focus = id.into();
        self.blink = Instant::now();
        self.dirty = true;
        if let Some(f) = self.fields.get_mut(id) { f.from = f.at; }
        out
    }
    /// Pone el teclado en una caja que puede no existir todavía.
    pub fn type_in(&mut self, id: &str, all: bool) { self.focus = id.into(); self.blink = Instant::now(); self.dirty = true; self.show(id, false); if all { if let Some(f) = self.fields.get_mut(id) { f.from = 0; } } }
    fn edited(&mut self) -> Vec<Call> {
        self.blink = Instant::now();
        self.dirty = true;
        let s = self.field(&self.focus);
        self.input().and_then(|i| i.change.clone()).map(|c| Box::new(move |a: &mut App| c(a, &s)) as Call).into_iter().collect()
    }
    pub fn char(&mut self, c: &str) -> Vec<Call> {
        let Some(max) = self.input().map(|i| i.max) else { return vec![] };
        if c.chars().all(|c| c.is_control()) { return vec![]; }
        if let Some(f) = self.fields.get_mut(&self.focus) { f.put(c, max); }
        self.edited()
    }
    /// None si la tecla no era para la pantalla.
    pub fn key(&mut self, k: VIRTUAL_KEY, ctrl: bool, shift: bool) -> Option<Vec<Call>> {
        if k == VK_TAB {
            let mut l = vec![];
            self.root.as_ref()?.each(&mut |e| if e.on && !e.id.is_empty() && (e.click.is_some() && e.look != Look::None || matches!(e.k, K::Input(_))) { l.push(e.id.clone()); });
            if l.is_empty() { return None; }
            let i = l.iter().position(|x| *x == self.focus);
            let n = match (i, shift) { (None, _) => 0, (Some(i), false) => (i + 1) % l.len(), (Some(i), true) => (i + l.len() - 1) % l.len() };
            let out = self.set_focus(&l[n]);
            self.rings = true;
            self.reveal_now(&l[n].clone(), false);
            return Some(out);
        }
        if let Some(e) = self.input() {
            let (enter, esc, max) = (e.enter.clone(), e.esc.clone(), e.max);
            let hwnd = self.hwnd;
            let f = self.fields.get_mut(&self.focus)?;
            let (a, b) = f.sel();
            let go = |f: &mut Field, i: usize| { f.at = i; if !shift { f.from = i; } };
            match k {
                VK_RETURN => { let s = f.text(); return enter.map(|e| vec![Box::new(move |a: &mut App| e(a, &s)) as Call]); }
                VK_ESCAPE => return esc.map(|e| vec![Box::new(move |a: &mut App| e(a)) as Call]),
                VK_LEFT => { let i = if a != b && !shift { a } else { f.step(true, ctrl) }; go(f, i); }
                VK_RIGHT => { let i = if a != b && !shift { b } else { f.step(false, ctrl) }; go(f, i); }
                VK_HOME | VK_UP => go(f, 0),
                VK_END | VK_DOWN => { let n = f.t.len(); go(f, n); }
                VK_BACK | VK_DELETE => { if a == b { let i = f.step(k == VK_BACK, ctrl); f.from = i; } if f.at == f.from { return Some(vec![]); } f.put("", max); return Some(self.edited()); }
                VK_A if ctrl => { f.from = 0; f.at = f.t.len(); }
                VK_C | VK_X if ctrl => { if a != b { base::clipboard::copy_text(hwnd, &String::from_utf16_lossy(&f.t[a..b])); if k == VK_X { f.put("", max); return Some(self.edited()); } } }
                VK_V if ctrl => { if let Some(s) = base::clipboard::paste_text(hwnd, usize::MAX) { f.put(&s.replace(['\r', '\n', '\t'], " ").trim().to_string(), max); return Some(self.edited()); } }
                VK_Z if ctrl => { if let Some((t, at)) = f.undo.pop() { f.t = t; f.at = at; f.from = at; return Some(self.edited()); } }
                _ => return None,
            }
            self.blink = Instant::now();
            self.dirty = true;
            return Some(vec![]);
        }
        if (k == VK_RETURN || k == VK_SPACE) && !self.focus.is_empty() { return Some(self.click(&self.focus.clone())); }
        if matches!(k, VK_DOWN | VK_UP | VK_NEXT | VK_PRIOR | VK_HOME | VK_END) {
            let (mut name, mut h) = (String::new(), 0.0);
            self.root.as_ref()?.each(&mut |e| if matches!(e.k, K::Scroll { .. }) { name = e.name.clone(); h = e.r.h; });
            let d = match k { VK_DOWN => 48.0, VK_UP => -48.0, VK_NEXT => h * 0.9, VK_PRIOR => -h * 0.9, VK_HOME => -1e6, _ => 1e6 };
            self.scroll_by(&name, d);
            return Some(vec![]);
        }
        None
    }

    // ---------- Pintar ----------
    pub fn draw_input(&self, e: &El, i: &Entry, p: &Pen) {
        let Some(f) = self.fields.get(&e.id) else { return };
        let boxed = e.r.h > i.size * 1.9;
        let pad = if boxed { 12.0 } else { 0.0 };
        let r = R::new(e.r.x + pad, e.r.y, e.r.w - pad - if boxed { i.right } else { 0.0 }, e.r.h);
        let l = f.laid(i.size);
        let on = self.focus == e.id;
        let y = r.y + (r.h - l.h) / 2.0;
        p.clip(r.grow(1.0), || {
            if f.t.is_empty() { let h = crate::draw::text(&Txt { s: i.hint.clone(), size: 1400, fat: false, bold: false, strike: false, wrap: false, center: false }, r.w.max(1.0), 1e5); p.text(&h, r.x + 1.0, r.y + (r.h - h.h) / 2.0, C::Hint, 1.0); }
            let c = f.x_of(&l, f.at);
            // El cursor siempre queda a la vista.
            let mut x = f.x.get().min((l.w - r.w + 2.0).max(0.0));
            if on { x = x.clamp(c - r.w + 2.0, c.max(0.0)).max(0.0); } else { x = 0.0; }
            f.x.set(x);
            let (a, b) = f.sel();
            if on && a != b { let (u, v) = (f.x_of(&l, a), f.x_of(&l, b)); p.fill(R::new(r.x - x + u, y, v - u, l.h), 0.0, C::Teal, 0.4); }
            p.text(&l, r.x - x, y, i.c, 1.0);
            if on && self.blink.elapsed().as_millis() % 1060 < 530 { p.fill(R::new(r.x - x + c, y + 1.0, 1.0, l.h - 2.0), 0.0, C::Ink, 1.0); }
        });
    }
    pub fn burst(&mut self, x: f32, y: f32, n: usize, power: f32) {
        if self.anims.still { return; }
        let rnd = || crate::dice(10_000) as f32 / 10_000.0;
        let mut l = self.bits.borrow_mut();
        for i in 0..n {
            let (a, v) = (rnd() * std::f32::consts::TAU, (90.0 + rnd() * 230.0) * power);
            l.push(Bit { x, y, vx: a.cos() * v, vy: a.sin() * v - 130.0 * power, r: 0.0, vr: rnd() * 1000.0 - 500.0, life: 0.7 + rnd() * 0.5, s: 5.0 + rnd() * 6.0, round: i % 3 == 0, c: [C::Now, C::Act, C::Plan][i % 3] });
        }
        self.last.set(None);
    }
    pub fn flip(&mut self, old: Vec<u32>, x: f32, y: f32) { if !self.anims.still { self.flip = Some((old, x * self.k, y * self.k, Instant::now())); } }
    /// Milisegundos hasta el próximo cuadro, si hace falta.
    pub fn next_frame(&self) -> Option<u32> { if self.anims.alive() || !self.bits.borrow().is_empty() || self.flip.is_some() { Some(10) } else if self.typing() { Some(265) } else { None } }
    pub fn draw(&mut self, c: &Canvas, pal: &Pal, alpha: &[f32; N], after: &dyn Fn(&Pen, &View)) {
        let now = Instant::now();
        let dt = self.last.replace(Some(now)).map_or(0.016, |l| (now - l).as_secs_f32().min(0.05));
        for b in self.bits.borrow_mut().iter_mut() { b.life -= dt; b.vy += 620.0 * dt; b.x += b.vx * dt; b.y += b.vy * dt; b.r += b.vr * dt; }
        self.bits.borrow_mut().retain(|b| b.life > 0.0);
        let Some(root) = &self.root else { return };
        let all = R::new(0.0, 0.0, self.w, self.h);
        let _ = c.paint(self.k, pal, alpha, |p| {
            root.draw(p, self, all, None);
            after(p, self);
            for b in self.bits.borrow().iter() {
                let (s, co) = (b.r.to_radians()).sin_cos();
                p.with(Matrix3x2 { M11: co, M12: s, M21: -s, M22: co, M31: b.x, M32: b.y }, (b.life * 4.0).min(1.0), || p.fill_loose(R::new(-b.s / 2.0, -b.s / 2.0, b.s, if b.round { b.s } else { b.s * 1.6 }), if b.round { b.s / 2.0 } else { 2.0 }, b.c));
            }
        });
        if let Some((old, x, y, at)) = &self.flip {
            let t = at.elapsed().as_secs_f32() / 0.42;
            let e = if t < 0.5 { 4.0 * t * t * t } else { 1.0 - (-2.0 * t + 2.0).powi(3) / 2.0 };
            let (rad, px) = (e * (c.w + c.h) as f32, c.pixels());
            if t >= 1.0 || old.len() != px.len() { self.flip = None; } else {
                let r2 = rad * rad;
                for (j, line) in px.chunks_mut(c.w as usize).enumerate() { let dy = (j as f32 - y).powi(2); let o = &old[j * c.w as usize..]; for (i, v) in line.iter_mut().enumerate() { if (i as f32 - x).powi(2) + dy > r2 { *v = o[i]; } } }
            }
        }
        self.dirty = false;
    }
}
