//! Las reglas de siempre: lo que daba la versión anterior lo tiene que dar esta.
use crate::activity::*;
use crate::agenda::{clean_url, Ev};
use crate::brain::*;
use crate::data::*;
use crate::ics;
use crate::lang;
use crate::projects::Pace;
use crate::time::*;
use std::sync::{Mutex, MutexGuard};

static ONE: Mutex<()> = Mutex::new(());
/// El idioma y el estado del disco son de todo el programa: las pruebas van de a una, cada una con su carpeta.
pub struct Lab(#[allow(dead_code)] MutexGuard<'static, ()>);
pub fn lab() -> Lab {
    let g = ONE.lock().unwrap_or_else(|e| e.into_inner());
    let p = std::env::temp_dir().join(format!("enfoca-test-{}", new_id()));
    std::fs::create_dir_all(&p).unwrap();
    set_dir(p);
    lang::set("es");
    FAILED.store(false, std::sync::atomic::Ordering::SeqCst);
    Lab(g)
}
impl Drop for Lab { fn drop(&mut self) { lang::set("es"); flush(); let _ = std::fs::remove_dir_all(dir()); } }
fn at(y: i32, m: i32, d: i32, h: i32, mi: i32) -> Time { let t = Time::new(y, m, d, h, mi); set_now(t); t }
pub fn fresh() -> Data { let mut d = Data { welcomed: true, greeted_day: today(), tomorrow_day: today(), ..Default::default() }; d.s.volume = 0; d }
fn brain(d: Data) -> Brain { Brain::new(d, Place::default()) }
fn reopen() -> Brain { flush(); brain(load().unwrap().0) }
fn run(b: &mut Brain, s: f64) { for _ in 0..(s * 2.0).ceil() as i64 { set_now(now() + SEC / 2); b.tick(); } }
fn top(b: &Brain) -> &str { b.current().map_or("", |n| &n.title) }
fn press(b: &mut Brain, i: usize) { let k = b.current().expect("sin aviso").key.clone(); b.answer(&k, Some(i)); }
fn close(b: &mut Brain) { let k = b.current().unwrap().key.clone(); b.answer(&k, None); }
fn has(b: &Brain, k: &str) -> bool { b.queue.iter().any(|q| q.key == k) }

// ---------- Calendario ----------
const NY: &str = "BEGIN:VTIMEZONE\r\nTZID:America/New_York\r\nBEGIN:DAYLIGHT\r\nTZOFFSETFROM:-0500\r\nTZOFFSETTO:-0400\r\nDTSTART:19700308T020000\r\nRRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=2SU\r\nEND:DAYLIGHT\r\nBEGIN:STANDARD\r\nTZOFFSETFROM:-0400\r\nTZOFFSETTO:-0500\r\nDTSTART:19701101T020000\r\nRRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=1SU\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
fn e(s: &str) -> String { format!("BEGIN:VEVENT\r\n{}\r\nEND:VEVENT\r\n", s.replace('|', "\r\n")) }
fn r(body: &str, a: &str, b: &str) -> Vec<Ev> { ics::read(&format!("BEGIN:VCALENDAR\r\nX-WR-CALNAME:yo@x.com\r\n{NY}{body}END:VCALENDAR\r\n"), Time::from_key(a).unwrap(), Time::from_key(b).unwrap()).unwrap() }
fn d(l: Vec<Ev>) -> String { l.iter().map(|e| e.start.key()[5..].to_string()).collect::<Vec<_>>().join(" ") }
fn utc(s: &str) -> Time { Time::from_iso(s).unwrap().to_local() }

#[test]
fn calendario() {
    let _l = lab();
    let l = r(&e("UID:1|DTSTART;TZID=America/New_York:20260706T090000|DTEND;TZID=America/New_York:20260706T100000|SUMMARY:Hola\\, mun\r\n do"), "2026-07-01", "2026-07-20");
    assert_eq!((l[0].start, l[0].title.as_str(), l[0].end - l[0].start), (utc("2026-07-06T13:00"), "Hola, mundo", HOUR));
    let l = r(&e("UID:1|DTSTART;TZID=America/New_York:20260706T090000|RRULE:FREQ=WEEKLY;BYDAY=MO|SUMMARY:a"), "2026-12-01", "2026-12-16");
    assert_eq!((l[0].start, l.len()), (utc("2026-12-07T14:00"), 2));
    let one = |rule: &str, a, b| d(r(&e(&format!("UID:1|{rule}|SUMMARY:a")), a, b));
    assert_eq!(one("DTSTART:20261201T150000Z|RRULE:FREQ=WEEKLY;INTERVAL=2;BYDAY=TU,TH", "2026-12-01", "2026-12-31"), "12-01 12-03 12-15 12-17 12-29");
    assert_eq!(one("DTSTART:20261201T150000Z|RRULE:FREQ=DAILY;COUNT=3", "2026-12-02", "2026-12-31"), "12-02 12-03");
    assert_eq!(one("DTSTART;TZID=America/New_York:20261201T220000|RRULE:FREQ=DAILY;UNTIL=20261204T030000Z", "2026-11-01", "2026-12-31").split(' ').count(), 3);
    assert_eq!(one("DTSTART;VALUE=DATE:20260130|RRULE:FREQ=MONTHLY;BYDAY=-1FR", "2026-10-01", "2026-12-31"), "10-30 11-27 12-25");
    assert_eq!(one("DTSTART;VALUE=DATE:20260831|RRULE:FREQ=MONTHLY", "2026-08-01", "2026-12-31"), "08-31 10-31");
    assert_eq!(one("DTSTART;VALUE=DATE:19920229|RRULE:FREQ=YEARLY", "2027-01-01", "2028-12-31"), "02-29");
    assert_eq!(one("DTSTART;VALUE=DATE:20261001|RRULE:FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1", "2026-10-01", "2026-12-01"), "10-30 11-30");
    let l = r(&(e("UID:1|DTSTART:20261201T150000Z|DTEND:20261201T160000Z|RRULE:FREQ=DAILY;COUNT=4|EXDATE:20261202T150000Z|SUMMARY:a")
        + &e("UID:1|RECURRENCE-ID:20261203T150000Z|DTSTART:20261203T180000Z|DTEND:20261203T190000Z|SUMMARY:movida")
        + &e("UID:1|RECURRENCE-ID:20261204T150000Z|DTSTART:20261204T150000Z|STATUS:CANCELLED|SUMMARY:x")), "2026-11-30", "2026-12-31");
    assert_eq!(l.iter().map(|e| e.title.as_str()).collect::<Vec<_>>(), ["a", "movida"]);
    assert_eq!(l[1].start, utc("2026-12-03T18:00"));
    assert!(r(&e("UID:1|DTSTART:20261201T150000Z|SUMMARY:a|ATTENDEE;PARTSTAT=DECLINED;CN=\"a:b\":mailto:yo@x.com"), "2026-11-30", "2026-12-31").is_empty());
    let l = r(&e("UID:1|DTSTART;VALUE=DATE:20261229|DTEND;VALUE=DATE:20261231|SUMMARY:viaje|DESCRIPTION:ver https://meet.google.com/abc-defg-hij\\nchau"), "2026-12-30", "2026-12-31");
    assert!(l.len() == 1 && l[0].all_day && l[0].link == "https://meet.google.com/abc-defg-hij");
    let good = e("UID:2|DTSTART:20261201T150000Z|SUMMARY:b");
    for bad in ["UID:1|DTSTART:basura|SUMMARY:a", "UID:1|RECURRENCE-ID:basura|DTSTART:20261201T150000Z|SUMMARY:a", "UID:1|DTSTART:20261201T150000Z|RRULE:FREQ=DAILY;INTERVAL=99999999999|SUMMARY:a", "UID:1|DTSTART:20261201T150000Z|DURATION:P99999999999999999W|SUMMARY:ñ", "UID:1|DTSTART:20261201T150000Z|RRULE:FREQ=WEEKLY;BYDAY=ñ|SUMMARY:a"] {
        assert!(r(&(e(bad) + &good), "2026-11-30", "2026-12-31").iter().any(|e| e.title == "b"), "{bad}");
    }
    // Series viejas: arrancar cerca de hoy no cambia los días (con COUNT enorme cuenta desde el principio).
    for rr in ["FREQ=DAILY;INTERVAL=3", "FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,TH", "FREQ=WEEKLY;INTERVAL=3;WKST=SU;BYDAY=SU,SA", "FREQ=MONTHLY;INTERVAL=4;BYMONTHDAY=31", "FREQ=MONTHLY;BYDAY=-1FR", "FREQ=YEARLY;INTERVAL=11;BYMONTH=12;BYDAY=1MO", "FREQ=DAILY;BYMONTH=12;INTERVAL=2"] {
        let o = format!("DTSTART;TZID=America/New_York:20150131T233000|RRULE:{rr}");
        let x = one(&o, "2026-01-01", "2027-02-01");
        assert!(!x.is_empty() && x == one(&(o + ";COUNT=90000"), "2026-01-01", "2027-02-01"), "{rr}");
    }
    for u in ["hola", "http://x.com/a.ics", "https://calendar.google.com/calendar/embed?src=x"] { assert!(clean_url(u).is_err(), "{u}"); }
    assert_eq!(clean_url(" webcal://x.com/a.ics ").unwrap(), "https://x.com/a.ics");
    assert!(ics::read("hola", Time(0), Time(1)).is_none());
}

// ---------- Motor ----------
#[test]
fn pomodoro_y_avisos() {
    let _l = lab();
    at(2026, 12, 29, 10, 0);
    let mut b = brain(Data { tomorrow_day: String::new(), ..fresh() });
    let t1 = b.add_task("Planos").unwrap();
    let t2 = b.add_task("Mail").unwrap();
    b.focus_on(&t2, 0.0);
    assert_eq!(b.visible()[0].title, "Mail");
    run(&mut b, 60.0);
    b.play_pause();
    let left = b.seconds_left();
    run(&mut b, 100.0);
    assert_eq!(b.seconds_left(), left);
    b.play_pause();
    run(&mut b, left + 1.0);
    assert_eq!(top(&b), "Fin del foco");
    assert_eq!(b.task(&t2).unwrap().pomos + b.d.pomos_today, 2);
    run(&mut b, 21.0);
    assert_eq!(b.current().unwrap().level, 1);
    run(&mut b, 90.0);
    assert_eq!(b.current().unwrap().level, 3);
    press(&mut b, 0);
    assert!(b.resting());
    run(&mut b, 241.0);
    assert_eq!(top(&b), "Queda 1 minuto");
    run(&mut b, 60.0);
    assert_eq!(top(&b), "Fin del descanso");
    press(&mut b, 0);
    assert_eq!(b.focus_task().unwrap().id, t2);
    b.agenda.events.push(Ev { uid: "r".into(), title: "Obra".into(), start: now() + 20 * MIN, end: now() + HOUR, link: "https://meet.google.com/x".into(), ..Default::default() });
    let c = b.clash().unwrap().start;
    b.fit_before(c);
    assert_eq!((b.seconds_left() / 60.0).round(), 18.0);
    assert!(b.clash().is_none());
    run(&mut b, 301.0);
    assert_eq!(top(&b), "En 15 min");
    press(&mut b, 1);
    assert!(b.current().is_none());
    run(&mut b, 301.0);
    assert_eq!(top(&b), "En 10 min");
    run(&mut b, 300.0);
    assert_eq!(top(&b), "En 5 min");
    run(&mut b, 300.0);
    let n = b.current().unwrap();
    assert_eq!((n.title.as_str(), n.kind, n.actions[0].0.as_str()), ("Empieza ahora", Kind::Meeting, "Entrar"));
    close(&mut b);
    assert_eq!(b.current().unwrap().key, "timer");
    b.stop();
    run(&mut b, 1800.0);
    assert!(b.current().is_none(), "en reunión no molesta");
    for _ in 0..7200 { if b.current().is_some() { break; } run(&mut b, 0.5); }
    assert_eq!(b.current().unwrap().key, "nag");
    b.away = true;
    close(&mut b);
    run(&mut b, 3600.0);
    assert!(b.current().is_none(), "si no estás, no");
    b.away = false;
    b.toggle(&t1);
    set_now(now() + DAY);
    b.tick();
    assert_eq!(b.d.tasks.iter().map(|t| t.title.as_str()).collect::<Vec<_>>(), ["Mail"]);
    assert_eq!(b.current().unwrap().key, "hola");
}

#[test]
fn rutinas_y_puntos() {
    let _l = lab();
    at(2026, 12, 1, 10, 0);
    let mut b = brain(Data { tomorrow_day: "x".into(), ..fresh() });
    fn next(b: &mut Brain) { b.queue.clear(); set_now(now().date() + DAY + 10 * HOUR); b.d.greeted_day = today(); b.tick(); }
    let h = Habit { title: "Dibujar".into(), minutes: 30, at: "19:00".into(), ..Default::default() };
    let h1 = h.id.clone();
    b.save_habit(h);
    macro_rules! h { () => { b.habit(&h1).unwrap() } }
    b.start_habit(&h1, 0.0);
    assert_eq!(b.seconds_left(), 1500.0);
    run(&mut b, 361.0);
    b.stop();
    assert_eq!((h!().done(now()), h!().kept(now()), h!().full(now()), h!().streak(), b.d.xp), (6, true, false, 1, 8));
    b.start_habit(&h1, 0.0);
    assert_eq!(b.seconds_left(), 1440.0);
    run(&mut b, 24.0 * 60.0 + 1.0);
    assert!(h!().full(now()) && b.d.wins_today == 1 && b.d.focus_habit.is_empty());
    b.queue.clear();
    b.stop();
    b.toggle_habit(&h1);
    assert_eq!((h!().streak(), b.d.wins_today), (0, 0));
    b.toggle_habit(&h1);
    for i in 0..6 { next(&mut b); assert_eq!(h!().streak(), i + 1); b.toggle_habit(&h1); }
    assert_eq!((h!().streak(), h!().shields), (7, 1));
    b.toggle_habit(&h1);
    assert_eq!(h!().shields, 0);
    b.toggle_habit(&h1);
    assert_eq!(h!().shields, 1);
    next(&mut b);
    next(&mut b);
    assert_eq!((h!().streak(), h!().shields), (7, 0));
    next(&mut b);
    assert_eq!((h!().streak(), h!().best), (0, 7));
    let g = Habit { title: "Gym".into(), days: vec![1, 3, 5], ..Default::default() }; // jueves 10
    let gym = g.id.clone();
    b.save_habit(g);
    next(&mut b);
    b.toggle_habit(&gym);
    for _ in 0..3 { next(&mut b); }
    assert_eq!(b.habit(&gym).unwrap().streak(), 1);
    b.queue.clear();
    set_now(now().date() + 18 * HOUR + 59 * MIN);
    b.tick();
    b.queue.clear();
    run(&mut b, 62.0);
    assert_eq!(top(&b), "Dibujar");
    press(&mut b, 1);
    assert_eq!(b.seconds_left(), 300.0);
    run(&mut b, 301.0);
    assert_eq!((top(&b), b.d.pomos_today), ("Se terminó el tiempo", 0));
    press(&mut b, 0);
    assert_eq!(b.seconds_left(), 1200.0);
    b.stop();
    b.d.habits[0].set_minutes(0);
    assert!(h!().kept(now()));
    let tk = b.add_task("Llamar a Ana a las 20:15").unwrap();
    assert_eq!((b.task(&tk).unwrap().title.as_str(), b.task(&tk).unwrap().at.as_str()), ("Llamar a Ana", "20:15"));
    for (s, t, a) in [("Capítulo 3", "Capítulo 3", ""), ("plano 1:50", "plano 1:50", ""), ("cena a la 1:50", "cena", "01:50"), ("gym 9:05", "gym", "09:05"), ("call Bob at 18:30", "call Bob", "18:30"), ("20:15", "20:15", ""), ("x 24:00", "x 24:00", "")] {
        let id = b.add_task(s).unwrap();
        assert_eq!((b.task(&id).unwrap().title.as_str(), b.task(&id).unwrap().at.as_str()), (t, a), "{s}");
        b.delete(&id);
    }
    b.queue.clear();
    set_now(now().date() + 20 * HOUR + 14 * MIN + 50 * SEC);
    run(&mut b, 15.0);
    assert_eq!(b.current().unwrap().body, "Llamar a Ana");
    press(&mut b, 1);
    run(&mut b, 30.0);
    let k = format!("t:{tk}");
    assert!(!has(&b, &k));
    b.queue.clear();
    run(&mut b, 600.0);
    assert!(has(&b, &k));
    let xp = b.d.xp;
    b.toggle(&tk);
    assert_eq!(b.d.xp - xp, 10);
    b.toggle(&tk);
    assert_eq!(b.d.xp, xp);
    b.d.xp = 59;
    b.queue.clear();
    b.toggle(&tk);
    assert_eq!((b.level(), top(&b)), (2, "Nivel 2"));
    b.store();
    flush();
    let (q, _) = load().unwrap();
    assert_eq!(q, b.d, "lo guardado vuelve igual");
}

#[test]
fn avisos_que_se_pisan_y_disco() {
    let _l = lab();
    at(2026, 12, 29, 10, 0);
    fn put(b: &mut Brain, id: &str, m: i64) { b.agenda.events.push(Ev { uid: id.into(), title: id.into(), start: now() + m * MIN, end: now() + (m + 45) * MIN, link: "https://meet.google.com/x".into(), ..Default::default() }); }
    let mut b = brain(fresh());
    put(&mut b, "A", 16);
    put(&mut b, "B", 21);
    run(&mut b, 60.0 * 14.0);
    assert!(b.current().unwrap().body.starts_with('A'));
    run(&mut b, 240.0);
    assert!(b.current().unwrap().body.starts_with('B') && top(&b) == "En 3 min");
    let mut q = fresh();
    q.s.leads = vec![15];
    b = brain(q);
    put(&mut b, "C", 16);
    run(&mut b, 62.0);
    assert_eq!((top(&b), b.current().unwrap().actions[0].0.as_str()), ("En 15 min", "Entendido"));
    run(&mut b, 600.0);
    assert_eq!((top(&b), b.current().unwrap().actions[0].0.as_str()), ("En 5 min", "Entrar"));
    b = brain(fresh());
    b.start(Phase::Focus, 0.0);
    set_now(now() + 3 * HOUR);
    b.tick();
    assert!(b.d.pomos_today == 1 && b.d.phase == Phase::Idle && b.current().is_none());
    b.start(Phase::Focus, 0.0);
    set_now(now() + DAY);
    (b.d.greeted_day, b.d.tomorrow_day) = (today(), today());
    b = brain(b.d);
    b.tick();
    assert!(b.d.pomos_today == 0 && b.d.phase == Phase::Idle);

    use std::os::windows::fs::OpenOptionsExt;
    flush();
    let f = dir().join("datos.json");
    let mut q = fresh();
    q.tasks.push(Task { title: "importante".into(), ..Default::default() });
    for _ in 0..2 { save(&q, &Place::default()); flush(); }
    let lock = std::fs::OpenOptions::new().read(true).share_mode(0).open(&f).unwrap();
    assert!(load().is_err(), "bloqueado: no abre una copia vieja");
    save(&q, &Place::default());
    flush();
    assert!(FAILED.load(std::sync::atomic::Ordering::SeqCst));
    drop(lock);
    save(&q, &Place { x: Some(-12.5), y: None });
    flush();
    let (q2, p) = load().unwrap();
    assert!(!FAILED.load(std::sync::atomic::Ordering::SeqCst) && q2.tasks[0].title == "importante" && p.x == Some(-12.5) && p.y.is_none());
    std::fs::write(&f, "{roto").unwrap();
    assert_eq!(load().unwrap().0.tasks.len(), 1, "recupera la copia");
    std::fs::write(f.with_extension("json.bak"), "{roto 2").unwrap();
    set_now(now() + SEC);
    assert!(load().unwrap().0.tasks.is_empty());
    assert_eq!(std::fs::read_dir(dir()).unwrap().filter(|e| e.as_ref().unwrap().file_name().to_string_lossy().starts_with("danado-")).count(), 3);
    assert_eq!(unprotect(&protect("https://sí").unwrap()).unwrap(), "https://sí");
    // Datos de la versión 1, sin nada de lo nuevo.
    std::fs::write(&f, r#"{"D":{"S":{"Dark":true,"Tone":"Marimba","PetName":"Lolo","PetSize":140,"Calendars":[{"Name":"yo","Secret":"abc"}]},"Tasks":[{"Id":"1","Title":"limpiar la casa","Day":"2026-12-01"}],"Habits":null},"X":"10","Y":""}"#).unwrap();
    let (o, p) = load().unwrap();
    assert!(o.tasks[0].title == "limpiar la casa" && o.s.calendars.len() == 1 && o.habits.is_empty() && o.s.tone == "Marimba" && o.s.glass && o.s.modules.len() == 5 && p.x == Some(10.0));
}

#[test]
fn lo_pospuesto_sobrevive() {
    let _l = lab();
    at(2026, 12, 29, 15, 0);
    let mut b = brain(fresh());
    let ev = Ev { uid: "m".into(), title: "Obra".into(), start: now() + 14 * MIN, end: now() + HOUR, ..Default::default() };
    b.agenda.events.push(ev.clone());
    let tk = b.add_task("Regar 15:01").unwrap();
    b.add_step(&tk, "llenar la jarra");
    b.save_habit(Habit { title: "Agua".into(), at: "15:02".into(), ..Default::default() });
    run(&mut b, 1.0);
    press(&mut b, 1);
    run(&mut b, 125.0);
    assert_eq!(b.queue.iter().find(|q| q.key == format!("t:{tk}")).unwrap().body, "Regar. Primer paso pendiente: llenar la jarra");
    for q in b.queue.clone() { b.answer(&q.key, Some(q.actions.len() - 1)); }
    assert_eq!((b.d.snoozes.len(), b.queue.len()), (3, 0));
    b = reopen();
    b.agenda.events.push(ev.clone());
    run(&mut b, 30.0);
    assert!(b.queue.is_empty());
    run(&mut b, 200.0);
    assert_eq!(b.current().unwrap().key, format!("ev:{}", ev.key()));
    run(&mut b, 480.0);
    assert_eq!((b.queue.iter().filter(|q| q.key.as_bytes()[1] == b':').count(), b.d.snoozes.len()), (2, 0));
    assert_eq!(reopen().d.tasks[0].next().unwrap().title, "llenar la jarra");
}

fn plan(sizes: &[i32]) -> Project { Project { title: "Retrato".into(), goal: "Colgado".into(), limit: 7, mins: 60, days: (0..7).collect(), parts: sizes.iter().enumerate().map(|(i, s)| Part { title: format!("P{i}"), size: *s, ..Default::default() }).collect(), ..Default::default() } }
fn launch(b: &mut Brain, p: Project) -> Option<String> { let id = p.id.clone(); b.d.draft = Some(p); b.launch(&id).then_some(id) }

#[test]
fn proyectos() {
    let _l = lab();
    at(2026, 12, 7, 10, 0); // lunes
    let mut b = brain(fresh());
    fn to(b: &mut Brain, days: i64, h: i64) { set_now(now().date() + days * DAY + h * HOUR); (b.d.greeted_day, b.d.tomorrow_day) = (today(), today()); b.tick(); }
    macro_rules! pr { ($id:expr) => { b.project(&$id).unwrap() } }
    // planear
    let mut p = plan(&[240, 240]);
    assert_eq!(b.plan_problem(&p), "Lo imprescindible se pasa por 1 h.");
    assert!(launch(&mut b, p.clone()).is_none());
    p.parts[1].extra = true;
    assert_eq!(b.plan_problem(&p), "");
    assert_eq!(b.plan_problem(&Project { limit: 3, days: vec![0], ..plan(&[60, 60]) }), "Ninguno de los días elegidos cae en ese plazo.");
    assert_eq!(b.plan_problem(&plan(&[60])), "Divídelo en 2 partes o más.");
    let mut ex = plan(&[60, 60]);
    for x in &mut ex.parts { x.extra = true; }
    assert_ne!(b.plan_problem(&ex), "");
    p.limit = 90;
    let id = launch(&mut b, p).unwrap();
    assert_eq!((pr!(id).to() - pr!(id).from()) / DAY, 20);
    b.discard(&id);
    // en marcha
    let mut p = plan(&[120, 60, 60]);
    p.parts[2].extra = true;
    let parts: Vec<String> = p.parts.iter().map(|x| x.id.clone()).collect();
    let id = launch(&mut b, p).unwrap();
    macro_rules! p { () => { b.project(&id).unwrap() } }
    assert!(b.active().unwrap().id == id && p!().end == "2026-12-13" && p!().days_left() == 7 && p!().budget() == 420);
    assert_eq!(b.pace(p!()), Pace::Good);
    let other = launch(&mut b, plan(&[60, 60])).unwrap();
    assert_eq!(pr!(other).state, "espera");
    b.start_part(&parts[0], 0.0);
    run(&mut b, 601.0);
    b.stop();
    assert_eq!((p!().parts[0].spent, p!().done(now()), p!().time_left()), (10.0, 10, 410));
    b.add_time(&parts[0], 50);
    assert_eq!((p!().parts[0].spent, p!().done(now())), (60.0, 60));
    assert!((p!().work_done() - 0.25).abs() < 1e-3);
    let t = b.add_task("otra cosa").unwrap();
    b.focus_on(&t, 0.0);
    run(&mut b, 300.0);
    b.start_part(&parts[1], 0.0);
    assert_eq!(p!().parts[1].spent, 0.0);
    let hb = Habit { title: "H".into(), minutes: 30, ..Default::default() };
    let h = hb.id.clone();
    b.save_habit(hb);
    b.focus_on(&t, 0.0);
    run(&mut b, 300.0);
    b.start_habit(&h, 0.0);
    assert_eq!(b.habit(&h).unwrap().done(now()), 0);
    b.stop();
    b.start_part(&parts[1], 0.0);
    run(&mut b, 1501.0);
    assert_eq!(top(&b), "Fin del foco");
    press(&mut b, 0);
    run(&mut b, 301.0);
    assert_eq!(b.current().unwrap().body, "Sigue: P1");
    press(&mut b, 0);
    assert_eq!(b.focus_part().unwrap().id, parts[1]);
    let xp = b.d.xp;
    run(&mut b, 120.0);
    b.toggle_part(&parts[1]);
    assert!(p!().parts[1].done && b.d.phase == Phase::Idle && p!().parts[1].spent == 27.0 && b.d.xp > xp);
    let (xp, px) = (b.d.xp, p!().parts[1].xp);
    b.toggle_part(&parts[1]);
    assert_eq!(xp - b.d.xp, px);
    b.toggle_part(&parts[1]);
    // límites
    b.add_idea(&id, "marco dorado");
    let idea = p!().later[0].id.clone();
    b.project_mut(&id).unwrap().later[0].size = 240;
    assert!(Brain::swappable(p!(), 240).is_empty());
    b.project_mut(&id).unwrap().later[0].size = 60;
    assert!(!b.swap(&id, &idea, &parts[1]), "no sale algo hecho");
    assert!(b.swap(&id, &idea, &parts[2]));
    assert!(p!().parts.len() == 3 && p!().parts[2].id == idea && p!().parts[2].extra && p!().later.len() == 1);
    b.simplify(&parts[0]);
    assert_eq!(p!().parts[0].size, 60);
    b.cut_extras(&id);
    assert_eq!((p!().parts.len(), p!().later.len()), (2, 2));
    // ritmo y avisos
    b = brain(fresh());
    let mut q = plan(&[120, 120, 60]);
    q.parts[2].extra = true;
    q.at = "19:00".into();
    let id = launch(&mut b, q).unwrap();
    macro_rules! p { () => { b.project(&id).unwrap() } }
    set_now(now().date() + 18 * HOUR + 59 * MIN + 50 * SEC);
    b.queue.clear();
    run(&mut b, 15.0);
    assert_eq!((top(&b), b.current().unwrap().body.as_str()), ("Retrato", "P0. Quedan 7 días."));
    press(&mut b, 2);
    b = reopen();
    let k = format!("p:{id}");
    run(&mut b, 590.0);
    assert!(!has(&b, &k));
    run(&mut b, 20.0);
    assert!(has(&b, &k));
    b.queue.clear();
    to(&mut b, 1, 11);
    to(&mut b, 1, 11);
    assert_eq!(b.pace(p!()), Pace::Good);
    b.project_mut(&id).unwrap().parts[2].size = 90;
    assert_eq!(b.pace(p!()), Pace::Core);
    b.project_mut(&id).unwrap().parts[2].size = 60;
    to(&mut b, 1, 11);
    assert_eq!(b.pace(p!()), Pace::Tight);
    to(&mut b, 1, 11);
    assert_eq!((b.pace(p!()), b.pace_text(p!()).as_str()), (Pace::Cut, "No alcanza: hay que recortar 1 h."));
    to(&mut b, 1, 11);
    assert_eq!((top(&b), b.current().unwrap().actions[0].0.as_str()), ("Quedan 2 días", "Quitar lo opcional"));
    press(&mut b, 0);
    assert_eq!(p!().parts.len(), 2);
    to(&mut b, 2, 11);
    assert!(p!().over() && top(&b) == "Se terminó el plazo" && p!().end == "2026-12-13");
    let first = p!().parts[0].id.clone();
    b.add_time(&first, 200);
    b.project_mut(&id).unwrap().parts[0].done = true;
    b.close(&id, "chico");
    assert!(b.active().is_none() && p!().parts.len() == 1 && p!().later.len() == 2 && !b.queue.iter().any(|q| q.key.starts_with("p:")));
    b.next_version(&id);
    let v = b.d.draft.as_ref().unwrap();
    assert_eq!((v.version, v.parts.len(), v.title.as_str()), (2, 2, "Retrato"));
    // revisión semanal
    b = brain(fresh());
    let id = launch(&mut b, Project { limit: 21, ..plan(&[120, 60]) }).unwrap();
    to(&mut b, 7, 11);
    assert!(top(&b) == "Revisión semanal" && b.current().unwrap().body.contains("no hay partes terminadas"));
    close(&mut b);
    to(&mut b, 1, 11);
    assert!(b.current().is_none());
    set_now(now().date() + 17 * HOUR + 30 * MIN);
    b.tick();
    assert_eq!(top(&b), "Retrato");
    // aprende
    assert_eq!(b.habitual(), 0.0);
    for x in &mut b.project_mut(&id).unwrap().parts { x.spent = x.size as f64 * 2.0; x.done = true; }
    b.close(&id, "listo");
    assert_eq!(b.habitual(), 0.0);
    let q3 = launch(&mut b, plan(&[60, 60])).unwrap();
    let x = &mut b.project_mut(&q3).unwrap().parts[0];
    (x.spent, x.done) = (120.0, true);
    b.close(&q3, "chico");
    assert_eq!(b.habitual(), 2.0);
    assert_eq!(b.plan_problem(&plan(&[120, 120])), "Lo imprescindible se pasa por 1 h.");
}

// ---------- Actividad ----------
fn see(b: &mut Brain, app: &str, host: &str, private: bool) { b.act.now = Some(Seen { app: app.into(), name: if app == "chrome.exe" { "Google Chrome".into() } else { "Juego".into() }, host: host.into(), private, hwnd: 1, top: 0 }); }

#[test]
fn actividad() {
    let _l = lab();
    at(2026, 12, 29, 10, 0);
    for (u, h) in [("https://www.youtube.com/watch?v=1", "youtube.com"), ("youtube.com/feed", "youtube.com"), ("m.facebook.com", "facebook.com"), ("https://user:pw@x.com:443/a", "x.com"), ("chrome://settings", ""), ("about:blank", ""), ("localhost:3000", ""), ("192.168.0.1", ""), ("buscar algo", ""), ("file:///C:/a.html", ""), ("", ""), ("https://m.co/a", "m.co")] { assert_eq!(host_of(u), h, "{u}"); }
    assert!(under("music.youtube.com", "youtube.com") && !under("notyoutube.com", "youtube.com"));
    assert_eq!((dur(30).as_str(), dur(3600).as_str(), dur(5400).as_str()), ("menos de 1 min", "1 h", "1 h 30 min"));
    let mut b = brain(fresh());
    see(&mut b, "juego.exe", "", false);
    run(&mut b, 60.0);
    assert_eq!(b.act.total(now()), 0, "apagado no anota nada");
    b.d.track = true;
    run(&mut b, 120.0);
    see(&mut b, "chrome.exe", "instagram.com", false);
    run(&mut b, 60.0);
    see(&mut b, "chrome.exe", "banco.com", true);
    run(&mut b, 30.0);
    let day = b.act.day(now());
    assert!((day.secs["app:juego.exe"] - 120).abs() <= 1 && (day.secs["web:instagram.com"] - 60).abs() <= 1 && (day.browsers["chrome.exe"] - 60).abs() <= 1, "{day:?}");
    assert!(!day.secs.contains_key("web:banco.com") && day.secs.contains_key("app:chrome.exe"), "lo privado no queda escrito");
    assert_eq!((b.kind_of("web:instagram.com"), b.kind_of("app:juego.exe")), ("distrae", ""));
    assert_eq!((b.act.resolve("insta").as_str(), b.act.resolve("Juego").as_str(), b.act.resolve("taskmgr.exe").as_str(), b.act.resolve("netflix").as_str(), b.act.resolve("zz").as_str()), ("web:instagram.com", "app:juego.exe", "", "web:netflix.com", ""));
    b.act.idle = 300.0;
    let was = b.act.total(now());
    run(&mut b, 30.0);
    assert_eq!(b.act.total(now()), was, "sin nadie no cuenta");
    b.act.idle = 0.0;
    // topes
    assert!(b.add_limit("app:explorer.exe").is_none());
    let id = b.add_limit("app:juego.exe").unwrap();
    b.limit_mut(&id).unwrap().min = 3;
    see(&mut b, "juego.exe", "", false);
    run(&mut b, 70.0);
    assert!(b.act.block.as_deref() == Some(&id) && b.act.why == "Llegaste al límite de hoy: 3 min.", "{}", b.act.why);
    let was = b.act.total(now());
    run(&mut b, 30.0);
    assert_eq!(b.act.total(now()), was, "tapado no suma");
    assert_eq!(b.wait_secs(b.limit(&id).unwrap()), 10);
    b.pass(&id, 1);
    assert!(b.act.block.is_none());
    assert_eq!(b.wait_secs(b.limit(&id).unwrap()), 20);
    run(&mut b, 62.0);
    assert!(b.act.block.is_some());
    b.limit_mut(&id).unwrap().mode = "firme".into();
    assert!(b.firm());
    b.pass(&id, 5);
    run(&mut b, 1.0);
    assert!(b.act.block.is_some(), "firme no cede");
    b.erase_activity();
    assert!(b.act.total(now()) > 0);
    b.release(&id);
    set_now(now() + DAY);
    (b.d.greeted_day, b.d.tomorrow_day) = (today(), today());
    b.tick();
    assert_eq!(b.limit(&id).unwrap().mode, "pausa");
    b.start(Phase::Focus, 0.0);
    run(&mut b, 1.0);
    assert!(b.act.why.starts_with("En foco hasta las"));
    b.stop();
    // se guarda y se resume
    set_now(now().date() + 21 * HOUR + 30 * MIN);
    b.act.log.days.entry(today()).or_default().secs.insert("app:juego.exe".into(), 5400);
    b.queue.clear();
    b.last_touch = now();
    b.act.block = None;
    b.act.now = None;
    b.tick();
    assert!(top(&b) == "Hoy en pantalla" && b.current().unwrap().body == "1 h 30 min. Más usado: Juego (1 h 30 min).", "{}", b.current().unwrap().body);
    b.erase_activity();
    flush();
    assert!(Activity::load().log.days.is_empty());
}

// ---------- Clima e idioma ----------
#[test]
fn clima_e_idioma() {
    let _l = lab();
    at(2026, 12, 29, 10, 0);
    let mut w = crate::weather::Weather::default();
    let hours: Vec<String> = (0..24).map(|h| format!("\"2026-12-29T{h:02}:00\"")).collect();
    let row = |f: &dyn Fn(i32) -> i32| (0..24).map(|h| f(h).to_string()).collect::<Vec<_>>().join(",");
    w.read(&format!(r#"{{"current":{{"time":"2026-12-29T10:00","temperature_2m":18.4,"apparent_temperature":18,"weather_code":3,"is_day":1,"wind_gusts_10m":50}},"hourly":{{"time":[{}],"temperature_2m":[{}],"apparent_temperature":[{}],"precipitation_probability":[{}],"weather_code":[{}],"uv_index":[{}],"is_day":[{}],"wind_gusts_10m":[{}]}},"daily":{{"time":["2026-12-29"],"temperature_2m_min":[8],"temperature_2m_max":[21],"precipitation_probability_max":[60],"weather_code":[61]}}}}"#,
        hours.join(","), row(&|_| 15), row(&|h| if h >= 18 { 8 } else { 17 }), row(&|h| if h >= 16 { 60 } else { 0 }), row(&|_| 3), row(&|_| 1), row(&|_| 1), row(&|_| 10))).unwrap();
    let a = w.advice();
    assert_eq!((a.title, a.items.join(" ").as_str()), ("Suéter liviano", "sueter paraguas"));
    assert_eq!(a.later, ["Sensación a las 18:00: 8°. Lleva un abrigo.", "Puede llover desde las 16:00 (60 %).", "Mucho viento: mejor capucha que paraguas."]);
    assert_eq!(w.line(), "18°. Suéter liviano, con paraguas.");
    assert!(w.read("{}").is_none());
    let t = Time::new(2026, 9, 7, 0, 0);
    assert_eq!((lang::day(t).as_str(), lang::short(t).as_str(), lang::long_day(t).as_str()), ("lunes 7", "7 sept", "lunes 7 de septiembre"));
    lang::set("en");
    assert_eq!((lang::day(t).as_str(), lang::short(t).as_str(), lang::long_day(t).as_str(), lang::pct(40.0).as_str()), ("Mon, Sep 7", "Sep 7", "Monday, September 7", "40%"));
}
/// Un archivo de la 4.0, con tema, letra, forma y colores propios: se abren las tareas y lo demás, y eso se ignora.
#[test]
fn abre_los_datos_con_tema() {
    let _l = lab();
    let d = std::env::temp_dir().join(format!("enfoca-tema-{}", std::process::id()));
    std::fs::create_dir_all(&d).unwrap();
    let was = crate::data::dir();
    crate::data::set_dir(d.clone());
    std::fs::write(d.join("datos.json"), r##"{"D":{"S":{"Dark":false,"FocusMin":40,"Palette":"Bosque","Font":"Minimalista","Shape":"Suave","Custom":{"Light":{"Principal":"#AA3366"},"Dark":{"Fondo":"#101418"}},"Glass":false,"WinW":340,"WinH":620,"Calendars":[{"Name":"Casa","Secret":"QUJD"}]},
        "Tasks":[{"Id":"a","Title":"Mandar presupuesto","At":"18:30","Steps":[{"Title":"Abrir","Done":true}]},{"Id":"b","Title":"Café","Done":true}],
        "Habits":[{"Id":"h","Title":"Dibujar","Minutes":30,"Log":{"2026-12-28":30}}],"Projects":[{"Id":"p","Title":"Retrato","State":"activo","Parts":[{"Id":"x","Title":"Boceto","Size":60}]}],"Xp":240},"X":"30","Y":"40"}"##).unwrap();
    let (o, p) = crate::data::load().unwrap();
    crate::data::set_dir(was);
    let _ = std::fs::remove_dir_all(&d);
    assert_eq!((o.s.focus_min, o.s.win_w, o.s.win_h, o.s.glass, o.s.calendars.len(), o.xp), (40, 340.0, 620.0, false, 1, 240));
    assert_eq!((o.tasks.len(), o.tasks[0].at.as_str(), o.tasks[0].steps[0].done, o.tasks[1].done), (2, "18:30", true, true));
    assert_eq!((o.habits[0].log.get("2026-12-28"), o.projects[0].parts[0].size, p.x, p.y), (Some(&30), 60, Some(30.0), Some(40.0)));
}
