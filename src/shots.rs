//! Capturas de cada pantalla con datos inventados: ENFOCA_CAPTURAS=carpeta cargo test capturas -- --ignored
use crate::activity::{Seen, UseDay};
use crate::app::*;
use crate::brain::*;
use crate::data::*;
use crate::draw::Canvas;
use crate::el::{El, K};
use crate::ics::Ev;
use crate::tests::{fresh, lab};
use crate::theme::{self, th, Rgb};
use crate::time::*;
use crate::win;

struct Shop { a: App, dir: String }
fn shop(d: Data) -> Shop {
    let mut a = App::new(Brain::new(d, Place::default()), false);
    for w in &mut a.wins { w.v.anims.still = true; }
    a.wins[MAIN].want = true;
    Shop { a, dir: std::env::var("ENFOCA_CAPTURAS").expect("falta ENFOCA_CAPTURAS") }
}
fn bmp(f: &str, w: i32, h: i32, px: &[u32]) {
    let n = (w * h * 4) as u32;
    let mut o = Vec::with_capacity(54 + n as usize);
    o.extend(b"BM"); o.extend((54 + n).to_le_bytes()); o.extend([0; 4]); o.extend(54u32.to_le_bytes());
    o.extend(40u32.to_le_bytes()); o.extend(w.to_le_bytes()); o.extend((-h).to_le_bytes()); o.extend([1, 0, 32, 0]); o.extend([0; 4]); o.extend(n.to_le_bytes()); o.extend([0; 16]);
    for p in px { o.extend(p.to_le_bytes()); }
    std::fs::write(f, o).unwrap();
}
/// Lo premultiplicado, puesto sobre un fondo.
fn on(px: &[u32], w: i32, h: i32, bg: &dyn Fn(f32, f32) -> Rgb) -> Vec<u32> {
    px.iter().enumerate().map(|(i, p)| {
        let b = bg((i as i32 % w) as f32 / w as f32, (i as i32 / w) as f32 / h as f32);
        let a = 1.0 - (p >> 24) as f32 / 255.0;
        let ch = |s: u32, v: f32| (((p >> s & 255) as f32 + v * 255.0 * a).min(255.0) as u32) << s;
        0xFF000000 | ch(16, b[0]) | ch(8, b[1]) | ch(0, b[2])
    }).collect()
}
/// Lo que pone Windows detrás: un escritorio desenfocado bajo su tinte.
fn acrylic(x: f32, y: f32) -> Rgb { let (b, k) = (desk(x, y), if th().light { [0.953; 3] } else { [0.173; 3] }); std::array::from_fn(|i| b[i] * 0.1 + k[i] * 0.9) }
fn desk(x: f32, y: f32) -> Rgb {
    let (a, b) = if th().light { ([0.98, 0.745, 0.549], [0.353, 0.667, 0.82]) } else { ([0.078, 0.235, 0.353], [0.47, 0.196, 0.43]) };
    std::array::from_fn(|i| a[i] + (b[i] - a[i]) * (x * 0.4 + y * 0.6))
}
/// Los colores de siempre de Windows, sin mirar los de esta PC.
fn mode(dark: bool) { theme::set(!dark, if dark { 0x60CDFF } else { 0x005FB8 }); }
impl Shop {
    fn build(&mut self) { self.a.outs(); win::build(&mut self.a); win::build(&mut self.a); }
    fn save(&mut self, i: usize, n: &str, bg: &dyn Fn(f32, f32) -> Rgb) {
        let (pal, op, _) = if i == MAIN { self.a.tint.now() } else { (th().pal, th().al, 0.0) };
        let v = &mut self.a.wins[i].v;
        v.focus.clear();
        let (w, h) = ((v.w * v.k).round() as i32, (v.h * v.k).round() as i32);
        let c = Canvas::new(w, h).unwrap();
        v.draw(&c, &pal, &op, &|_, _| ());
        bmp(&format!("{}/{n}.bmp", self.dir), w, h, &on(c.pixels(), w, h, bg));
    }
    fn shot(&mut self, n: &str) { self.build(); self.save(MAIN, n, &acrylic); }
    /// Como si se hiciera clic en lo que se llama así.
    fn hit(&mut self, n: &str) {
        self.build();
        let id = self.a.main().root.as_ref().unwrap().find(&|e| e.click.is_some() && e.name == n).unwrap_or_else(|| panic!("no está {n}")).id.clone();
        for c in self.a.main().click(&id) { c(&mut self.a); }
    }
    fn scroll(&mut self, y: f32) {
        self.build();
        let mut l = vec![];
        self.a.main().root.as_ref().unwrap().each(&mut |e: &El| if let K::Scroll { .. } = e.k { l.push(e.name.clone()); });
        for n in l { self.a.main().scrolls.insert(n, y); }
    }
    fn page(&mut self, p: Page) { self.a.go(Page::Week); self.a.go(p); }
}
fn sky(a: &mut App, now: Time, code: i32, feels: &dyn Fn(i32) -> i32, rain: &dyn Fn(i32) -> i32, at: &dyn Fn(i32) -> i32) {
    let row = |f: &dyn Fn(i32) -> String| (0..96).map(f).collect::<Vec<_>>().join(",");
    let sun = |i: i32| i % 24 >= 7 && i % 24 < 19;
    let four = |f: &dyn Fn(i32) -> String| (0..4).map(f).collect::<Vec<_>>().join(",");
    let n = now.hour();
    let z = now.date();
    a.b.sky.read(&format!(r#"{{"current":{{"time":"{}T{}","temperature_2m":{},"apparent_temperature":{},"weather_code":{code},"is_day":{},"wind_gusts_10m":10}},"hourly":{{"time":[{}],"temperature_2m":[{}],"apparent_temperature":[{}],"precipitation_probability":[{}],"weather_code":[{}],"uv_index":[{}],"is_day":[{}],"wind_gusts_10m":[{}]}},"daily":{{"time":[{}],"temperature_2m_min":[{}],"temperature_2m_max":[{}],"precipitation_probability_max":[{}],"weather_code":[3,61,2,0]}}}}"#,
        now.key(), now.hm(), feels(n) + 1, feels(n), sun(n) as i32, row(&|i| { let t = z + i as i64 * HOUR; format!("\"{}T{}\"", t.key(), t.hm()) }), row(&|i| (feels(i) + 1).to_string()), row(&|i| feels(i).to_string()), row(&|i| rain(i).to_string()), row(&|i| at(i).to_string()),
        row(&|_| "0".into()), row(&|i| (sun(i) as i32).to_string()), row(&|_| "10".into()), four(&|i| format!("\"{}\"", z.add_days(i as i64).key())), four(&|i| (6 + i).to_string()), four(&|i| (15 + i).to_string()), four(&|i| (i * 30).to_string()))).unwrap();
}
fn ev(n: Time, day: i64, h: f64, len: f64, s: &str) -> Ev { let t = n.date().add_days(day).add_min(h * 60.0); Ev { uid: s.into(), title: s.into(), start: t, end: t.add_min(len * 60.0), cal: s.encode_utf16().count() % 2, ..Default::default() } }
fn start() -> Time { let t = Time::new(2026, 12, 29, 14, 40) + 20 * SEC; set_now(t); t }
fn rainy(a: &mut App, now: Time, code: i32) { sky(a, now, code, &|i| if i < 18 { 12 } else { 6 }, &|i| if i >= 16 { 60 } else { 0 }, &|i| if i % 24 < 14 { 2 } else { 61 }); }

#[test]
#[ignore]
fn capturas_principal() {
    for dark in [false, true] {
        let _l = lab();
        let mut now = start();
        let e = if dark { "oscuro" } else { "claro" };
        let mut d = Data { tomorrow_day: String::new(), pomos_today: 2, cycle: 2, pomo_day: today(), ..fresh() };
        mode(dark);
        d.s.glass = false;
        d.s.city = "París, Isla de Francia, Francia".into();
        let mut s = shop(d);
        rainy(&mut s.a, now, if dark { 61 } else { 2 });
        if dark { s.shot("vacio"); }
        let l = &mut s.a.b.agenda.events;
        for (d, h, n, t) in [(0, 9.5, 1.0, "Visita de obra"), (0, 11.0, 0.5, "Dentista"), (0, 15.0, 1.0, "Reunión con el cliente"), (0, 18.0, 1.5, "Yoga"), (1, 10.0, 2.0, "Entrega de planos municipales, versión final"), (1, 16.0, 1.0, "Llamada con proveedor"), (3, 9.0, 6.0, "Taller"), (5, 13.0, 1.0, "Almuerzo")] { l.push(ev(now, d, h, n, t)); }
        l.push(Ev { uid: "v".into(), title: "Año nuevo".into(), all_day: true, start: now.date().add_days(3), end: now.date().add_days(4), ..Default::default() });
        l[2].link = "https://meet.google.com/x".into();
        for t in ["Mandar presupuesto", "Corregir la planta baja del proyecto de la calle Mitre", "Comprar café"] { s.a.b.add_task(t); }
        s.a.b.d.tasks[1].pomos = 2;
        s.a.b.d.tasks[0].day = "2026-12-28".into();
        let x = s.a.b.add_task("Responder mails").unwrap();
        s.a.b.toggle(&x);
        let t1 = s.a.b.d.tasks[1].id.clone();
        s.a.b.focus_on(&t1, 0.0);
        now = now.add_min(4.0);
        set_now(now);
        s.a.b.tick();
        for x in ["Abrir el plano", "Medir el pasillo", "Mover la puerta"] { s.a.b.add_step(&t1, x); }
        s.a.b.toggle_step(&t1, 0);
        s.build();
        let n = { let mut n = String::new(); s.a.main().root.as_ref().unwrap().each(&mut |e: &El| if e.name.starts_with("Dividir en pasos: Corregir") { n = e.name.clone(); }); n };
        s.hit(&n);
        s.shot(&format!("pasos-{e}"));
        s.a.go(Page::Solo);
        s.shot(&format!("solo-{e}"));
        s.a.go(Page::Today);
        (s.a.b.d.phase, s.a.b.d.running) = (Phase::Idle, false);
        s.shot(&format!("quieto-{e}"));
        (s.a.b.d.phase, s.a.b.d.running) = (Phase::Focus, true);
        s.a.go(Page::Settings);
        s.shot(&format!("ajustes1-{e}"));
        s.a.go(Page::Today);
        s.a.b.d.tasks[1].steps.clear();
        crate::small::quick(&mut s.a);
        s.build();
        s.a.wins[QUICK].v.fill("idea", "Comprar cinta para la maqueta 18:30");
        s.build();
        s.save(QUICK, &format!("anotar-{e}"), &acrylic);
        s.a.wins[QUICK].hide();
        s.shot(&format!("hoy-{e}"));
        s.a.b.d.s.glass_pct = 30;
        s.a.set_glass(true);
        s.build();
        s.save(MAIN, &format!("cristal-{e}"), &desk);
        s.a.set_glass(false);
        let key = |q: i64| now.add_days(-q).key();
        let mut h = Habit { title: "Dibujar".into(), minutes: 30, at: "19:00".into(), ..Default::default() };
        s.a.b.save_habit(h.clone());
        h = s.a.b.d.habits[0].clone();
        h.created = "2026-11-01".into();
        for q in 1..12 { if q != 5 { h.log.insert(key(q), if q == 3 { 6 } else { 30 }); } }
        h.shielded.push(key(5));
        h.shields = 1;
        s.a.b.d.habits[0] = h;
        s.a.b.save_habit(Habit { title: "Hacer ejercicio".into(), minutes: 20, days: vec![1, 3, 5], ..Default::default() });
        s.a.b.save_habit(Habit { title: "Tomar agua".into(), ..Default::default() });
        let id = s.a.b.d.habits[2].id.clone();
        s.a.b.toggle_habit(&id);
        s.a.b.d.xp = 260;
        s.a.b.queue.clear();
        s.shot(&format!("hoy2-{e}"));
        s.a.go(Page::Streaks);
        s.shot(&format!("rachas-{e}"));
        s.a.go(Page::Forecast);
        s.shot(&format!("clima-{e}"));
        s.a.b.d.s.mod_order = ["tareas", "reloj", "agenda", "clima"].map(String::from).to_vec();
        s.a.b.d.s.modules.retain(|m| m != "pomodoro");
        s.a.go(Page::Today);
        s.shot(&format!("partes-{e}"));
        s.a.b.d.s.mod_order.clear();
        s.a.b.d.s.modules.push("pomodoro".into());
        s.a.go(Page::Week);
        s.shot(&format!("semana-{e}"));
        s.a.go(Page::Settings);
        s.scroll(640.0);
        s.shot(&format!("ajustes-{e}"));
    }
}
#[test]
#[ignore]
fn capturas_tamanos() {
    let _l = lab();
    mode(true);
    let now = start();
    let mut d = fresh();
    d.s.glass = false;
    d.s.city = "París".into();
    let mut s = shop(d);
    rainy(&mut s.a, now, 61);
    s.a.b.agenda.events = [(0, 9.5, 1.0, "Visita de obra"), (0, 15.0, 1.0, "Reunión con el cliente"), (1, 10.0, 2.0, "Entrega de planos"), (3, 9.0, 6.0, "Taller")].map(|(d, h, n, t)| Ev { cal: 0, ..ev(now, d, h, n, t) }).to_vec();
    for t in ["Mandar presupuesto", "Corregir la planta baja de la calle Mitre", "Comprar café", "Llamar a Ana 18:30", "Ordenar el escritorio"] { s.a.b.add_task(t); }
    s.a.b.save_habit(Habit { title: "Dibujar".into(), minutes: 30, ..Default::default() });
    s.a.b.queue.clear();
    use Page::*;
    for (p, w, h, n) in [(Today, 400, 728, "base"), (Today, 340, 620, "chica"), (Today, 250, 560, "angosto"), (Today, 340, 360, "bajo"), (Today, 760, 460, "ancho"), (Today, 760, 250, "ancho-bajo"), (Today, 340, 900, "alto"), (Streaks, 760, 460, "rachas"), (Forecast, 760, 460, "clima"), (Settings, 900, 600, "ajustes"), (Week, 900, 600, "semana"), (Solo, 340, 620, "solo")] {
        (s.a.b.d.s.win_w, s.a.b.d.s.win_h) = (w as f64, h as f64);
        s.page(p);
        s.shot(&format!("tam-{n}"));
        if n == "semana" {
            s.a.more = true;
            (s.a.b.d.s.win_w, s.a.b.d.s.win_h) = (400.0, 728.0);
            for i in 0..8 { s.page(Settings); s.scroll(i as f32 * 480.0); s.shot(&format!("aj-{i}")); }
            s.a.more = false;
        }
    }
    let mini = |s: &mut Shop, n: &str, m: &str, w: f64| { s.a.b.d.s.mini_mods = m.split(',').map(String::from).collect(); s.a.b.d.s.mini_w = w; s.page(Mini); s.shot(&format!("mini-{n}")); };
    mini(&mut s, "base", "reloj,clima", 268.0);
    mini(&mut s, "tareas", "tareas", 260.0);
    mini(&mut s, "hora", "reloj", 130.0);
    mini(&mut s, "pila", "reloj,clima,agenda,pomodoro,tareas", 260.0);
    mini(&mut s, "barra", "reloj,clima,agenda,pomodoro", 660.0);
    let id = s.a.b.d.tasks[1].id.clone();
    s.a.b.focus_on(&id, 0.0);
    set_now(now.add_min(9.0));
    s.a.b.tick();
    mini(&mut s, "foco", "reloj,clima,pomodoro,tareas", 260.0);
}
#[test]
#[ignore]
fn capturas_actividad() {
    for dark in [true, false] {
        let _l = lab();
        let now = Time::new(2026, 12, 30, 16, 20);
        set_now(now);
        let mut d = Data { day_said: today(), ..fresh() };
        mode(dark);
        d.s.glass = false;
        let mut s = shop(d);
        let tail = if dark { "" } else { "-claro" };
        let f = |n: &str| format!("act-{n}{tail}");
        s.a.go(Page::Activity);
        s.shot(&f("inicio"));
        for (q, k) in [1.0, 1.3, 0.8, 0.35, 0.5, 1.2, 1.1, 0.9, 1.0, 0.4, 0.6, 1.2f64].iter().enumerate() {
            let mut u = UseDay::default();
            for (j, (key, name, n)) in [("app:revit.exe", "Autodesk Revit", 7800.0), ("web:instagram.com", "", 2040.0), ("web:mail.google.com", "", 1500.0), ("app:whatsapp.exe", "WhatsApp", 1260.0), ("web:youtube.com", "", 3000.0), ("app:excel.exe", "Microsoft Excel", 1900.0), ("web:archdaily.com", "", 900.0), ("app:juego.exe", "Stardew Valley", 2400.0f64)].iter().enumerate() {
                u.secs.insert(key.to_string(), (n * k * (1.0 + 0.25 * ((q * 2 + j) as f64).sin())) as i32);
                if !name.is_empty() { s.a.b.act.log.names.insert(key.to_string(), name.to_string()); }
            }
            let mut left = u.total();
            for h in 9..24 { if left <= 0 { break; } let t = left.min((3600.0 * (0.55 + 0.45 * (h as f64 * 1.7).sin())) as i32); u.hours[h] = t; left -= t; }
            s.a.b.act.log.days.insert(now.add_days(-(q as i64)).key(), u);
        }
        s.a.b.d.marks.insert("app:revit.exe".into(), "sirve".into());
        s.a.b.d.marks.insert("app:juego.exe".into(), "distrae".into());
        s.a.b.d.track = true;
        for (k, m) in [("web:instagram.com", 45), ("app:juego.exe", 30), ("web:tiktok.com", 0)] { let id = s.a.b.add_limit(k).unwrap(); let l = s.a.b.limit_mut(&id).unwrap(); l.min = m; l.in_work = k.contains("insta"); }
        s.shot(&f("dia"));
        s.scroll(330.0);
        s.shot(&f("dia2"));
        s.hit("Cambiar límite de Instagram");
        s.shot(&f("limite"));
        s.hit("Cerrar límite de Instagram");
        s.scroll(0.0);
        s.hit("Abrir YouTube");
        s.scroll(160.0);
        s.shot(&f("fila"));
        s.hit("Cerrar YouTube");
        s.hit("Ver semana");
        s.scroll(0.0);
        s.shot(&f("semana"));
        for (w, h, n) in [(760.0, 560.0, "ancho"), (250.0, 560.0, "angosto")] { (s.a.b.d.s.win_w, s.a.b.d.s.win_h) = (w, h); s.a.go(Page::Today); s.a.go(Page::Activity); s.shot(&f(n)); }
        (s.a.b.d.s.win_w, s.a.b.d.s.win_h) = (400.0, 728.0);
        s.a.b.d.s.modules.push("actividad".into());
        s.a.b.d.s.mini_mods.push("actividad".into());
        s.a.b.add_task("Mandar presupuesto");
        s.a.go(Page::Today);
        s.shot(&f("hoy"));
        s.a.go(Page::Mini);
        s.shot(&f("mini"));
        s.a.b.act.now = Some(Seen { app: "juego.exe".into(), name: "Stardew Valley".into(), hwnd: 1, ..Default::default() });
        s.a.b.tick();
        crate::small::sync(&mut s.a);
        s.a.cover.at = (0, 0, 1350, 840);
        s.a.wins[COVER].want = true;
        s.build();
        s.save(COVER, &f("pausa"), &acrylic);
    }
}
#[test]
#[ignore]
fn capturas_proyectos() {
    for dark in [false, true] {
        let _l = lab();
        let zero = Time::new(2026, 12, 21, 17, 0);
        set_now(zero);
        let mut d = fresh();
        mode(dark);
        d.s.glass = false;
        d.s.modules.retain(|m| m != "clima");
        let mut s = shop(d);
        let e = if dark { "oscuro" } else { "claro" };
        let f = |n: &str| format!("py-{n}-{e}");
        s.a.go(Page::Projects);
        s.shot(&f("vacio"));
        s.hit("Planear proyecto");
        macro_rules! draft { ($d:ident, $($x:tt)*) => { { let $d = s.a.b.d.draft.as_mut().unwrap(); $($x)*; s.a.main().fields.clear(); } } }
        draft!(d, d.title = "Retrato de Ana al óleo".into(); d.goal = "Un retrato de 40x50, con fondo liso, colgado en la sala".into());
        s.shot(&f("plan1"));
        s.hit("Siguiente");
        draft!(d, d.limit = 21; d.days = vec![1, 3, 5, 6]);
        s.shot(&f("plan2"));
        s.hit("Siguiente");
        draft!(d, for (t, n) in [("Boceto y composición", 60), ("Mancha de color", 120), ("Cara y manos", 240), ("Fondo", 120), ("Barniz y marco", 60)] { d.parts.push(Part { title: t.into(), size: n, ..Default::default() }); } d.parts[4].extra = true);
        s.shot(&f("plan3mal"));
        draft!(d, d.parts[3].size = 60);
        s.shot(&f("plan3"));
        draft!(d, d.mins = 60);
        s.hit("Empezar hoy");
        let p = s.a.b.active().unwrap().clone();
        for x in [0, 2, 4] { set_now(zero.add_days(x)); s.a.b.add_time(&p.parts[(x > 0) as usize].id, if x == 2 { 35 } else { 60 }); }
        s.a.b.toggle_part(&p.parts[0].id);
        set_now(zero.add_days(5));
        s.a.b.add_time(&p.parts[1].id, 20);
        s.a.b.add_idea(&p.id, "Retrato de la hermana, a juego");
        s.a.b.queue.clear();
        s.a.b.add_task("Mandar presupuesto");
        s.shot(&f("sigue"));
        s.scroll(1e5);
        s.shot(&f("sigue2"));
        s.hit("Intercambiar");
        s.shot(&f("cambio"));
        s.hit("Volver");
        s.a.go(Page::Today);
        s.shot(&f("hoy"));
        s.a.b.start_part(&p.parts[1].id, 0.0);
        set_now(now().add_min(4.0));
        s.a.go(Page::Solo);
        s.shot(&f("solo"));
        s.a.go(Page::Projects);
        s.a.b.tick();
        s.shot(&f("foco"));
        s.a.b.stop();
        set_now(now().add_days(9));
        s.hit("Abrir Cara y manos");
        s.shot(&f("recorte"));
        s.a.go(Page::Week);
        s.scroll(1e5);
        s.shot(&f("semana"));
        s.a.go(Page::Projects);
        set_now(Time::new(2027, 1, 11, 17, 0));
        s.a.b.save();
        s.shot(&f("fin"));
        s.hit("Cerrar proyecto");
        s.shot(&f("cierre"));
        s.hit("Terminado en parte");
        let q = s.a.b.project_mut(&p.id).unwrap();
        for x in &mut q.parts { x.spent = x.size as f64 * 1.6; }
        for t in ["x", "y"] { q.parts.push(Part { title: t.into(), done: true, size: 60, spent: 95.0, ..Default::default() }); }
        s.shot(&f("historia"));
    }
}
#[test]
#[ignore]
fn capturas_enfasis() {
    for (light, accent) in [(true, 0xC30052), (false, 0xF7630C), (true, 0x107C10), (false, 0xFFF100)] {
        let _l = lab();
        theme::set(light, accent);
        let now = start();
        let mut d = fresh();
        d.s.glass = false;
        d.s.city = "París".into();
        let mut s = shop(d);
        sky(&mut s.a, now, 2, &|_| 12, &|_| 0, &|_| 2);
        s.a.b.agenda.events = vec![Ev { cal: 0, ..ev(now, 0, 9.5, 1.0, "Visita de obra") }, Ev { cal: 0, ..ev(now, 0, 17.0, 1.0, "Reunión") }];
        for x in ["Mandar presupuesto", "Corregir la planta baja", "Comprar café"] { s.a.b.add_task(x); }
        let (a, b) = (s.a.b.d.tasks[2].id.clone(), s.a.b.d.tasks[1].id.clone());
        s.a.b.toggle(&a);
        s.a.b.focus_on(&b, 0.0);
        set_now(now.add_min(6.0));
        s.a.b.tick();
        s.a.b.queue.clear();
        s.shot(&format!("enfasis-{accent:06X}"));
    }
}
/// La misma escena que el dibujo aprobado.
#[test]
#[ignore]
fn capturas_modelo() {
    for dark in [true, false] {
        let _l = lab();
        mode(dark);
        let now = Time::new(2026, 12, 29, 14, 40);
        set_now(now);
        let mut d = fresh();
        (d.s.glass, d.s.game, d.s.city, d.cycle) = (false, false, "París".into(), 1);
        let mut s = shop(d);
        sky(&mut s.a, now, 61, &|_| 12, &|_| 80, &|_| 61);
        for (h, n, t) in [(9.5, 1.0, "Visita de obra"), (11.1, 0.5, "Dentista"), (15.0, 1.0, "Reunión con el cliente"), (18.1, 1.5, "Yoga")] { s.a.b.agenda.events.push(Ev { cal: 0, ..ev(now, 0, h, n, t) }); }
        for x in ["Corregir la planta baja", "Mandar presupuesto", "Comprar café", "Llamar a Ana"] { s.a.b.add_task(x); }
        s.a.b.d.tasks[1].day = "2026-12-28".into();
        let l: Vec<String> = s.a.b.d.tasks.iter().map(|x| x.id.clone()).collect();
        s.a.b.toggle(&l[3]);
        s.a.b.focus_on(&l[0], 0.0);
        set_now(now.add_min(4.0));
        s.a.b.tick();
        s.a.b.queue.clear();
        s.shot(if dark { "modelo-oscuro" } else { "modelo-claro" });
        // Con el cursor sobre la segunda tarea.
        let r = s.a.main().rect(&format!("c:{}", l[1])).unwrap();
        s.a.main().moved(Some((r.x + 120.0, r.y + 9.0)));
        s.shot(if dark { "encima-oscuro" } else { "encima-claro" });
        s.a.main().moved(None);
        crate::lang::set("en");
        s.shot(if dark { "ingles-oscuro" } else { "ingles-claro" });
        s.a.go(Page::Settings);
        s.a.more = true;
        s.scroll(1100.0);
        s.shot(if dark { "ingles-ajustes-oscuro" } else { "ingles-ajustes-claro" });
        crate::lang::set("es");
    }
}
#[test]
#[ignore]
fn capturas_avisos() {
    for dark in [true, false] {
    let _l = lab();
    mode(dark);
    start();
    let mut s = shop(fresh());
    for (i, n) in [
        Notice::new("a", "En 15 min", "Reunión con el cliente por la casa · 15:00").kind(Kind::Meeting).add("Entendido", Act::Ok).add("Avisar en 5 min", Act::Ok),
        Notice::new("b", "Fin del foco", "Descanso: 5 min.").kind(Kind::Timer).add("Descansar", Act::Ok).add("5 min más", Act::Ok),
        Notice::new("c", "Siguiente tarea", "Mandar presupuesto").add("Empezar 5 min", Act::Ok).add("Ahora no", Act::Ok),
        Notice::new("d", "Dibujar", "Racha: 4. Con 5 min cuenta.").kind(Kind::Timer).add("Empezar", Act::Ok).add("Solo 5", Act::Ok).add("Avisar en 10 min", Act::Ok),
    ].into_iter().enumerate() {
        s.a.b.queue.clear();
        s.a.b.show(n);
        s.build();
        s.save(TOAST, &format!("aviso-{i}{}", if dark { "" } else { "-claro" }), &acrylic);
    }
    }
}
