//! Ajustes.
use crate::app::*;
use crate::el::*;
use crate::lang::{self, t};
use crate::theme::C;
use crate::today::{mod_name, on, order};
use crate::win;

pub const KEYS: [&str; 4] = ["Ctrl + Alt + Espacio", "Ctrl + Shift + Espacio", "Shift + F9", "Apagado"];
fn store(a: &mut App, f: impl FnOnce(&mut crate::data::Settings)) { f(&mut a.b.d.s); a.b.store(); }
fn shown(l: &[&str]) -> Vec<String> { l.iter().map(|x| lang::show(x).to_string()).collect() }
fn say(s: &str, size: f32) -> El { wrap(s, size, C::Soft) }

pub fn settings(a: &App) -> El {
    let s = a.s();
    let mut v = vec![calendar(a),
        section(t("Secciones del panel", "Panel sections"), vec![say(t("Las flechas cambian el orden.", "Use the arrows to change the order."), 13.0).m(0.0, 0.0, 0.0, 4.0), pick(a, false)]),
        section(t("Modo compacto", "Compact mode"), vec![say(t("Muestra solo lo que elijas: en una fila si el panel es ancho, en una columna si es angosto.", "Shows only what you choose: in a row when the panel is wide, in a column when it's narrow."), 13.0).m(0.0, 0.0, 0.0, 4.0), pick(a, true),
            stepper(t("Tareas visibles", "Visible tasks"), "", s.mini_tasks, 1, 1, 10, |a, v| store(a, |s| s.mini_tasks = v)), text_btn(t("Usar modo compacto", "Use compact mode"), C::Act, C::OnAct, 32.0, 14.0).left().m(0.0, 7.0, 0.0, 0.0).on(|a| a.go(Page::Mini))]).fx("compacto"),
        section(t("Tamaño", "Size"), vec![say(t("Arrastra un borde para cambiar el ancho o el alto. Ctrl + rueda del ratón cambia la escala.", "Drag an edge to change the width or height. Ctrl + mouse wheel changes the scale."), 13.0).m(0.0, 0.0, 0.0, 4.0),
            stepper(t("Escala", "Scale"), if lang::en() { "%" } else { " %" }, s.scale, 10, 60, 180, |a, v| a.set_scale(v)), text_btn(t("Volver al tamaño original", "Reset size"), C::Card, C::Ink, 32.0, 14.0).left().m(0.0, 6.0, 0.0, 0.0).on(App::reset_size)]),
        section(t("Insistencia de los avisos", "Alert persistence"), vec![chips(&[t("Baja", "Low"), t("Media", "Medium"), t("Alta", "High")], |i| s.intensity == i as i32, |a, i| store(a, |s| s.intensity = i as i32))]),
        section(t("Ventana", "Window"), vec![toggle(t("Abrir al iniciar Windows", "Open when Windows starts"), "", crate::setup::auto_run(), |_, v| crate::setup::set_auto_run(v)), toggle(t("Siempre visible", "Always on top"), t("Desactivado, queda detrás de las ventanas", "When off, it stays behind other windows"), s.on_top, |a, v| { store(a, |s| s.on_top = v); a.layer(); })]),
        // El título va en los dos idiomas: quien no entiende el actual lo encuentra igual.
        section("Idioma / Language", vec![chips(&["Español", "English"], |i| (i == 1) == lang::en(), |a, i| { let id = ["es", "en"][i]; store(a, |s| s.lang = id.into()); lang::set(id); if !a.b.agenda.error.is_empty() { a.b.agenda.sync_now(); } })]),
        text_btn(if a.more { t("Menos opciones", "Fewer options") } else { t("Más opciones", "More options") }, C::Card, C::Ink, 32.0, 14.0).name("mas").m(0.0, 0.0, 0.0, 9.0).wide().on(|a| { a.more = !a.more; if a.more { a.view().anims.slide("mas", 0.0, 40.0); } })];
    if a.more { v.push(masonry(more(a)).fx("mas").wide()); }
    if a.installable { v.push(section(t("Instalar", "Install"), vec![say(t("Copia la app a tu usuario y crea accesos en el escritorio y el menú Inicio.", "Copies the app to your user folder and adds shortcuts to the desktop and the Start menu."), 13.0).m(0.0, 0.0, 0.0, 8.0), act_btn(t("Instalar en esta PC", "Install on this PC"), 32.0).left().on(crate::setup::install)])); }
    v.push(crate::updater::part(a));
    scroll("ajustes", masonry(v))
}
fn calendar(a: &App) -> El {
    fn connect(a: &mut App) {
        let u = a.view().field("ical");
        if u.trim().is_empty() || a.cal_busy { return; }
        match a.b.agenda.add(&a.b.d, &u) { Ok(()) => { a.cal_busy = true; a.cal_msg = t("Comprobando el enlace...", "Checking the link...").into(); } Err(e) => { a.cal_msg = e; a.view().anims.bump("calmsg", 1.05); } }
    }
    let (ag, on) = (&a.b.agenda, !a.s().calendars.is_empty());
    let mut c: Vec<El> = a.s().calendars.iter().map(|k| { let s = k.secret.clone(); cols("* auto", vec![text(&k.name, 14.0, C::Ink), a.twice(28.0, 16.0, format!("{}{}", t("Desconectar ", "Disconnect "), k.name), move |a| { a.b.agenda.remove(&mut a.b.d, &s); a.b.save(); })]).m(0.0, 0.0, 0.0, 4.0) }).collect();
    if on { c.push(cols("* auto", vec![say(&if !ag.error.is_empty() { ag.error.clone() } else if let Some(l) = ag.last_sync { format!("{}{}", t("Actualizado a las ", "Updated at "), l.hm()) } else { t("Cargando...", "Loading...").into() }, 12.0), bare(icon("sync", 18.0, C::Ink), t("Actualizar ahora", "Refresh now"), 28.0).on(|a| a.b.agenda.sync_now())]).m(0.0, 0.0, 0.0, 8.0)); }
    if on && !a.cal_open { c.push(text_btn(t("Agregar otro calendario", "Add another calendar"), C::Card, C::Ink, 32.0, 14.0).left().on(|a| { a.cal_open = true; a.view().type_in("ical", false); })); } else {
        c.push(col(vec![say(t("1. Abre la configuración de Google Calendar.", "1. Open Google Calendar settings."), 13.0), say(t("2. A la izquierda, elige tu calendario.", "2. On the left, choose your calendar."), 13.0), say(t("3. Baja hasta \"Dirección secreta en formato iCal\", cópiala y pégala aquí.", "3. Scroll down to \"Secret address in iCal format\", copy it and paste it here."), 13.0)]).m(0.0, 0.0, 0.0, 7.0));
        c.push(text_btn(t("Abrir Google Calendar", "Open Google Calendar"), C::Card, C::Ink, 32.0, 14.0).left().on(|a| a.open_link("https://calendar.google.com/calendar/u/0/r/settings")));
        c.push(entry(t("Dirección secreta", "Secret address"), "", 4000).enter(|a, _| connect(a)).boxed(36.0).name("ical").m(0.0, 8.0, 0.0, 0.0));
        c.push(act_btn(t("Conectar", "Connect"), 32.0).enabled(!a.cal_busy).left().m(0.0, 8.0, 0.0, 0.0).on(connect));
    }
    if !a.cal_msg.is_empty() { c.push(wrap(&a.cal_msg, 14.0, C::Ink).m(0.0, 6.0, 0.0, 0.0).fx("calmsg")); }
    c.push(say(t("El enlace se guarda cifrado en esta PC y solo permite leer el calendario.", "The link is stored encrypted on this PC and only allows reading the calendar."), 12.0).m(0.0, 8.0, 0.0, 0.0));
    section("Google Calendar", c)
}
/// Lista de partes con flechas e interruptor: sirve para Hoy y para el modo compacto.
fn pick(a: &App, mini: bool) -> El {
    let (o, on) = (order(a.s(), mini), on(a.s(), mini));
    let (n, tail) = (o.len(), if mini { t(" en compacto", " in compact mode") } else { "" });
    col(o.iter().enumerate().map(|(i, id)| {
        let id = *id;
        let fx = format!("m{mini}{id}");
        let arrow = |ic: &'static str, s: &str, ok: bool, by: isize| { let fx = fx.clone(); bare(icon(ic, 14.0, C::Ink), format!("{s}{}{tail}", mod_name(id)), 28.0).enabled(ok).op(if ok { 1.0 } else { 0.3 }).on(move |a| {
            let mut o = order(a.s(), mini);
            o.swap(i, (i as isize + by) as usize);
            let o = o.into_iter().map(String::from).collect();
            if mini { a.b.d.s.mini_order = o } else { a.b.d.s.mod_order = o }
            a.b.save();
            a.view().anims.pop(&fx, 0.95);
        }) };
        let mut tg = toggle(mod_name(id), "", on.contains(&id), move |a, v| { let l = if mini { &mut a.b.d.s.mini_mods } else { &mut a.b.d.s.modules }; l.retain(|x| x != id); if v { l.push(id.into()); } a.b.save(); });
        tg.kids[1].name = format!("{}{tail}", mod_name(id));
        cols("auto auto *", vec![arrow("up", t("Subir ", "Move up: "), i > 0, -1), arrow("down", t("Bajar ", "Move down: "), i + 1 < n, 1).m(0.0, 0.0, 8.0, 0.0), tg]).fx(fx.clone())
    }).collect())
}
fn more(a: &App) -> Vec<El> {
    const LEADS: [i32; 6] = [60, 30, 15, 10, 5, 0];
    let s = a.s();
    vec![
        section(t("Atajo para agregar tareas", "Shortcut to add tasks"), vec![chips(&shown(&KEYS), |i| s.shortcut == KEYS[i], |a, i| { a.b.d.s.shortcut = KEYS[i].into(); a.hot_ok = win::hot_key(KEYS[i]); a.b.store(); }),
            say(if a.hot_ok { t("Abre una ventana para agregar una tarea sin cambiar de programa.", "Opens a window to add a task without switching apps.") } else { t("Otro programa ya usa esa combinación. Elige otra.", "Another app already uses that shortcut. Choose another one.") }, 12.0)]),
        section(t("Cristal", "Glass"), vec![toggle(t("Modo cristal", "Glass mode"), t("Transparente hasta que pasas el cursor", "Transparent until you hover over it"), s.glass, |a, v| store(a, |s| s.glass = v)),
            cols("auto *", vec![text(t("Transparencia", "Transparency"), 14.0, C::Ink).m(0.0, 0.0, 10.0, 0.0), slider("transparencia", 1.0 - s.glass_pct as f32 / 100.0, |a, v, _| { a.b.d.s.glass_pct = 100 - (v * 100.0).round() as i32; a.peek_for(1200); a.save_soon(); })]),
            toggle(t("Desenfocar el fondo", "Blur the background"), t("Desactivado, el fondo se ve nítido", "When off, the background stays sharp"), s.frost, |a, v| { store(a, |s| s.frost = v); if a.s().glass { a.peek_for(1800); } })]),
        section(t("Avisos antes de un evento", "Alerts before an event"), vec![chips(&LEADS.map(|l| match l { 0 => t("Al empezar", "At start").into(), 60 => "1 h".into(), _ => format!("{l} min") }), |i| s.leads.contains(&LEADS[i]), |a, i| store(a, |s| if s.leads.contains(&LEADS[i]) { s.leads.retain(|x| *x != LEADS[i]); } else { s.leads.push(LEADS[i]); }))]),
        section(t("Sonido", "Sound"), vec![chips(&shown(&crate::sound::TONES), |i| crate::sound::pick(&s.tone) == i, |a, i| { store(a, |s| s.tone = crate::sound::TONES[i].into()); a.sound("alarma"); }),
            cols("auto *", vec![text(t("Volumen", "Volume"), 14.0, C::Ink).m(0.0, 0.0, 10.0, 0.0), slider("volumen", s.volume as f32 / 100.0, |a, v, done| { a.b.d.s.volume = (v * 100.0).round() as i32; if done { a.b.store(); a.sound("aviso"); } })]), say(t("Grabaciones de la colección VCSL (licencia CC0).", "Recordings from the VCSL collection (CC0 license)."), 12.0).m(0.0, 8.0, 0.0, 0.0)]),
        section("Pomodoro", vec![stepper(t("Foco", "Focus"), " min", s.focus_min, 5, 5, 120, |a, v| store(a, |s| s.focus_min = v)), stepper(t("Descanso", "Break"), " min", s.short_min, 1, 1, 30, |a, v| store(a, |s| s.short_min = v)), stepper(t("Descanso largo", "Long break"), " min", s.long_min, 5, 5, 60, |a, v| store(a, |s| s.long_min = v)),
            stepper(t("Largo después de", "Long break after"), t(" focos", " rounds"), s.long_every, 1, 2, 8, |a, v| store(a, |s| s.long_every = v)), toggle(t("Continuar automáticamente", "Continue automatically"), t("Pasa de foco a descanso, y al revés, sin preguntar", "Goes from focus to break, and back, without asking"), s.auto_start, |a, v| store(a, |s| s.auto_start = v))]),
        section(t("Tu día", "Your day"), vec![stepper(t("Empieza", "Starts"), ":00", s.day_from, 1, 5, 12, |a, v| store(a, |s| s.day_from = v)), stepper(t("Termina", "Ends"), ":00", s.day_to, 1, 18, 24, |a, v| store(a, |s| s.day_to = v))]),
        section(t("Puntos", "Points"), vec![toggle(t("Puntos y niveles", "Points and levels"), t("Las rachas funcionan igual sin puntos", "Streaks work the same without points"), s.game, |a, v| { a.b.d.s.game = v; a.b.save(); })]),
    ]
}
