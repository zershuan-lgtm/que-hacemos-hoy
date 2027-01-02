using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace QueHacemosHoy {
static partial class Tests {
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
    static bool Press(WidgetWindow w, string name) { w.UpdateLayout(); var b = All<System.Windows.Controls.Primitives.ButtonBase>(w).FirstOrDefault(x => Nm(x) == name && x.IsVisible); if (b == null) return false; var tg = b as System.Windows.Controls.Primitives.ToggleButton; if (tg != null) tg.IsChecked = tg.IsChecked != true; b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return true; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static void KeyOn(System.Windows.UIElement e, System.Windows.Input.Key k) { e.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(e), 0, k) { RoutedEvent = System.Windows.UIElement.KeyDownEvent }); }
    static double Fit(WidgetWindow w) { w.UpdateLayout(); return w.Root.ActualHeight; }
    static bool Has(WidgetWindow w, string s) { w.UpdateLayout(); return All<System.Windows.Controls.TextBlock>(w).Any(x => x.IsVisible && x.Text == s); }
    static Project Plan(params int[] sizes) { var p = new Project { Title = "Retrato", Goal = "Colgado", Limit = 7, Mins = 60, Days = new List<int> { 0, 1, 2, 3, 4, 5, 6 } }; foreach (var s in sizes) p.Parts.Add(new Part { Title = "P" + p.Parts.Count, Size = s }); return p; }
    static void ProjectRules() {
        now = new DateTime(2026, 12, 7, 10, 0, 0); Func<Data> nd = () => { var x = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; x.S.Volume = 0; return x; };   // lunes
        var d = nd(); var b = new Brain(d, new Agenda(d)); Action<double> run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
        Action<int, int> to = (days, h) => { now = now.Date.AddDays(days).AddHours(h); d.GreetedDay = d.TomorrowDay = Clock.Today; b.Tick(); };
        // planear
        var p = Plan(240, 240); Is("no entra", b.PlanProblem(p), "Lo imprescindible se pasa por 1 h."); Is("no arranca", b.Launch(p), false); p.Parts[1].Extra = true; Is("con extra entra", b.PlanProblem(p), "");
        var few = Plan(60, 60); few.Limit = 3; few.Days = new List<int> { 0 }; Is("plazo sin dias", b.PlanProblem(few), "Ninguno de los días elegidos cae en ese plazo."); Is("una sola parte", b.PlanProblem(Plan(60)), "Divídelo en 2 partes o más."); var ex = Plan(60, 60); ex.Parts.ForEach(x => x.Extra = true); Is("todo extra", b.PlanProblem(ex) != "", true);
        p.Limit = 90; Is("tope", b.Launch(p) && (p.To - p.From).Days == 20, true); b.Discard(p);
        // en marcha
        p = Plan(120, 60, 60); p.Parts[2].Extra = true; b.Launch(p); Is("activo", b.Active == p && p.End == "2026-12-13" && p.DaysLeft == 7 && p.Budget == 420, true); Is("ritmo", b.PaceOf(p), Pace.Good);
        var other = Plan(60, 60); b.Launch(other); Is("el segundo espera", other.State, "espera");
        b.StartPart(p.Parts[0]); run(10 * 60 + 1); b.Stop(); Is("el reloj suma", p.Parts[0].Spent + "/" + p.Done(now) + "/" + p.TimeLeft, "10/10/410"); b.AddTime(p.Parts[0], 50); Is("sumar a mano", p.Parts[0].Spent + "/" + p.Done(now), "60/60"); Is("mitad de la parte", Math.Round(p.WorkDone, 3), .25);
        var t = b.AddTask("otra cosa"); b.FocusOn(t); run(300); b.StartPart(p.Parts[1]); Is("los minutos de una tarea no son del proyecto", p.Parts[1].Spent, 0.0); var hb = new Habit { Title = "H", Minutes = 30 }; b.SaveHabit(hb); b.FocusOn(t); run(300); b.StartHabit(hb); Is("ni de la rutina", hb.Done(now), 0); b.Stop();
        b.StartPart(p.Parts[1]); run(25 * 60 + 1); Is("descanso", b.Current.Title, "Fin del foco"); b.Answer(b.Current, b.Current.Actions[0]); run(301); Is("vuelve a la parte", b.Current.Body, "Sigue: P1"); b.Answer(b.Current, b.Current.Actions[0]); Is("sigue", b.FocusPart, p.Parts[1]);
        int xp = d.Xp; run(120); b.TogglePart(p.Parts[1]); Is("lista: para el reloj y guarda", p.Parts[1].Done + "" + d.Phase + p.Parts[1].Spent + (d.Xp > xp), "TrueIdle27True"); xp = d.Xp; int px = p.Parts[1].Xp; b.TogglePart(p.Parts[1]); Is("deshacer", xp - d.Xp, px); b.TogglePart(p.Parts[1]);
        // limites
        b.AddIdea(p, "marco dorado"); var idea = p.Later[0]; Is("la idea espera", p.Parts.Contains(idea), false); idea.Size = 240; Is("nada tan grande", b.Swappable(p, 240).Count, 0); idea.Size = 60; Is("no sale algo hecho", b.Swap(p, idea, p.Parts[1]), false); Is("entra una, sale otra", b.Swap(p, idea, p.Parts[2]) && p.Parts.Count == 3 && p.Parts[2] == idea && idea.Extra && p.Later.Count == 1, true);
        b.Simplify(p.Parts[0]); Is("mas simple", p.Parts[0].Size, 60); b.CutExtras(p); Is("sin extras", p.Parts.Count + "/" + p.Later.Count, "2/2");
        // ritmo y avisos
        b.Queue.Clear(); d = nd(); b = new Brain(d, new Agenda(d)); p = Plan(120, 120, 60); p.Parts[2].Extra = true; p.At = "19:00"; b.Launch(p); now = now.Date.AddHours(18).AddMinutes(59).AddSeconds(50); b.Queue.Clear(); run(15);
        Is("recuerda a su hora", b.Current != null ? b.Current.Title + b.Current.Body : "", "RetratoP0. Quedan 7 días."); b.Answer(b.Current, b.Current.Actions[2]); d = Store.Load(); b = new Brain(d, new Agenda(d)); p = b.Active; run(590); Is("pospuesto", b.Queue.Any(q => q.Key == "p:" + p.Id), false); run(20); Is("vuelve aunque se cierre", b.Queue.Any(q => q.Key == "p:" + p.Id), true); b.Queue.Clear();
        to(1, 11); to(1, 11); Is("miercoles", b.PaceOf(p), Pace.Good); p.Parts[2].Size = 90; Is("solo lo importante", b.PaceOf(p), Pace.Core); p.Parts[2].Size = 60; to(1, 11); Is("justo", b.PaceOf(p), Pace.Tight); to(1, 11); Is("recortar", b.PaceOf(p) + b.PaceText(p), "CutNo alcanza: hay que recortar 1 h.");
        to(1, 11); Is("aviso de recorte", b.Current.Title + b.Current.Actions[0].Label, "Quedan 2 díasQuitar lo opcional"); b.Answer(b.Current, b.Current.Actions[0]); Is("los saco", p.Parts.Count, 2);
        to(2, 11); Is("se termino", p.Over && b.Current.Title == "Se terminó el plazo", true); Is("no se corre la fecha", p.End, "2026-12-13"); b.AddTime(p.Parts[0], 200); p.Parts[0].Done = true; b.Close(p, "chico"); Is("cierra", b.Active == null && p.Parts.Count == 1 && p.Later.Count == 2 && b.Queue.Count(q => q.Key.StartsWith("p:")) == 0, true);
        var v2 = b.NextVersion(p); Is("version 2", v2.Version + "/" + v2.Parts.Count + d.Draft.Title, "2/2Retrato");
        // revision semanal
        d = nd(); b = new Brain(d, new Agenda(d)); p = Plan(120, 60); p.Limit = 21; b.Launch(p); to(7, 11); Is("revision", b.Current.Title + b.Current.Body.Contains("no hay partes terminadas"), "Revisión semanalTrue"); b.Answer(b.Current, null); to(1, 11); Is("una por semana", b.Current, null);
        now = now.Date.AddHours(17.5); b.Tick(); Is("sin hora, avisa a la tarde", b.Current != null && b.Current.Title == "Retrato", true);
        // aprende
        Is("todavia no sabe", b.Habitual, 0.0); foreach (var x in p.Parts) { x.Spent = x.Size * 2; x.Done = true; } b.Close(p, "listo"); Is("con dos no alcanza", b.Habitual, 0.0); var q3 = Plan(60, 60); b.Launch(q3); q3.Parts[0].Spent = 120; q3.Parts[0].Done = true; b.Close(q3, "chico"); Is("tarda el doble", b.Habitual, 2.0); Is("y lo cuenta", b.PlanProblem(Plan(120, 120)), "Lo imprescindible se pasa por 1 h.");
        Store.Save(d); Is("se guarda", Store.Load().Projects.Count + "" + Store.Load().Projects[0].Parts[0].Spent, "2240"); foreach (var x in Directory.GetFiles(Store.Dir)) File.Delete(x);
    }
    static System.Windows.Controls.TextBox Bx(WidgetWindow w, string hint) { w.UpdateLayout(); return All<System.Windows.Controls.TextBox>(w).First(x => Nm(x) == hint); }
    static void ProjectClicks() {
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; d.S.Glass = false; var b = new Brain(d, new Agenda(d)); var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.1); var en = System.Windows.Input.Key.Enter;
        Is("abre proyectos", Press(w, "Proyectos") && Press(w, "Planear proyecto"), true); Bx(w, "Nombre del proyecto").Text = "Retrato de Ana"; Press(w, "Siguiente"); Is("pide la meta", d.Draft.Goal + Has(w, "Resultado final"), "True"); Bx(w, "Ej: retrato de 40x50, colgado").Text = "Colgado"; Press(w, "Siguiente");
        Press(w, "3 semanas"); foreach (var x in new[] { "S", "D" }) Press(w, x); Press(w, "1 h"); Bx(w, "Hora (ej: 19:00)").Text = "19"; Is("plazo", d.Draft.Limit + "/" + d.Draft.Days.Count + "/" + d.Draft.Mins + d.Draft.At, "21/7/6019:00"); Press(w, "Siguiente");
        foreach (var x in new[] { "Boceto", "Color", "Marco" }) { Bx(w, "Parte (ej: boceto)").Text = x; KeyOn(Bx(w, "Parte (ej: boceto)"), en); } Press(w, "Tamaño de Color"); Press(w, "Hacer opcional Marco"); Press(w, "Subir Color"); Is("partes", string.Join(",", d.Draft.Parts.Select(x => x.Title + x.Size + x.Extra)), "Color120False,Boceto60False,Marco60True");
        Is("empieza hoy", Press(w, "Empezar hoy") && b.Active != null && d.Draft == null, true); var p = b.Active; Press(w, "Sumar 30 minutos"); Is("suma", p.Parts[0].Spent, 30.0); Press(w, "Empezar"); Is("foco", b.FocusPart, p.Parts[0]); Press(w, "Pausar"); Is("pausa", d.Running, false); Press(w, "Completar"); Pump(.8); Is("parte lista", p.Parts[0].Done, true);
        Bx(w, "Idea nueva").Text = "Otra idea"; KeyOn(Bx(w, "Idea nueva"), en); Is("cambiar", Press(w, "Intercambiar") && Press(w, "Quitar Boceto") && p.Parts.Any(x => x.Title == "Otra idea"), true);
        Press(w, "Abrir Marco"); Press(w, "Achicar a 30 min"); Is("simple", p.Parts.Last().Size, 30); Press(w, "Quitar"); Is("sacada", p.Parts.Count, 2);
        w.ShowPage("hoy"); Is("en hoy", Press(w, "Ver proyecto Retrato de Ana") && Has(w, "Partes"), true); w.ShowPage("hoy"); Press(w, "Empezar: Otra idea"); w.ShowPage("solo"); Is("en una sola cosa", Has(w, "Otra idea"), true); Press(w, "Hecho"); Pump(.8); Is("completo", p.Complete, true); w.ShowPage("proyectos");
        Is("cerrar", Press(w, "Cerrar proyecto") && Press(w, "Terminado") && p.State == "listo", true); Pump(.1); Is("version 2", Press(w, "Planear versión 2") && d.Draft.Version == 2, true); Press(w, "Cerrar y guardar el borrador"); Is("descarta", Press(w, "Descartar borrador") && d.Draft != null && Sure(w, "Descartar borrador") && d.Draft == null, true); w.Close();
    }
    /// En inglés no queda nada en español, y lo guardado no cambia.
    static void Languages() {
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; d.S.Glass = false; d.S.Lang = "es"; Theme.Apply(d.S); var b = new Brain(d, new Agenda(d)); var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; int built = 0; w.Rebuild = () => built++; w.Show(); Pump(.1);
        var ids = d.S.Tone + d.S.Palette + d.S.Font + d.S.Shape + d.S.Shortcut; w.ShowPage("ajustes"); Is("cambia el idioma", Press(w, "English") && Lang.En && d.S.Lang == "en", true); Pump(.1); Is("rehace el panel", built, 1); Is("lo guardado es lo mismo", d.S.Tone + d.S.Palette + d.S.Font + d.S.Shape + d.S.Shortcut, ids); w.Close();
        var now0 = Clock.Now; d.Track = true; b.Act.Log.Days[Clock.Today] = new UseDay(); b.Act.Log.Days[Clock.Today].Secs["app:zz.exe"] = 4000; var lim = b.Act.AddLimit("web:tiktok.com"); lim.InWork = true;
        var t = b.AddTask("Call Ana at 18:30"); Is("hora en inglés", t.Title + "|" + t.At, "Call Ana|18:30"); b.AddStep(t, "one"); b.AddTask("Two"); b.SaveHabit(new Habit { Title = "Draw", Minutes = 30, At = "19:00" }); b.Agenda.Events.Add(new Ev { Uid = "e", Title = "Meet", Start = Clock.Now.AddMinutes(50), End = Clock.Now.AddMinutes(110) }); d.S.City = "Paris"; b.Sky.Read(Fake.Sky(Clock.Now, 61, i => 11, i => 90, null, 7, 60)); d.S.Palette = "Propio"; WidgetWindow.More = true; d.S.Modules = Mods.Ids.ToList(); d.S.MiniMods = Mods.Ids.ToList();
        w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false, InstallMe = () => { } }; w.Show(); Pump(.2); var seen = new HashSet<string>(); int texts = 0;
        var es = new System.Text.RegularExpressions.Regex(@"[áéíóúñ¿¡]|\b(el|la|los|las|de|del|un|una|en|con|para|por|que|hoy|(?-i:tu)|sin|más|no hay|hasta|desde|días?|horas?|agregar|empezar|borrar|elegir|subir|bajar|ver|abrir|cerrar)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Action look = () => { w.UpdateLayout(); foreach (var x in All<System.Windows.FrameworkElement>(w)) foreach (var s in new[] { x is System.Windows.Controls.TextBlock ? ((System.Windows.Controls.TextBlock)x).Text : "", System.Windows.Automation.AutomationProperties.GetName(x), x.ToolTip as string ?? "" }) { if (s == "" || s.StartsWith("Español") || s.StartsWith("Idioma")) continue; texts++; if (es.IsMatch(s)) seen.Add(s); } };
        foreach (var pg in new[] { "hoy", "semana", "rachas", "proyectos", "actividad", "clima", "ajustes", "solo", "compacto" }) { w.ShowPage(pg); Pump(.05); look(); } w.ShowPage("actividad"); Press(w, "Change limit for TikTok"); look(); Press(w, "View week"); look();
        w.ShowPage("rachas"); Press(w, "Edit Draw"); look(); Press(w, "Cancel"); w.ShowPage("hoy"); Press(w, "Split into steps: Call Ana"); look(); b.StartPhase(Phase.Focus); Pump(.05); look(); b.PlayPause(); look(); b.Stop();
        w.ShowPage("proyectos"); Press(w, "Plan a project"); look(); d.Draft.Title = "Portrait"; d.Draft.Goal = "On the wall"; w.ShowPage("hoy"); w.ShowPage("proyectos"); Press(w, "Next"); look(); Press(w, "Next"); look(); d.Draft.Parts.Add(new Part { Title = "A", Size = 60 }); d.Draft.Parts.Add(new Part { Title = "B", Size = 60, Extra = true }); w.ShowPage("hoy"); w.ShowPage("proyectos"); look(); Is("proyecto en inglés", Press(w, "Start today"), true);
        b.AddIdea(b.Active, "C"); w.ShowPage("hoy"); w.ShowPage("proyectos"); look(); Press(w, "Open B"); look(); Press(w, "Swap"); look(); Press(w, "Back"); w.ShowPage("hoy"); look(); Press(w, "Complete Two"); w.ShowPage("proyectos"); b.TogglePart(b.Active.Parts[0]); look(); Press(w, "Close project"); look(); Press(w, "Finished"); Pump(.05); look();
        Is("nada en español", string.Join(" | ", seen), ""); Is("reviso muchos (" + texts + ")", texts > 1500, true); w.Close(); b.Act.Erase(); Lang.Set("es"); Theme.Apply(new Settings());
        // quien ya la usaba sigue en español; una instalacion nueva sigue a Windows
        var dir = Path.Combine(Store.Dir, "idioma"); Directory.CreateDirectory(dir); var f = Path.Combine(dir, "datos.json"); File.WriteAllText(f, "{}"); Lang.Peek(dir); Is("datos viejos: español", Lang.En, false); File.WriteAllText(f, "{\"Lang\":\"en\"}"); Lang.Peek(dir); Is("elegido: inglés", Lang.En, true); Lang.Set("es"); Directory.Delete(dir, true);
    }
    static void Sizes() {
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; d.S.Glass = false; Theme.Apply(d.S); var b = new Brain(d, new Agenda(d)); for (int i = 0; i < 6; i++) b.AddTask("tarea " + i);
        Is("tema de fabrica", new Settings().Palette + new Settings().Font + new Settings().Shape + new Settings().Dark + new Settings().GlassPct, "PapelTécnicaRectaTrue10");
        var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.2); double px = System.Windows.PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11;
        Func<string, System.Windows.Point> at = n => { w.UpdateLayout(); return All<System.Windows.FrameworkElement>(w).First(x => x.IsVisible && (Nm(x) == n || x is System.Windows.Controls.TextBlock && ((System.Windows.Controls.TextBlock)x).Text == n)).TranslatePoint(new System.Windows.Point(), w.Root); };
        Is("medida de fabrica", w.ActualWidth + "x" + w.ActualHeight, "340x620"); Is("una columna", at("Tareas").X < 60, true);
        double L0 = w.Left; w.Grab("BR"); w.Pull(420 * px, 60 * px); w.UpdateLayout(); Is("sigue al cursor", Math.Round(w.ActualWidth) + "x" + Math.Round(w.ActualHeight), "760x680"); w.LetGo(); Pump(.1); Is("ancho: dos columnas", at("Tareas").X > 250 && Math.Abs(at("Tareas").Y - at("Empezar").Y) < 200, true); Is("lo recuerda", d.S.WinW + "x" + d.S.WinH + (w.Left == L0), "760x680True"); Is("cabecera en un renglon", Math.Abs(at("Hoy").Y - at("Ajustes").Y) < 12, true);
        double right = w.Left + w.ActualWidth; w.Grab("L"); w.Pull(5000, 0); w.LetGo(); Is("tope angosto", d.S.WinW, 250.0); Is("el otro borde no se mueve", Math.Abs(w.Left + w.ActualWidth - right) < 2, true);
        w.Grab("B"); w.Pull(0, -5000); w.LetGo(); Pump(.1); Is("tope bajo", d.S.WinH, 220.0); Is("bajo: se desliza entero", All<System.Windows.Controls.ScrollViewer>(w).Any(x => x.IsVisible && x.ScrollableHeight > 50), true); d.S.WinW = 340; d.S.WinH = 620;
        w.ShowPage("semana"); w.ShowPage("hoy"); w.SetScale(120); w.UpdateLayout(); Is("escala", Math.Round(w.ActualWidth) + "x" + Math.Round(w.ActualHeight) + "/" + w.Root.ActualWidth, "408x744/340"); w.Grab("R"); w.Pull(120 * px, 0); w.LetGo(); Is("ajustar con escala", d.S.WinW, 440.0); w.SetScale(999); Is("tope de escala", d.S.Scale, 180); w.SetScale(100);
        // fluidez: cuanto cuesta acomodar todo en cada paso del arrastre
        var took = new List<double>(); w.Grab("BR"); for (int i = 0; i < 60; i++) { var sw = System.Diagnostics.Stopwatch.StartNew(); w.Pull(i * 7 * px, i * 3 * px); w.UpdateLayout(); took.Add(sw.Elapsed.TotalMilliseconds); } w.LetGo(); var ms = took.OrderBy(x => x).ElementAt(30); Console.WriteLine("arrastre: " + ms.ToString("0.0") + " ms por paso"); Is("arrastre fluido", ms < 150, true); d.S.WinW = 440; d.S.WinH = 620; w.ShowPage("semana"); w.ShowPage("hoy"); Pump(.05);
        // compacto
        Is("compacto", Press(w, "Modo compacto") && Fit(w) > 0 && d.S.Compact && w.ActualHeight < 110 && w.ActualWidth == 268 && !Has(w, "Semana"), true); w.SetScale(120); Is("escala propia", d.S.MiniScale + "/" + d.S.Scale, "120/100"); w.SetScale(100);
        Is("va a elegir partes", Press(w, "Elegir qué mostrar") && Press(w, "Tareas en compacto") && d.S.MiniMods.Contains("tareas"), true); Press(w, "Subir Tareas en compacto"); Is("no toca el panel grande", string.Join(",", Mods.On(d.S)), "reloj,clima,agenda,pomodoro,tareas"); Press(w, "Ajustes"); Is("vuelve a compacto", d.S.Compact && Has(w, "tarea 0") && Has(w, "y 3 más"), true);
        Press(w, "Completar tarea 0"); Pump(.8); Is("marca desde compacto", b.D.Tasks.First(x => x.Title == "tarea 0").Done && !Has(w, "tarea 0"), true); double h1 = w.ActualHeight; w.Grab("R"); w.Pull(400 * px, 0); w.LetGo(); w.UpdateLayout(); Is("ensanchado queda en una fila", w.ActualHeight < h1 && d.S.MiniW == 668, true);
        Store.Save(d); var e = Store.Load().S; Is("se guarda", e.Compact + "" + e.MiniW + string.Join(",", e.MiniMods) + e.WinW, "True668reloj,clima,tareas440"); Is("agrandar", Press(w, "Panel completo") && !d.S.Compact && Has(w, "Semana"), true); w.Close();
    }
    /// Espera a que la animacion termine: con la PC ocupada tarda mas que su duracion.
    static bool Until(Func<bool> ok) { var t = System.Diagnostics.Stopwatch.StartNew(); while (!ok()) { if (t.ElapsedMilliseconds > 8000) return false; Pump(.05); } return true; }
    static void GlassRules() {
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; d.S.Glass = d.S.Dark = false; Theme.Apply(d.S); var w = new WidgetWindow(new Brain(d, new Agenda(d))) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show();
        Func<string, System.Windows.Media.SolidColorBrush> b = k => (System.Windows.Media.SolidColorBrush)w.Resources[k]; Func<string, bool> light = k => b(k).Color.R > 128;
        d.S.GlassPct = 0; w.SetGlass(true); Is("al maximo no quedan bordes", Until(() => b("Water").Opacity == 0 && b("CardEdge").Opacity == 0 && b("Card").Opacity < .05 && b("PinkEdge").Opacity < .05), true);
        d.S.GlassPct = 100; w.SetGlass(true); Is("al minimo es solido", Until(() => b("Water").Opacity == 1 && b("Card").Opacity == 1 && b("Pink").Opacity == 1), true);
        d.S.GlassPct = 20; w.Behind = () => .1; w.SetGlass(true); Is("fondo oscuro, letra clara", Until(() => light("Ink")), true); w.Behind = () => .9; w.SetGlass(true); Is("fondo claro, letra oscura", Until(() => !light("Ink")), true);
        w.Behind = () => .1; w.SetGlass(true); Pump(.9); w.SetGlass(false); Until(() => b("Card").Opacity == 1 && b("Ink").Color.R == Theme.All(d.S, false)["Ink"].R && b("White").Color.R == 255); Is("con el cursor vuelve todo", b("Ink").Color.R + "/" + b("White").Color.R + "/" + b("Card").Opacity, Theme.All(d.S, false)["Ink"].R + "/255/1"); w.Close();
    }
    static void News() {
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; d.S.Glass = false; var b = new Brain(d, new Agenda(d)); var t = b.AddTask("Ordenar el escritorio"); var o = b.AddTask("Otra");
        var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.2); double H = w.Root.ActualHeight;
        // pasos
        Is("abre los pasos", Press(w, "Dividir en pasos: Ordenar el escritorio"), true); w.UpdateLayout(); Func<System.Windows.Controls.TextBox> sb = () => { w.UpdateLayout(); return All<System.Windows.Controls.TextBox>(w).FirstOrDefault(x => Nm(x) == "Primer paso" || Nm(x) == "Siguiente paso"); };
        sb().Text = "tirar papeles"; KeyOn(sb(), System.Windows.Input.Key.Enter); Is("agrega un paso", t.Steps.Count + sb().Text, "1"); sb().Text = "a medias"; b.Save(); Is("un cambio no borra lo escrito", sb().Text, "a medias"); sb().Text = "guardar cables"; KeyOn(sb(), System.Windows.Input.Key.Enter);
        Is("marca un paso", Press(w, "Completar paso tirar papeles") + t.Next.Title + Has(w, "1/2") + t.Done, "Trueguardar cablesTrueFalse"); KeyOn(sb(), System.Windows.Input.Key.Enter); Is("Enter vacio cierra", sb() == null, true);
        Press(w, "Dividir en pasos: Ordenar el escritorio"); Press(w, "Quitar paso tirar papeles"); Is("quita un paso", t.Steps.Count, 1);
        // una sola cosa
        Is("pomodoro chico en reposo", Press(w, "Restar 5 minutos") && !Press(w, "Ir al descanso"), true);
        Is("una sola cosa", Press(w, "Ver una sola tarea") && d.S.Solo && Fit(w) < H, true); Is("solo muestra la de ahora", Has(w, "Ordenar el escritorio") && Has(w, "guardar cables") && !Has(w, "Otra") && !Has(w, "Semana"), true);
        Is("empieza", Press(w, "Solo 5 minutos") && b.Focusing && d.FocusTask == t.Id, true); Is("pausa", Press(w, "Pausar") && !d.Running, true); Press(w, "Completar paso guardar cables"); Is("paso listo", t.Next, null);
        w.ShowPage("ajustes"); Press(w, "Ajustes"); Is("de ajustes vuelve a una sola cosa", Has(w, "Ver todo"), true); Press(w, "Hecho"); Pump(.8); Is("listo y pasa a la otra", t.Done && Has(w, "Otra"), true); b.Stop(); Press(w, "Hecho"); Pump(.8); Is("no queda nada", o.Done && All<System.Windows.Controls.TextBox>(w).Any(x => x.IsVisible), true);
        Is("ver todo", Press(w, "Ver todo") && !d.S.Solo && Fit(w) == H && Has(w, "Semana"), true);
        // ajustes
        WidgetWindow.More = false; w.ShowPage("ajustes"); Is("lo avanzado empieza cerrado", Has(w, "Pomodoro") && !Has(w, "Foco"), true); Press(w, "Más opciones"); Is("y se abre", Has(w, "Foco") && Press(w, "Menos opciones") && !Has(w, "Foco"), true); WidgetWindow.More = true; w.Close();
        // atajo y ventanita
        int hits = 0; var k1 = new HotKey(() => hits++); var k2 = new HotKey(() => { }); Is("toma el atajo", k1.Set("Shift + F9"), true); Is("avisa si esta ocupado", k2.Set("Shift + F9"), false); SendMessage(k1.Handle, 0x312, new IntPtr(1), IntPtr.Zero); Is("responde", hits, 1); k1.Set(HotKey.Off); Is("apagarlo lo suelta", k2.Set("Shift + F9"), true); k1.Dispose(); k2.Dispose();
        foreach (var nm in new[] { "Llamar a Ana 18:30", "" }) { int n = d.Tasks.Count; var qw = new QuickWindow(b) { ShowActivated = false }; bool closed = false; qw.Closed += (s, e) => closed = true; qw.Show(); Pump(.1); qw.Entry.Text = nm; if (!closed) KeyOn(qw.Entry, System.Windows.Input.Key.Enter); Pump(1); Is("anota y se cierra '" + nm + "'", closed + "" + (d.Tasks.Count - n), "True" + (nm == "" ? 0 : 1)); }
        Is("con su hora", d.Tasks.Last().At, "18:30");
    }
    static void Clicks() {
        new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());   // como en la app: lo asincrono vuelve a este hilo
        Updater.Api = "http://127.0.0.1:9/";
        var d = new Data { Welcomed = true, GreetedDay = Clock.Today }; d.S.Volume = 0; Theme.Apply(d.S); var b = new Brain(d, new Agenda(d)); var opened = new List<string>(); b.OpenLink = opened.Add;
        var t = b.AddTask("limpiar la casa"); b.AddTask("otra"); var h = new Habit { Title = "Dibujar", Minutes = 30 }; b.SaveHabit(h);
        var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.2);
        Is("hay casilla", Press(w, "Completar limpiar la casa"), true); Pump(.9); Is("LA PALOMA MARCA LA TAREA", t.Done, true); Press(w, "Desmarcar limpiar la casa"); Pump(.1); Is("y se desmarca", t.Done, false);
        Press(w, "Completar Dibujar"); Pump(.9); Is("marca la rutina", h.Full(Clock.Now), true);
        Press(w, "Solo 5 minutos"); Is("solo 5 minutos", b.Focusing && b.SecondsLeft <= 300, true); b.Stop();
        int n = 0; var err = ""; WidgetWindow.More = true;
        foreach (var pg in new[] { "hoy", "semana", "rachas", "clima", "ajustes" }) {
            w.ShowPage(pg); Pump(.05); var names = All<System.Windows.Controls.Primitives.ButtonBase>(w).Where(x => x.IsVisible && x.IsEnabled).Select(Nm).Distinct().ToList();
            foreach (var nm in names) { if (nm.StartsWith("Otra...") || nm == "English" || nm == "Más opciones" || nm == "Menos opciones" || nm == "?") continue; w.ShowPage(pg); try { if (Press(w, nm)) n++; Pump(.02); if (nm.StartsWith("Nueva") || nm.StartsWith("Editar")) { Press(w, "Guardar"); Press(w, "Cancelar"); } } catch (Exception x) { err += pg + ":" + nm + " " + x.GetType().Name + "; "; } }
        }
        Is("ningun boton falla", err, ""); Is("pulso muchos (" + n + ")", n > 60, true);
        d.S.Palette = "Propio"; d.S.Custom = new Scheme(); w.ShowPage("hoy"); w.ShowPage("ajustes"); Press(w, "Bosque"); Pump(.05); Press(w, "Propio"); Pump(.05); Is("propio parte de la paleta", d.S.Custom.Light["Pink"], "#2F7D55");
        Press(w, "Color de Principal"); w.UpdateLayout(); var tb = All<System.Windows.Controls.TextBox>(w).First(x => Nm(x) == "Código del color"); tb.Text = "#123456"; Is("color propio", (d.S.Dark ? d.S.Custom.Dark : d.S.Custom.Light)["Pink"], "#123456");
        System.Windows.Media.Color c = System.Windows.Media.Colors.Black; double H, S, V; U.ToHsv(System.Windows.Media.Color.FromRgb(18, 52, 86), out H, out S, out V); Is("matiz ida y vuelta", Theme.Hex(U.FromHsv(H, S, V)), "#123456");
        d.S.Modules = Mods.Ids.ToList(); d.S.ModOrder.Clear(); b.AddTask("tarea nueva"); w.ShowPage("hoy"); w.UpdateLayout(); Is("hay clima", Press(w, "Elegir ciudad"), true); Pump(.3);
        w.ShowPage("ajustes"); Is("apaga el clima", Press(w, "Clima"), true); Press(w, "Subir Tareas"); Is("orden", string.Join(",", Mods.On(d.S)), "reloj,agenda,tareas,pomodoro,actividad"); w.ShowPage("hoy"); Pump(.4); Is("ya no esta", Press(w, "Elegir ciudad"), false); Is("la lista sigue", Press(w, "Completar tarea nueva"), true);
        Pump(.6);
        // llegan cambios mientras editas: no se pierde lo escrito
        var ed = b.AddTask("a medio escribir"); w.UpdateLayout(); var nm0 = All<System.Windows.Controls.TextBlock>(w).First(x => x.Text == "a medio escribir");
        var dbl = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.UIElement.MouseLeftButtonDownEvent }; typeof(System.Windows.Input.MouseButtonEventArgs).GetField("_count", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(dbl, 2); nm0.RaiseEvent(dbl);
        w.UpdateLayout(); var box = All<System.Windows.Controls.TextBox>(w).First(x => Nm(x) == "Editar tarea"); box.Text = "escrito"; b.Save(); w.UpdateLayout(); Is("editar sobrevive a un cambio", All<System.Windows.Controls.TextBox>(w).Contains(box), true);
        box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(w), 0, System.Windows.Input.Key.Enter) { RoutedEvent = System.Windows.UIElement.KeyDownEvent }); w.UpdateLayout(); Is("y se guarda", ed.Title + All<System.Windows.Controls.TextBox>(w).Contains(box), "escritoFalse");
        w.Close();
        // la tarjeta de avisos: aparece dentro de la pantalla, sus botones responden y se va
        b.Queue.Clear(); int did = 0; var tw = new ToastWindow(b); tw.OnNotice(); Is("sin aviso no se ve", tw.IsVisible, false);
        b.Show(new Notice { Key = "p1", Title = "Uno", Body = "Largo largo largo largo largo largo largo largo largo largo largo largo" }.Add("Dale", () => did++).Add("Otro rato", () => { })); Pump(.4); var wa = System.Windows.SystemParameters.WorkArea;
        Is("aviso visible y dentro de la pantalla", tw.IsVisible && tw.Left >= wa.Left && tw.Top >= wa.Top && tw.Left + tw.ActualWidth <= wa.Right && tw.Top + tw.ActualHeight <= wa.Bottom, true);
        b.Show(new Notice { Key = "p2", Kind = Kind.Meeting, Title = "Dos" }); Pump(.2); Is("la reunion pasa adelante", All<System.Windows.Controls.TextBlock>(tw).Any(x => x.Text == "Dos"), true);
        Action<string> hit = nm => All<System.Windows.Controls.Button>(tw).First(x => Nm(x) == nm).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        hit("Cerrar aviso"); Pump(.2); Is("vuelve el anterior", All<System.Windows.Controls.TextBlock>(tw).Any(x => x.Text == "Uno"), true); hit("Dale"); Pump(.2); Is("el boton responde y se va", did + "" + tw.IsVisible, "1False"); tw.Close();
        tw = new ToastWindow(b); b.NoticeChanged += tw.OnNotice; b.Show(new Notice { Key = "ev:z", Title = "En 6 min" }); Pump(.1); b.Current.Title = "En 5 min"; tw.OnNotice(); Is("la tarjeta actualiza el texto", All<System.Windows.Controls.TextBlock>(tw).Any(x => x.Text == "En 5 min"), true); b.NoticeChanged -= tw.OnNotice; tw.Close();
        News(); ProjectClicks(); Languages(); GlassRules(); Sizes(); Updates();
    }
    static string Fails(System.Threading.Tasks.Task t) { for (int i = 0; i < 200 && !t.IsCompleted; i++) Pump(.05); return t.IsFaulted ? t.Exception.InnerException.Message : t.IsCompleted ? "" : "no termino"; }
    static void Updates() {
        var me = System.Reflection.Assembly.GetExecutingAssembly().Location; var good = File.ReadAllBytes(me); var body = good; var ver = Updater.Mine.ToString(3); string sha; using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(good)).Replace("-", "").ToLower();
        int port = 20000 + new Random().Next(20000); var url = "http://127.0.0.1:" + port + "/"; Func<string, string, string> J = (v, from) => "{\"tag_name\":\"v" + v + "\",\"body\":\"### Nuevo\",\"assets\":[{\"name\":\"Que.hacemos.hoy.exe\",\"digest\":\"sha256:" + sha + "\",\"browser_download_url\":\"" + from + "a.exe\"}]}"; var json = J(ver, url);
        using (var hub = Fake.Hub(port, () => json, () => body)) {
            Updater.Api = url + "latest"; Updater.From = url;
            var c = Updater.Check(Updater.Mine); Is("sin novedad", Fails(c) + (c.Result == null), "True");
            var c2 = Updater.Check(new Version(1, 0, 0, 0)); Is("encuentra la nueva", Fails(c2) + c2.Result.Name, ver); var r = c2.Result;
            json = J(ver, "https://otro.com/"); Is("solo baja del proyecto", Fails(Updater.Check(new Version(1, 0, 0, 0))).Contains("no está lista"), true);
            var own = Updater.From2; Updater.From2 = url; Updater.From = "https://otro.com/"; json = J(ver, url); Is("baja si el proyecto cambia de nombre", Fails(Updater.Check(new Version(1, 0, 0, 0))), ""); Updater.From = url; Updater.From2 = own;
            json = ""; Is("sin publicar", Fails(Updater.Check(Updater.Mine)), "Todavía no hay versiones públicas para descargar."); json = J(ver, url);
            var exe = Path.Combine(Store.Dir, "app.exe"); Directory.CreateDirectory(Store.Dir); File.WriteAllText(exe, "vieja");
            body = good.Take(good.Length - 9).ToArray(); Is("descarga rota no se instala", Fails(Updater.Install(r, exe, p => { })).Contains("no coincide") + File.ReadAllText(exe) + File.Exists(exe + ".nuevo"), "TrueviejaFalse"); body = good;
            Is("version cambiada no se instala", Fails(Updater.Install(new Release { V = new Version(9, 9, 9, 0), Url = r.Url, Sha = r.Sha }, exe, p => { })).Contains("no es la versión") + File.ReadAllText(exe), "Truevieja");
            Is("instala", Fails(Updater.Install(r, exe, p => { })) + (new FileInfo(exe).Length == good.Length) + File.ReadAllText(exe + ".viejo"), "Truevieja"); Updater.Clean(exe); Is("limpia la anterior", File.Exists(exe + ".viejo"), false);
        }
    }
    static void SkyAndClock() {
        now = new DateTime(2026, 12, 29, 9, 0, 0); var d = new Data(); var s = new Weather(d); Func<Outfit, string> I = o => o.Level + " " + string.Join(",", o.Items);
        s.Read(Fake.Sky(now, 0, i => 28, i => 0, null, 7)); var a = s.Advice(); Is("calor", I(a), "0 camiseta,shorts,lentes"); Is("protector", a.Later.Last(), "Sol fuerte: usa protector.");
        s.Read(Fake.Sky(now, 3, i => i < 16 ? 17 : 7, i => i >= 14 ? 70 : 0)); a = s.Advice(); Is("refresca y llueve", I(a), "2 sueter,paraguas"); Is("para volver", a.Later[0], "Sensación a las 16:00: 7°. Lleva un abrigo."); Is("cuando llueve", a.Later[1], "Puede llover desde las 14:00 (70 %).");
        s.Read(Fake.Sky(now, 73, i => -4, i => 80)); Is("nieve", I(s.Advice()), "5 abrigo,botas,gorro,bufanda,guantes"); Is("frio en el saludo", s.Line, "-3°. Abrigo y guantes.");
        s.Read(Fake.Sky(now, 61, i => 11, i => 90, null, 0, 60)); a = s.Advice(); Is("viento", a.Later.Last(), "Mucho viento: mejor capucha que paraguas."); Is("menos cero", Weather.Deg(-.3), "0°"); now = now.AddHours(4); Is("clima viejo no se muestra", s.Ready, false);
        foreach (var c in new[] { 0, 1, 2, 3, 45, 51, 61, 71, 80, 86, 95 }) foreach (var sun in new[] { true, false }) Art.Draw(Weather.Icon(c, sun), 30); foreach (var n in Art.Names.Keys) Art.Draw(n, 30);
        string part, art; double done; Func<int, int, string> C = (h, m) => { var x = WidgetWindow.DayContext(new DateTime(2026, 12, 29, h, m, 0), 8, 23, out part, out art, out done); return part + ": " + x + " " + Math.Round(done, 2).ToString(System.Globalization.CultureInfo.InvariantCulture); };
        Is("antes de empezar", C(7, 30), "Mañana: Tu día empieza en 30 min 0"); Is("cierre", C(22, 30), "Noche: Quedan 30 min 0.97"); Is("tarde", C(15, 30).StartsWith("Tarde: Quedan 7") && C(15, 30).EndsWith(" 0.5"), true); Is("noche", C(23, 10), "Noche: Tu día terminó 1"); Is("madrugada", C(2, 0), "Madrugada: Tu día terminó 1");
        d.S.Modules = new List<string> { "tareas", "reloj" }; d.S.ModOrder = new List<string> { "tareas", "algo raro" }; d.S.City = "Paris"; Store.Save(d); var e = Store.Load(); Is("guarda las partes", string.Join(",", Mods.On(e.S)) + e.S.City, "tareas,relojParis"); Is("orden completo", string.Join(",", Mods.Order(e.S)), "tareas,reloj,clima,agenda,pomodoro,actividad");
        File.Delete(Path.Combine(Store.Dir, "datos.json")); File.Delete(Path.Combine(Store.Dir, "datos.json.bak"));
    }

    [STAThread] static int Main(string[] a) {
        var part = a.Length > 0 ? a[0] : "";      // "motor", "panel" y "actividad" corren a la vez; sin nada, todo
        Store.Dir = Path.Combine(Path.GetTempPath(), "qhh-test-" + Guid.NewGuid().ToString("N"));
        if (part == "actividad") { Clock.Source = () => now; new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; ActivityRules(); ActivityClicks(); if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true); Console.WriteLine(bad == 0 ? "TODO OK" : bad + " FALLAS"); return bad; }
        if (part == "repaso") { Clock.Source = () => now; new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; ReviewRules(); ReviewClicks(); Boxes_(); if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true); Console.WriteLine(bad == 0 ? "TODO OK" : bad + " FALLAS"); return bad; }
        if (part == "panel") { now = new DateTime(2026, 12, 29, 14, 0, 0); Clock.Source = () => now; Clicks(); if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true); Console.WriteLine(bad == 0 ? "TODO OK" : bad + " FALLAS"); return bad; }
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
        Is("cambio puntual roto no tumba", R(E("UID:1|RECURRENCE-ID:basura|DTSTART:20261201T150000Z|SUMMARY:a") + E("UID:2|DTSTART:20261201T150000Z|SUMMARY:b"), "2026-11-30", "2026-12-31").Any(e => e.Title == "b"), true);
        Is("numero enorme no tumba", R(E("UID:1|DTSTART:20261201T150000Z|RRULE:FREQ=DAILY;INTERVAL=99999999999|SUMMARY:a") + E("UID:2|DTSTART:20261201T150000Z|SUMMARY:b"), "2026-11-30", "2026-12-31").Any(e => e.Title == "b"), true);
        // series viejas: arrancar cerca de hoy no cambia los dias (con COUNT enorme cuenta desde el principio)
        foreach (var rr in new[] { "FREQ=DAILY;INTERVAL=3", "FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,TH", "FREQ=WEEKLY;INTERVAL=3;WKST=SU;BYDAY=SU,SA", "FREQ=MONTHLY;INTERVAL=4;BYMONTHDAY=31", "FREQ=MONTHLY;BYDAY=-1FR", "FREQ=YEARLY;INTERVAL=11;BYMONTH=12;BYDAY=1MO", "FREQ=DAILY;BYMONTH=12;INTERVAL=2" })
        { var o = "UID:1|DTSTART;TZID=America/New_York:20150131T233000|RRULE:" + rr; var x = D(R(E(o + "|SUMMARY:a"), "2026-01-01", "2027-02-01")); Is("salto igual " + rr, x, D(R(E(o + ";COUNT=90000|SUMMARY:a"), "2026-01-01", "2027-02-01"))); Is("hay dias " + rr, x != "", true); }
        foreach (var u in new[] { "hola", "http://x.com/a.ics", "https://calendar.google.com/calendar/embed?src=x" }) { bool t = false; try { Agenda.CleanUrl(u); } catch (FormatException) { t = true; } Is("rechaza " + u, t, true); }

        // --- motor ---
        now = new DateTime(2026, 12, 29, 10, 0, 0); Clock.Source = () => now;
        var d = new Data { Welcomed = true, GreetedDay = "2026-12-29" }; var ag = new Agenda(d); var b = new Brain(d, ag);
        Action<double> run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
        var t1 = b.AddTask("Planos"); var t2 = b.AddTask("Mail"); b.FocusOn(t2);
        Is("la elegida va primero", b.Visible()[0].Title, "Mail");
        run(60); b.PlayPause(); var left = b.SecondsLeft; run(100); Is("pausa congela", b.SecondsLeft, left); b.PlayPause();
        run(left + 1); Is("fin de foco", b.Current.Title, "Fin del foco"); Is("suma pomodoro", t2.Pomos + d.PomosToday, 2);
        run(21); Is("insiste 1", b.Current.Level, 1); run(90); Is("insiste 3", b.Current.Level, 3);
        b.Answer(b.Current, b.Current.Actions[0]); Is("arranca descanso", b.Resting, true);
        run(241); Is("avisa 1 minuto", b.Current.Title, "Queda 1 minuto"); run(60); Is("fin descanso", b.Current.Title, "Fin del descanso");
        b.Answer(b.Current, b.Current.Actions[0]); Is("vuelve a la misma tarea", b.FocusTask, t2);
        ag.Events.Add(new Ev { Uid = "r", Title = "Obra", Start = now.AddMinutes(20), End = now.AddMinutes(60), Link = "https://meet.google.com/x" });
        Is("detecta choque", b.Clash() != null, true); b.FitBefore(b.Clash()); Is("ajusta", Math.Round(b.SecondsLeft / 60), 18.0); Is("sin choque", b.Clash(), null);
        run(301); Is("aviso 15", b.Current.Title, "En 15 min"); var n = b.Current; b.Answer(n, n.Actions[1]); Is("pospuesto", b.Current, null);
        run(301); Is("vuelve a los 10", b.Current.Title, "En 10 min"); run(300); Is("aviso 5", b.Current.Title, "En 5 min");
        run(300); Is("ya empieza", b.Current.Title, "Empieza ahora"); Is("reunion gana al pomodoro", b.Current.Kind, Kind.Meeting); Is("entrar", b.Current.Actions[0].Label, "Entrar");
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
            run(301); Is("ofrece seguir", b.Current.Title, "Se terminó el tiempo"); Is("no cuenta como pomodoro", q.PomosToday, 0); b.Answer(b.Current, b.Current.Actions[0]); Is("sigue lo que falta", b.SecondsLeft, 1200.0); b.Stop();
            h.SetMinutes(0); Is("cambiar la meta conserva lo hecho", h.Kept(now), true);
            var tk = b.AddTask("Llamar a Ana a las 20:15"); Is("hora en la tarea", tk.Title + "|" + tk.At, "Llamar a Ana|20:15"); Is("sin hora", b.AddTask("Capítulo 3").At, "");
            b.Queue.Clear(); now = now.Date.AddHours(20).AddMinutes(14).AddSeconds(50); run(15); Is("avisa la tarea", b.Current.Body, "Llamar a Ana"); b.Answer(b.Current, b.Current.Actions[1]); run(30); Is("pospone", b.Current == null || b.Current.Key != "t:" + tk.Id, true); b.Queue.Clear(); run(600); Is("vuelve", b.Queue.Any(x => x.Key == "t:" + tk.Id), true);
            int xp = q.Xp; b.Toggle(tk); Is("tarea da puntos", q.Xp - xp, 10); b.Toggle(tk); Is("deshacer los quita", q.Xp, xp);
            q.Xp = 59; b.Queue.Clear(); b.Toggle(tk); Is("sube de nivel", b.Level + b.Current.Title, "2Nivel 2");
            Store.Save(q); var q2 = Store.Load(); Is("guarda rutinas", q2.Habits[0].Best + "/" + q2.Habits[0].Log.Count, "7/" + h.Log.Count);
        }
        // --- avisos que se pisan, suspension y datos en peligro ---
        {
            Func<Data> nd = () => { var x = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; x.S.Volume = 0; return x; };
            Func<Brain, string, double, Ev> put = (bb, id, m) => { var e = new Ev { Uid = id, Title = id, Start = now.AddMinutes(m), End = now.AddMinutes(m + 45), Link = "https://meet.google.com/x" }; bb.Agenda.Events.Add(e); return e; };
            now = new DateTime(2026, 12, 29, 10, 0, 0); var q = nd(); b = new Brain(q, new Agenda(q)); run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
            put(b, "A", 16); put(b, "B", 21); run(60 * 14); Is("dos reuniones: primero la proxima", b.Current.Body.Substring(0, 1), "A"); run(60 * 4); Is("al empezar una, sigue la otra", b.Current.Body.Substring(0, 1) + b.Current.Title, "BEn 3 min");
            q = nd(); q.S.Leads = new List<int> { 15 }; b = new Brain(q, new Agenda(q)); put(b, "C", 16); run(62); Is("aviso temprano", b.Current.Title + b.Current.Actions[0].Label, "En 15 minEntendido"); run(60 * 10); Is("el texto se pone al dia", b.Current.Title + b.Current.Actions[0].Label, "En 5 minEntrar");
            q = nd(); b = new Brain(q, new Agenda(q)); b.StartPhase(Phase.Focus); now = now.AddHours(3); b.Tick(); Is("desperto 3 h despues: cuenta sin molestar", q.PomosToday + "" + q.Phase + (b.Current == null), "1IdleTrue");
            b.StartPhase(Phase.Focus); now = now.AddDays(1); q.GreetedDay = q.TomorrowDay = Clock.Today; b = new Brain(q, new Agenda(q)); b.Tick(); Is("foco de ayer no suma hoy", q.PomosToday + "" + q.Phase, "0Idle");
            Func<int, int, Ev> at = (h1, h2) => new Ev { Start = now.Date.AddHours(h1), End = now.Date.AddHours(h2) }; Is("reuniones pisadas cuentan una vez", WidgetWindow.Busy(new[] { at(9, 12), at(10, 11), at(11, 13), at(-3, 1) }, now.Date), 5.0);
            var f = Path.Combine(Store.Dir, "datos.json"); q = nd(); q.Tasks.Add(new TaskItem { Title = "importante" }); Store.Save(q); Store.Save(q);
            bool threw = false; using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.None)) { try { Store.Load(); } catch (IOException) { threw = true; } Store.Save(q); Is("disco ocupado: lo sabe", Store.Failed, true); } Is("bloqueado: no abre una copia vieja", threw, true);
            Store.Save(q); Is("y se recupera", Store.Failed + Store.Load().Tasks[0].Title, "Falseimportante");
            File.WriteAllText(f, "{roto 1"); File.WriteAllText(f + ".bak", "{roto 2"); Is("los dos rotos: empieza de cero", Store.Load().Tasks.Count, 0); Is("pero guarda lo danado", Directory.GetFiles(Store.Dir, "danado-*").Length, 2);
            foreach (var x in Directory.GetFiles(Store.Dir)) File.Delete(x);
        }
        // --- lo pospuesto sobrevive a cerrar la app ---
        {
            now = new DateTime(2026, 12, 29, 15, 0, 0); var q = new Data { Welcomed = true, GreetedDay = "2026-12-29", TomorrowDay = "2026-12-29" }; b = new Brain(q, new Agenda(q)); run = s => { for (double i = 0; i < s; i += 0.5) { now = now.AddSeconds(0.5); b.Tick(); } };
            var ev = new Ev { Uid = "m", Title = "Obra", Start = now.AddMinutes(14), End = now.AddMinutes(60) }; b.Agenda.Events.Add(ev); var tk = b.AddTask("Regar 15:01"); b.AddStep(tk, "llenar la jarra"); var hb = new Habit { Title = "Agua", At = "15:02" }; b.SaveHabit(hb);
            run(1); b.Answer(b.Current, b.Current.Actions[1]); run(125); Is("avisos con paso", b.Queue.First(x => x.Key == "t:" + tk.Id).Body, "Regar. Primer paso pendiente: llenar la jarra");
            foreach (var x in b.Queue.ToList()) b.Answer(x, x.Actions.Last()); Is("los tres pospuestos", q.Snoozes.Count + "" + b.Queue.Count, "30");
            q = Store.Load(); b = new Brain(q, new Agenda(q)); b.Agenda.Events.Add(ev); run(30); Is("al reabrir respeta la espera", b.Queue.Count, 0); run(200); Is("vuelve la reunion", b.Current != null && b.Current.Key == "ev:" + ev.Key, true);
            run(480); Is("vuelven tarea y rutina", b.Queue.Count(x => x.Key[1] == ':') + "" + q.Snoozes.Count, "20"); Is("los pasos se guardan", Store.Load().Tasks[0].Next.Title, "llenar la jarra");
        }
        ProjectRules();
        // datos de la version 1, sin nada de lo nuevo
        File.WriteAllText(Path.Combine(Store.Dir, "datos.json"), "{\"D\":{\"S\":{\"Dark\":true,\"Tone\":\"Marimba\",\"PetName\":\"Lolo\",\"Animal\":\"gato\",\"Wear\":\"Moño\",\"PetSize\":140,\"Voices\":true,\"Calendars\":[{\"Name\":\"yo\",\"Secret\":\"abc\"}]},\"Tasks\":[{\"Id\":\"1\",\"Title\":\"limpiar la casa\",\"Day\":\"2026-12-01\"}]},\"X\":\"10\",\"Y\":\"\"}");
        { var o = Store.Load(); Is("abre datos viejos", o.Tasks[0].Title + o.S.Calendars.Count + o.Habits.Count + Sound.Pick(o.S.Tone) + o.S.Glass + Mods.On(o.S).Count, "limpiar la casa10MarimbaTrue5"); }
        SkyAndClock();
        Is("tonos viejos", Sound.Pick("Cajita de música") + Sound.Pick("Campanitas") + Sound.Pick("Tambor zen") + Sound.Pick("nada"), "ArpaCampanas de manoMarimbaArpa");
        foreach (var tn in Sound.Tones) foreach (var w in new[] { "aviso", "alarma", "listo", "listo2" }) if (Sound.Load(Sound.File_(tn) + "-" + w).Length < 20000) Is("sonido " + tn + w, "falta", "");
        foreach (var pn in Theme.Palettes) foreach (var dk in new[] { false, true }) { var c = Theme.All(new Settings { Palette = pn }, dk); foreach (var par in new[] { "Ink Card", "Ink Water", "Soft Card", "Hint Card", "OnPink Pink", "OnYellow Yellow", "OnTeal Teal", "Soft Water", "Hint Water", "OnAct Act", "Ink Sel" }) { var x = par.Split(' '); var k = Theme.Contrast(c[x[0]], c[x[1]]); if (k < (x[0] == "OnPink" ? 4 : 4.5)) Is("contraste " + pn + dk + " " + par, Math.Round(k, 2), "4.5"); } }
        foreach (var pn in Theme.Palettes) foreach (var dk in new[] { false, true }) { var c = Theme.All(new Settings { Palette = pn }, dk); foreach (var x in new[] { "Act", "Plan", "Now" }) if (Theme.Contrast(c[x], c["Water"]) < 2.55) Is("se distingue " + pn + dk + x, Math.Round(Theme.Contrast(c[x], c["Water"]), 2), "2.6 o mas"); }
        if (part != "motor") { Clicks(); ActivityRules(); ActivityClicks(); ReviewRules(); ReviewClicks(); Boxes_(); }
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
