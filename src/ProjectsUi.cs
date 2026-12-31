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
            say(Lang.Short(P.From), 0, false); say(Lang.Short(P.To), 0, true);
        }
    }

    /// La seccion Proyectos: planear con limite, seguir y cerrar.
    partial class WidgetWindow
    {
        readonly Grid projects = new Grid(); ScrollViewer projScroll; string projView = "", openPart = "", projDraft = ""; TextBlock projClock; DayRoad road;
        static readonly int[] Limits = { 3, 7, 14, 21 }; static string[] LimitNames { get { return new[] { Lang.T("3 días", "3 days"), Lang.T("1 semana", "1 week"), Lang.T("2 semanas", "2 weeks"), Lang.T("3 semanas", "3 weeks") }; } }
        static readonly int[] WeekOrder = { 1, 2, 3, 4, 5, 6, 0 };
        static string SizeName(int m) { return m >= 240 ? Lang.T("Grande", "Large") : m >= 120 ? Lang.T("Mediana", "Medium") : Lang.T("Chica", "Small"); }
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
        static string Pct(double x) { return Math.Round(100 * Math.Max(0, Math.Min(1, x))) + (Lang.En ? "%" : " %"); }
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
            if (hint == Lang.T("Nombre de la parte", "Part name")) return; FillProjects(); if (hint == "") return;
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
            if (page != projects || projClock == null) return; int s = (int)Math.Ceiling(brain.SecondsLeft - .001); projClock.Text = (D.Running ? Lang.T("En curso", "Running") : Lang.T("En pausa", "Paused")) + "  " + (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        // ================= SEGUIR =================
        void FillOverview(Panel col, Project p)
        {
            if (p != null) { col.Children.Add(Hero(p)); if (p.Over) col.Children.Add(OverCard(p)); else { if (p.Next != null) col.Children.Add(NowCard(p, brain.NextPart)); else col.Children.Add(DoneCard(p)); } FillParts(col, p); }
            else if (D.Draft == null && D.Projects.Count == 0)
            {
                col.Children.Add(U.Block(U.Col(Big(Lang.T("Un proyecto con fecha límite", "A project with a deadline"), 21, "OnPink"), U.Wrap(Lang.T("Elige el plazo, hasta tres semanas. La fecha no cambia: si algo no entra, se achica el proyecto.", "Choose the time frame, up to three weeks. The date doesn't move: if something doesn't fit, the project gets smaller."), 14, "OnPink").M(0, 7, 0, 12),
                    Left_(U.TextBtn(Lang.T("Planear proyecto", "Plan a project"), "Yellow", "YellowEdge", "OnYellow", NewPlan, 42))), "Pink", "PinkEdge", 24, new Thickness(18, 15, 18, 16), 6).M(0, 0, 2, 10));
                col.Children.Add(Section(Lang.T("Cómo funciona", "How it works"), Tip("1", Lang.T("Eliges el plazo y ves cuántas horas hay disponibles.", "Choose the time frame and see how many hours are available.")), Tip("2", Lang.T("Lo divides en partes y ves si entran antes de empezar.", "Split it into parts and see whether they fit before you start.")), Tip("3", Lang.T("Las ideas nuevas van a una lista. Para sumar una, tiene que salir otra parte.", "New ideas go to a list. To add one, another part has to come out.")), Tip("4", Lang.T("Cada día ves si alcanza el tiempo. Al final, lo cierras.", "Each day you see whether there's enough time. At the end, you close it."))));
            }
            // Borrador y los que esperan
            var wait = D.Projects.Where(x => x.State == "espera").ToList();
            if (D.Draft != null) col.Children.Add(U.Block(U.Cols("* auto auto").With(U.Col(U.Text(Lang.T("Borrador", "Draft"), 12, "Soft"), U.Text(D.Draft.Title == "" ? Lang.T("Sin nombre", "Untitled") : Label(D.Draft), 15, "Ink", true)), Plain(Lang.T("Continuar", "Continue"), () => ShowProj("1"), "Yellow", "OnYellow").At(1), U.Bare(U.Icon("x", 15, "Ink"), Lang.T("Descartar borrador", "Discard draft"), () => brain.Discard(D.Draft), 30).At(2).M(4, 0, 0, 0)), "Card", "CardEdge", 18, new Thickness(14, 8, 8, 9), 5).M(0, 0, 2, 9));
            if (wait.Count > 0)
            {
                var l = new StackPanel(); foreach (var x in wait)
                {
                    var w = x; var go = Plain(Lang.T("Empezar", "Start"), () => { if (brain.PlanProblem(w) == "") brain.Launch(w); else { D.Projects.Remove(w); w.State = "borrador"; D.Draft = w; Store.Save(D); ShowProj("3"); } }, "Yellow", "OnYellow"); go.IsEnabled = p == null; go.Opacity = p == null ? 1 : .45; go.ToolTip = p == null ? null : Lang.T("Cierra antes el proyecto en curso.", "Close the current project first."); ToolTipService.SetShowOnDisabled(go, true);
                    l.Children.Add(U.Cols("* auto auto").M(0, 0, 0, 5).With(U.Col(U.Text(Label(w), 14, "Ink"), U.Text(LimitNames[Math.Max(0, Array.IndexOf(Limits, w.Limit))] + ", " + Lang.N(w.Parts.Count, "parte", "partes", "part", "parts"), 12, "Soft")), go.At(1), U.Bare(U.Icon("x", 14, "Ink"), Lang.T("Quitar ", "Remove ") + Label(w), () => brain.Discard(w), 30).At(2).M(4, 0, 0, 0)));
                }
                col.Children.Add(Section(Lang.T("En espera", "On hold"), l));
            }
            if ((p != null || wait.Count > 0 || D.Projects.Any(x => x.Closed != "")) && D.Draft == null) col.Children.Add(LeftF(p == null ? U.TextBtn(Lang.T("Planear proyecto", "Plan a project"), "Yellow", "YellowEdge", "OnYellow", NewPlan, 42) : Plain(Lang.T("Planear otro", "Plan another"), NewPlan, "Card", "Ink", 38)).M(0, 0, 0, 10));
            FillHistory(col);
        }
        static FrameworkElement Tip(string n, string t)
        {
            var c = U.Text(n, 13, "OnYellow", true); c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center;
            var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Top, Child = c }.Res(Border.BackgroundProperty, "Yellow"); return U.Cols("auto *").M(0, 3, 0, 5).With(dot, U.Wrap(t, 13.5, "Ink").At(1).M(10, 2, 0, 0));
        }

        FrameworkElement Hero(Project p)
        {
            var pace = brain.PaceOf(p); road = new DayRoad { P = p }; road.ToolTip = Lang.T("Cada punto es un día. El más grande es hoy.", "Each dot is a day. The largest is today.");
            Func<string, double, string, FrameworkElement> line = (t, v, fill) => U.Cols("58 * 50").M(0, 3, 0, 3).With(U.Text(t, 13, "OnPink"), Meter(v, "PinkEdge", fill, 11).At(1), Right(U.Text(Pct(v), 13, "OnPink", true)).At(2));
            var goal = U.Wrap(p.Goal, 13, "OnPink"); goal.MaxHeight = 38; goal.TextTrimming = TextTrimming.CharacterEllipsis; goal.ToolTip = p.Goal;
            var name = Big(Label(p), 20, "OnPink"); name.MaxHeight = 54; name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = name.Text;
            var left = p.DaysLeft; var c = U.Col(name, goal.M(0, 1, 0, 6),
                U.Cols("auto *").With(new BubbleText(left <= 0 ? Lang.T("Terminó", "Ended") : left == 1 ? Lang.T("Último día", "Last day") : left + Lang.T(" días", " days"), 32, "OnPink"), Right(U.Text((left <= 0 ? Lang.T("el ", "on ") : Lang.T("hasta el ", "until ")) + Lang.Day(p.To), 13, "OnPink")).At(1).M(0, 12, 0, 0)), road.M(0, 7, 0, 5),
                line(Lang.T("Tiempo", "Time"), p.TimeUsed, "Rose"), line(Lang.T("Trabajo", "Work"), p.WorkDone, "Yellow"));
            string bg = pace == Pace.Tight ? "Yellow" : pace == Pace.Cut ? "White" : "Teal", on = pace == Pace.Tight ? "OnYellow" : pace == Pace.Cut ? "Dark" : "OnTeal";
            c.Children.Add(Tag_(brain.PaceText(p), bg, on, 14).M(0, 7, 0, 0));
            if (!p.Over && !p.Complete)
            {
                double need = p.Need(false) * brain.Factor; var sum = U.Wrap(Lang.T("Imprescindible: ", "Essentials: ") + Brain.Ago(need) + Lang.T(". Disponible: ", ". Available: ") + Brain.Ago(p.TimeLeft) + "." + (brain.Factor > 1.1 ? Lang.T(" Cuenta que sueles tardar ", " Assumes you usually take ") + Times(brain.Habitual) + "." : ""), 12.5, "OnPink"); c.Children.Add(sum.M(2, 6, 0, 0));
            }
            return U.Block(c, "Pink", "PinkEdge", 24, new Thickness(17, 13, 17, 13), 6).M(0, 0, 2, 9);
        }
        static FrameworkElement LeftF(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        static FrameworkElement Right(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
        static string Times(double k) { return k.ToString("0.#", Es) + Lang.T(" veces lo calculado", " times your estimate"); }

        FrameworkElement NowCard(Project p, Part x)
        {
            bool on = brain.FocusPart == x && D.Phase == Phase.Focus; int today_ = p.Done(Clock.Now);
            var c = U.Col(U.Cols("* auto").With(U.Text(on ? Lang.T("Ahora", "Now") : Lang.T("Sigue", "Next"), 13, "OnYellow"), U.Text(!p.Due(Clock.Now) && today_ == 0 ? Lang.T("Hoy no toca", "Not scheduled today") : Lang.T("Hoy ", "Today ") + today_ + Lang.T(" de ", " of ") + p.Mins + " min", 13, "OnYellow").At(1)), Big(x.Title, 18, "OnYellow").M(0, 1, 0, 2),
                U.Text(x.Spent < 1 ? Lang.T("Calculado: ", "Estimate: ") + Brain.Ago(x.Size) : Brain.Ago(x.Spent) + Lang.T(" de ", " of ") + Brain.Ago(x.Size) + (x.Spent > x.Size ? Lang.T(". Se pasó de lo calculado", ". Over the estimate") : ""), 13, "OnYellow"));
            var row = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
            if (on)
            {
                projClock = U.Text("", 15, "OnYellow", true); projClock.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(U.Btn(U.Icon(D.Running ? "pause" : "play", 19, "OnPink", 4), "Pink", "PinkEdge", () => brain.PlayPause(), 13, 38, 48).Named(D.Running ? Lang.T("Pausar", "Pause") : Lang.T("Continuar", "Resume")).M(0, 0, 9, 0)); row.Children.Add(projClock.M(0, 0, 11, 0));
            }
            else
            {
                row.Children.Add(U.TextBtn(Lang.T("Empezar", "Start"), "Pink", "PinkEdge", "OnPink", () => brain.StartPart(x), 38).M(0, 0, 7, 0)); row.Children.Add(Plain(Lang.T("Solo 5", "Just 5"), () => brain.StartPart(x, 5), "White", "Dark", 38).M(0, 0, 7, 0));
            }
            var ok = U.TextBtn(Lang.T("Completar", "Complete"), "Teal", "TealEdge", "OnTeal", null, 38); PartDone(ok, x); row.Children.Add(ok); c.Children.Add(row);
            c.Children.Add(U.Row(U.Text(Lang.T("Sumar minutos", "Add minutes"), 12.5, "OnYellow").M(0, 0, 8, 0), Mini("+15", x, 15), Mini("+30", x, 30), Mini("+60", x, 60)).M(0, 10, 0, 0));
            return U.Block(c, "Yellow", "YellowEdge", 20, new Thickness(16, 11, 14, 11), 6).M(0, 0, 2, 9);
        }
        Button Mini(string t, Part x, int m) { var b = U.TextBtn(t, "White", "YellowEdge", "Dark", () => { brain.AddTime(x, m); }, 28, 12).Named(Lang.T("Sumar ", "Add ") + m + Lang.T(" minutos", " minutes")); b.Padding = new Thickness(8, 0, 8, 0); b.M(0, 0, 5, 0); return b; }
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
            return U.Block(U.Col(Big(Lang.T("Todas las partes hechas", "All parts done"), 20, "OnTeal"), U.Wrap(Lang.T("Falta cerrar el proyecto.", "The project still needs closing."), 14, "OnTeal").M(0, 3, 0, 10), Left_(U.TextBtn(Lang.T("Cerrar proyecto", "Close project"), "Yellow", "YellowEdge", "OnYellow", () => ShowProj("cerrar"), 40))), "Teal", "TealEdge", 20, new Thickness(16, 12, 16, 13), 6).M(0, 0, 2, 9);
        }
        FrameworkElement OverCard(Project p)
        {
            return U.Block(U.Col(Big(Lang.T("Se terminó el plazo", "The deadline has passed"), 19, "OnYellow"), U.Wrap(Lang.T("Al cerrarlo, lo que falta queda guardado para otra versión.", "When you close it, unfinished parts are saved for another version."), 14, "OnYellow").M(0, 3, 0, 10), Left_(U.TextBtn(Lang.T("Cerrar proyecto", "Close project"), "Pink", "PinkEdge", "OnPink", () => ShowProj("cerrar"), 40))), "Yellow", "YellowEdge", 20, new Thickness(16, 12, 16, 13), 6).M(0, 0, 2, 9);
        }

        void FillParts(Panel col, Project p)
        {
            var must = p.Parts.Where(x => !x.Extra).ToList(); var extra = p.Parts.Where(x => x.Extra).ToList(); var c = new StackPanel();
            if (!p.Over && brain.PaceOf(p) == Pace.Cut) c.Children.Add(U.Wrap(Lang.T("Abre una parte para achicarla o quitarla.", "Open a part to shrink or remove it."), 13, "Ink").M(0, 0, 0, 5));
            foreach (var x in must) c.Children.Add(PartRow(p, x));
            if (extra.Count > 0) { c.Children.Add(U.Text(Lang.T("Opcional", "Optional"), 13, "Soft", true).M(2, 7, 0, 3)); foreach (var x in extra) c.Children.Add(PartRow(p, x)); }
            col.Children.Add(Section(Lang.T("Partes", "Parts"), c));
            if (p.Over) return;
            // Las ideas no se pierden, pero tampoco entran solas
            var hint = Lang.T("Idea nueva", "New idea"); var l = new StackPanel(); Action add = () => { if (projDraft.Trim() == "") return; var t = projDraft; projDraft = ""; brain.AddIdea(p, t); FillProjects(); FocusBox(hint); };
            foreach (var x in p.Later) { var i = x; var n = U.Text(i.Title, 14, "Ink"); n.ToolTip = i.Title; l.Children.Add(U.Cols("* auto auto").M(2, 0, 0, 5).With(n, Plain(Lang.T("Intercambiar", "Swap"), () => ShowProj("cambio" + i.Id), "Well", "Ink", 28).At(1).M(6, 0, 0, 0), U.Bare(U.Icon("x", 13, "Ink"), Lang.T("Borrar idea ", "Delete idea ") + i.Title, () => { p.Later.Remove(i); brain.Save(); FillProjects(); }, 26).At(2).M(3, 0, 0, 0))); }
            col.Children.Add(Section(Lang.T("Para la próxima versión", "For the next version"), U.Wrap(Lang.T("Para usar una idea en este proyecto, tiene que salir otra parte.", "To use an idea in this project, another part has to come out."), 13).M(0, 0, 0, 7), l,
                U.Cols("* auto").With(Box(hint, projDraft, 90, s => projDraft = s, add), U.Btn(U.Icon("plus", 20, "OnYellow", 4), "Yellow", "YellowEdge", add, 13, 42, 42).Named(Lang.T("Guardar idea", "Save idea")).At(1).M(8, 0, 0, 0))));
            col.Children.Add(LeftF(Plain(Lang.T("Cerrar proyecto", "Close project"), () => ShowProj("cerrar"), "Card", "Ink", 38)).M(0, 0, 0, 10));
        }
        FrameworkElement PartRow(Project p, Part x)
        {
            bool open = openPart == x.Id && !p.Over && !x.Done, now = !x.Done && brain.NextPart == x && !p.Over;
            var box = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(8 * Theme.Round), BorderThickness = new Thickness(2.8) }.Res(Border.BorderBrushProperty, x.Done ? "TealEdge" : now ? "Pink" : "Hint").Res(Border.BackgroundProperty, x.Done ? "TealEdge" : "Card"); if (x.Done) box.Child = U.Icon("check", 16, "OnEdge", 4.5);
            var chk = U.Bare(box, (x.Done ? Lang.T("Desmarcar parte ", "Uncheck part ") : Lang.T("Completar parte ", "Complete part ")) + x.Title, null, 32); chk.ToolTip = null; PartDone(chk, x);
            var name = U.Text(x.Title, 14, x.Done ? "Hint" : "Ink"); name.ToolTip = x.Title; if (x.Done) name.TextDecorations = TextDecorations.Strikethrough;
            var info = U.Text(x.Done ? x.Spent < 1 ? "" : Brain.Ago(x.Spent) : x.Spent < 1 ? Brain.Ago(x.Size) : Brain.Ago(x.Spent) + " / " + Brain.Ago(x.Size), 12, "Soft");
            var g = U.Cols("auto * auto auto").With(chk, name.At(1).M(4, 0, 6, 0), info.At(2)); if (!x.Done && !p.Over) g.Children.Add(U.Bare(U.Icon(open ? "up" : "down", 14, "Soft", 3.4), (open ? Lang.T("Cerrar ", "Close ") : Lang.T("Abrir ", "Open ")) + x.Title, () => { openPart = open ? "" : x.Id; FillProjects(); }, 28).At(3).M(3, 0, 0, 0));
            var c = U.Col(g);
            if (!x.Done && x.Spent >= 1) c.Children.Add(Meter(x.Spent / x.Size, "Well", "Accent", 5).M(36, 0, 0, 4));
            if (open)
            {
                string t = x.Title; Action keep = () => { if (t.Trim() != "" && t.Trim() != x.Title) x.Title = t.Trim(); openPart = ""; brain.Save(); FillProjects(); };
                int s = Brain.Simpler(x); var row = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
                if (brain.NextPart != x) row.Children.Add(Plain(Lang.T("Empezar", "Start"), () => { openPart = ""; brain.StartPart(x); projScroll.ScrollToTop(); }, "Pink", "OnPink").M(0, 0, 6, 6));
                if (s > 0) { var b = Plain(Lang.T("Achicar a ", "Shrink to ") + Brain.Ago(s), () => { brain.Simplify(x); FillProjects(); }); b.ToolTip = Lang.T("Baja el tiempo calculado de esta parte.", "Lowers this part's time estimate."); row.Children.Add(b.M(0, 0, 6, 6)); }
                if (p.Parts.Count > 1) { var b = Plain(Lang.T("Quitar", "Remove"), () => { openPart = ""; brain.Cut(p, x); FillProjects(); }); b.ToolTip = Lang.T("Queda guardada para la próxima versión.", "It's saved for the next version."); row.Children.Add(b.M(0, 0, 6, 6)); }
                c.Children.Add(U.Col(Box(Lang.T("Nombre de la parte", "Part name"), x.Title, 60, v => t = v, keep, 36), row).M(34, 3, 0, 4));
            }
            return c.M(0, 0, 0, 2);
        }

        /// Entra una, sale otra del mismo tamano o mas.
        void FillSwap(Panel col, Project p, Part idea)
        {
            if (idea == null) { projView = ""; FillOverview(col, p); return; }
            if (!Brain.Sizes.Contains(idea.Size)) idea.Size = Brain.Sizes.OrderBy(s => Math.Abs(s - idea.Size)).First();
            var l = new StackPanel(); var can = brain.Swappable(p, idea.Size);
            foreach (var x in can) { var g = x; l.Children.Add(U.Cols("* auto").M(0, 0, 0, 6).With(U.Col(U.Text(g.Title, 14, "Ink"), U.Text(Lang.T("Faltan ", "Left: ") + Brain.Ago(g.Left) + (g.Extra ? Lang.T(", opcional", ", optional") : ""), 12, "Soft")), Plain(Lang.T("Quitar", "Remove"), () => { brain.Swap(p, idea, g); ShowProj(""); }, "Yellow", "OnYellow").Named(Lang.T("Quitar ", "Remove ") + g.Title).At(1))); }
            if (can.Count == 0) l.Children.Add(U.Wrap(Lang.T("Ninguna parte es tan grande. Elige un tamaño menor o déjala para la próxima versión.", "No part is that large. Choose a smaller size or leave it for the next version."), 13.5, "Ink"));
            col.Children.Add(BackTo("", Lang.T("Intercambiar una parte", "Swap a part"))); col.Children.Add(Section(idea.Title, U.Text(Lang.T("Tamaño", "Size"), 13, "Soft").M(0, 0, 0, 5), U.Chips(Brain.Sizes.Select(s => SizeName(s) + ", " + Brain.Ago(s)), i => idea.Size == Brain.Sizes[i], i => { idea.Size = Brain.Sizes[i]; Dispatcher.BeginInvoke(new Action(FillProjects)); }), U.Text(Lang.T("Parte que sale", "Part to remove"), 15, "Ink", true).M(0, 6, 0, 7), l));
        }
        FrameworkElement BackTo(string v, string t) { return U.Cols("auto *").M(0, 0, 0, 9).With(U.Btn(U.Icon("back", 18, "Ink"), "Card", "CardEdge", () => ShowProj(v), 12, 36, 38).Named(Lang.T("Volver", "Back")), U.Text(t, 17, "Ink", true).At(1).M(10, 0, 0, 0)); }

        // ================= PLANEAR =================
        void NewPlan() { if (D.Draft == null) { D.Draft = new Project(); Store.Save(D); } ShowProj("1"); FocusBox(Lang.T("Nombre del proyecto", "Project name")); }
        FrameworkElement Steps_(int n)
        {
            var r = U.Row(); for (int i = 1; i <= 3; i++) r.Children.Add(new Border { Width = i == n ? 30 : 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 5, 0) }.Res(Border.BackgroundProperty, i == n ? "Pink" : i < n ? "TealEdge" : "Hint")); r.VerticalAlignment = VerticalAlignment.Center;
            var x = U.Bare(U.Icon("x", 18, "Ink"), Lang.T("Cerrar y guardar el borrador", "Close and keep the draft"), () => ShowProj(""), 32); return U.Cols("auto * auto").M(4, 0, 0, 7).With(r, U.Text(new[] { Lang.T("Resultado", "Result"), Lang.T("Tiempo", "Time"), Lang.T("Partes", "Parts") }[n - 1], 17, "Ink", true).At(1).M(8, 0, 0, 0), x.At(2));
        }
        void FillPlan(Panel col, Project p)
        {
            int n = int.Parse(projView); col.Children.Add(Steps_(n)); var msg = U.Wrap("", 13, "Ink"); msg.Visibility = Visibility.Collapsed; Action save = () => Store.Save(D);
            if (n == 1)
            {
                Action next = () => { if (p.Title.Trim() == "" || p.Goal.Trim() == "") { Say(msg, p.Title.Trim() == "" ? Lang.T("Escribe un nombre.", "Enter a name.") : Lang.T("Describe el resultado final.", "Describe the final result.")); U.Bump(msg, 1.04); FocusBox(p.Title.Trim() == "" ? Lang.T("Nombre del proyecto", "Project name") : Lang.T("Ej: retrato de 40x50, colgado", "E.g. a 40x50 portrait, on the wall")); return; } p.Title = p.Title.Trim(); p.Goal = p.Goal.Trim(); save(); ShowProj("2"); };
                col.Children.Add(Section(Lang.T("Proyecto", "Project"), Box(Lang.T("Nombre del proyecto", "Project name"), p.Title, 60, s => { p.Title = s; saveSoon(); }, () => FocusBox(Lang.T("Ej: retrato de 40x50, colgado", "E.g. a 40x50 portrait, on the wall"))), U.Text(Lang.T("Resultado final", "Final result"), 15, "Ink", true).M(0, 13, 0, 2), U.Wrap(Lang.T("Algo que puedas comprobar a simple vista.", "Something you can check at a glance."), 13).M(0, 0, 0, 7), Box(Lang.T("Ej: retrato de 40x50, colgado", "E.g. a 40x50 portrait, on the wall"), p.Goal, 120, s => { p.Goal = s; saveSoon(); }, next), msg.M(0, 7, 0, 0)));
                col.Children.Add(Left_(U.TextBtn(Lang.T("Siguiente", "Next"), "Yellow", "YellowEdge", "OnYellow", next, 42)));
            }
            else if (n == 2)
            {
                var host = new ContentControl { Focusable = false }; var mins = new[] { 15, 30, 45, 60, 90, 120 };
                Action total = () =>
                {
                    save(); var q = new Project { Limit = p.Limit, Mins = p.Mins, Days = p.Days }; int b = q.Budget;
                    host.Content = U.Block(U.Col(U.Text(Lang.T("Tiempo disponible", "Available time"), 13, "OnPink"), new BubbleText(b == 0 ? "0 min" : Brain.Ago(b), 36, "OnPink"), U.Wrap(b == 0 ? Lang.T("Elige al menos un día que caiga en el plazo.", "Choose at least one day within the time frame.") : Lang.T("Si empiezas hoy, termina el ", "If you start today, it ends on ") + Lang.LongDay(q.To) + ".", 13.5, "OnPink").M(0, 3, 0, 0)), "Pink", "PinkEdge", 22, new Thickness(16, 10, 16, 12), 6).M(0, 0, 2, 10);
                };
                var hour = Box(Lang.T("Hora (ej: 19:00)", "Time (e.g. 19:00)"), p.At, 5, s => { TimeSpan ts; var h = s.Trim().Replace('.', ':'); if (h != "" && !h.Contains(":")) h += ":00"; bool ok = h == "" || TimeSpan.TryParse(h, out ts) && ts.TotalHours < 24 && ts >= TimeSpan.Zero; Say(msg, ok ? "" : Lang.T("Escribe la hora como 19:00.", "Enter the time as 19:00.")); if (ok) { p.At = h == "" ? "" : TimeSpan.Parse(h).ToString(@"hh\:mm"); saveSoon(); } }, () => ShowProj("3"));
                col.Children.Add(Section(Lang.T("Plazo", "Time frame"), U.Chips(LimitNames, i => p.Limit == Limits[i], i => { p.Limit = Limits[i]; if (p.Limit == 3 && p.Days.Count < 7) { p.Days = Enumerable.Range(0, 7).ToList(); save(); Dispatcher.BeginInvoke(new Action(FillProjects)); } total(); }), U.Wrap(Lang.T("Tres semanas es el máximo. Un proyecto más largo se divide en versiones.", "Three weeks is the maximum. Longer projects are split into versions."), 12.5).M(0, 0, 0, 0),
                    U.Text(Lang.T("Días", "Days"), 14).M(0, 9, 0, 5), U.Chips(Lang.Week, i => p.Days.Contains(WeekOrder[i]), i => { if (!p.Days.Remove(WeekOrder[i])) p.Days.Add(WeekOrder[i]); total(); }),
                    U.Text(Lang.T("Tiempo por día", "Time per day"), 14).M(0, 4, 0, 5), U.Chips(mins.Select(m => Brain.Ago(m)), i => p.Mins == mins[i], i => { p.Mins = mins[i]; total(); }), U.Text(Lang.T("Recordatorio (opcional)", "Reminder (optional)"), 14).M(0, 4, 0, 5), hour, msg.M(0, 5, 0, 0)));
                total(); col.Children.Add(host); col.Children.Add(U.Row(U.TextBtn(Lang.T("Siguiente", "Next"), "Yellow", "YellowEdge", "OnYellow", () => { if (msg.Text == "") ShowProj("3"); }, 42), U.TextBtn(Lang.T("Atrás", "Back"), "Card", "CardEdge", "Ink", () => ShowProj("1"), 42).M(8, 0, 0, 0)));
            }
            else
            {
                var hint = Lang.T("Parte (ej: boceto)", "Part (e.g. sketch)"); Action again = () => { save(); FillProjects(); };
                Action add = () => { if (projDraft.Trim() == "" || p.Parts.Count >= Brain.MaxParts) return; p.Parts.Add(new Part { Title = projDraft.Trim() }); projDraft = ""; again(); FocusBox(hint); };
                var q = new Project { Limit = p.Limit, Mins = p.Mins, Days = p.Days }; double f = brain.Factor, have = Math.Max(1, q.Budget), must = p.Parts.Where(x => !x.Extra).Sum(x => x.Size) * f, all = p.Parts.Sum(x => x.Size) * f; var bad = brain.PlanProblem(p);
                var l = new StackPanel();
                foreach (var y in p.Parts)
                {
                    var x = y; int i = p.Parts.IndexOf(x); var nm = U.Text(x.Title, 14.5, "Ink"); nm.ToolTip = x.Title;
                    var up = U.Bare(U.Icon("up", 13, "Soft", 3.4), Lang.T("Subir ", "Move up: ") + x.Title, () => { p.Parts.RemoveAt(i); p.Parts.Insert(i - 1, x); again(); }, 26); up.Visibility = i > 0 ? Visibility.Visible : Visibility.Hidden;
                    var size = Plain(SizeName(x.Size) + ", " + Brain.Ago(x.Size), () => { x.Size = Brain.Sizes[(Math.Max(0, Array.IndexOf(Brain.Sizes, x.Size)) + 1) % 3]; again(); }, "Card", "Ink", 28).Named(Lang.T("Tamaño de ", "Size of ") + x.Title); size.ToolTip = Lang.T("Cambiar tamaño", "Change size");
                    var kind = Plain(x.Extra ? Lang.T("Opcional", "Optional") : Lang.T("Imprescindible", "Essential"), () => { x.Extra = !x.Extra; again(); }, x.Extra ? "Card" : "Teal", x.Extra ? "Ink" : "OnTeal", 28).Named((x.Extra ? Lang.T("Hacer imprescindible ", "Make essential: ") : Lang.T("Hacer opcional ", "Make optional: ")) + x.Title);
                    l.Children.Add(new Border { CornerRadius = new CornerRadius(14 * Theme.Round), Padding = new Thickness(12, 6, 6, 9), Margin = new Thickness(0, 0, 0, 7), Child = U.Col(U.Cols("* auto auto").With(nm, up.At(1), U.Bare(U.Icon("x", 13, "Ink"), Lang.T("Quitar ", "Remove ") + x.Title, () => { p.Parts.Remove(x); again(); }, 26).At(2)), U.Row(size, kind.M(6, 0, 0, 0)).M(0, 3, 0, 0)) }.Res(Border.BackgroundProperty, "Well"));
                }
                bool over = must > q.Budget; double k = Math.Max(all, have);
                var mark = new Border { Width = 4, Height = 24, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Right }.Res(Border.BackgroundProperty, "Ink");
                var bar = new Grid { Height = 24 }.With(Meter(all / k, "Well", over ? "Yellow" : "Rose", 16), Meter(must / k, "", over ? "Pink" : "TealEdge", 16), Share(have / k, mark)); bar.ToolTip = Lang.T("La marca es el tiempo disponible.", "The mark is the available time.");
                var state = p.Parts.Count == 0 ? Lang.T("Disponible: ", "Available: ") + Brain.Ago(q.Budget) + "." : Brain.Ago(all) + Lang.T(" de ", " of ") + Brain.Ago(q.Budget) + Lang.T(" disponibles.", " available.");
                var say = Big(state, 15, "Ink"); var sub = U.Wrap(p.Parts.Count == 0 ? "" : bad != "" ? bad + (over ? Lang.T(" Achica una parte, hazla opcional o quítala.", " Shrink a part, make it optional or remove it.") : "") : all > q.Budget ? Lang.T("Entra lo imprescindible. Lo opcional, solo si sobra tiempo.", "The essentials fit. Optional parts, only if there's time left.") : Lang.T("Entra todo.", "Everything fits."), 13.5, "Ink"); if (sub.Text == "") sub.Visibility = Visibility.Collapsed;
                col.Children.Add(Section(Lang.T("Tiempo", "Time"), bar.M(0, 5, 0, 9), say, sub.M(0, 2, 0, 0))); if (brain.Factor > 1.1) ((Panel)((Border)((Grid)col.Children[1]).Children[((Grid)col.Children[1]).Children.Count - 1]).Child).Children.Add(U.Wrap(Lang.T("La suma cuenta que sueles tardar ", "The total assumes you usually take ") + Times(brain.Habitual) + ".", 12.5).M(0, 4, 0, 0));
                var entry_ = U.Cols("* auto").With(Box(hint, projDraft, 60, s => projDraft = s, add), U.Btn(U.Icon("plus", 20, "OnYellow", 4), "Yellow", "YellowEdge", add, 13, 42, 42).Named(Lang.T("Agregar parte", "Add part")).At(1).M(8, 0, 0, 0));
                col.Children.Add(Section(Lang.T("Partes", "Parts"), U.Wrap(Lang.T("De 2 a 7 partes. Pon primero algo que puedas mostrar en la primera semana.", "2 to 7 parts. Start with something you can show in the first week."), 13).M(0, 0, 0, 8), l, p.Parts.Count >= Brain.MaxParts ? U.Wrap(Lang.T("Llegaste al máximo de 7 partes.", "You've reached the maximum of 7 parts."), 13, "Ink") : (UIElement)entry_));
                var go = U.TextBtn(brain.Active != null ? Lang.T("Guardar en espera", "Save on hold") : Lang.T("Empezar hoy", "Start today"), "Yellow", "YellowEdge", "OnYellow", () => { if (!brain.Launch(p)) return; ShowProj(""); if (p.State == "activo") { Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(new Point(192, 330), 70, 1.6); } }, 42); go.IsEnabled = bad == ""; go.Opacity = bad == "" ? 1 : .45;
                col.Children.Add(U.Row(go, U.TextBtn(Lang.T("Atrás", "Back"), "Card", "CardEdge", "Ink", () => ShowProj("2"), 42).M(8, 0, 0, 0)));
            }
        }

        // ================= CERRAR =================
        void FillClose(Panel col, Project p)
        {
            int done = p.Parts.Count(x => x.Done); bool full = p.Complete; if (!p.Over) col.Children.Add(BackTo("", Lang.T("Cerrar proyecto", "Close project")));
            col.Children.Add(U.Block(U.Col(Big(Label(p), 21, "OnPink"), U.Wrap(Lang.T("Resultado: ", "Result: ") + p.Goal, 14, "OnPink").M(0, 3, 0, 9), U.Cols("* * *").With(Fact(done + Lang.T(" de ", " of ") + p.Parts.Count, Lang.T("partes", "parts")), Fact(Brain.Ago(p.Spent), Lang.T("de trabajo", "of work")).At(1), Fact(p.Log.Count.ToString(), p.Log.Count == 1 ? Lang.T("día", "day") : Lang.T("días", "days")).At(2))), "Pink", "PinkEdge", 24, new Thickness(17, 14, 17, 14), 6).M(0, 0, 2, 10));
            Action<string, string, string, string, string, string> way = (how, t, sub, bg, edge, on) =>
            {
                var b = new Button { Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = U.Block(U.Col(Big(t, 17, on), U.Wrap(sub, 13.5, on).M(0, 2, 0, 0)), bg, edge, 18, new Thickness(16, 10, 16, 12), 5) }.Named(t);
                b.Click += (s, e) => { var name = Label(p); brain.Close(p, how); projView = ""; FillProjects(); projScroll.ScrollToTop(); if (how != "dejado") { Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(new Point(110, 330), 60, 1.6); confetti.Burst(new Point(270, 330), 60, 1.6); } }; col.Children.Add(b.M(0, 0, 2, 9));
            };
            if (full) way("listo", Lang.T("Terminado", "Finished"), Lang.T("Lo imprescindible está hecho.", "The essentials are done."), "Teal", "TealEdge", "OnTeal");
            else if (done > 0) way("chico", Lang.T("Terminado en parte", "Partly finished"), Lang.T("Lo que falta queda guardado para la próxima versión.", "Unfinished parts are saved for the next version."), "Teal", "TealEdge", "OnTeal");
            way("dejado", Lang.T("Abandonar", "Abandon"), Lang.T("Se cierra sin terminar y queda en el historial.", "It closes unfinished and stays in the history."), "Card", "CardEdge", "Ink");
        }
        static FrameworkElement Fact(string a, string b) { return U.Col(U.Text(a, 17, "OnPink", true), U.Text(b, 12.5, "OnPink")); }

        void FillHistory(Panel col)
        {
            var old = D.Projects.Where(x => x.Closed != "").Reverse().ToList(); if (old.Count == 0) return; var c = new StackPanel(); double k = brain.Habitual;
            if (k > 0) c.Children.Add(U.Wrap(k > 1.1 ? Lang.T("Sueles tardar ", "You usually take ") + Times(k) + Lang.T(". Los planes nuevos ya lo tienen en cuenta.", ". New plans already account for it.") : k < .9 ? Lang.T("Sueles tardar menos de lo calculado.", "You usually take less time than you estimate.") : Lang.T("Sueles tardar lo calculado.", "You usually take the time you estimate."), 13.5, "Ink").M(0, 0, 0, 8));
            foreach (var y in old)
            {
                var p = y; var ds = p.Parts.Where(x => x.Done && x.Spent >= 1).ToList(); bool ok = p.State != "dejado";
                var mark = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0), Child = U.Icon(ok ? "check" : "minus", 17, ok ? "OnEdge" : "Card", 4) }.Res(Border.BackgroundProperty, ok ? "TealEdge" : "Hint");
                var t = (p.State == "listo" ? Lang.T("Terminado", "Finished") : p.State == "chico" ? Lang.T("Terminado en parte", "Partly finished") : Lang.T("Abandonado", "Abandoned")) + Lang.T(" el ", " on ") + Lang.Date(Project.Date(p.Closed)) + ". " + (ds.Count > 0 ? Lang.T("Calculado: ", "Estimate: ") + Brain.Ago(ds.Sum(x => x.Size)) + Lang.T(". Real: ", ". Actual: ") + Brain.Ago(ds.Sum(x => x.Spent)) + "." : "");
                var r = U.Col(U.Text(Label(p), 14.5, "Ink", true), U.Wrap(t.Trim(), 12.5)); if (p.Later.Count > 0 && D.Draft == null && !D.Projects.Any(x => x.Title == p.Title && x.Version > p.Version)) r.Children.Add(LeftF(Plain(Lang.T("Planear versión ", "Plan version ") + (p.Version + 1), () => { brain.NextVersion(p); ShowProj("1"); }, "Well", "Ink", 30)).M(0, 5, 0, 0));
                c.Children.Add(U.Cols("auto *").M(0, 0, 0, 9).With(mark, r.At(1)));
            }
            col.Children.Add(Section(Lang.T("Proyectos cerrados", "Closed projects"), c));
        }

        // ================= EN HOY =================
        /// La parte que toca aparece entre las tareas, solo los dias elegidos.
        FrameworkElement ProjectRow(Project p)
        {
            var x = brain.NextPart; bool on = brain.FocusPart != null, met = p.Done(Clock.Now) >= p.Mins, end = p.Over || x == null;
            var name = U.Text(end ? Lang.T("Cerrar ", "Close ") + Label(p) : x.Title, 14, met && !on && !end ? "Hint" : "Ink"); name.ToolTip = name.Text;
            var sub = U.Text(end ? p.Over ? Lang.T("Se terminó el plazo", "The deadline has passed") : Lang.T("Todo hecho", "All done") : Brain.DaysSay(p) + ", " + Label(p), 11.5, "Soft"); sub.ToolTip = Label(p);
            var icon = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(9 * Theme.Round), Margin = new Thickness(4, 0, 8, 0), Child = U.Icon("flag", 16, "OnPink", 2) }.Res(Border.BackgroundProperty, "Pink");
            var txt = new Button { Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = U.Cols("auto *").With(icon, U.Col(name, sub).At(1)) }.Named(Lang.T("Ver proyecto ", "View project ") + Label(p)); txt.Click += (s, e) => OpenProject();
            var g = U.Cols("* auto auto").With(txt, U.Text(end ? "" : met ? Lang.T("Hecho", "Done") : p.Done(Clock.Now) + " / " + p.Mins + " min", 12, "Soft").At(1).M(6, 0, 5, 0));
            if (!end && !(on && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 18, "Accent"), Lang.T("Empezar: ", "Start: ") + x.Title, () => brain.StartPart(x), 32).At(2));
            return U.Block(g, "Card", "Pink", 15, new Thickness(5, 4, 5, 4), 4).M(0, 0, 2, 6);
        }
        bool ProjectToday { get { var p = brain.Active; return p != null && (p.Over || p.Next == null || p.Due(Clock.Now) || brain.FocusPart != null); } }
    }
}
