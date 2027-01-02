//! Dibujo con Direct2D y DirectWrite: formas, textos, íconos y las prendas del clima.
use crate::lang;
use crate::theme::{th, Pal, Rgb, C, N};
use std::cell::{Cell, RefCell};
use std::collections::HashMap;
use std::rc::Rc;
use windows::core::*;
use windows::Foundation::Numerics::Matrix3x2;
use windows::Win32::Foundation::*;
use windows::Win32::Graphics::Direct2D::Common::*;
use windows::Win32::Graphics::Direct2D::*;
use windows::Win32::Graphics::DirectWrite::*;
use windows::Win32::Graphics::Dxgi::Common::DXGI_FORMAT_B8G8R8A8_UNORM;
use windows::Win32::Graphics::Gdi::*;

#[derive(Clone, Copy, Default, PartialEq, Debug)]
pub struct R { pub x: f32, pub y: f32, pub w: f32, pub h: f32 }
impl R {
    pub fn new(x: f32, y: f32, w: f32, h: f32) -> R { R { x, y, w, h } }
    pub fn right(&self) -> f32 { self.x + self.w }
    pub fn bottom(&self) -> f32 { self.y + self.h }
    pub fn has(&self, x: f32, y: f32) -> bool { x >= self.x && x < self.right() && y >= self.y && y < self.bottom() }
    pub fn mid(&self) -> (f32, f32) { (self.x + self.w / 2.0, self.y + self.h / 2.0) }
    pub fn grow(&self, v: f32) -> R { R::new(self.x - v, self.y - v, self.w + 2.0 * v, self.h + 2.0 * v) }
    pub fn cut(&self, o: R) -> R { let (x, y) = (self.x.max(o.x), self.y.max(o.y)); R::new(x, y, (self.right().min(o.right()) - x).max(0.0), (self.bottom().min(o.bottom()) - y).max(0.0)) }
}

pub struct Kit { d2: ID2D1Factory, dw: IDWriteFactory, fonts: IDWriteFontCollection, pub round: ID2D1StrokeStyle }
thread_local! {
    static KIT: Rc<Kit> = Rc::new(unsafe {
        let d2: ID2D1Factory = D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, None).expect("Direct2D");
        let dw: IDWriteFactory = DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED).expect("DirectWrite");
        let mut fonts = None;
        dw.GetSystemFontCollection(&mut fonts, false).expect("fuentes");
        let round = d2.CreateStrokeStyle(&D2D1_STROKE_STYLE_PROPERTIES { startCap: D2D1_CAP_STYLE_ROUND, endCap: D2D1_CAP_STYLE_ROUND, dashCap: D2D1_CAP_STYLE_ROUND, lineJoin: D2D1_LINE_JOIN_ROUND, miterLimit: 10.0, ..Default::default() }, None).expect("trazo");
        Kit { d2, dw, fonts: fonts.expect("fuentes"), round }
    });
    static TEXTS: RefCell<HashMap<(Txt, u32, u32), Laid>> = RefCell::new(HashMap::new());
    static SHAPES: RefCell<HashMap<&'static str, ID2D1Geometry>> = RefCell::new(HashMap::new());
    static ARTS: RefCell<HashMap<&'static str, [ID2D1Geometry; 2]>> = RefCell::new(HashMap::new());
    static GLYPHS: RefCell<HashMap<(char, u32), Glyph>> = RefCell::new(HashMap::new());
    static FACES: RefCell<HashMap<(String, i32), Face>> = RefCell::new(HashMap::new());
}
pub fn kit() -> Rc<Kit> { KIT.with(|k| k.clone()) }
/// Cambió la letra: lo calculado ya no sirve.
pub fn forget() { TEXTS.with(|t| t.borrow_mut().clear()); GLYPHS.with(|t| t.borrow_mut().clear()); }

// ---------- Textos ----------
#[derive(Clone, PartialEq, Eq, Hash, Debug)]
pub struct Txt { pub s: String, /** En centésimas. */ pub size: u32, pub fat: bool, pub bold: bool, pub strike: bool, pub wrap: bool, pub center: bool }
#[derive(Clone)]
pub struct Laid { pub l: IDWriteTextLayout, pub w: f32, pub h: f32, /** Cuánto subirlo: DirectWrite deja arriba todo el aire entre renglones, y se ve mejor repartido. */ up: f32 }

fn make(k: &Txt, s: &str, w: f32, h: f32) -> Result<Laid> {
    let (kit, th) = (kit(), th());
    let (face, weight) = if k.fat { &th.fat } else { &th.body };
    let weight = if k.bold { (*weight).max(700) } else { *weight };
    unsafe {
        let f = kit.dw.CreateTextFormat(&HSTRING::from(face.as_str()), &kit.fonts, DWRITE_FONT_WEIGHT(weight), DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, k.size as f32 / 100.0, w!("es"))?;
        f.SetWordWrapping(if k.wrap { DWRITE_WORD_WRAPPING_WRAP } else { DWRITE_WORD_WRAPPING_NO_WRAP })?;
        if k.center { f.SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER)?; }
        let u: Vec<u16> = s.encode_utf16().collect();
        let l = kit.dw.CreateTextLayout(&u, &f, w, h)?;
        if !k.wrap && w < 9000.0 { l.SetTrimming(&DWRITE_TRIMMING { granularity: DWRITE_TRIMMING_GRANULARITY_CHARACTER, ..Default::default() }, &kit.dw.CreateEllipsisTrimmingSign(&f)?)?; }
        if k.strike { l.SetStrikethrough(true, DWRITE_TEXT_RANGE { startPosition: 0, length: u.len() as u32 })?; }
        let mut m = DWRITE_TEXT_METRICS::default();
        l.GetMetrics(&mut m)?;
        let up = face_of(&(face.clone(), weight)).map_or(0.0, |f| f.gap / 2.0 * k.size as f32 / 100.0);
        Ok(Laid { l, w: m.widthIncludingTrailingWhitespace, h: m.height, up })
    }
}
/// `h` corta con puntos suspensivos lo que no entra de alto.
pub fn text(k: &Txt, w: f32, h: f32) -> Laid {
    let key = (k.clone(), w.to_bits(), h.to_bits());
    if let Some(l) = TEXTS.with(|t| t.borrow().get(&key).cloned()) { return l; }
    let mut l = make(k, &k.s, w, 1e5).expect("texto");
    if k.wrap && l.h > h + 0.5 {
        let mut n = 0u32;
        let mut m = vec![DWRITE_LINE_METRICS::default(); 64];
        unsafe { let _ = l.l.GetLineMetrics(Some(&mut m), &mut n); }
        let (mut y, mut len) = (0.0, 0usize);
        for x in &m[..(n as usize).min(64)] { y += x.height; if y > h + 0.5 && len > 0 { break; } len += x.length as usize; }
        let mut u: Vec<u16> = k.s.encode_utf16().take(len).collect();
        while !u.is_empty() {
            l = make(k, &format!("{}…", String::from_utf16_lossy(&u).trim_end()), w, 1e5).expect("texto");
            if l.h <= h + 0.5 { break; }
            u.pop();
        }
    }
    TEXTS.with(|t| { let mut t = t.borrow_mut(); if t.len() > 900 { t.clear(); } t.insert(key, l.clone()); });
    l
}

// ---------- Letras sueltas, como dibujos ----------
#[derive(Clone)]
pub struct Glyph { g: ID2D1Geometry, pub w: f32, pub left: f32 }
/// Medidas en partes del tamaño de la letra; `em` en unidades del dibujo.
#[derive(Clone)]
struct Face { f: IDWriteFontFace, ascent: f32, gap: f32, em: f32 }
fn face_of(key: &(String, i32)) -> Option<Face> {
    if let Some(f) = FACES.with(|f| f.borrow().get(key).cloned()) { return Some(f); }
    unsafe {
        let k = kit();
        let find = |n: &str| { let (mut i, mut ok) = (0, BOOL(0)); k.fonts.FindFamilyName(&HSTRING::from(n), &mut i, &mut ok).ok()?; if ok.as_bool() { k.fonts.GetFontFamily(i).ok() } else { None } };
        let fam = find(&key.0).or_else(|| find("Segoe UI"))?;
        let f = fam.GetFirstMatchingFont(DWRITE_FONT_WEIGHT(key.1), DWRITE_FONT_STRETCH_NORMAL, DWRITE_FONT_STYLE_NORMAL).ok()?.CreateFontFace().ok()?;
        let mut m = DWRITE_FONT_METRICS::default();
        f.GetMetrics(&mut m);
        let em = m.designUnitsPerEm as f32;
        let r = Face { f, ascent: m.ascent as f32 / em, gap: m.lineGap.max(0) as f32 / em, em };
        FACES.with(|f| f.borrow_mut().insert(key.clone(), r.clone()));
        Some(r)
    }
}
fn path(f: impl FnOnce(&ID2D1GeometrySink) -> Result<()>) -> Result<ID2D1Geometry> { unsafe { let p = kit().d2.CreatePathGeometry()?; let s = p.Open()?; f(&s)?; s.Close()?; p.cast() } }
fn bounds(g: &ID2D1Geometry) -> D2D_RECT_F { unsafe { g.GetBounds(None).unwrap_or_default() } }
pub fn glyph(c: char, size: f32) -> Option<Glyph> {
    let key = (c, (size * 100.0) as u32);
    if let Some(g) = GLYPHS.with(|g| g.borrow().get(&key).cloned()) { return Some(g); }
    let Face { f, ascent, gap, em } = face_of(&th().fat)?;
    unsafe {
        let (code, mut i, mut m) = ([c as u32], [0u16], [DWRITE_GLYPH_METRICS::default()]);
        f.GetGlyphIndices(code.as_ptr(), 1, i.as_mut_ptr()).ok()?;
        f.GetDesignGlyphMetrics(i.as_ptr(), 1, m.as_mut_ptr(), false).ok()?;
        let raw = path(|s| f.GetGlyphRunOutline(size, i.as_ptr(), None, None, 1, false, false, &s.cast::<ID2D1SimplifiedGeometrySink>()?)).ok()?;
        let g: ID2D1Geometry = kit().d2.CreateTransformedGeometry(&raw, &Matrix3x2::translation(0.0, (ascent + gap / 2.0 - 0.1) * size)).ok()?.cast().ok()?;
        let g = Glyph { left: bounds(&g).left, g, w: m[0].advanceWidth as f32 / em * size };
        GLYPHS.with(|t| t.borrow_mut().insert(key, g.clone()));
        Some(g)
    }
}
/// Dónde va cada letra y el ancho total.
pub fn spread(s: &str, size: f32) -> (Vec<(Glyph, f32)>, f32) {
    let puff = th().puff;
    let l: Vec<Glyph> = s.chars().filter_map(|c| glyph(c, size)).collect();
    let mut x = if puff || l.is_empty() { size * 0.05 } else { 0.8 - l[0].left };
    let v = l.into_iter().map(|g| { let at = x; x += g.w + if puff { size * 0.035 } else { 0.0 }; (g, at) }).collect();
    (v, x)
}

// ---------- Trazos escritos como en SVG ----------
fn parse(s: &str) -> Result<ID2D1Geometry> {
    path(|k| unsafe {
        k.SetFillMode(D2D1_FILL_MODE_WINDING);
        let s = s.strip_prefix("F1").unwrap_or(s).as_bytes();
        let (mut i, mut cmd, mut at, mut from, mut open) = (0, b'M', (0f32, 0f32), (0f32, 0f32), false);
        let num = |i: &mut usize| -> f32 {
            while *i < s.len() && matches!(s[*i], b' ' | b',') { *i += 1; }
            let a = *i;
            if *i < s.len() && s[*i] == b'-' { *i += 1; }
            while *i < s.len() && (s[*i].is_ascii_digit() || s[*i] == b'.') { *i += 1; }
            std::str::from_utf8(&s[a..*i]).ok().and_then(|t| t.parse().ok()).unwrap_or(0.0)
        };
        let p = |x: (f32, f32)| D2D_POINT_2F { x: x.0, y: x.1 };
        loop {
            while i < s.len() && matches!(s[i], b' ' | b',') { i += 1; }
            if i >= s.len() { break; }
            if s[i].is_ascii_alphabetic() { cmd = s[i]; i += 1; } else if cmd == b'M' { cmd = b'L'; }
            let rel = cmd.is_ascii_lowercase();
            let add = |a: (f32, f32), b: (f32, f32)| if rel { (a.0 + b.0, a.1 + b.1) } else { b };
            let up = cmd.to_ascii_uppercase();
            if up == b'M' { let v = (num(&mut i), num(&mut i)); if open { k.EndFigure(D2D1_FIGURE_END_OPEN); } at = add(at, v); from = at; k.BeginFigure(p(at), D2D1_FIGURE_BEGIN_FILLED); open = true; continue; }
            if up == b'Z' { if open { k.EndFigure(D2D1_FIGURE_END_CLOSED); open = false; } at = from; continue; }
            if !open { k.BeginFigure(p(at), D2D1_FIGURE_BEGIN_FILLED); open = true; }
            match up {
                b'L' => { at = add(at, (num(&mut i), num(&mut i))); k.AddLine(p(at)); }
                b'H' => { let v = num(&mut i); at.0 = if rel { at.0 + v } else { v }; k.AddLine(p(at)); }
                b'V' => { let v = num(&mut i); at.1 = if rel { at.1 + v } else { v }; k.AddLine(p(at)); }
                b'C' => { let v: [(f32, f32); 3] = std::array::from_fn(|_| (num(&mut i), num(&mut i))); let v = v.map(|x| add(at, x)); at = v[2]; k.AddBezier(&D2D1_BEZIER_SEGMENT { point1: p(v[0]), point2: p(v[1]), point3: p(v[2]) }); }
                b'A' => {
                    let (rx, ry, rot, big, sweep) = (num(&mut i), num(&mut i), num(&mut i), num(&mut i), num(&mut i));
                    at = add(at, (num(&mut i), num(&mut i)));
                    k.AddArc(&D2D1_ARC_SEGMENT { point: p(at), size: D2D_SIZE_F { width: rx, height: ry }, rotationAngle: rot, sweepDirection: if sweep > 0.0 { D2D1_SWEEP_DIRECTION_CLOCKWISE } else { D2D1_SWEEP_DIRECTION_COUNTER_CLOCKWISE }, arcSize: if big > 0.0 { D2D1_ARC_SIZE_LARGE } else { D2D1_ARC_SIZE_SMALL } });
                }
                _ => break,
            }
        }
        if open { k.EndFigure(D2D1_FIGURE_END_OPEN); }
        Ok(())
    })
}
/// Íconos de trazo redondo en una caja de 24. Los que empiezan con F1 van llenos.
fn icon(n: &str) -> &'static str {
    match n {
        "play" => "F1 M8,5 L19,12 L8,19 Z", "pause" => "M8.5,6 V18 M15.5,6 V18", "skip" => "F1 M5,6 L14,12 L5,18 Z M18.5,6 V18", "plus" => "M12,5 V19 M5,12 H19", "minus" => "M5,12 H19", "check" => "M5,12.5 L10,17.5 L19,7", "x" => "M7,7 L17,17 M17,7 L7,17",
        "back" => "M14.5,5 L7.5,12 L14.5,19", "next" => "M9.5,5 L16.5,12 L9.5,19", "stop" => "F1 M7,7 H17 V17 H7 Z", "moon" => "F1 M19,14.5 A8,8 0 1 1 9.5,5 A6.5,6.5 0 0 0 19,14.5 Z",
        "sun" => "F1 M12,8.2 A3.8,3.8 0 1 1 11.99,8.2 Z M12,2.5 V4 M12,20 V21.5 M2.5,12 H4 M20,12 H21.5 M5.3,5.3 L6.3,6.3 M17.7,17.7 L18.7,18.7 M5.3,18.7 L6.3,17.7 M17.7,6.3 L18.7,5.3",
        "flame" => "F1 M12.5,2.5 C13,7 18.5,9 18.5,15 A6.5,6.5 0 0 1 5.5,15 C5.5,12 7,10.5 8,8.5 C9,10 9.5,10.5 10.5,11 C10,8 11,5 12.5,2.5 Z",
        "dice" => "M5,5 H19 V19 H5 Z M9,9 h.1 M15,9 h.1 M12,12 h.1 M9,15 h.1 M15,15 h.1", "pencil" => "M5,19 L6,15 L16,5 L19,8 L9,18 Z", "shield" => "F1 M12,3 L19,6 V11 C19,16 16,19 12,21 C8,19 5,16 5,11 V6 Z",
        "up" => "M5,15 L12,8 L19,15", "down" => "M5,9 L12,16 L19,9", "tune" => "M4,8 H20 M4,16 H20 M9,5.5 V10.5 M15,13.5 V18.5", "flag" => "F1 M7,3.5 V21 M7,4.5 C11,2 13,7.5 18.5,4.5 V13 C13,16 11,10.5 7,13 Z",
        "one" => "M12,4 A8,8 0 1 1 11.99,4 Z M12,12 h.1", "steps" => "M5,7 h.1 M10,7 H19 M5,12 h.1 M10,12 H19 M5,17 h.1 M10,17 H19",
        "mini" => "M10,4.5 V10 H4.5 M14,19.5 V14 H19.5 M10,10 L4,4 M14,14 L20,20", "grow" => "M14,4.5 H19.5 V10 M10,19.5 H4.5 V14 M19.5,4.5 L13.5,10.5 M4.5,19.5 L10.5,13.5", "sync" => "M19,8 A8,8 0 1 0 20,13 M19.5,3.5 V8.5 H14.5",
        _ => "M12,12 h.1",
    }
}
const CLOUD: &str = "M18,46 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z";
const HIGH: &str = "M18,38 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z";
const LOW: &str = "M18,54 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z";
/// Prendas y clima, en una caja de 64. Cada capa: grosor (0 = llena) y trazo.
fn layers(n: &str) -> &'static [(f32, &'static str)] {
    match n {
        "camiseta" => &[(0.0, "M22,10 L8,18 L13,31 L20,27 V54 H44 V27 L51,31 L56,18 L42,10 C40,18 24,18 22,10 Z"), (3.0, "M23,11 C26,19 38,19 41,11")],
        "shorts" => &[(0.0, "M15,14 H49 L53,48 H36 L32,31 L28,48 H11 Z"), (4.0, "M16,17 H48"), (2.5, "M32,20 V28")],
        "sueter" => &[(0.0, "M23,10 L11,17 L5,46 L15,49 L19,33 V55 H45 V33 L49,49 L59,46 L53,17 L41,10 C39,17 25,17 23,10 Z"), (3.5, "M20,36 H44 M20,43 H44"), (3.5, "M21,53 H43 M24,11 C27,18 37,18 40,11")],
        "chaqueta" => &[(0.0, "M22,9 L10,16 L4,46 L15,49 L18,33 V55 H46 V33 L49,49 L60,46 L54,16 L42,9 L32,15 Z"), (3.0, "M32,16 V54 M23,40 H28 M36,40 H41"), (3.5, "M22,10 L32,18 L42,10"), (3.0, "M32,24 V28")],
        "abrigo" => &[(0.0, "M22,6 L10,14 L5,45 L16,48 L18,34 L14,60 H50 L46,34 L48,48 L59,45 L54,14 L42,6 L32,13 Z"), (3.0, "M23,8 L32,26 L41,8 M32,26 V59"), (5.0, "M26,36 h.1 M26,45 h.1"), (3.0, "M37,44 H43")],
        "bufanda" => &[(0.0, "M34,34 L48,32 L52,58 H39 Z"), (13.0, "M14,22 C20,36 44,36 50,22"), (3.0, "M22,27 L18,36 M32,29 V38 M42,27 L46,36 M41,50 L50,49")],
        "gorro" => &[(0.0, "M12,42 C9,12 55,12 52,42 Z"), (3.0, "M24,21 V38 M32,19 V38 M40,21 V38"), (9.0, "M13,44 H51"), (0.0, "M25,13 a7,7 0 1 0 14,0 a7,7 0 1 0 -14,0 Z")],
        "guantes" => &[(0.0, "M21,48 V37 C14,37 9,30 12,25 C15,21 20,24 23,28 V20 C23,7 46,7 46,22 V48 Z"), (3.0, "M31,14 V24 M38,15 V25"), (8.0, "M22,51 H45")],
        "paraguas" => &[(4.0, "M32,30 V50 C32,59 43,59 43,51"), (0.0, "M6,34 C6,6 58,6 58,34 C53,28 46,28 41,34 C37,28 27,28 23,34 C18,28 11,28 6,34 Z"), (2.5, "M23,33 C24,24 28,17 32,14 C36,17 40,24 41,33")],
        "lentes" => &[(0.0, "M7,25 H29 V32 C29,46 9,46 7,32 Z M35,25 H57 V32 C55,46 35,46 35,32 Z"), (4.0, "M5,25 H59"), (3.0, "M12,31 L17,31 M40,31 L45,31")],
        "botas" => &[(0.0, "M18,8 H38 V36 C48,37 56,42 56,52 H18 Z"), (5.0, "M18,54 H56"), (3.0, "M19,14 H37")],
        "sol" => &[(5.0, "M32,5 V11 M32,53 V59 M5,32 H11 M53,32 H59 M13,13 L17,17 M47,47 L51,51 M13,51 L17,47 M47,17 L51,13"), (0.0, "M17,32 a15,15 0 1 0 30,0 a15,15 0 1 0 -30,0 Z"), (4.0, "M24,29 A9,9 0 0 1 31,23")],
        "luna" => &[(0.0, "M42,46 A21,21 0 1 1 30,9 A17,17 0 0 0 42,46 Z"), (4.0, "M47,17 h.1 M53,29 h.1 M44,28 h.1")],
        "nube" => &[(0.0, CLOUD), (4.0, "M17,30 C20,26 26,28 27,24")],
        "parcial" => &[(4.5, "M42,4 V8 M58,20 H62 M54,8 L57,5 M26,8 L29,11"), (0.0, "M29,20 a13,13 0 1 0 26,0 a13,13 0 1 0 -26,0 Z"), (0.0, LOW)],
        "parcialnoche" => &[(0.0, "M56,25 A14,14 0 1 1 45,4 A11,11 0 0 0 56,25 Z"), (0.0, LOW)],
        "lluvia" => &[(0.0, HIGH), (5.0, "M20,45 L17,54 M33,45 L30,54 M46,45 L43,54")],
        "tormenta" => &[(0.0, HIGH), (0.0, "M34,34 L22,49 H30 L26,61 L42,44 H33 L39,34 Z")],
        "nieve" => &[(0.0, HIGH), (6.0, "M19,46 h.1 M32,46 h.1 M45,46 h.1 M25,55 h.1 M39,55 h.1")],
        _ => &[(0.0, HIGH), (5.0, "M14,47 H50 M22,56 H44")],
    }
}
pub fn wear_name(id: &str) -> &'static str {
    let (a, b) = match id { "camiseta" => ("Camiseta", "T-shirt"), "shorts" => ("Shorts", "Shorts"), "sueter" => ("Suéter", "Sweater"), "chaqueta" => ("Chaqueta", "Jacket"), "abrigo" => ("Abrigo", "Coat"), "bufanda" => ("Bufanda", "Scarf"), "gorro" => ("Gorro", "Hat"), "guantes" => ("Guantes", "Gloves"), "paraguas" => ("Paraguas", "Umbrella"), "lentes" => ("Lentes", "Sunglasses"), "botas" => ("Botas", "Boots"), _ => ("", "") };
    lang::t(a, b)
}
/// Contornos y detalles. Lo que está detrás se recorta y lo grueso se vuelve contorno.
fn art(n: &'static str) -> Result<[ID2D1Geometry; 2]> {
    if let Some(a) = ARTS.with(|a| a.borrow().get(n).cloned()) { return Ok(a); }
    unsafe {
        let (k, mut shapes, mut fine) = (kit(), vec![], vec![]);
        for (w, s) in layers(n) {
            let mut g = parse(s)?;
            if *w > 0.0 && *w < 8.0 { fine.push(Some(g)); continue; }
            if *w > 0.0 { let fat = path(|s| g.Widen(*w, &k.round, None, 0.1, s))?; g = path(|s| fat.Outline(None, 0.1, s))?; }
            for x in shapes.iter_mut() { let was: ID2D1Geometry = Option::take(x).unwrap(); *x = Some(path(|s| was.CombineWithGeometry(&g, D2D1_COMBINE_MODE_EXCLUDE, None, 0.1, s))?); }
            shapes.push(Some(g));
        }
        let group = |v: &[Option<ID2D1Geometry>]| -> Result<ID2D1Geometry> { if v.is_empty() { return path(|_| Ok(()))?.cast(); } k.d2.CreateGeometryGroup(D2D1_FILL_MODE_WINDING, v)?.cast() };
        let a = [group(&shapes)?, group(&fine)?];
        ARTS.with(|t| t.borrow_mut().insert(n, a.clone()));
        Ok(a)
    }
}

// ---------- Lienzo ----------
/// Un mapa de bits en memoria donde se dibuja; después Windows lo mezcla con el escritorio.
pub struct Canvas { pub dc: HDC, bmp: HBITMAP, old: HGDIOBJ, pub bits: *mut u32, pub w: i32, pub h: i32, rt: ID2D1DCRenderTarget, brush: ID2D1SolidColorBrush }
impl Drop for Canvas { fn drop(&mut self) { unsafe { SelectObject(self.dc, self.old); let _ = DeleteObject(self.bmp); let _ = DeleteDC(self.dc); } } }
impl Canvas {
    pub fn new(w: i32, h: i32) -> Result<Canvas> {
        unsafe {
            let dc = CreateCompatibleDC(None);
            let info = BITMAPINFO { bmiHeader: BITMAPINFOHEADER { biSize: 40, biWidth: w, biHeight: -h, biPlanes: 1, biBitCount: 32, ..Default::default() }, ..Default::default() };
            let mut bits = std::ptr::null_mut();
            let bmp = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &mut bits, None, 0)?;
            let old = SelectObject(dc, bmp);
            let rt = kit().d2.CreateDCRenderTarget(&D2D1_RENDER_TARGET_PROPERTIES { r#type: D2D1_RENDER_TARGET_TYPE_SOFTWARE, pixelFormat: D2D1_PIXEL_FORMAT { format: DXGI_FORMAT_B8G8R8A8_UNORM, alphaMode: D2D1_ALPHA_MODE_PREMULTIPLIED }, dpiX: 96.0, dpiY: 96.0, ..Default::default() })?;
            rt.SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
            let brush = rt.CreateSolidColorBrush(&D2D1_COLOR_F::default(), None)?;
            Ok(Canvas { dc, bmp, old, bits: bits as _, w, h, rt, brush })
        }
    }
    pub fn pixels(&self) -> &mut [u32] { unsafe { std::slice::from_raw_parts_mut(self.bits, (self.w * self.h) as usize) } }
    pub fn paint(&self, k: f32, pal: &Pal, alpha: &[f32; N], f: impl FnOnce(&Pen)) -> Result<()> {
        unsafe {
            self.rt.BindDC(self.dc, &RECT { left: 0, top: 0, right: self.w, bottom: self.h })?;
            self.rt.BeginDraw();
            self.rt.Clear(Some(&D2D1_COLOR_F::default()));
            let p = Pen { rt: &self.rt, b: &self.brush, pal, alpha, k, op: Cell::new(1.0), tr: Cell::new(Matrix3x2::identity()) };
            p.set(Matrix3x2::identity());
            f(&p);
            self.rt.EndDraw(None, None)?;
            let _ = GdiFlush();
        }
        Ok(())
    }
}
pub fn mul(a: Matrix3x2, b: Matrix3x2) -> Matrix3x2 {
    Matrix3x2 { M11: a.M11 * b.M11 + a.M12 * b.M21, M12: a.M11 * b.M12 + a.M12 * b.M22, M21: a.M21 * b.M11 + a.M22 * b.M21, M22: a.M21 * b.M12 + a.M22 * b.M22, M31: a.M31 * b.M11 + a.M32 * b.M21 + b.M31, M32: a.M31 * b.M12 + a.M32 * b.M22 + b.M32 }
}
pub fn scale_at(k: f32, x: f32, y: f32) -> Matrix3x2 { Matrix3x2 { M11: k, M12: 0.0, M21: 0.0, M22: k, M31: x - x * k, M32: y - y * k } }

/// Con qué se dibuja: colores, opacidad y lugar del momento.
pub struct Pen<'a> { rt: &'a ID2D1DCRenderTarget, b: &'a ID2D1SolidColorBrush, pub pal: &'a Pal, alpha: &'a [f32; N], pub k: f32, op: Cell<f32>, tr: Cell<Matrix3x2> }
impl Pen<'_> {
    fn set(&self, t: Matrix3x2) { self.tr.set(t); unsafe { self.rt.SetTransform(&mul(t, Matrix3x2 { M11: self.k, M12: 0.0, M21: 0.0, M22: self.k, M31: 0.0, M32: 0.0 })); } }
    /// Dibuja algo movido, escalado o más transparente.
    pub fn with(&self, t: Matrix3x2, op: f32, f: impl FnOnce()) { let (was, o) = (self.tr.get(), self.op.get()); self.op.set(o * op); self.set(mul(t, was)); f(); self.op.set(o); self.set(was); }
    pub fn clip(&self, r: R, f: impl FnOnce()) { unsafe { self.rt.PushAxisAlignedClip(&rect(self.snap(r)), D2D1_ANTIALIAS_MODE_ALIASED); f(); self.rt.PopAxisAlignedClip(); } }
    fn rgba(&self, c: Rgb, a: f32) -> &ID2D1SolidColorBrush { unsafe { self.b.SetColor(&D2D1_COLOR_F { r: c[0], g: c[1], b: c[2], a: a * self.op.get() }); } self.b }
    fn c(&self, c: C, a: f32) -> &ID2D1SolidColorBrush { self.rgba(self.pal[c as usize], self.alpha[c as usize] * a) }
    /// Al píxel, para que los bordes salgan nítidos.
    pub fn snap(&self, r: R) -> R { let f = |v: f32| (v * self.k).round() / self.k; let (x, y) = (f(r.x), f(r.y)); R::new(x, y, f(r.right()) - x, f(r.bottom()) - y) }
    pub fn fill(&self, r: R, rad: f32, c: C, a: f32) { if c != C::None && r.w > 0.0 && r.h > 0.0 { self.fill_rgb_(self.snap(r), rad, self.c(c, a)); } }
    /// Sin ajustar al píxel: para lo que gira o vuela.
    pub fn fill_loose(&self, r: R, rad: f32, c: C) { self.fill_rgb_(r, rad, self.c(c, 1.0)); }
    pub fn fill_rgb(&self, r: R, rad: f32, c: Rgb, a: f32) { self.fill_rgb_(r, rad, self.rgba(c, a)); }
    fn fill_rgb_(&self, r: R, rad: f32, b: &ID2D1SolidColorBrush) { unsafe { let rad = rad.min(r.w / 2.0).min(r.h / 2.0); if rad > 0.05 { self.rt.FillRoundedRectangle(&D2D1_ROUNDED_RECT { rect: rect(r), radiusX: rad, radiusY: rad }, b); } else { self.rt.FillRectangle(&rect(r), b); } } }
    /// Borde por dentro del rectángulo.
    pub fn border(&self, r: R, rad: f32, w: f32, c: C, a: f32) {
        if c == C::None { return; }
        let (w, r) = (((w * self.k).round().max(1.0)) / self.k, self.snap(r));
        let (rr, rad) = (r.grow(-w / 2.0), (rad.min(r.w / 2.0).min(r.h / 2.0) - w / 2.0).max(0.0));
        if rr.w > 0.0 && rr.h > 0.0 { unsafe { self.rt.DrawRoundedRectangle(&D2D1_ROUNDED_RECT { rect: rect(rr), radiusX: rad, radiusY: rad }, self.c(c, a), w, None); } }
    }
    pub fn ring_rgb(&self, x: f32, y: f32, r: f32, w: f32, c: Rgb) { unsafe { self.rt.DrawEllipse(&D2D1_ELLIPSE { point: pt(x, y), radiusX: r, radiusY: r }, self.rgba(c, 1.0), w, None); } }
    pub fn ring(&self, x: f32, y: f32, r: f32, w: f32, c: C) { unsafe { self.rt.DrawEllipse(&D2D1_ELLIPSE { point: pt(x, y), radiusX: r, radiusY: r }, self.c(c, 1.0), w, None); } }
    pub fn dot(&self, x: f32, y: f32, r: f32, c: C) { unsafe { self.rt.FillEllipse(&D2D1_ELLIPSE { point: pt(x, y), radiusX: r, radiusY: r }, self.c(c, 1.0)); } }
    pub fn line(&self, a: (f32, f32), b: (f32, f32), w: f32, c: C) { unsafe { self.rt.DrawLine(pt(a.0, a.1), pt(b.0, b.1), self.c(c, 1.0), w, None); } }
    pub fn poly(&self, p: &[(f32, f32)], c: C) { let g = path(|s| unsafe { s.BeginFigure(pt(p[0].0, p[0].1), D2D1_FIGURE_BEGIN_FILLED); for q in &p[1..] { s.AddLine(pt(q.0, q.1)); } s.EndFigure(D2D1_FIGURE_END_CLOSED); Ok(()) }); if let Ok(g) = g { unsafe { self.rt.FillGeometry(&g, self.c(c, 1.0), None); } } }
    /// Porción de un círculo, desde arriba y en el sentido del reloj. `part` de 0 a 1.
    pub fn slice(&self, x: f32, y: f32, r: f32, part: f32, c: C) {
        let a = part * std::f32::consts::TAU;
        let g = path(|s| unsafe {
            s.BeginFigure(pt(x, y), D2D1_FIGURE_BEGIN_FILLED);
            s.AddLine(pt(x, y - r));
            s.AddArc(&D2D1_ARC_SEGMENT { point: pt(x + a.sin() * r, y - a.cos() * r), size: D2D_SIZE_F { width: r, height: r }, rotationAngle: 0.0, sweepDirection: D2D1_SWEEP_DIRECTION_CLOCKWISE, arcSize: if part > 0.5 { D2D1_ARC_SIZE_LARGE } else { D2D1_ARC_SIZE_SMALL } });
            s.EndFigure(D2D1_FIGURE_END_CLOSED);
            Ok(())
        });
        if let Ok(g) = g { unsafe { self.rt.FillGeometry(&g, self.c(c, 1.0), None); } }
    }
    /// De un color a otro, en la dirección dada.
    pub fn fade(&self, r: R, rad: f32, from: (f32, f32), to: (f32, f32), stops: &[(f32, Rgb, f32)]) {
        let v: Vec<D2D1_GRADIENT_STOP> = stops.iter().map(|(p, c, a)| D2D1_GRADIENT_STOP { position: *p, color: D2D1_COLOR_F { r: c[0], g: c[1], b: c[2], a: a * self.op.get() } }).collect();
        unsafe {
            let Ok(s) = self.rt.CreateGradientStopCollection(&v, D2D1_GAMMA_2_2, D2D1_EXTEND_MODE_CLAMP) else { return };
            let Ok(b) = self.rt.CreateLinearGradientBrush(&D2D1_LINEAR_GRADIENT_BRUSH_PROPERTIES { startPoint: pt(from.0, from.1), endPoint: pt(to.0, to.1) }, None, &s) else { return };
            self.rt.FillRoundedRectangle(&D2D1_ROUNDED_RECT { rect: rect(r), radiusX: rad, radiusY: rad }, &b);
        }
    }
    pub fn fade_border(&self, r: R, rad: f32, stops: &[(f32, f32)]) {
        let v: Vec<D2D1_GRADIENT_STOP> = stops.iter().map(|(p, a)| D2D1_GRADIENT_STOP { position: *p, color: D2D1_COLOR_F { r: 1.0, g: 1.0, b: 1.0, a: a * self.op.get() } }).collect();
        unsafe {
            let Ok(s) = self.rt.CreateGradientStopCollection(&v, D2D1_GAMMA_2_2, D2D1_EXTEND_MODE_CLAMP) else { return };
            let Ok(b) = self.rt.CreateLinearGradientBrush(&D2D1_LINEAR_GRADIENT_BRUSH_PROPERTIES { startPoint: pt(r.x, r.y), endPoint: pt(r.right(), r.bottom()) }, None, &s) else { return };
            self.rt.DrawRoundedRectangle(&D2D1_ROUNDED_RECT { rect: rect(r.grow(-0.5)), radiusX: rad - 0.5, radiusY: rad - 0.5 }, &b, 1.0, None);
        }
    }
    pub fn text(&self, l: &Laid, x: f32, y: f32, c: C, a: f32) { unsafe { self.rt.DrawTextLayout(pt(x, y - l.up), &l.l, self.c(c, a), D2D1_DRAW_TEXT_OPTIONS_NONE); } }
    /// Texto corto de un solo renglón, para gráficos. `at`: 0 a la izquierda de x, .5 centrado, 1 a la derecha; no se sale de `lim`.
    pub fn say(&self, s: &str, size: f32, x: f32, y: f32, at: f32, lim: (f32, f32), c: C) { let l = text(&Txt { s: s.into(), size: (size * 100.0) as u32, fat: false, bold: false, strike: false, wrap: false, center: false }, 1e5, 1e5); self.text(&l, (x - l.w * at).min(lim.1 - l.w).max(lim.0), y, c, 1.0); }
    pub fn glyph(&self, g: &Glyph, size: f32, c: C) { unsafe { let b = self.c(c, 1.0); self.rt.FillGeometry(&g.g, b, None); if th().puff { self.rt.DrawGeometry(&g.g, b, size * 0.075, &kit().round); } } }
    fn boxed(&self, r: R, side: f32, f: impl FnOnce()) { let k = r.w / side; self.with(Matrix3x2 { M11: k, M12: 0.0, M21: 0.0, M22: k, M31: r.x, M32: r.y }, 1.0, f); }
    pub fn icon(&self, n: &'static str, r: R, c: C, weight: f32) {
        let s = icon(n);
        let g = SHAPES.with(|m| m.borrow_mut().entry(s).or_insert_with(|| parse(s).expect("ícono")).clone());
        let solid = s.starts_with("F1");
        self.boxed(r, 24.0, || unsafe { let b = self.c(c, 1.0); if solid { self.rt.FillGeometry(&g, b, None); } self.rt.DrawGeometry(&g, b, if solid { weight.min(2.6) } else { weight }, &kit().round); });
    }
    pub fn art(&self, n: &'static str, r: R) { if let Ok(a) = art(n) { self.boxed(r, 64.0, || for g in &a { unsafe { self.rt.DrawGeometry(g, self.c(C::Ink, 1.0), (1.5 * 64.0 / r.w).max(2.2), &kit().round); } }); } }
}
fn pt(x: f32, y: f32) -> D2D_POINT_2F { D2D_POINT_2F { x, y } }
fn rect(r: R) -> D2D_RECT_F { D2D_RECT_F { left: r.x, top: r.y, right: r.right(), bottom: r.bottom() } }
