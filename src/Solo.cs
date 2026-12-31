using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QueHacemosHoy
{
    /// Pasos chiquitos de una tarea y la vista "una sola cosa".
    partial class WidgetWindow
    {
        // ================= PASOS =================
        string openTask = "", stepDraft = ""; TextBox stepBox;
        void OpenSteps(TaskItem t) { openTask = openTask == t.Id ? "" : t.Id; stepDraft = ""; FillTasks(); if (openTask != "") FocusStep(0); }
        void FocusStep(int caret) { if (stepBox == null) return; UpdateLayout(); stepBox.Focus(); stepBox.CaretIndex = caret; stepBox.BringIntoView(); }

        /// null si no hay nada que mostrar.
        FrameworkElement StepsPanel(TaskItem t, string ink, bool open)
        {
            if (!open && (t.Steps.Count == 0 || t.Done)) return null;
            var c = new StackPanel { Margin = new Thickness(9, 0, 4, 5) };
            foreach (var x in t.Steps)
            {
                var s = x; var box = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(6 * Theme.Round), BorderThickness = new Thickness(1.6) }
                    .Res(Border.BorderBrushProperty, s.Done ? "Plan" : ink == "Ink" ? "Hint" : ink).Res(Border.BackgroundProperty, s.Done ? "Plan" : "Card");
                if (s.Done) box.Child = U.Icon("check", 12, "OnEdge", 3.4);
                var chk = U.Bare(box, (s.Done ? Lang.T("Desmarcar paso ", "Uncheck step ") : Lang.T("Completar paso ", "Complete step ")) + s.Title, () =>
                {
                    if (!s.Done) { Sound.Play("listo", D.S.Tone, D.S.Volume * 6 / 10); }
                    brain.ToggleStep(t, s);
                }, 26); chk.ToolTip = null;
                var name = U.Text(s.Title, 13, ink).M(5, 0, 4, 0); name.ToolTip = s.Title; if (s.Done) { name.TextDecorations = TextDecorations.Strikethrough; name.Opacity = .65; }
                var r = U.Cols("auto * auto").With(chk, name.At(1)); if (open) r.Children.Add(U.Bare(U.Icon("x", 12, ink, 3.4), Lang.T("Quitar paso ", "Remove step ") + s.Title, () => brain.RemoveStep(t, s), 24).At(2));
                c.Children.Add(r);
            }
            if (open)
            {
                stepBox = new TextBox { MaxLength = 120, Text = stepDraft }; var tb = stepBox; var box = U.Input(tb, t.Steps.Count == 0 ? Lang.T("Primer paso", "First step") : Lang.T("Siguiente paso", "Next step"), 36);
                if (stepDraft != "") ((UIElement)box.Children[1]).Visibility = Visibility.Collapsed;
                tb.TextChanged += (s, e) => { if (tb == stepBox) stepDraft = tb.Text; };
                tb.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Escape) { e.Handled = true; openTask = ""; FillTasks(); }
                    if (e.Key != Key.Enter) return;
                    var txt = tb.Text; stepDraft = ""; if (!brain.AddStep(t, txt)) { openTask = ""; FillTasks(); }     // vacio = termine
                };
                c.Children.Add(box.M(0, 4, 2, 2));
            }
            return c;
        }

        // ================= UNA SOLA COSA =================
        readonly Grid solo = new Grid(); PieClock soloPie; BubbleText soloDigits; TextBlock soloNext; Border soloNextBox;
        Grid Home { get { return D.S.Compact ? mini : D.S.Solo ? solo : today; } }

        void FillSolo()
        {
            solo.Children.Clear(); var h = brain.FocusHabit; var fp = brain.FocusPart; if (fp == null && h == null && brain.FocusTask == null && brain.TopTask == null && ProjectToday && !brain.Active.Over) fp = brain.NextPart;
            if (fp == null && h == null && brain.FocusTask == null && brain.TopTask == null) h = brain.DueToday.FirstOrDefault(x => !x.Full(Clock.Now));      // sin tareas, siguen las rutinas
            var t = h != null || fp != null ? null : brain.FocusTask ?? brain.TopTask;
            soloNext = U.Text("", 14, "Ink"); soloNextBox = new Border { CornerRadius = new CornerRadius(12 * Theme.Round), Padding = new Thickness(12, 6, 12, 7), Margin = new Thickness(0, 0, 0, 9), Child = soloNext }.Res(Border.BackgroundProperty, "Sel");
            var col = new StackPanel(); col.Children.Add(soloNextBox);

            if (h == null && t == null && fp == null)
            {
                var tb = new TextBox { MaxLength = 160 }; tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) brain.AddTask(tb.Text); };
                col.Children.Add(U.Wrap(D.Tasks.Count + brain.DueToday.Count > 0 ? Lang.T("Todo hecho", "All done") : Lang.T("Sin tareas para hoy", "No tasks for today"), 19, "Ink").M(2, 8, 2, 12)); col.Children.Add(U.Input(tb, Lang.T("Nueva tarea", "New task")));
            }
            else
            {
                var name = U.Wrap(fp != null ? fp.Title : h != null ? h.Title : t.Title, 21, "Ink"); name.FontFamily = U.Fat; name.FontWeight = U.FatW; name.TextAlignment = TextAlignment.Center; name.MaxHeight = 84; name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = name.Text;
                col.Children.Add(name.M(4, 2, 4, 8));
                if (fp != null) { var ap = brain.Active; var where = U.Text(Label(ap) + ", " + Brain.DaysSay(ap).ToLower(), 13, "Soft"); where.HorizontalAlignment = HorizontalAlignment.Center; col.Children.Add(where.M(4, -4, 4, 9)); }
                if (t != null)
                {
                    // Solo el paso que toca: los demas distraen.
                    var s = t.Next; if (s != null) col.Children.Add(U.Block(U.Cols("auto *").With(SoloStep(t, s), U.Col(U.Text(Lang.T("Paso ", "Step ") + (t.Steps.IndexOf(s) + 1) + Lang.T(" de ", " of ") + t.Steps.Count, 12, "Soft"), U.Wrap(s.Title, 15, "Ink")).At(1).M(8, 0, 0, 0)), "Card", "CardEdge", 16, new Thickness(8, 6, 12, 7), 4).M(0, 0, 0, 10));
                }
                soloPie = new PieClock { Width = 178, Height = 178, HorizontalAlignment = HorizontalAlignment.Center }; soloDigits = new BubbleText("00:00", 50, "OnPink") { HorizontalAlignment = HorizontalAlignment.Center };
                var row = U.Row(); row.HorizontalAlignment = HorizontalAlignment.Center;
                row.Children.Add(U.Btn(U.Icon(D.Running ? "pause" : "play", 24, "OnYellow", 2.6), "Yellow", "YellowEdge", () => { if (D.Phase != Phase.Idle) brain.PlayPause(); else if (fp != null) brain.StartPart(fp); else if (h != null) brain.StartHabit(h); else brain.FocusOn(t); }, 15, 38, 60).Named(D.Running ? Lang.T("Pausar", "Pause") : D.Phase == Phase.Idle ? Lang.T("Empezar", "Start") : Lang.T("Continuar", "Resume")));
                if (D.Phase == Phase.Idle && (h == null || h.Minutes > 0)) { var five = U.TextBtn(Lang.T("Solo 5", "Just 5"), "Card", "CardEdge", "OnPink", () => { if (fp != null) brain.StartPart(fp, 5); else if (h != null) brain.StartHabit(h, 5); else brain.FocusOn(t, 5); }, 38).Named(Lang.T("Solo 5 minutos", "Just 5 minutes")); row.Children.Add(five.M(8, 0, 0, 0)); }
                else if (D.Phase != Phase.Idle) { row.Children.Add(Small("+5", Lang.T("Sumar 5 minutos", "Add 5 minutes"), () => brain.AddMinutes(5)).M(8, 0, 0, 0)); if (D.Phase != Phase.Focus || !D.Running) row.Children.Add(U.Btn(U.Icon("stop", 18, "OnPink"), "Card", "CardEdge", () => brain.Stop(), 14, 34, 40, "OnPink").Named(D.Phase == Phase.Focus ? Lang.T("Cancelar", "Cancel") : Lang.T("Terminar descanso", "End break")).M(8, 0, 0, 0)); }
                bool busy = false; Button ok = null;
                ok = U.TextBtn(Lang.T("Hecho", "Done"), "Card", "CardEdge", "OnPink", () =>
                {
                    if (busy) return; busy = true; Sound.Play("listo", D.S.Tone, D.S.Volume); Party(ok);
                    After(620, () => { if (fp != null) { if (!fp.Done) brain.TogglePart(fp); } else if (h != null) { if (!h.Full(Clock.Now) && D.Habits.Contains(h)) { brain.Stop(); brain.ToggleHabit(h); } } else if (!t.Done && D.Tasks.Contains(t)) brain.Toggle(t); });
                }, 38); row.Children.Add(ok.Named(Lang.T("Hecho", "Done")).M(8, 0, 0, 0));
                col.Children.Add(U.Block(U.Col(soloPie, soloDigits.M(0, 6, 0, 8), row), "Pink", "PinkEdge", 24, new Thickness(14, 14, 14, 14), 6));
            }
            var foot = U.Row(); foot.HorizontalAlignment = HorizontalAlignment.Center; foot.M(0, 12, 0, 0);
            if (!brain.Focusing && D.Tasks.Count(x => !x.Done) > 1) foot.Children.Add(U.TextBtn(Lang.T("Otra tarea", "Another task"), "Card", "CardEdge", "Ink", () => brain.PickOne(), 36, 13).M(0, 0, 8, 0));
            foot.Children.Add(U.TextBtn(Lang.T("Ver todo", "Show all"), "Card", "CardEdge", "Ink", () => Go(today), 36, 13));
            col.Children.Add(foot); solo.Children.Add(col); TickSolo(Clock.Now);
        }
        FrameworkElement SoloStep(TaskItem t, Step s)
        {
            var box = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(9 * Theme.Round), BorderThickness = new Thickness(1.6) }.Res(Border.BorderBrushProperty, "Hint").Res(Border.BackgroundProperty, "Card");
            return U.Bare(box, Lang.T("Completar paso ", "Complete step ") + s.Title, () => { Sound.Play("listo", D.S.Tone, D.S.Volume * 6 / 10); brain.ToggleStep(t, s); }, 34);
        }
        void TickSolo(DateTime now)
        {
            if (page != solo || soloNext == null) return;
            // La hora no se pierde de vista: solo aparece lo que esta cerca.
            var nx = brain.Agenda.Next(now); double mins = nx == null ? double.NaN : (nx.Start - now).TotalMinutes; bool near = mins <= 60;
            soloNextBox.Visibility = near ? Visibility.Visible : Visibility.Collapsed; if (near) { soloNext.Text = Lang.T("En ", "In ") + Brain.Ago(mins) + ": " + nx.Title; soloNext.ToolTip = nx.Title; }
            if (soloPie == null || soloPie.Parent == null) return;
            int s = (int)Math.Ceiling(brain.SecondsLeft - .001); soloDigits.Set((s / 60).ToString("00") + ":" + (s % 60).ToString("00"), false);
            bool rest = D.Phase == Phase.Short || D.Phase == Phase.Long; if (Math.Abs(soloPie.Minutes - s / 60.0) > .08 || soloPie.Rest != rest || soloPie.Minutes == 0) soloPie.Show(s / 60.0, mins, rest);
        }
    }
}
