using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    /// Todo el plazo en una mirada: un punto por dia, el de hoy con anillo y la meta al final.
    class DayRoad : FrameworkElement
    {
        public Project P;
        protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? 320 : s.Width, 34); }
        protected override void OnRender(DrawingContext d)
        {
            if (P == null) return; Func<string, Brush> b = k => (Brush)FindResource(k);
            int n = (P.To - P.From).Days + 1; double w = ActualWidth, step = n < 2 ? 0 : (w - 18) / (n - 1), y = 12; var today = Clock.Now.Date;
            d.DrawLine(new Pen(b("PinkEdge"), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(9, y), new Point(9 + step * (n - 1), y));
            double max = Math.Min(8, Math.Max(4.5, step * .42));
            for (int i = 0; i < n; i++)
            {
                var day = P.From.AddDays(i); var c = new Point(9 + step * i, y); int done = P.Done(day); bool due = P.Due(day);
                if (day == today) d.DrawEllipse(b("White"), null, c, max + 3.5, max + 3.5);
                if (done > 0) { double k = Math.Min(1, .55 + .45 * done / Math.Max(1, P.Mins)); d.DrawEllipse(b("Yellow"), null, c, max * k, max * k); }
                else if (day == today) d.DrawEllipse(b("Pink"), null, c, max * .6, max * .6);
                else if (due) d.DrawEllipse(day < today ? b("PinkEdge") : b("Rose"), null, c, max * .72, max * .72);
                else d.DrawEllipse(b(day < today ? "PinkEdge" : "Rose"), null, c, 2, 2);
            }
            Action<string, double, bool> say = (t, x, right) => { var ft = new FormattedText(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(U.Body, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11, b("OnPink"), 1.0); d.DrawText(ft, new Point(right ? w - ft.Width : x, 21)); };
            say(P.From.ToString("d MMM", WidgetWindow.Spanish), 0, false); say(P.To.ToString("d MMM", WidgetWindow.Spanish), 0, true);
        }
    }

    /// La seccion Proyectos: planear con limite, seguir y cerrar.
    partial class WidgetWindow
    {
        public static System.Globalization.CultureInfo Spanish { get { return Es; } }
        readonly Grid projects = new Grid(); ScrollViewer projScroll; string projView = "", openPart = "", projDraft = ""; TextBlock projClock; DayRoad road;
        static readonly int[] Limits = { 3, 7, 14, 21 }; static readonly string[] LimitNames = { "3 días", "1 semana", "2 semanas", "3 semanas" };
        static readonly int[] WeekOrder = { 1, 2, 3, 4, 5, 6, 0 };
        static string SizeName(int m) { return m >= 240 ? "Grande" : m >= 120 ? "Mediana" : "Chica"; }
        static string Label(Project p) { return p.Title + (p.Version > 1 ? " " + p.Version : ""); }

        public void OpenProject(string view = null) { Reveal(); projView = view ?? (brain.Active != null && (brain.Active.Over || brain.Active.Parts.All(x => x.Done)) ? "cerrar" : ""); if (page == projects) FillProjects(); else Go(projects); }
        void ShowProj(string v) { projView = v; projDraft = ""; openPart = ""; FillProjects(); if (projScroll != null) projScroll.ScrollToTop(); U.SlideIn(projects, 0, 34); }

        // ---------- piezas ----------
        /// Barra que ocupa todo el ancho disponible.
        static Grid Meter(double part, string back, string fill, double h = 10)
        {
            var g = new Grid { Height = h, VerticalAlignment = VerticalAlignment.Center }; if (back != "") g.Children.Add(new Border { CornerRadius = new CornerRadius(h / 2) }.Res(Border.BackgroundProperty, back)); g.Children.Add(Share(part, new Border { CornerRadius = new CornerRadius(h / 2), MinWidth = part > 0 ? h : 0 }.Res(Border.BackgroundProperty, fill))); return g;
        }
        static Grid Share(double part, FrameworkElement e)
        {
            part = Math.Max(0, Math.Min(1, part)); var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - part, GridUnitType.Star) }); g.Children.Add(e); return g;
        }
        static void Say(TextBlock x, string t) { x.Text = t; x.Visibility = t == "" ? Visibility.Collapsed : Visibility.Visible; }
        static FrameworkElement Tag_(string t, string bg, string ink, double size = 12.5)
        {
            var x = U.Wrap(t, size, ink); x.FontFamily = U.Fat; x.FontWeight = U.FatW; return new Border { CornerRadius = new CornerRadius(11 * Theme.Round), Padding = new Thickness(11, 5, 11, 6), Child = x }.Res(Border.BackgroundProperty, bg);
        }
        static TextBlock Big(string t, double size, string ink) { var x = U.Wrap(t, size, ink); x.FontFamily = U.Fat; x.FontWeight = U.FatW; return x; }
        static string Pct(double x) { return Math.Round(100 * Math.Max(0, Math.Min(1, x))) + " %"; }
        Button Plain(string t, Action a, string bg = "Well", string ink = "Ink", double h = 34) { var b = U.TextBtn(t, bg, bg == "Well" || bg == "Card" ? "CardEdge" : bg + "Edge", ink, a, h, 13); b.Padding = new Thickness(11, 0, 11, 0); return b; }
        /// Caja que guarda lo escrito mientras la pantalla se rehace.
        Grid Box(string hint, string val, int max, Action<string> on, Action enter, double h = 42)
        {
            var tb = new TextBox { Text = val, MaxLength = max }; var g = U.Input(tb, hint, h); ((UIElement)g.Children[1]).Visibility = val == "" ? Visibility.Visible : Visibility.Collapsed;
            tb.TextChanged += (s, e) => on(tb.Text); tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) enter(); }; return g;
        }
        void FocusBox(string hint) { projects.UpdateLayout(); var b = Boxes(projects).FirstOrDefault(x => System.Windows.Automation.AutomationProperties.GetName(x) == hint); if (b != null) { b.Focus(); b.CaretIndex = b.Text.Length; } }
        static IEnumerable<TextBox> Boxes(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is TextBox) yield return (TextBox)c; else foreach (var x in Boxes(c)) yield return x; } }

        /// Rehace la pantalla sin perder lo que estabas escribiendo.
        void OnProjects()
        {
            if (page != projects) return; var tb = projects.IsKeyboardFocusWithin ? Keyboard.FocusedElement as TextBox : null; var hint = tb == null ? "" : System.Windows.Automation.AutomationProperties.GetName(tb); int caret = tb == null ? 0 : tb.CaretIndex;
            if (hint == "Nombre de la parte") return; FillProjects(); if (hint == "") return;
            var b = Boxes(projects).FirstOrDefault(x => System.Windows.Automation.AutomationProperties.GetName(x) == hint); if (b != null) { b.Focus(); b.CaretIndex = Math.Min(caret, b.Text.Length); }
        }
        void FillProjects()
        {
            double at = projScroll == null ? 0 : projScroll.VerticalOffset; projects.Children.Clear(); projClock = null; road = null; var a = brain.Active;
            if (projView.Length == 1 && D.Draft == null || (projView == "cerrar" || projView.StartsWith("cambio")) && a == null) projView = "";
            var col = projView == "" ? (Panel)new Masonry() : new StackPanel { MaxWidth = 520 };     // un formulario muy ancho cuesta leerlo
            if (projView.Length == 1) FillPlan(col, D.Draft);
            else if (projView == "cerrar") FillClose(col, a);
            else if (projView.StartsWith("cambio")) FillSwap(col, a, a.Later.FirstOrDefault(x => x.Id == projView.Substring(6)));
            else FillOverview(col, a);
            projects.Children.Add(projScroll = U.Scroll(col)); projScroll.UpdateLayout(); projScroll.ScrollToVerticalOffset(at); TickProjects();
        }
        void TickProjects()
        {
            if (page != projects || projClock == null) return; int s = (int)Math.Ceiling(brain.SecondsLeft - .001); projClock.Text = (D.Running ? "En curso  " : "En pausa  ") + (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        // ================= SEGUIR =================
        void FillOverview(Panel col, Project p)
        {
            if (p != null) { col.Children.Add(Hero(p)); if (p.Over) col.Children.Add(OverCard(p)); else { if (p.Next != null) col.Children.Add(NowCard(p, brain.NextPart)); else col.Children.Add(DoneCard(p)); } FillParts(col, p); }
            else if (D.Draft == null && D.Projects.Count == 0)
            {
                col.Children.Add(U.Block(U.Col(Big("Primero el tiempo, después el proyecto", 21, "OnPink"), U.Wrap("Tú decides cuánto le das: tres semanas como máximo. La fecha no se mueve. Si algo no entra, se achica el proyecto.", 14, "OnPink").M(0, 7, 0, 12),
                    Left_(U.TextBtn("Planear uno", "Yellow", "YellowEdge", "OnYellow", NewPlan, 42))), "Pink", "PinkEdge", 24, new Thickness(18, 15, 18, 16), 6).M(0, 0, 2, 10));
                col.Children.Add(Section("Cómo te ayuda", Tip("1", "Eliges el plazo y ves cuántas horas tienes de verdad."), Tip("2", "Lo divides en partes. Si no entra, lo sabes antes de empezar."), Tip("3", "Las ideas nuevas esperan en una lista. Para que una entre, otra sale."), Tip("4", "Ves cada día si llegas, y al final lo cierras.")));
            }
            // Borrador y los que esperan
            var wait = D.Projects.Where(x => x.State == "espera").ToList();
            if (D.Draft != null) col.Children.Add(U.Block(U.Cols("* auto auto").With(U.Col(U.Text("A medio planear", 12, "Soft"), U.Text(D.Draft.Title == "" ? "Sin nombre" : Label(D.Draft), 15, "Ink", true)), Plain("Seguir", () => ShowProj("1"), "Yellow", "OnYellow").At(1), U.Bare(U.Icon("x", 15, "Ink"), "Descartar borrador", () => brain.Discard(D.Draft), 30).At(2).M(4, 0, 0, 0)), "Card", "CardEdge", 18, new Thickness(14, 8, 8, 9), 5).M(0, 0, 2, 9));
            if (wait.Count > 0)
            {
                var l = new StackPanel(); foreach (var x in wait)
                {
                    var w = x; var go = Plain("Empezar", () => { if (brain.PlanProblem(w) == "") brain.Launch(w); else { D.Projects.Remove(w); w.State = "borrador"; D.Draft = w; Store.Save(D); ShowProj("3"); } }, "Yellow", "OnYellow"); go.IsEnabled = p == null; go.Opacity = p == null ? 1 : .45; go.ToolTip = p == null ? null : "Primero cierra el que está en marcha."; ToolTipService.SetShowOnDisabled(go, true);
                    l.Children.Add(U.Cols("* auto auto").M(0, 0, 0, 5).With(U.Col(U.Text(Label(w), 14, "Ink"), U.Text(LimitNames[Math.Max(0, Array.IndexOf(Limits, w.Limit))] + ", " + w.Parts.Count + " partes", 12, "Soft")), go.At(1), U.Bare(U.Icon("x", 14, "Ink"), "Quitar " + Label(w), () => brain.Discard(w), 30).At(2).M(4, 0, 0, 0)));
                }
                col.Children.Add(Section("En espera", l));
            }
            if ((p != null || wait.Count > 0 || D.Projects.Any(x => x.Closed != "")) && D.Draft == null) col.Children.Add(LeftF(p == null ? U.TextBtn("Planear uno nuevo", "Yellow", "YellowEdge", "OnYellow", NewPlan, 42) : Plain("Planear otro para después", NewPlan, "Card", "Ink", 38)).M(0, 0, 0, 10));
            FillHistory(col);
        }
        static FrameworkElement Tip(string n, string t)
        {
            var c = U.Text(n, 13, "OnYellow", true); c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center;
            var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Top, Child = c }.Res(Border.BackgroundProperty, "Yellow"); return U.Cols("auto *").M(0, 3, 0, 5).With(dot, U.Wrap(t, 13.5, "Ink").At(1).M(10, 2, 0, 0));
        }

        FrameworkElement Hero(Project p)
        {
            var pace = brain.PaceOf(p); road = new DayRoad { P = p }; road.ToolTip = "Cada punto es un día. Amarillo: trabajaste. Blanco: hoy.";
            Func<string, double, string, FrameworkElement> line = (t, v, fill) => U.Cols("58 * 50").M(0, 3, 0, 3).With(U.Text(t, 13, "OnPink"), Meter(v, "PinkEdge", fill, 11).At(1), Right(U.Text(Pct(v), 13, "OnPink", true)).At(2));
            var goal = U.Wrap(p.Goal, 13, "OnPink"); goal.MaxHeight = 38; goal.TextTrimming = TextTrimming.CharacterEllipsis; goal.ToolTip = p.Goal;
            var name = Big(Label(p), 20, "OnPink"); name.MaxHeight = 54; name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = name.Text;
            var left = p.DaysLeft; var c = U.Col(name, goal.M(0, 1, 0, 6),
                U.Cols("auto *").With(new BubbleText(left <= 0 ? "Se terminó" : left == 1 ? "Último día" : left + " días", 32, "OnPink"), Right(U.Text((left <= 0 ? "era hasta el " : "hasta el ") + p.To.ToString("dddd d", Es), 13, "OnPink")).At(1).M(0, 12, 0, 0)), road.M(0, 7, 0, 5),
                line("Tiempo", p.TimeUsed, "Rose"), line("Trabajo", p.WorkDone, "Yellow"));
            string bg = pace == Pace.Tight ? "Yellow" : pace == Pace.Cut ? "White" : "Teal", on = pace == Pace.Tight ? "OnYellow" : pace == Pace.Cut ? "Dark" : "OnTeal";
            c.Children.Add(Tag_(brain.PaceText(p), bg, on, 14).M(0, 7, 0, 0));
            if (!p.Over && !p.Complete)
            {
                double need = p.Need(false) * brain.Factor; var sum = U.Wrap("Falta " + Brain.Ago(need) + " imprescindible y te quedan " + Brain.Ago(p.TimeLeft) + "." + (brain.Factor > 1.1 ? " Ya cuenta que sueles tardar " + Times(brain.Habitual) + "." : ""), 12.5, "OnPink"); c.Children.Add(sum.M(2, 6, 0, 0));
            }
            return U.Block(c, "Pink", "PinkEdge", 24, new Thickness(17, 13, 17, 13), 6).M(0, 0, 2, 9);
        }
        static FrameworkElement LeftF(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        static FrameworkElement Right(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
        static string Times(double k) { return k.ToString("0.#", Es) + " veces lo que calculas"; }

        FrameworkElement NowCard(Project p, Part x)
        {
            bool on = brain.FocusPart == x && D.Phase == Phase.Focus; int today_ = p.Done(Clock.Now);
            var c = U.Col(U.Cols("* auto").With(U.Text(on ? "Ahora" : "Toca", 13, "OnYellow"), U.Text(!p.Due(Clock.Now) && today_ == 0 ? "Hoy es día libre" : "Hoy " + today_ + " de " + p.Mins + " min", 13, "OnYellow").At(1)), Big(x.Title, 18, "OnYellow").M(0, 1, 0, 2),
                U.Text(x.Spent < 1 ? "Calculaste " + Brain.Ago(x.Size) : Brain.Ago(x.Spent) + " de " + Brain.Ago(x.Size) + (x.Spent > x.Size ? ". Ya se pasó: ¿alcanza así?" : ""), 13, "OnYellow"));
            var row = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
            if (on)
            {
                projClock = U.Text("", 15, "OnYellow", true); projClock.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(U.Btn(U.Icon(D.Running ? "pause" : "play", 19, "OnPink", 4), "Pink", "PinkEdge", () => brain.PlayPause(), 13, 38, 48).Named(D.Running ? "Pausar" : "Seguir").M(0, 0, 9, 0)); row.Children.Add(projClock.M(0, 0, 11, 0));
            }
            else
            {
                row.Children.Add(U.TextBtn("Empezar", "Pink", "PinkEdge", "OnPink", () => brain.StartPart(x), 38).M(0, 0, 7, 0)); row.Children.Add(Plain("Solo 5", () => brain.StartPart(x, 5), "White", "Dark", 38).M(0, 0, 7, 0));
            }
            var ok = U.TextBtn("Está lista", "Teal", "TealEdge", "OnTeal", null, 38); PartDone(ok, x); row.Children.Add(ok); c.Children.Add(row);
            c.Children.Add(U.Row(U.Text("¿Avanzaste sin el reloj?", 12.5, "OnYellow").M(0, 0, 8, 0), Mini("+15", x, 15), Mini("+30", x, 30), Mini("+60", x, 60)).M(0, 10, 0, 0));
            return U.Block(c, "Yellow", "YellowEdge", 20, new Thickness(16, 11, 14, 11), 6).M(0, 0, 2, 9);
        }
        Button Mini(string t, Part x, int m) { var b = U.TextBtn(t, "White", "YellowEdge", "Dark", () => { brain.AddTime(x, m); }, 28, 12).Named("Sumar " + m + " minutos"); b.Padding = new Thickness(8, 0, 8, 0); b.M(0, 0, 5, 0); return b; }
        void PartDone(Button b, Part x)
        {
            bool busy = false; b.Click += (s, e) =>
            {
                if (busy) return; busy = true; if (x.Done) { brain.TogglePart(x); return; }
                Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(b.TranslatePoint(new Point(b.ActualWidth / 2, 14), confetti), 44, 1.25); U.Bump(b, 1.2); After(620, () => { if (!x.Done && D.Projects.Any(p => p.Parts.Contains(x))) brain.TogglePart(x); });
            };
        }
        FrameworkElement DoneCard(Project p)
        {
            return U.Block(U.Col(Big("¡Está todo hecho!", 20, "OnTeal"), U.Wrap("Ciérralo ahora, antes de que se te ocurra algo más.", 14, "OnTeal").M(0, 3, 0, 10), Left_(U.TextBtn("Cerrar el proyecto", "Yellow", "YellowEdge", "OnYellow", () => ShowProj("cerrar"), 40))), "Teal", "TealEdge", 20, new Thickness(16, 12, 16, 13), 6).M(0, 0, 2, 9);
        }
        FrameworkElement OverCard(Project p)
        {
            return U.Block(U.Col(Big("Hasta aquí llegó el tiempo", 19, "OnYellow"), U.Wrap("Terminado más chico también es terminado. Lo que falta queda guardado para la próxima versión.", 14, "OnYellow").M(0, 3, 0, 10), Left_(U.TextBtn("Cerrar el proyecto", "Pink", "PinkEdge", "OnPink", () => ShowProj("cerrar"), 40))), "Yellow", "YellowEdge", 20, new Thickness(16, 12, 16, 13), 6).M(0, 0, 2, 9);
        }

        void FillParts(Panel col, Project p)
        {
            var must = p.Parts.Where(x => !x.Extra).ToList(); var extra = p.Parts.Where(x => x.Extra).ToList(); var c = new StackPanel();
            if (!p.Over && brain.PaceOf(p) == Pace.Cut) c.Children.Add(U.Wrap("Abre una parte para hacerla más simple o sacarla.", 13, "Ink").M(0, 0, 0, 5));
            foreach (var x in must) c.Children.Add(PartRow(p, x));
            if (extra.Count > 0) { c.Children.Add(U.Text("Si sobra tiempo", 13, "Soft", true).M(2, 7, 0, 3)); foreach (var x in extra) c.Children.Add(PartRow(p, x)); }
            col.Children.Add(Section("Partes", c));
            if (p.Over) return;
            // Las ideas no se pierden, pero tampoco entran solas
            const string hint = "¿Se te ocurrió algo más?"; var l = new StackPanel(); Action add = () => { if (projDraft.Trim() == "") return; var t = projDraft; projDraft = ""; brain.AddIdea(p, t); FillProjects(); FocusBox(hint); };
            foreach (var x in p.Later) { var i = x; var n = U.Text(i.Title, 14, "Ink"); n.ToolTip = i.Title; l.Children.Add(U.Cols("* auto auto").M(2, 0, 0, 5).With(n, Plain("Cambiar por otra", () => ShowProj("cambio" + i.Id), "Well", "Ink", 28).At(1).M(6, 0, 0, 0), U.Bare(U.Icon("x", 13, "Ink"), "Borrar idea " + i.Title, () => { p.Later.Remove(i); brain.Save(); FillProjects(); }, 26).At(2).M(3, 0, 0, 0))); }
            col.Children.Add(Section("Para la próxima versión", U.Wrap("Anótala aquí y sigue. Para que entre ahora, tiene que salir otra parte.", 13).M(0, 0, 0, 7), l,
                U.Cols("* auto").With(Box(hint, projDraft, 90, s => projDraft = s, add), U.Btn(U.Icon("plus", 20, "OnYellow", 4), "Yellow", "YellowEdge", add, 13, 42, 42).Named("Guardar idea").At(1).M(8, 0, 0, 0))));
            col.Children.Add(LeftF(Plain("Cerrar el proyecto", () => ShowProj("cerrar"), "Card", "Ink", 38)).M(0, 0, 0, 10));
        }
        FrameworkElement PartRow(Project p, Part x)
        {
            bool open = openPart == x.Id && !p.Over && !x.Done, now = !x.Done && brain.NextPart == x && !p.Over;
            var box = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(8 * Theme.Round), BorderThickness = new Thickness(2.8) }.Res(Border.BorderBrushProperty, x.Done ? "TealEdge" : now ? "Pink" : "Hint").Res(Border.BackgroundProperty, x.Done ? "TealEdge" : "Card"); if (x.Done) box.Child = U.Icon("check", 16, "OnEdge", 4.5);
            var chk = U.Bare(box, (x.Done ? "Desmarcar parte " : "Completar parte ") + x.Title, null, 32); chk.ToolTip = null; PartDone(chk, x);
            var name = U.Text(x.Title, 14, x.Done ? "Hint" : "Ink"); name.ToolTip = x.Title; if (x.Done) name.TextDecorations = TextDecorations.Strikethrough;
            var info = U.Text(x.Done ? x.Spent < 1 ? "" : Brain.Ago(x.Spent) : x.Spent < 1 ? Brain.Ago(x.Size) : Brain.Ago(x.Spent) + " / " + Brain.Ago(x.Size), 12, "Soft");
            var g = U.Cols("auto * auto auto").With(chk, name.At(1).M(4, 0, 6, 0), info.At(2)); if (!x.Done && !p.Over) g.Children.Add(U.Bare(U.Icon(open ? "up" : "down", 14, "Soft", 3.4), (open ? "Cerrar " : "Abrir ") + x.Title, () => { openPart = open ? "" : x.Id; FillProjects(); }, 28).At(3).M(3, 0, 0, 0));
            var c = U.Col(g);
            if (!x.Done && x.Spent >= 1) c.Children.Add(Meter(x.Spent / x.Size, "Well", "Accent", 5).M(36, 0, 0, 4));
            if (open)
            {
                string t = x.Title; Action keep = () => { if (t.Trim() != "" && t.Trim() != x.Title) x.Title = t.Trim(); openPart = ""; brain.Save(); FillProjects(); };
                int s = Brain.Simpler(x); var row = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
                if (brain.NextPart != x) row.Children.Add(Plain("Hacer ahora", () => { openPart = ""; brain.StartPart(x); projScroll.ScrollToTop(); }, "Pink", "OnPink").M(0, 0, 6, 6));
                if (s > 0) { var b = Plain("Más simple: " + Brain.Ago(s), () => { brain.Simplify(x); FillProjects(); }); b.ToolTip = "Piensa una versión más chica de esta parte."; row.Children.Add(b.M(0, 0, 6, 6)); }
                if (p.Parts.Count > 1) { var b = Plain("Sacar", () => { openPart = ""; brain.Cut(p, x); FillProjects(); }); b.ToolTip = "Queda guardada para la próxima versión."; row.Children.Add(b.M(0, 0, 6, 6)); }
                c.Children.Add(U.Col(Box("Nombre de la parte", x.Title, 60, v => t = v, keep, 36), row).M(34, 3, 0, 4));
            }
            return c.M(0, 0, 0, 2);
        }

        /// Entra una, sale otra del mismo tamano o mas.
        void FillSwap(Panel col, Project p, Part idea)
        {
            if (idea == null) { projView = ""; FillOverview(col, p); return; }
            if (!Brain.Sizes.Contains(idea.Size)) idea.Size = Brain.Sizes.OrderBy(s => Math.Abs(s - idea.Size)).First();
            var l = new StackPanel(); var can = brain.Swappable(p, idea.Size);
            foreach (var x in can) { var g = x; l.Children.Add(U.Cols("* auto").M(0, 0, 0, 6).With(U.Col(U.Text(g.Title, 14, "Ink"), U.Text("Le falta " + Brain.Ago(g.Left) + (g.Extra ? ", si sobra tiempo" : ""), 12, "Soft")), Plain("Sale esta", () => { brain.Swap(p, idea, g); ShowProj(""); }, "Yellow", "OnYellow").Named("Sale " + g.Title).At(1))); }
            if (can.Count == 0) l.Children.Add(U.Wrap("Ninguna parte es tan grande. Hazla más chica o déjala para la próxima versión.", 13.5, "Ink"));
            col.Children.Add(BackTo("", "Entra una, sale otra")); col.Children.Add(Section(idea.Title, U.Text("¿Cuánto lleva?", 13, "Soft").M(0, 0, 0, 5), U.Chips(Brain.Sizes.Select(s => SizeName(s) + ", " + Brain.Ago(s)), i => idea.Size == Brain.Sizes[i], i => { idea.Size = Brain.Sizes[i]; Dispatcher.BeginInvoke(new Action(FillProjects)); }), U.Text("¿Qué sale a cambio?", 15, "Ink", true).M(0, 6, 0, 7), l));
        }
        FrameworkElement BackTo(string v, string t) { return U.Cols("auto *").M(0, 0, 0, 9).With(U.Btn(U.Icon("back", 18, "Ink"), "Card", "CardEdge", () => ShowProj(v), 12, 36, 38).Named("Volver"), U.Text(t, 17, "Ink", true).At(1).M(10, 0, 0, 0)); }

        // ================= PLANEAR =================
        void NewPlan() { if (D.Draft == null) { D.Draft = new Project(); Store.Save(D); } ShowProj("1"); FocusBox("¿Qué quieres hacer?"); }
        FrameworkElement Steps_(int n)
        {
            var r = U.Row(); for (int i = 1; i <= 3; i++) r.Children.Add(new Border { Width = i == n ? 30 : 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 5, 0) }.Res(Border.BackgroundProperty, i == n ? "Pink" : i < n ? "TealEdge" : "Hint")); r.VerticalAlignment = VerticalAlignment.Center;
            var x = U.Bare(U.Icon("x", 18, "Ink"), "Dejarlo para después", () => ShowProj(""), 32); return U.Cols("auto * auto").M(4, 0, 0, 7).With(r, U.Text(new[] { "Qué", "Cuánto tiempo", "Las partes" }[n - 1], 17, "Ink", true).At(1).M(8, 0, 0, 0), x.At(2));
        }
        void FillPlan(Panel col, Project p)
        {
            int n = int.Parse(projView); col.Children.Add(Steps_(n)); var msg = U.Wrap("", 13, "Ink"); msg.Visibility = Visibility.Collapsed; Action save = () => Store.Save(D);
            if (n == 1)
            {
                Action next = () => { if (p.Title.Trim() == "" || p.Goal.Trim() == "") { Say(msg, p.Title.Trim() == "" ? "Ponle un nombre." : "Escribe cómo se ve terminado: es lo que te va a frenar cuando quieras agrandarlo."); U.Bump(msg, 1.04); FocusBox(p.Title.Trim() == "" ? "¿Qué quieres hacer?" : "Un retrato de 40x50, colgado"); return; } p.Title = p.Title.Trim(); p.Goal = p.Goal.Trim(); save(); ShowProj("2"); };
                col.Children.Add(Section("El proyecto", Box("¿Qué quieres hacer?", p.Title, 60, s => { p.Title = s; saveSoon(); }, () => FocusBox("Un retrato de 40x50, colgado")), U.Text("¿Cómo se ve terminado?", 15, "Ink", true).M(0, 13, 0, 2), U.Wrap("Una frase que puedas comprobar mirándolo.", 13).M(0, 0, 0, 7), Box("Un retrato de 40x50, colgado", p.Goal, 120, s => { p.Goal = s; saveSoon(); }, next), msg.M(0, 7, 0, 0)));
                col.Children.Add(Left_(U.TextBtn("Seguir", "Yellow", "YellowEdge", "OnYellow", next, 42)));
            }
            else if (n == 2)
            {
                var host = new ContentControl { Focusable = false }; var mins = new[] { 15, 30, 45, 60, 90, 120 };
                Action total = () =>
                {
                    save(); var q = new Project { Limit = p.Limit, Mins = p.Mins, Days = p.Days }; int b = q.Budget;
                    host.Content = U.Block(U.Col(U.Text("Tienes de verdad", 13, "OnPink"), new BubbleText(b == 0 ? "0 min" : Brain.Ago(b), 36, "OnPink"), U.Wrap(b == 0 ? "Elige al menos un día que caiga en ese plazo." : "Si empiezas hoy, termina el " + q.To.ToString("dddd d 'de' MMMM", Es) + ". Esa fecha no se mueve.", 13.5, "OnPink").M(0, 3, 0, 0)), "Pink", "PinkEdge", 22, new Thickness(16, 10, 16, 12), 6).M(0, 0, 2, 10);
                };
                var hour = Box("Hora (ej: 19:00)", p.At, 5, s => { TimeSpan ts; var h = s.Trim().Replace('.', ':'); if (h != "" && !h.Contains(":")) h += ":00"; bool ok = h == "" || TimeSpan.TryParse(h, out ts) && ts.TotalHours < 24 && ts >= TimeSpan.Zero; Say(msg, ok ? "" : "Escribe la hora como 19:00."); if (ok) { p.At = h == "" ? "" : TimeSpan.Parse(h).ToString(@"hh\:mm"); saveSoon(); } }, () => ShowProj("3"));
                col.Children.Add(Section("¿Cuánto le das?", U.Chips(LimitNames, i => p.Limit == Limits[i], i => { p.Limit = Limits[i]; if (p.Limit == 3 && p.Days.Count < 7) { p.Days = Enumerable.Range(0, 7).ToList(); save(); Dispatcher.BeginInvoke(new Action(FillProjects)); } total(); }), U.Wrap("Tres semanas es el tope. Lo más largo se divide en versiones.", 12.5).M(0, 0, 0, 0),
                    U.Text("Qué días", 14).M(0, 9, 0, 5), U.Chips(new[] { "L", "M", "X", "J", "V", "S", "D" }, i => p.Days.Contains(WeekOrder[i]), i => { if (!p.Days.Remove(WeekOrder[i])) p.Days.Add(WeekOrder[i]); total(); }),
                    U.Text("Cuánto rato cada día", 14).M(0, 4, 0, 5), U.Chips(mins.Select(m => Brain.Ago(m)), i => p.Mins == mins[i], i => { p.Mins = mins[i]; total(); }), U.Text("Recordarme a las (opcional)", 14).M(0, 4, 0, 5), hour, msg.M(0, 5, 0, 0)));
                total(); col.Children.Add(host); col.Children.Add(U.Row(U.TextBtn("Seguir", "Yellow", "YellowEdge", "OnYellow", () => { if (msg.Text == "") ShowProj("3"); }, 42), U.TextBtn("Atrás", "Card", "CardEdge", "Ink", () => ShowProj("1"), 42).M(8, 0, 0, 0)));
            }
            else
            {
                const string hint = "Una parte (ej: boceto)"; Action again = () => { save(); FillProjects(); };
                Action add = () => { if (projDraft.Trim() == "" || p.Parts.Count >= Brain.MaxParts) return; p.Parts.Add(new Part { Title = projDraft.Trim() }); projDraft = ""; again(); FocusBox(hint); };
                var q = new Project { Limit = p.Limit, Mins = p.Mins, Days = p.Days }; double f = brain.Factor, have = Math.Max(1, q.Budget), must = p.Parts.Where(x => !x.Extra).Sum(x => x.Size) * f, all = p.Parts.Sum(x => x.Size) * f; var bad = brain.PlanProblem(p);
                var l = new StackPanel();
                foreach (var y in p.Parts)
                {
                    var x = y; int i = p.Parts.IndexOf(x); var nm = U.Text(x.Title, 14.5, "Ink"); nm.ToolTip = x.Title;
                    var up = U.Bare(U.Icon("up", 13, "Soft", 3.4), "Subir " + x.Title, () => { p.Parts.RemoveAt(i); p.Parts.Insert(i - 1, x); again(); }, 26); up.Visibility = i > 0 ? Visibility.Visible : Visibility.Hidden;
                    var size = Plain(SizeName(x.Size) + ", " + Brain.Ago(x.Size), () => { x.Size = Brain.Sizes[(Math.Max(0, Array.IndexOf(Brain.Sizes, x.Size)) + 1) % 3]; again(); }, "Card", "Ink", 28).Named("Tamaño de " + x.Title); size.ToolTip = "Toca para cambiar el tamaño";
                    var kind = Plain(x.Extra ? "Si sobra tiempo" : "Imprescindible", () => { x.Extra = !x.Extra; again(); }, x.Extra ? "Card" : "Teal", x.Extra ? "Ink" : "OnTeal", 28).Named((x.Extra ? "Hacer imprescindible " : "Hacer extra ") + x.Title);
                    l.Children.Add(new Border { CornerRadius = new CornerRadius(14 * Theme.Round), Padding = new Thickness(12, 6, 6, 9), Margin = new Thickness(0, 0, 0, 7), Child = U.Col(U.Cols("* auto auto").With(nm, up.At(1), U.Bare(U.Icon("x", 13, "Ink"), "Quitar " + x.Title, () => { p.Parts.Remove(x); again(); }, 26).At(2)), U.Row(size, kind.M(6, 0, 0, 0)).M(0, 3, 0, 0)) }.Res(Border.BackgroundProperty, "Well"));
                }
                bool over = must > q.Budget; double k = Math.Max(all, have);
                var mark = new Border { Width = 4, Height = 24, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Right }.Res(Border.BackgroundProperty, "Ink");
                var bar = new Grid { Height = 24 }.With(Meter(all / k, "Well", over ? "Yellow" : "Rose", 16), Meter(must / k, "", over ? "Pink" : "TealEdge", 16), Share(have / k, mark)); bar.ToolTip = "La marca es el tiempo que tienes.";
                var state = p.Parts.Count == 0 ? "Tienes " + Brain.Ago(q.Budget) + " para repartir." : "Suma " + Brain.Ago(all) + " y tienes " + Brain.Ago(q.Budget) + ".";
                var say = Big(state, 15, "Ink"); var sub = U.Wrap(p.Parts.Count == 0 ? "" : bad != "" ? bad + (over ? " Achica una parte, márcala \"si sobra tiempo\" o quítala." : "") : all > q.Budget ? "Entra lo imprescindible. Los extras, solo si sobra tiempo." : "Entra todo. ¡A empezar!", 13.5, "Ink"); if (sub.Text == "") sub.Visibility = Visibility.Collapsed;
                col.Children.Add(Section("¿Entra?", bar.M(0, 5, 0, 9), say, sub.M(0, 2, 0, 0))); if (brain.Factor > 1.1) ((Panel)((Border)((Grid)col.Children[1]).Children[((Grid)col.Children[1]).Children.Count - 1]).Child).Children.Add(U.Wrap("La suma ya cuenta que sueles tardar " + Times(brain.Habitual) + ".", 12.5).M(0, 4, 0, 0));
                var entry_ = U.Cols("* auto").With(Box(hint, projDraft, 60, s => projDraft = s, add), U.Btn(U.Icon("plus", 20, "OnYellow", 4), "Yellow", "YellowEdge", add, 13, 42, 42).Named("Agregar parte").At(1).M(8, 0, 0, 0));
                col.Children.Add(Section("Las partes", U.Wrap("De 3 a 7. Pon primero algo que ya puedas mostrar en la primera semana, aunque sea feo.", 13).M(0, 0, 0, 8), l, p.Parts.Count >= Brain.MaxParts ? U.Wrap("Siete es el máximo. Con más, es otro proyecto.", 13, "Ink") : (UIElement)entry_));
                var go = U.TextBtn(brain.Active != null ? "Guardar en espera" : "Empezar hoy", "Yellow", "YellowEdge", "OnYellow", () => { if (!brain.Launch(p)) return; ShowProj(""); if (p.State == "activo") { Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(new Point(192, 330), 70, 1.6); } }, 42); go.IsEnabled = bad == ""; go.Opacity = bad == "" ? 1 : .45;
                col.Children.Add(U.Row(go, U.TextBtn("Atrás", "Card", "CardEdge", "Ink", () => ShowProj("2"), 42).M(8, 0, 0, 0)));
            }
        }

        // ================= CERRAR =================
        void FillClose(Panel col, Project p)
        {
            int done = p.Parts.Count(x => x.Done); bool full = p.Complete; if (!p.Over) col.Children.Add(BackTo("", "Cerrar el proyecto"));
            col.Children.Add(U.Block(U.Col(Big(Label(p), 21, "OnPink"), U.Wrap("Dijiste: \"" + p.Goal + "\"", 14, "OnPink").M(0, 3, 0, 9), U.Cols("* * *").With(Fact(done + " de " + p.Parts.Count, "partes"), Fact(Brain.Ago(p.Spent), "de trabajo").At(1), Fact(p.Log.Count.ToString(), p.Log.Count == 1 ? "día" : "días").At(2))), "Pink", "PinkEdge", 24, new Thickness(17, 14, 17, 14), 6).M(0, 0, 2, 10));
            Action<string, string, string, string, string, string> way = (how, t, sub, bg, edge, on) =>
            {
                var b = new Button { Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = U.Block(U.Col(Big(t, 17, on), U.Wrap(sub, 13.5, on).M(0, 2, 0, 0)), bg, edge, 18, new Thickness(16, 10, 16, 12), 5) }.Named(t);
                b.Click += (s, e) => { var name = Label(p); brain.Close(p, how); projView = ""; FillProjects(); projScroll.ScrollToTop(); if (how != "dejado") { Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(new Point(110, 330), 60, 1.6); confetti.Burst(new Point(270, 330), 60, 1.6); } }; col.Children.Add(b.M(0, 0, 2, 9));
            };
            if (full) way("listo", "Terminado", "Quedó como dijiste.", "Teal", "TealEdge", "OnTeal");
            else if (done > 0) way("chico", "Terminado más chico", "Lo que hay ya es un resultado. El resto queda para la próxima versión.", "Teal", "TealEdge", "OnTeal");
            way("dejado", "Lo dejo", "Decidirlo también cuenta: libera la cabeza para el próximo.", "Card", "CardEdge", "Ink");
        }
        static FrameworkElement Fact(string a, string b) { return U.Col(U.Text(a, 17, "OnPink", true), U.Text(b, 12.5, "OnPink")); }

        void FillHistory(Panel col)
        {
            var old = D.Projects.Where(x => x.Closed != "").Reverse().ToList(); if (old.Count == 0) return; var c = new StackPanel(); double k = brain.Habitual;
            if (k > 0) c.Children.Add(U.Wrap(k > 1.1 ? "Sueles tardar " + Times(k) + ". Los próximos planes ya lo cuentan." : k < .9 ? "Sueles tardar menos de lo que calculas." : "Calculas muy bien: tardas lo que dices.", 13.5, "Ink").M(0, 0, 0, 8));
            foreach (var y in old)
            {
                var p = y; var ds = p.Parts.Where(x => x.Done && x.Spent >= 1).ToList(); bool ok = p.State != "dejado";
                var mark = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0), Child = U.Icon(ok ? "check" : "minus", 17, ok ? "OnEdge" : "Card", 4) }.Res(Border.BackgroundProperty, ok ? "TealEdge" : "Hint");
                var t = (p.State == "listo" ? "Terminado" : p.State == "chico" ? "Terminado más chico" : "Lo dejaste") + " el " + Project.Date(p.Closed).ToString("d 'de' MMMM", Es) + ". " + (ds.Count > 0 ? "Calculaste " + Brain.Ago(ds.Sum(x => x.Size)) + " y fueron " + Brain.Ago(ds.Sum(x => x.Spent)) + "." : "");
                var r = U.Col(U.Text(Label(p), 14.5, "Ink", true), U.Wrap(t.Trim(), 12.5)); if (p.Later.Count > 0 && D.Draft == null && !D.Projects.Any(x => x.Title == p.Title && x.Version > p.Version)) r.Children.Add(LeftF(Plain("Planear la versión " + (p.Version + 1), () => { brain.NextVersion(p); ShowProj("1"); }, "Well", "Ink", 30)).M(0, 5, 0, 0));
                c.Children.Add(U.Cols("auto *").M(0, 0, 0, 9).With(mark, r.At(1)));
            }
            col.Children.Add(Section("Los que ya cerraste", c));
        }

        // ================= EN HOY =================
        /// La parte que toca aparece entre las tareas, solo los dias elegidos.
        FrameworkElement ProjectRow(Project p)
        {
            var x = brain.NextPart; bool on = brain.FocusPart != null, met = p.Done(Clock.Now) >= p.Mins, end = p.Over || x == null; int d = p.DaysLeft;
            var name = U.Text(end ? "Cerrar " + Label(p) : x.Title, 14, met && !on && !end ? "Hint" : "Ink"); name.ToolTip = name.Text;
            var sub = U.Text(end ? p.Over ? "Se terminó el tiempo" : "Está todo hecho" : (d == 1 ? "Último día" : "Quedan " + d + " días") + ", " + Label(p), 11.5, "Soft"); sub.ToolTip = Label(p);
            var icon = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(9 * Theme.Round), Margin = new Thickness(4, 0, 8, 0), Child = U.Icon("flag", 16, "OnPink", 2) }.Res(Border.BackgroundProperty, "Pink");
            var txt = new Button { Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = U.Cols("auto *").With(icon, U.Col(name, sub).At(1)) }.Named("Ver proyecto " + Label(p)); txt.Click += (s, e) => OpenProject();
            var g = U.Cols("* auto auto").With(txt, U.Text(end ? "" : met ? "¡Hecho!" : p.Done(Clock.Now) + " / " + p.Mins + " min", 12, "Soft").At(1).M(6, 0, 5, 0));
            if (!end && !(on && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 18, "Accent"), "Hacer ahora: " + x.Title, () => brain.StartPart(x), 32).At(2));
            return U.Block(g, "Card", "Pink", 15, new Thickness(5, 4, 5, 4), 4).M(0, 0, 2, 6);
        }
        bool ProjectToday { get { var p = brain.Active; return p != null && (p.Over || p.Next == null || p.Due(Clock.Now) || brain.FocusPart != null); } }
    }
}
