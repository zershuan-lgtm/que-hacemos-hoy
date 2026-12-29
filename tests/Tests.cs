using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace QueHacemosHoy {
static class Tests {
    static int bad = 0;
    static void Is(string name, object got, object want) {
        bool ok = Equals(got, want); if (!ok) bad++; if (ok && Environment.GetEnvironmentVariable("CORTO") != null) return;
        Console.WriteLine((ok ? "ok   " : "FALLA ") + name + (ok ? "" : "  dio: " + got + "  esperaba: " + want));
    }
    static DateTime now;
    static string Cal(string body) { return "BEGIN:VCALENDAR\r\nX-WR-CALNAME:yo@x.com\r\n" + NY + body + "END:VCALENDAR\r\n"; }
    const string NY = "BEGIN:VTIMEZONE\r\nTZID:America/New_York\r\nBEGIN:DAYLIGHT\r\nTZOFFSETFROM:-0500\r\nTZOFFSETTO:-0400\r\nDTSTART:19700308T020000\r\nRRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=2SU\r\nEND:DAYLIGHT\r\nBEGIN:STANDARD\r\nTZOFFSETFROM:-0400\r\nTZOFFSETTO:-0500\r\nDTSTART:19701101T020000\r\nRRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=1SU\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
    static string E(string s) { return "BEGIN:VEVENT\r\n" + s.Replace("|", "\r\n") + "\r\nEND:VEVENT\r\n"; }
    static List<Ev> R(string body, string a, string b) { return Ics.Read(Cal(body), DateTime.Parse(a), DateTime.Parse(b), 0); }
    static string D(IEnumerable<Ev> l) { return string.Join(" ", l.Select(e => e.Start.ToString("MM-dd"))); }
    static DateTime L(string utc) { return DateTime.SpecifyKind(DateTime.Parse(utc), DateTimeKind.Utc).ToLocalTime(); }

    // ---- pulsa de verdad cada boton del panel ----
    static void Pump(double s) { var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(s) }; t.Tick += (a, b) => { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); }
    static IEnumerable<T> All<T>(System.Windows.DependencyObject o) where T : System.Windows.DependencyObject
    { for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++) { var c = System.Windows.Media.VisualTreeHelper.GetChild(o, i); if (c is T) yield return (T)c; foreach (var x in All<T>(c)) yield return x; } }
    static string Nm(System.Windows.DependencyObject b) { var n = System.Windows.Automation.AutomationProperties.GetName(b); if (n != "") return n; var t = All<System.Windows.Controls.TextBlock>(b).FirstOrDefault(); return t == null ? "?" : t.Text; }
    static bool Press(WidgetWindow w, string name) { w.UpdateLayout(); var b = All<System.Windows.Controls.Primitives.ButtonBase>(w).FirstOrDefault(x => Nm(x) == name && x.IsVisible); if (b == null) return false; b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return true; }
    static void Clicks() {
        new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today }; d.S.Volume = 0; Theme.Apply(d.S); var b = new Brain(d, new Agenda(d)); var opened = new List<string>(); b.OpenLink = opened.Add;
        var t = b.AddTask("limpiar la casa"); b.AddTask("otra"); var h = new Habit { Title = "Dibujar", Minutes = 30 }; b.SaveHabit(h);
        var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.2);
        Is("hay casilla", Press(w, "Completar limpiar la casa"), true); Pump(.9); Is("LA PALOMA MARCA LA TAREA", t.Done, true); Press(w, "Desmarcar limpiar la casa"); Pump(.1); Is("y se desmarca", t.Done, false);
        Press(w, "Completar Dibujar"); Pump(.9); Is("marca la rutina", h.Full(Clock.Now), true);
        Press(w, "Solo 5 minutos"); Is("solo 5 minutos", b.Focusing && b.SecondsLeft <= 300, true); b.Stop();
        int n = 0; var err = "";
        foreach (var pg in new[] { "hoy", "semana", "rachas", "ajustes" }) {
            w.ShowPage(pg); Pump(.05); var names = All<System.Windows.Controls.Primitives.ButtonBase>(w).Where(x => x.IsVisible && x.IsEnabled).Select(Nm).Distinct().ToList();
            foreach (var nm in names) { if (nm.StartsWith("Otra...") || nm == "?") continue; w.ShowPage(pg); try { if (Press(w, nm)) n++; Pump(.02); if (nm.StartsWith("Nueva") || nm.StartsWith("Editar")) { Press(w, "Guardar"); Press(w, "Cancelar"); } } catch (Exception x) { err += pg + ":" + nm + " " + x.GetType().Name + "; "; } }
        }
        Is("ningun boton falla", err, ""); Is("pulso muchos (" + n + ")", n > 60, true);
        d.S.Palette = "Propio"; d.S.Custom = new Scheme(); w.ShowPage("hoy"); w.ShowPage("ajustes"); Press(w, "Bosque"); Pump(.05); Press(w, "Propio"); Pump(.05); Is("propio parte de la paleta", d.S.Custom.Light["Pink"], "#2F7D55");
        Press(w, "Color de Principal"); w.UpdateLayout(); var tb = All<System.Windows.Controls.TextBox>(w).First(x => Nm(x) == "Código del color"); tb.Text = "#123456"; Is("color propio", (d.S.Dark ? d.S.Custom.Dark : d.S.Custom.Light)["Pink"], "#123456");
        System.Windows.Media.Color c = Theme.On(System.Windows.Media.Colors.Black); double H, S, V; U.ToHsv(System.Windows.Media.Color.FromRgb(18, 52, 86), out H, out S, out V); Is("matiz ida y vuelta", Theme.Hex(U.FromHsv(H, S, V)), "#123456");
        Pump(.6); w.Close();
    }

    [STAThread] static int Main() {
        Store.Dir = Path.Combine(Path.GetTempPath(), "qhh-test-" + Guid.NewGuid().ToString("N"));
        // --- calendario ---
        var l = R(E("UID:1|DTSTART;TZID=America/New_York:20260706T090000|DTEND;TZID=America/New_York:20260706T100000|SUMMARY:Hola\\, mun\r\n do"), "2026-07-01", "2026-07-20");
        Is("verano NY es -4", l[0].Start, L("2026-07-06 13:00")); Is("texto plegado", l[0].Title, "Hola, mundo");
        l = R(E("UID:1|DTSTART;TZID=America/New_York:20260706T090000|RRULE:FREQ=WEEKLY;BYDAY=MO|SUMMARY:a"), "2026-12-01", "2026-12-16");
        Is("invierno NY es -5", l[0].Start, L("2026-12-07 14:00")); Is("semanal", l.Count, 2);
        Is("cada 2 semanas", D(R(E("UID:1|DTSTART:20261201T150000Z|RRULE:FREQ=WEEKLY;INTERVAL=2;BYDAY=TU,TH|SUMMARY:a"), "2026-12-01", "2026-12-31")), "12-01 12-03 12-15 12-17 12-29");
        Is("count", D(R(E("UID:1|DTSTART:20261201T150000Z|RRULE:FREQ=DAILY;COUNT=3|SUMMARY:a"), "2026-12-02", "2026-12-31")), "12-02 12-03");
        Is("until incluye el ultimo", D(R(E("UID:1|DTSTART;TZID=America/New_York:20261201T220000|RRULE:FREQ=DAILY;UNTIL=20261204T030000Z|SUMMARY:a"), "2026-11-01", "2026-12-31")).Split(' ').Length, 3);
        Is("ultimo viernes", D(R(E("UID:1|DTSTART;VALUE=DATE:20260130|RRULE:FREQ=MONTHLY;BYDAY=-1FR|SUMMARY:a"), "2026-10-01", "2026-12-31")), "10-30 11-27 12-25");
        Is("dia 31 salta meses", D(R(E("UID:1|DTSTART;VALUE=DATE:20260831|RRULE:FREQ=MONTHLY|SUMMARY:a"), "2026-08-01", "2026-12-31")), "08-31 10-31");
        Is("cumple anual", D(R(E("UID:1|DTSTART;VALUE=DATE:19900229|RRULE:FREQ=YEARLY|SUMMARY:a").Replace("19900229","19920229"), "2027-01-01", "2028-12-31")), "02-29");
        Is("setpos", D(R(E("UID:1|DTSTART;VALUE=DATE:20261001|RRULE:FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1|SUMMARY:a"), "2026-10-01", "2026-12-01")), "10-30 11-30");
        l = R(E("UID:1|DTSTART:20261201T150000Z|DTEND:20261201T160000Z|RRULE:FREQ=DAILY;COUNT=4|EXDATE:20261202T150000Z|SUMMARY:a")
            + E("UID:1|RECURRENCE-ID:20261203T150000Z|DTSTART:20261203T180000Z|DTEND:20261203T190000Z|SUMMARY:movida")
            + E("UID:1|RECURRENCE-ID:20261204T150000Z|DTSTART:20261204T150000Z|STATUS:CANCELLED|SUMMARY:x"), "2026-11-30", "2026-12-31");
        Is("excepciones", string.Join(",", l.Select(e => e.Title)), "a,movida"); Is("movida de hora", l[1].Start, L("2026-12-03 18:00"));
        Is("rechazada no aparece", R(E("UID:1|DTSTART:20261201T150000Z|SUMMARY:a|ATTENDEE;PARTSTAT=DECLINED;CN=\"a:b\":mailto:yo@x.com"), "2026-11-30", "2026-12-31").Count, 0);
        l = R(E("UID:1|DTSTART;VALUE=DATE:20261229|DTEND;VALUE=DATE:20261231|SUMMARY:viaje|DESCRIPTION:ver https://meet.google.com/abc-defg-hij\\nchau"), "2026-12-30", "2026-12-31");
        Is("todo el dia en curso", l.Count == 1 && l[0].AllDay, true); Is("enlace", l[0].Link, "https://meet.google.com/abc-defg-hij");
        Is("evento roto no tumba", R(E("UID:1|DTSTART:basura|SUMMARY:a") + E("UID:2|DTSTART:20261201T150000Z|SUMMARY:b"), "2026-11-30", "2026-12-31").Count, 1);
        foreach (var u in new[] { "hola", "http://x.com/a.ics", "https://calendar.google.com/calendar/embed?src=x" }) { bool t = false; try { Agenda.CleanUrl(u); } catch (FormatException) { t = true; } Is("rechaza " + u, t, true); }

        // --- motor ---
        now = new DateTime(2026, 12, 29, 10, 0, 0); Clock.Source = () => now;
        var d = new Data { Welcomed = true, GreetedDay = "2026-12-29" }; var ag = new Agenda(d); var b = new Brain(d, ag);
        Action<double> run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
        var t1 = b.AddTask("Planos"); var t2 = b.AddTask("Mail"); b.FocusOn(t2);
        Is("la elegida va primero", b.Visible()[0].Title, "Mail");
        run(60); b.PlayPause(); var left = b.SecondsLeft; run(100); Is("pausa congela", b.SecondsLeft, left); b.PlayPause();
        run(left + 1); Is("fin de foco", b.Current.Title, "¡A descansar!"); Is("suma pomodoro", t2.Pomos + d.PomosToday, 2);
        run(21); Is("insiste 1", b.Current.Level, 1); run(90); Is("insiste 3: te busca", b.Current.Level, 3);
        b.Pet(); Is("caricia calma", b.Current.Level, 0);
        b.Answer(b.Current, b.Current.Actions[0]); Is("arranca descanso", b.Resting, true);
        run(241); Is("avisa 1 minuto", b.Current.Title, "Queda 1 minuto"); run(60); Is("fin descanso", b.Current.Title, "¿Volvemos?");
        b.Answer(b.Current, b.Current.Actions[0]); Is("vuelve a la misma tarea", b.FocusTask, t2);
        ag.Events.Add(new Ev { Uid = "r", Title = "Obra", Start = now.AddMinutes(20), End = now.AddMinutes(60), Link = "https://meet.google.com/x" });
        Is("detecta choque", b.Clash() != null, true); b.FitBefore(b.Clash()); Is("ajusta", Math.Round(b.SecondsLeft / 60), 18.0); Is("sin choque", b.Clash(), null);
        run(301); Is("aviso 15", b.Current.Title, "En 15 min"); var n = b.Current; b.Answer(n, n.Actions[1]); Is("pospuesto", b.Current, null);
        run(301); Is("vuelve a los 10", b.Current.Title, "En 10 min"); run(300); Is("aviso 5", b.Current.Title, "En 5 min");
        run(300); Is("ya empieza", b.Current.Title, "¡Ya empieza!"); Is("reunion gana al pomodoro", b.Current.Kind, Kind.Meeting); Is("entrar", b.Current.Actions[0].Label, "Entrar");
        b.Answer(b.Current, null); Is("queda el del pomodoro", b.Current.Key, "timer"); b.Stop();
        run(60 * 30); Is("en reunion no molesta", b.Current, null);
        for (int k = 0; k < 7200 && b.Current == null; k++) run(0.5); Is("te busca si lo ignoras", b.Current != null && b.Current.Key == "nag", true);
        b.UserAway = true; b.Answer(b.Current, null); run(60 * 60); Is("si no estas, no", b.Current, null); b.UserAway = false;
        b.Toggle(t1); now = now.AddDays(1); b.Tick(); Is("dia nuevo: queda lo pendiente", string.Join(",", d.Tasks.Select(x => x.Title)), "Mail"); Is("saluda", b.Current != null && b.Current.Key == "hola", true);
        // --- rutinas, rachas, puntos ---
        {
            now = new DateTime(2026, 12, 1, 10, 0, 0); var q = new Data { Welcomed = true, GreetedDay = "2026-12-01", TomorrowDay = "x" }; b = new Brain(q, new Agenda(q));
            run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
            Action next = () => { b.Queue.Clear(); now = now.Date.AddDays(1).AddHours(10); q.GreetedDay = Clock.DayKey(now); b.Tick(); };
            var h = new Habit { Title = "Dibujar", Minutes = 30, At = "19:00" }; b.SaveHabit(h);
            b.StartHabit(h); Is("rutina usa pomodoro", b.SecondsLeft, 1500.0); run(6 * 60 + 1); b.Stop(); Is("cortar antes cuenta lo hecho", h.Done(now), 6);
            Is("5 min mantienen la racha", h.Kept(now) + "/" + h.Full(now) + "/" + h.Streak, "True/False/1"); Is("puntos mini", q.Xp, 8);
            b.StartHabit(h); Is("sigue con lo que falta", b.SecondsLeft, 1440.0); run(24 * 60 + 1); Is("completa", h.Full(now), true); Is("suma una sola victoria", q.WinsToday, 1); Is("sale del foco", q.FocusHabit, "");
            b.Queue.Clear(); b.Stop(); b.ToggleHabit(h); Is("deshacer devuelve", h.Streak + "/" + q.WinsToday, "0/0"); b.ToggleHabit(h);
            for (int i = 0; i < 6; i++) { next(); Is("racha viva sin hacer hoy", h.Streak, i + 1); b.ToggleHabit(h); }
            Is("siete seguidas dan escudo", h.Streak + "/" + h.Shields, "7/1"); b.ToggleHabit(h); Is("deshacer quita el escudo", h.Shields, 0); b.ToggleHabit(h); Is("y vuelve uno solo", h.Shields, 1);
            next(); next(); Is("escudo cubre un dia", h.Streak + "/" + h.Shields, "7/0"); next(); Is("sin escudo se corta", h.Streak, 0); Is("queda la mejor", h.Best, 7);
            var wk = new Habit { Title = "Gym", Days = new List<int> { 1, 3, 5 } }; b.SaveHabit(wk); // jueves 10
            next(); b.ToggleHabit(wk); next(); next(); next(); Is("dia que no toca no rompe", wk.Streak, 1);
            b.Queue.Clear(); now = now.Date.AddHours(18).AddMinutes(59); b.Tick(); b.Queue.Clear(); run(62); Is("recuerda a su hora", b.Current != null ? b.Current.Title : "", "Dibujar"); b.Answer(b.Current, b.Current.Actions[1]); Is("solo 5", b.SecondsLeft, 300.0);
            run(301); Is("ofrece seguir", b.Current.Title, "¡Ya arrancaste!"); Is("no cuenta como pomodoro", q.PomosToday, 0); b.Answer(b.Current, b.Current.Actions[0]); Is("sigue lo que falta", b.SecondsLeft, 1200.0); b.Stop();
            h.SetMinutes(0); Is("cambiar la meta conserva lo hecho", h.Kept(now), true);
            var tk = b.AddTask("Llamar a Ana a las 20:15"); Is("hora en la tarea", tk.Title + "|" + tk.At, "Llamar a Ana|20:15"); Is("sin hora", b.AddTask("Capítulo 3").At, "");
            b.Queue.Clear(); now = now.Date.AddHours(20).AddMinutes(14).AddSeconds(50); run(15); Is("avisa la tarea", b.Current.Body, "Toca: Llamar a Ana"); b.Answer(b.Current, b.Current.Actions[1]); run(30); Is("pospone", b.Current == null || b.Current.Key != "t:" + tk.Id, true); b.Queue.Clear(); run(600); Is("vuelve", b.Queue.Any(x => x.Key == "t:" + tk.Id), true);
            int xp = q.Xp; b.Toggle(tk); Is("tarea da puntos", q.Xp - xp, 10); b.Toggle(tk); Is("deshacer los quita", q.Xp, xp);
            q.Xp = 59; b.Queue.Clear(); b.Toggle(tk); Is("sube de nivel", b.Level + b.Current.Title, "2¡Nivel 2!"); b.Answer(b.Current, b.Current.Actions[0]); Is("premio", q.S.Wear, "Moño");
            Store.Save(q); var q2 = Store.Load(); Is("guarda rutinas", q2.Habits[0].Best + "/" + q2.Habits[0].Log.Count + "/" + q2.S.Wear, "7/" + h.Log.Count + "/Moño");
        }
        // datos de la version 1, sin nada de lo nuevo
        File.WriteAllText(Path.Combine(Store.Dir, "datos.json"), "{\"D\":{\"S\":{\"Dark\":true,\"Tone\":\"Marimba\",\"PetName\":\"Lolo\",\"Calendars\":[{\"Name\":\"yo\",\"Secret\":\"abc\"}]},\"Tasks\":[{\"Id\":\"1\",\"Title\":\"limpiar la casa\",\"Day\":\"2026-12-01\"}]},\"X\":\"10\",\"Y\":\"\"}");
        { var o = Store.Load(); Is("abre datos viejos", o.Tasks[0].Title + o.S.Calendars.Count + o.S.Animal + o.Habits.Count + Sound.Pick(o.S.Tone) + o.S.Glass, "limpiar la casa1gato0KalimbaTrue"); }
        foreach (var tn in Sound.Tones) foreach (var w in new[] { "aviso", "alarma", "listo" }) if (Sound.Load(new[] { "kalimba", "cajita", "glock", "tambor" }[Array.IndexOf(Sound.Tones, tn)] + "-" + w).Length < 20000) Is("sonido " + tn + w, "falta", "");
        foreach (var kd in Critter.Kinds) Is("voz " + kd, Sound.Voices(kd).Length >= 2, true);
        foreach (var pn in Theme.Palettes) foreach (var dk in new[] { false, true }) { var c = Theme.All(new Settings { Palette = pn }, dk); foreach (var par in new[] { "Ink Card", "Ink Water", "Soft Card", "Hint Card", "OnPink Pink", "OnYellow Yellow", "OnTeal Teal", "Soft Water" }) { var x = par.Split(' '); var k = Theme.Contrast(c[x[0]], c[x[1]]); if (k < (x[0] == "OnPink" ? 4 : 4.5)) Is("contraste " + pn + dk + " " + par, Math.Round(k, 2), "4.5"); } }
        Clicks();
        now = new DateTime(2026, 12, 30, 10, 0, 0); File.Delete(Path.Combine(Store.Dir, "datos.json")); File.Delete(Path.Combine(Store.Dir, "datos.json.bak"));
        // --- guardado ---
        d.S.X = -12.5; Store.Save(d); Store.Save(d); var d2 = Store.Load(); Is("guarda", d2.Tasks[0].Title + d2.S.X, "Mail" + (-12.5));
        d.S.X = double.NaN; Store.Save(d); Is("guarda sin posicion", double.IsNaN(Store.Load().S.X), true);
        File.WriteAllText(Path.Combine(Store.Dir, "datos.json"), "{roto"); Is("recupera copia", Store.Load().Tasks.Count, 1);
        Is("cifra", Store.Unprotect(Store.Protect("https://s")), "https://s");
        var lnk = Path.Combine(Store.Dir, "a.lnk"); App.Shortcut(lnk, System.Reflection.Assembly.GetExecutingAssembly().Location); Is("acceso directo", File.Exists(lnk), true);
        Directory.Delete(Store.Dir, true);
        Console.WriteLine(bad == 0 ? "TODO OK" : bad + " FALLAS"); return bad;
    }
}}
