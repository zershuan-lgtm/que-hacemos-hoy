//! Lector de JSON mínimo, el mismo de Apunta: alcanza para las respuestas de GitHub.
#[derive(Debug, Clone, PartialEq)]
pub enum J { Null, Bool(bool), Num(f64), Str(String), Arr(Vec<J>), Obj(Vec<(String, J)>) }

impl J {
    pub fn parse(s: &str) -> Option<J> {
        let mut p = P { s: s.trim_start_matches('\u{feff}').as_bytes(), i: 0 };
        p.value(0)
    }
    pub fn get(&self, k: &str) -> Option<&J> {
        if let J::Obj(v) = self { v.iter().find(|x| x.0 == k).map(|x| &x.1) } else { None }
    }
    pub fn str(&self, k: &str) -> Option<&str> { if let Some(J::Str(s)) = self.get(k) { Some(s) } else { None } }
    pub fn num(&self, k: &str) -> Option<f64> { if let Some(J::Num(n)) = self.get(k) { Some(*n) } else { None } }
    pub fn bool(&self, k: &str) -> Option<bool> { if let Some(J::Bool(b)) = self.get(k) { Some(*b) } else { None } }
}

struct P<'a> { s: &'a [u8], i: usize }
impl P<'_> {
    fn ws(&mut self) { while self.s.get(self.i).is_some_and(|c| c.is_ascii_whitespace()) { self.i += 1; } }
    fn eat(&mut self, c: u8) -> bool { self.ws(); let y = self.s.get(self.i) == Some(&c); if y { self.i += 1; } y }
    fn lit(&mut self, t: &str, v: J) -> Option<J> {
        if self.s[self.i..].starts_with(t.as_bytes()) { self.i += t.len(); Some(v) } else { None }
    }
    fn value(&mut self, depth: usize) -> Option<J> {
        if depth > 64 { return None; }
        self.ws();
        match *self.s.get(self.i)? {
            b'{' => {
                self.i += 1;
                let mut v = Vec::new();
                if self.eat(b'}') { return Some(J::Obj(v)); }
                loop {
                    self.ws();
                    let k = self.string()?;
                    if !self.eat(b':') { return None; }
                    v.push((k, self.value(depth + 1)?));
                    if self.eat(b'}') { return Some(J::Obj(v)); }
                    if !self.eat(b',') { return None; }
                }
            }
            b'[' => {
                self.i += 1;
                let mut v = Vec::new();
                if self.eat(b']') { return Some(J::Arr(v)); }
                loop {
                    v.push(self.value(depth + 1)?);
                    if self.eat(b']') { return Some(J::Arr(v)); }
                    if !self.eat(b',') { return None; }
                }
            }
            b'"' => self.string().map(J::Str),
            b't' => self.lit("true", J::Bool(true)),
            b'f' => self.lit("false", J::Bool(false)),
            b'n' => self.lit("null", J::Null),
            _ => {
                let a = self.i;
                while self.s.get(self.i).is_some_and(|c| c.is_ascii_digit() || b"+-.eE".contains(c)) { self.i += 1; }
                std::str::from_utf8(&self.s[a..self.i]).ok()?.parse().ok().map(J::Num)
            }
        }
    }
    fn hex(&mut self) -> Option<u16> {
        let h = std::str::from_utf8(self.s.get(self.i..self.i + 4)?).ok()?;
        self.i += 4;
        u16::from_str_radix(h, 16).ok()
    }
    fn string(&mut self) -> Option<String> {
        if self.s.get(self.i) != Some(&b'"') { return None; }
        self.i += 1;
        let mut o: Vec<u8> = Vec::new();
        loop {
            let c = *self.s.get(self.i)?;
            self.i += 1;
            match c {
                b'"' => return String::from_utf8(o).ok(),
                b'\\' => {
                    let e = *self.s.get(self.i)?;
                    self.i += 1;
                    match e {
                        b'n' => o.push(b'\n'), b't' => o.push(b'\t'), b'r' => o.push(b'\r'), b'b' => o.push(8), b'f' => o.push(12),
                        b'u' => {
                            let mut u = vec![self.hex()?];
                            if (0xD800..0xDC00).contains(&u[0]) && self.s[self.i..].starts_with(b"\\u") { self.i += 2; u.push(self.hex()?); }
                            o.extend_from_slice(String::from_utf16_lossy(&u).as_bytes());
                        }
                        e => o.push(e),
                    }
                }
                c => o.push(c),
            }
        }
    }
}

#[test]
fn json() {
    let j = J::parse(r#" {"a":"x\u00e1\/\"","b":[1,-2.5e1,true,null],"c":{"d":false}} "#).unwrap();
    assert_eq!(j.str("a"), Some("xá/\""));
    assert_eq!(j.get("b"), Some(&J::Arr(vec![J::Num(1.0), J::Num(-25.0), J::Bool(true), J::Null])));
    assert_eq!(j.get("c").unwrap().bool("d"), Some(false));
    assert!(J::parse("{\"a\":").is_none());
}
