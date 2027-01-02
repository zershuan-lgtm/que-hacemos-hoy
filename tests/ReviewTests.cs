using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Enfoca {
/// Lo que salio de repasar la app entera: logica, flujo y recuadros.
static partial class Tests {
    static bool Sure(WidgetWindow w, string name) { Pump(.4); return Press(w, Lang.T("Confirmar: ", "Confirm: ") + name); }
    static Brain Fresh(out Data d) { d = new Data { Welcomed = true, GreetedDay = Clock.Today, TomorrowDay = Clock.Today }; d.S.Volume = 0; return new Brain(d, new Agenda(d)); }
    static void ReviewRules() {
        now = new DateTime(2026, 12, 29, 14, 0, 0); Data d; var b = Fresh(out d); Action<int> run = s => { for (int i = 0; i < s; i++) { now = now.AddSeconds(1); b.Tick(); } };
        // Accesos directos del nombre anterior
        var dir = System.IO.Path.Combine(Store.Dir, "accesos"); System.IO.Directory.CreateDirectory(dir); Func<string, string> L = n => System.IO.Path.Combine(dir, n); string was = L(Before.Exe), isNow = L("Enfoca.exe");
        Func<string> links = () => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return string.Join(",", System.IO.Directory.GetFiles(dir, "*.lnk").OrderBy(x => x).Select(x => System.IO.Path.GetFileNameWithoutExtension(x) + ">" + System.IO.Path.GetFileNameWithoutExtension((string)sh.CreateShortcut(x).TargetPath))); };
        App.Shortcut(L(Before.Link), was); App.Shortcut(L("Otra.lnk"), L("otra.exe")); App.Shortcut(L("Mia.lnk"), was); Before.Relink(dir, was, isNow); Is("accesos al nombre nuevo", links(), "Enfoca>Enfoca,Mia>Enfoca,Otra>otra");
        System.IO.Directory.Delete(dir, true); System.IO.Directory.CreateDirectory(dir); App.Shortcut(L(Before.Link), was); Before.Relink(dir, was, isNow, true); Is("el anclado conserva su archivo", links(), "Que hacemos hoy>Enfoca"); System.IO.Directory.Delete(dir, true);
        // Datos: se mudan enteros, y nunca pisan a los nuevos
        var home = Store.Dir; Func<string, string> I = n => System.IO.Path.Combine(home, n); Action<string, string> put = (f, txt) => { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f)); System.IO.File.WriteAllText(f, txt); };
        Func<string, string> see = f => System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f) : "-"; Before.Data = I("antes"); Store.Dir = I("ahora");
        put(I("antes/datos.json"), "D"); put(I("antes/actividad.json"), "A"); Before.MoveData(true); Is("los datos se mudan", see(I("ahora/datos.json")) + see(I("ahora/actividad.json")) + System.IO.Directory.Exists(I("antes")), "DAFalse");
        put(I("antes/datos.json"), "vieja"); Before.MoveData(true); Is("no pisa los nuevos", see(I("ahora/datos.json")) + see(I("antes/datos.json")), "Dvieja"); System.IO.Directory.Delete(I("ahora"), true);
        put(I("ahora/errores.log"), "n"); put(I("antes/errores.log"), "v"); Before.MoveData(true); Is("se junta con una carpeta sin tareas", see(I("ahora/datos.json")) + see(I("ahora/errores.log")) + see(I("ahora/errores.log.anterior")) + System.IO.Directory.Exists(I("antes")), "viejanvFalse"); System.IO.Directory.Delete(I("ahora"), true);
        put(I("antes/datos.json"), "D"); using (System.IO.File.Open(I("antes/datos.json"), System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read)) Before.MoveData(true); Is("en uso: los usa donde estan", Store.Dir == I("antes") && see(I("antes/datos.json")) == "D", true);
        System.IO.Directory.Delete(I("antes"), true); if (System.IO.Directory.Exists(I("ahora"))) System.IO.Directory.Delete(I("ahora"), true); Store.Dir = home; Before.Data = null;
        // Inicio con Windows, en una clave de prueba
        var root = @"Software\EnfocaPrueba-" + Guid.NewGuid().ToString("N"); var hk = Microsoft.Win32.Registry.CurrentUser;
        using (var k = hk.CreateSubKey(root + @"\Run")) k.SetValue(Before.Id, "x"); using (var k = hk.CreateSubKey(root + @"\Explorer\StartupApproved\Run")) k.SetValue(Before.Id, new byte[] { 3, 1 }); Before.MoveRun(root, "C:/e.exe"); Before.MoveRun(root, "otra");
        using (var k = hk.OpenSubKey(root + @"\Run")) using (var q = hk.OpenSubKey(root + @"\Explorer\StartupApproved\Run")) Is("inicio con Windows", string.Join(",", k.GetValueNames()) + k.GetValue("Enfoca") + string.Join(",", q.GetValueNames()) + ((byte[])q.GetValue("Enfoca"))[0], "Enfoca\"C:/e.exe\"Enfoca3"); hk.DeleteSubKeyTree(root);
        // Horas en las tareas
        Is("una escala no es una hora", b.AddTask("Imprimir plano 1:50").At, ""); Is("a la una si", b.AddTask("Llamar a la 1:50").At, "01:50");
        var t = b.AddTask("Llamar a Ana 13:00"); run(2); Is("una hora pasada no avisa ya", b.Queue.Count, 0); now = new DateTime(2026, 12, 30, 13, 0, 1); b.Tick(); Is("avisa al dia siguiente", b.Current != null && b.Current.Key == "t:" + t.Id, true); Is("las 13 no es la una", b.Current.Title, "Son las 13:00");
        b.Rename(t, "Llamar a Ana 18:30"); Is("cambiar la hora", t.Title + "|" + t.At + "|" + t.Reminded + "|" + b.Queue.Count(n => n.Key == "t:" + t.Id), "Llamar a Ana|18:30||0"); b.Rename(t, Brain.WithAt(t)); Is("sin tocar nada, igual", t.At, "18:30"); b.Rename(t, "Llamar a Ana"); Is("quitar la hora", t.At, "");
        // 5 min mas al terminar un foco
        b = Fresh(out d); t = b.AddTask("x"); b.FocusOn(t); run(25 * 60 + 1); int xp = d.Xp; b.Answer(b.Current, b.Current.Actions[1]); run(301); Is("5 min mas y vuelve a ofrecer descanso", b.Current.Title + "|" + b.Current.Body, "Fin del foco|Descanso: 5 min."); Is("no cuenta dos veces", d.PomosToday + "/" + t.Pomos + "/" + (d.Xp - xp), "1/1/0");
        // Continuar automaticamente
        b = Fresh(out d); d.S.AutoStart = true; t = b.AddTask("y"); b.StartPhase(Phase.Short); run(301); Is("la tarea anunciada queda en foco", d.FocusTask == t.Id && b.Focusing, true); b.Act.Idle = 8000; run(25 * 60 + 1); Is("sin nadie no sigue solo", d.Running, false);
        // Tu dia manda sobre las propuestas
        b = Fresh(out d); d.S.DayFrom = 11; now = new DateTime(2026, 12, 29, 9, 0, 0); d.GreetedDay = Clock.Today; b.LastTouch = now.AddHours(-5); b.Tick(); Is("antes de tu dia no propone", b.Queue.Count, 0); now = now.AddHours(2.1); b.LastTouch = now.AddHours(-5); b.Tick(); Is("despues si", b.Current != null && b.Current.Key == "nag", true); bool open = false; b.AddNow = () => open = true; b.Answer(b.Current, b.Current.Actions[0]); Is("agregar abre la ventana de agregar", open, true);
        // Racha deshecha
        b = Fresh(out d); var h = new Habit { Title = "H" }; b.SaveHabit(h); h.Created = "2026-12-01"; h.Log["2026-12-28"] = 1; h.Log["2026-12-27"] = 1; b.ToggleHabit(h); bool said = b.Queue.Any(n => n.Key == "racha"); b.ToggleHabit(h); Is("desmarcar retira el aviso de racha", said && b.Queue.All(n => n.Key != "racha"), true);
        // Un borrador no pisa a otro
        b = Fresh(out d); var p = Plan(60); p.State = "espera"; d.Projects.Add(p); d.Draft = new Project { Title = "Otro" }; b.Replan(p); Is("el borrador anterior queda en espera", d.Draft == p && d.Projects.Single().Title == "Otro" && d.Projects[0].State == "espera", true); d.Draft = new Project(); b.Replan(d.Projects[0]); Is("uno vacio no se guarda", d.Projects.Count, 0);
        // Un limite firme no se rodea
        b = Fresh(out d); d.Track = true; var l = b.Act.AddLimit("app:juego.exe"); l.Mode = "firme"; l.Min = 0; b.Act.Log.Days[Clock.Today] = new UseDay(); b.Act.Erase(); Is("firme: no se borra el registro", b.Act.Firm && b.Act.Log.Days.Count == 1, true); Is("el horario solo si bloquea por horario", b.Act.FirmWork, false); l.Mode = "pausa"; b.Act.Erase(); Is("pausa: si", b.Act.Log.Days.Count, 0);
    }
    static void ReviewClicks() {
        now = new DateTime(2026, 12, 29, 14, 0, 0); Data d; var b = Fresh(out d); d.S.Glass = false; Theme.Apply(d.S); var esc = System.Windows.Input.Key.Escape;
        var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show(); Pump(.3);
        var im = System.Windows.Input.InputManager.Current; var src = PresentationSource.FromVisual(w); Func<double> ring = () => (double)Application.Current.Resources["Ring"]; Is("sin teclado no hay recuadro", ring(), 0.0);
        im.ProcessInput(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, src, 0, System.Windows.Input.Key.Tab) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent }); Is("Tab lo muestra", ring(), 1.0);
        im.ProcessInput(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent }); Is("un clic lo esconde", ring(), 0.0);
        Action back = () => { w.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), 0, esc) { RoutedEvent = UIElement.PreviewKeyDownEvent }); w.UpdateLayout(); };
        w.ShowPage("rachas"); Press(w, "Nueva rutina"); bool ed = Has(w, "Duración"); back(); Is("Esc cierra el editor sin salir", ed && !Has(w, "Duración") && Has(w, "Nueva rutina"), true); back(); Is("otro Esc vuelve a Hoy", w.PageName, "hoy");
        w.ShowPage("proyectos"); Press(w, "Planear proyecto"); back(); Is("Esc deja el plan y queda en Proyectos", Press(w, "Continuar") || Press(w, "Descartar borrador"), true); back(); back();
        w.ShowPage("hoy"); var h = new Habit { Title = "Regar", Minutes = 0 }; b.SaveHabit(h); var t = b.AddTask("x"); b.Toggle(t); Is("con una rutina pendiente no dice Todo hecho", Has(w, "Todo hecho"), false); b.ToggleHabit(h); Is("ahora si", Has(w, "Todo hecho"), true); b.ToggleHabit(h);
        w.ShowPage("solo"); Is("una sola cosa muestra la rutina", Has(w, "Regar") && !Has(w, "Solo 5"), true); b.StartPhase(Phase.Focus); b.PlayPause(); Is("en pausa se puede cancelar", Press(w, "Cancelar") && d.Phase == Phase.Idle, true);
        d.S.City = "París"; d.S.Modules.Remove("clima"); w.ShowPage("compacto"); w.OpenToday(); Is("abrir no saca del compacto", d.S.Compact, true); w.Close();
    }
    /// En cada boton de cada pantalla: el recuadro no toca la letra ni queda cortado.
    static void Boxes_() {
        var found = new SortedSet<string>(); int seen = 0;
        foreach (var en in new[] { false, true }) {
            Lang.Set(en ? "en" : "es"); now = new DateTime(2026, 12, 29, 14, 0, 0); Data d; var b = Fresh(out d); d.S.Glass = false; d.S.Modules = Mods.Ids.ToList(); Theme.Apply(d.S); WidgetWindow.More = true;
            for (int i = 0; i < 4; i++) b.AddTask("Tarea " + i); b.SaveHabit(new Habit { Title = "Dibujar", Minutes = 30 }); var p = Plan(60, 60); b.Launch(p); b.AddIdea(p, "Idea"); d.Track = true; var u = new UseDay(); u.Secs["web:instagram.com"] = 3000; u.Secs["app:revit.exe"] = 5000; b.Act.Log.Days[Clock.Today] = u; b.Act.AddLimit("web:instagram.com");
            var w = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w.Show();
            foreach (var wide in new[] { 250.0, 340, 760 }) foreach (var pg in new[] { "hoy", "semana", "rachas", "proyectos", "actividad", "clima", "ajustes", "solo" }) {
                d.S.WinW = wide; w.ShowPage("semana"); w.ShowPage(pg); Pump(.05); w.UpdateLayout();
                foreach (var x in All<ButtonBase>(w).Where(x => x.IsVisible && x.ActualWidth > 0)) {
                    var r = x.Template.FindName("R", x) as Border; if (r == null) continue; seen++; var box = new Rect(r.RenderSize); string at = pg + " " + wide + (en ? " en " : " es ") + Nm(x) + ": ";
                    foreach (var tx in All<TextBlock>(x).Where(q => q.IsVisible && q.Text != "")) { var a = tx.TransformToVisual(r).TransformBounds(new Rect(tx.RenderSize)); double lx = Math.Min(a.Left, box.Right - a.Right); if (lx < 2.9) found.Add(at + "letra a " + Math.Round(lx, 1)); }
                    DependencyObject up = x; while (up != null && !(up is ScrollContentPresenter)) up = VisualTreeHelper.GetParent(up); var sc = up as FrameworkElement;
                    if (sc != null) { var a = r.TransformToVisual(sc).TransformBounds(box); if (a.Left < -.6 || a.Right > sc.ActualWidth + .6 || a.Top < -.6 && a.Bottom > 0) found.Add(at + "cortado " + Math.Round(a.Left, 1) + " / " + Math.Round(sc.ActualWidth - a.Right, 1)); }
                }
            }
            w.Close();
        }
        WidgetWindow.More = false; Lang.Set("es"); Is("recuadros revisados", seen > 1000, true); foreach (var g in found.GroupBy(f => f.Substring(f.IndexOf(' ', f.IndexOf(' ') + 1) + 1)).Take(40)) Console.WriteLine("  recuadro " + g.First()); Is("recuadros que tocan la letra o se cortan", found.Count, 0);
    }
}}
