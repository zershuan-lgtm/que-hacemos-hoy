//! Proyectos con plazo fijo: lo que se achica es el proyecto, no el tiempo.
use crate::brain::{ago, hit, Act, Brain, Kind, Notice};
use crate::data::*;
use crate::lang::{self, t};
use crate::time::{self, now, today, HOUR};

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Pace { Good, Core, Tight, Cut, Ready }
pub const MAX_PARTS: usize = 7;
pub const MAX_DAYS: i32 = 21;
pub const SIZES: [i32; 3] = [60, 120, 240];

/// Hacerla más simple: la mitad de grande. 0 si ya no se puede.
pub fn simpler(x: &Part) -> i32 { match x.size { 121.. => 120, 61.. => 60, 31.. => 30, _ => 0 } }
pub fn days_say(p: &Project) -> String { let n = p.days_left(); if n == 1 { t("Último día", "Last day").into() } else if lang::en() { format!("{n} days left") } else { format!("Quedan {n} días") } }

impl Brain {
    pub fn active(&self) -> Option<&Project> { self.d.projects.iter().find(|p| p.state == "activo") }
    pub fn project(&self, id: &str) -> Option<&Project> { self.d.projects.iter().find(|p| p.id == id) }
    pub fn project_mut(&mut self, id: &str) -> Option<&mut Project> { self.d.projects.iter_mut().find(|p| p.id == id) }
    pub fn focus_part(&self) -> Option<&Part> { if self.d.focus_part.is_empty() { None } else { self.active()?.parts.iter().find(|p| p.id == self.d.focus_part && !p.done) } }
    pub fn next_part(&self) -> Option<&Part> { self.focus_part().or_else(|| self.active()?.next()) }
    fn part_mut(&mut self, id: &str) -> Option<(&mut Project, usize)> { self.d.projects.iter_mut().find_map(|p| { let i = p.parts.iter().position(|x| x.id == id)?; Some((p, i)) }) }

    /// Cuánto tardas de verdad por cada hora que calculas, según lo ya cerrado. 0 = todavía no se sabe.
    pub fn habitual(&self) -> f64 {
        let l: Vec<&Part> = self.d.projects.iter().filter(|p| !p.closed.is_empty()).flat_map(|p| &p.parts).filter(|p| p.done && p.spent >= 10.0).collect();
        if l.len() < 3 { 0.0 } else { (l.iter().map(|p| p.spent).sum::<f64>() / l.iter().map(|p| p.size as f64).sum::<f64>()).clamp(0.5, 3.0) }
    }
    /// Solo corrige hacia arriba: es mejor que sobre.
    pub fn factor(&self) -> f64 { self.habitual().max(1.0) }
    pub fn pace(&self, p: &Project) -> Pace {
        if p.complete() { return Pace::Ready; }
        let (left, must, all) = (p.time_left() as f64, p.need(false) * self.factor(), p.need(true) * self.factor());
        if must > left { Pace::Cut } else if must > left * 0.85 { Pace::Tight } else if all > left { Pace::Core } else { Pace::Good }
    }
    pub fn pace_text(&self, p: &Project) -> String {
        match self.pace(p) {
            Pace::Ready if p.parts.iter().all(|x| x.done) => t("Todo hecho.", "All done.").into(),
            Pace::Ready => t("Lo imprescindible está hecho.", "The essentials are done.").into(),
            Pace::Good => t("Alcanza el tiempo para todo.", "Enough time for everything.").into(),
            Pace::Core => t("Alcanza para lo imprescindible.", "Enough time for the essentials.").into(),
            Pace::Tight => t("Alcanza justo para lo imprescindible.", "Barely enough time for the essentials.").into(),
            Pace::Cut if p.over() => t("Se terminó el plazo.", "The deadline has passed.").into(),
            Pace::Cut => format!("{}{}.", t("No alcanza: hay que recortar ", "Not enough time: cut "), ago(p.need(false) * self.factor() - p.time_left() as f64)),
        }
    }

    // ---------- Planear ----------
    /// "" si el plan se puede empezar; si no, qué falta.
    pub fn plan_problem(&self, p: &Project) -> String {
        if p.title.trim().is_empty() { return t("Escribe un nombre.", "Enter a name.").into(); }
        if p.goal.trim().is_empty() { return t("Describe el resultado final.", "Describe the final result.").into(); }
        if p.days.is_empty() { return t("Elige al menos un día.", "Choose at least one day.").into(); }
        let budget = Project { limit: p.limit, mins: p.mins, days: p.days.clone(), ..Default::default() }.budget(); // desde hoy, aunque esté en espera
        if budget == 0 { return t("Ninguno de los días elegidos cae en ese plazo.", "None of the chosen days fall within that time frame.").into(); }
        if p.parts.len() < 2 { return t("Divídelo en 2 partes o más.", "Split it into 2 or more parts.").into(); }
        if p.parts.iter().all(|x| x.extra) { return t("Marca al menos una parte como imprescindible.", "Mark at least one part as essential.").into(); }
        let over = p.parts.iter().filter(|x| !x.extra).map(|x| x.size).sum::<i32>() as f64 * self.factor() - budget as f64;
        if over > 0.0 { format!("{}{}.", t("Lo imprescindible se pasa por ", "The essentials go over by "), ago(over)) } else { String::new() }
    }
    fn take(&mut self, id: &str) -> Option<Project> {
        if self.d.draft.as_ref().is_some_and(|p| p.id == id) { return self.d.draft.take(); }
        let i = self.d.projects.iter().position(|p| p.id == id)?;
        Some(self.d.projects.remove(i))
    }
    /// Con otro andando queda en espera: uno a la vez.
    pub fn launch(&mut self, id: &str) -> bool {
        let Some(p) = self.d.draft.as_ref().filter(|p| p.id == id).or_else(|| self.project(id)) else { return false };
        if !self.plan_problem(p).is_empty() { return false; }
        let busy = self.active().is_some();
        let mut p = if self.project(id).is_none() { self.take(id).unwrap() } else { let i = self.d.projects.iter().position(|p| p.id == id).unwrap(); self.d.projects[i].clone() };
        if busy { p.state = "espera".into(); } else {
            p.limit = p.limit.min(MAX_DAYS);
            p.state = "activo".into();
            p.start = today();
            p.end = now().date().add_days(p.limit as i64 - 1).key();
            p.review = today();
            p.crunched = false;
        }
        if let Some(x) = self.project_mut(id) { *x = p; } else { self.d.projects.push(p); }
        self.touch();
        self.save();
        true
    }
    /// Vuelve a planear uno en espera. Si había un borrador, pasa a la espera: no se pierde.
    pub fn replan(&mut self, id: &str) {
        let Some(mut p) = self.take(id) else { return };
        if let Some(mut old) = self.d.draft.take() { if !old.title.trim().is_empty() || !old.goal.trim().is_empty() || !old.parts.is_empty() { old.state = "espera".into(); self.d.projects.push(old); } }
        p.state = "borrador".into();
        self.d.draft = Some(p);
        self.touch();
        self.store();
    }
    pub fn discard(&mut self, id: &str) { self.take(id); self.touch(); self.save(); }

    // ---------- Avanzar ----------
    pub fn start_part(&mut self, id: &str, minutes: f64) {
        self.credit();
        self.d.phase = Phase::Idle;
        self.d.focus_habit.clear();
        self.d.focus_task.clear();
        self.d.focus_part = id.into();
        self.start(Phase::Focus, minutes);
    }
    /// Lo trabajado lejos de la PC también cuenta.
    pub fn add_time(&mut self, id: &str, minutes: i32) { self.log_part(id, minutes); self.touch(); self.save(); }
    pub(crate) fn log_part(&mut self, id: &str, m: i32) {
        let (n, k) = (now(), today());
        let Some((p, i)) = self.part_mut(id) else { return };
        if m == 0 { return; }
        let was = p.done(n);
        let m = m.max(-was);
        p.parts[i].spent = (p.parts[i].spent + m as f64).max(0.0);
        if was + m == 0 { p.log.remove(&k); } else { p.log.insert(k, was + m); }
        let key = format!("p:{}", p.id);
        self.dismiss(&key);
    }
    pub fn toggle_part(&mut self, id: &str) {
        if self.d.focus_part == id && self.focus_part().is_some() {
            self.credit();
            self.d.focus_part.clear();
            if self.d.phase == Phase::Focus { self.d.phase = Phase::Idle; self.d.running = false; }
        }
        let Some((p, i)) = self.part_mut(id) else { return };
        let x = &mut p.parts[i];
        x.done = !x.done;
        x.done_day = if x.done { today() } else { String::new() };
        let (done, gain) = if x.done { x.xp = 15 + x.size / 12; (true, x.xp) } else { (false, -std::mem::take(&mut x.xp)) };
        let all = (p.state == "activo" && p.parts.iter().all(|q| q.done)).then(|| p.title.clone());
        self.win(if done { 1 } else { -1 });
        self.gain(gain);
        match all {
            Some(title) if done => self.show(Notice::new("pfin", t("Todas las partes hechas", "All parts done"), title + t(". Falta cerrar el proyecto.", ". The project still needs closing.")).level(1).add(t("Cerrar proyecto", "Close project"), Act::OpenProjects)),
            _ => self.dismiss("pfin"),
        }
        self.touch();
        self.save();
    }

    // ---------- Límites ----------
    pub fn add_idea(&mut self, id: &str, s: &str) {
        if s.trim().is_empty() { return; }
        if let Some(p) = self.project_mut(id) { p.later.push(Part { title: s.trim().into(), ..Default::default() }); }
        self.touch();
        self.save();
    }
    /// Sacar siempre se puede.
    pub fn cut(&mut self, part: &str) {
        if self.d.focus_part == part { self.stop(); }
        if let Some((p, i)) = self.part_mut(part) { let mut x = p.parts.remove(i); x.extra = false; p.later.insert(0, x); }
        self.touch();
        self.save();
    }
    pub fn cut_extras(&mut self, id: &str) { let l: Vec<String> = self.project(id).map(|p| p.parts.iter().filter(|x| x.extra && !x.done).map(|x| x.id.clone()).collect()).unwrap_or_default(); for x in l { self.cut(&x); } }
    pub fn simplify(&mut self, part: &str) { if let Some((p, i)) = self.part_mut(part) { let s = simpler(&p.parts[i]); if s > 0 { p.parts[i].size = s; } } self.touch(); self.save(); }
    /// Lo que puede salir a cambio de una idea de ese tamaño.
    pub fn swappable(p: &Project, size: i32) -> Vec<&Part> { p.parts.iter().filter(|x| !x.done && x.left() >= size as f64).collect() }
    pub fn swap(&mut self, id: &str, idea: &str, gone: &str) -> bool {
        let Some(p) = self.project(id) else { return false };
        let Some(size) = p.later.iter().find(|x| x.id == idea).map(|x| x.size) else { return false };
        if !Self::swappable(p, size).iter().any(|x| x.id == gone) { return false; }
        if self.d.focus_part == gone { self.stop(); }
        let p = self.project_mut(id).unwrap();
        let (i, j) = (p.parts.iter().position(|x| x.id == gone).unwrap(), p.later.iter().position(|x| x.id == idea).unwrap());
        let mut new = p.later.remove(j);
        new.extra = p.parts[i].extra;
        let mut old = std::mem::replace(&mut p.parts[i], new);
        old.extra = false;
        p.later.push(old);
        self.touch();
        self.save();
        true
    }

    // ---------- Cerrar ----------
    pub fn close(&mut self, id: &str, how: &str) {
        if self.focus_part().is_some() { self.stop(); }
        let Some(p) = self.project_mut(id) else { return };
        let (done, mut rest): (Vec<Part>, Vec<Part>) = std::mem::take(&mut p.parts).into_iter().partition(|x| x.done);
        p.parts = done;
        for x in &mut rest { x.extra = false; }
        p.later.extend(rest);
        p.state = how.into();
        p.closed = today();
        let k = format!("p:{id}");
        self.dismiss(&k);
        self.dismiss("pfin");
        self.d.snoozes.remove(&k);
        self.win(1);
        self.gain(match how { "listo" => 100, "chico" => 80, _ => 15 });
        self.touch();
        self.save();
    }
    /// Seguir es otro proyecto, con su propio límite.
    pub fn next_version(&mut self, id: &str) {
        let Some(p) = self.project(id) else { return };
        let parts = p.later.iter().take(MAX_PARTS).map(|x| Part { title: x.title.clone(), size: *SIZES.iter().min_by_key(|s| (**s - x.size).abs()).unwrap(), ..Default::default() }).collect();
        self.d.draft = Some(Project { title: p.title.clone(), version: p.version + 1, limit: p.limit, mins: p.mins, days: p.days.clone(), at: p.at.clone(), parts, ..Default::default() });
        self.save();
    }

    // ---------- Avisos ----------
    pub(crate) fn show_project(&mut self) {
        let (Some(p), Some(x)) = (self.active(), self.next_part()) else { return };
        let k = format!("p:{}", p.id);
        let q = Notice::new(k.clone(), p.title.clone(), format!("{}. {}.", x.title, days_say(p))).kind(Kind::Timer).expires(now() + 3 * HOUR)
            .add(t("Empezar", "Start"), Act::Part(x.id.clone(), 0.0)).add(t("Solo 5", "Just 5"), Act::Part(x.id.clone(), 5.0)).add(t("Avisar en 10 min", "Remind in 10 min"), Act::Snooze(k, 10));
        self.show(q);
    }
    pub(crate) fn remind_project(&mut self) {
        if self.away { return; }
        let Some(p) = self.active().cloned() else { return };
        let (n, day, k) = (now(), self.day.clone(), format!("p:{}", p.id));
        let free = self.queue.is_empty() && !self.calm() && !self.d.running && n.hour() >= self.d.s.day_from.max(9) && n.hour() < self.night_from();
        if p.over() {
            if p.end_day == day || !free { return; }
            self.project_mut(&p.id).unwrap().end_day = day;
            self.store();
            return self.show(Notice::new(k, t("Se terminó el plazo", "The deadline has passed"), p.title.clone() + t(". Al cerrarlo, lo que falta queda guardado para otra versión.", ". When you close it, unfinished parts are saved for another version.")).level(2)
                .add(t("Cerrar proyecto", "Close project"), Act::OpenProjects).add(t("Avisar mañana", "Remind tomorrow"), Act::Ok));
        }
        if p.reminded != day && p.due(n) && p.next().is_some() && p.done(n) < p.mins && self.focus_part().is_none() {
            let now_ = if p.at.is_empty() { free && n.hour() >= 17 && p.done(n) == 0 } else { hit(&p.at, n, 180) };
            if now_ { self.project_mut(&p.id).unwrap().reminded = day; self.store(); return self.show_project(); }
        }
        if !free || p.complete() { return; }
        let pace = self.pace(&p);
        // Cerca del final, lo que era "si sobra tiempo" sale primero.
        if !p.crunched && p.days_left() <= (p.limit / 4).max(2) && pace != Pace::Good {
            let x = self.project_mut(&p.id).unwrap();
            x.crunched = true;
            x.review = day;
            self.store();
            let extras = p.parts.iter().any(|x| x.extra && !x.done);
            let say = if pace == Pace::Cut { self.pace_text(&p) } else if extras { t("Alcanza para lo imprescindible, sin lo opcional.", "Enough time for the essentials, without the optional parts.").into() } else { t("Alcanza para lo imprescindible.", "Enough time for the essentials.").into() };
            let mut q = Notice::new(k, days_say(&p), format!("{}. {say}", p.title)).level(1);
            if extras { q = q.add(t("Quitar lo opcional", "Remove optional parts"), Act::CutExtras(p.id.clone())); }
            return self.show(q.add(t("Ver proyecto", "View project"), Act::OpenProjects));
        }
        if n.date() - p.reviewed() >= 7 * time::DAY && p.days_left() > 2 && n.hour() >= 10 {
            self.project_mut(&p.id).unwrap().review = day;
            self.store();
            let say = if p.parts.iter().all(|x| !x.done) { t("Todavía no hay partes terminadas.", "No parts finished yet.").into() } else { self.pace_text(&p) };
            self.show(Notice::new(k, t("Revisión semanal", "Weekly review"), format!("{}. {say}", p.title)).level(1).add(t("Ver proyecto", "View project"), Act::OpenProjects).add(t("Cerrar", "Close"), Act::Ok));
        }
    }
}
