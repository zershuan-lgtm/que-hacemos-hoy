using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    /// Rachas, puntos, apariencia y modo vidrio del panel.
    partial class WidgetWindow
    {
        public Action Rebuild = () => { };        // fuente o forma nuevas: hay que rehacer el panel
        ScrollViewer settingsScroll; Button diceBtn, levelBtn; TextBlock levelText; Border levelFill;
        public double SettingsAt { get { return settingsScroll == null ? 0 : settingsScroll.VerticalOffset; } set { settingsScroll.UpdateLayout(); settingsScroll.ScrollToVerticalOffset(value); } }
        public string PageName { get { return page == settings ? "ajustes" : page == streaks ? "rachas" : page == week ? "semana" : "hoy"; } }

        // ================= NIVEL =================
        FrameworkElement BuildLevel()
        {
            levelText = U.Text("", 12, "Soft"); levelText.HorizontalAlignment = HorizontalAlignment.Center;
            levelFill = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left }.Res(Border.BackgroundProperty, "Accent");
            var bar = new Grid { Width = 44, Height = 2, Margin = new Thickness(0, 3, 0, 0) }.With(new Border { CornerRadius = new CornerRadius(3) }.Res(Border.BackgroundProperty, "Well"), levelFill);
            return levelBtn = U.Btn(U.Col(levelText, bar), "Card", "CardEdge", () => Go(streaks), 10, 30, 58, "").Named(Lang.T("Nivel y rachas", "Level and streaks"));
        }
        void PaintLevel()
        {
            levelText.Text = Lang.T("Nivel ", "Level ") + brain.Level; levelBtn.Named(levelText.Text);
            levelBtn.ToolTip = Lang.N(D.Xp, "punto", "puntos", "point", "points") + ". " + brain.PointsLeft;
            double to = 44 * brain.LevelPart, from = double.IsNaN(levelFill.Width) ? 0 : levelFill.Width;
            levelFill.BeginAnimation(WidthProperty, U.Anim(from, to, 600, new CubicEase { EasingMode = EasingMode.EaseOut }));
        }
        /// "+15" que sube desde el nivel.
        void FlyPoints(int n)
        {
            if (!U.Motion || !IsLoaded || !levelBtn.IsVisible) return;
            var t = new BubbleText("+" + n, 20, "Act") { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top }; var at = levelBtn.TranslatePoint(new Point(12, 40), root); t.Margin = new Thickness(at.X, at.Y, 0, 0);
            var tt = new TranslateTransform(); t.RenderTransform = tt; root.Children.Add(t);
            tt.BeginAnimation(TranslateTransform.YProperty, U.Anim(26, -14, 900, new BackEase { Amplitude = 1, EasingMode = EasingMode.EaseOut }));
            var o = U.Anim(1, 0, 400, null, 800); o.Completed += (s, e) => root.Children.Remove(t); t.BeginAnimation(OpacityProperty, o); U.Bump(levelBtn, 1.2);
        }
        /// Baraja un momento y se queda con una.
        void Roll()
        {
            var t = brain.PickOne(); if (t == null) return;
            Sound.Play("aviso", D.S.Tone, D.S.Volume); if (list.Children.Count > 0) { var row = list.Children.OfType<FrameworkElement>().FirstOrDefault(r => ReferenceEquals(r.Tag, t)); if (row != null) { row.BringIntoView(); U.PopIn(row, 0, .6); } }
        }

        // ================= RUTINAS =================
        FrameworkElement Flame(Habit h, double size)
        {
            int s = h.Streak; bool today_ = h.Kept(Clock.Now);
            var r = U.Row(U.Icon("flame", size, s == 0 ? "Hint" : today_ ? "Act" : "Soft", 1.5), U.Text(s.ToString(), size * .85, s == 0 ? "Hint" : "Ink", true).M(2, 0, 0, 0)); r.VerticalAlignment = VerticalAlignment.Center;
            r.ToolTip = s == 0 ? Lang.T("Sin racha.", "No streak.") : Lang.T("Racha: ", "Streak: ") + s + (today_ ? Lang.T(". Hecha hoy.", ". Done today.") : Lang.T(". Falta hoy.", ". Not done today.")) + Lang.T(" Mejor racha: ", " Best: ") + Math.Max(h.Best, s) + "."; return r;
        }
        Button HabitCheck(Habit h)
        {
            bool full = h.Full(Clock.Now), kept = h.Kept(Clock.Now);
            var box = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10 * Theme.Round), BorderThickness = new Thickness(1.6) }.Res(Border.BorderBrushProperty, kept ? "Plan" : "Hint").Res(Border.BackgroundProperty, full ? "Plan" : "Card");
            if (full) box.Child = U.Icon("check", 15, "OnEdge", 3); else if (kept) box.Child = new Ellipse { Width = 10, Height = 10 }.Res(Shape.FillProperty, "Plan");
            bool busy = false; var b = U.Bare(box, (full ? Lang.T("Desmarcar ", "Uncheck ") : Lang.T("Completar ", "Complete ")) + h.Title, null, 32); b.ToolTip = full ? null : h.Minutes > 0 ? Lang.T("Completar", "Complete") : null;
            b.Click += (s, e) =>
            {
                if (busy) return; busy = true; if (full) { brain.ToggleHabit(h); return; }
                box.Res(Border.BackgroundProperty, "Plan").Res(Border.BorderBrushProperty, "Plan"); box.Child = U.Icon("check", 15, "OnEdge", 3); U.Bump(box, 1.35);
                Sound.Play("listo", D.S.Tone, D.S.Volume); Party(box); After(620, () => { if (!h.Full(Clock.Now) && D.Habits.Contains(h)) brain.ToggleHabit(h); });
            };
            return b;
        }
        static string Goal(Habit h) { int m = h.Done(Clock.Now); return h.Minutes == 0 ? "" : m > 0 ? m + Lang.T(" de ", " of ") + h.Minutes + " min" : h.Minutes + " min"; }
        FrameworkElement HabitRow(Habit h)
        {
            bool full = h.Full(Clock.Now), on = D.FocusHabit == h.Id;
            var name = U.Text(h.Title, 14, full ? "Hint" : "Ink"); name.ToolTip = h.Title; if (full) name.TextDecorations = TextDecorations.Strikethrough;
            var info = U.Text((h.At == "" ? "" : h.At + "  ") + Goal(h), 12, "Soft").M(6, 0, 7, 0);
            var g = U.Cols("auto * auto auto auto").With(HabitCheck(h), name.At(1).M(4, 0, 0, 0), info.At(2), Flame(h, 15).At(3).M(0, 0, 5, 0));
            if (h.Minutes > 0 && !full && !(on && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 15, "Ink"), Lang.T("Empezar: ", "Start: ") + h.Title, () => brain.StartHabit(h), 32).At(4));
            var b = U.Block(g, "Card", "", 15, new Thickness(0, 1, 0, 1), 4).M(-6, 0, 0, 2); b.Tag = h; return b;
        }

        Habit editing; ScrollViewer streakScroll;
        void FillStreaks()
        {
            double at = streakScroll == null ? 0 : streakScroll.VerticalOffset; streaks.Children.Clear(); var col = new Masonry(); var now = Clock.Now;
            if (editing != null) { col.Children.Add(HabitEditor(editing)); streaks.Children.Add(streakScroll = U.Scroll(col)); return; }
            if (D.S.Game) col.Children.Add(LevelCard());
            foreach (var h in D.Habits) col.Children.Add(HabitCard(h));
            if (D.Habits.Count == 0) col.Children.Add(U.Wrap(Lang.T("Una rutina es algo que repites en los días que elijas. Puedes empezar con una de estas:", "A routine is something you repeat on the days you choose. You can start with one of these:"), 14, "Ink").M(4, 6, 4, 8).Wide());
            if (D.Habits.Count < 3)
            {
                var ideas = new[] { new Habit { Title = Lang.T("Dibujar", "Draw"), Minutes = 30 }, new Habit { Title = Lang.T("Hacer ejercicio", "Exercise"), Minutes = 20 }, new Habit { Title = Lang.T("Ordenar", "Tidy up"), Minutes = 10 }, new Habit { Title = Lang.T("Tomar agua", "Drink water") } }.Where(x => D.Habits.All(h => h.Title != x.Title)).ToList();
                col.Children.Add(U.Chips(ideas.Select(x => x.Title + (x.Minutes > 0 ? " " + x.Minutes + " min" : "")), i => false, i => Edit(ideas[i])).Wide());
            }
            col.Children.Add(Left_(U.TextBtn(Lang.T("Nueva rutina", "New routine"), "Act", "ActEdge", "OnAct", () => Edit(new Habit { Minutes = 15 }), 34).M(0, 8, 0, 0).Wide()));
            col.Children.Add(U.Wrap(Lang.T("5 minutos alcanzan para mantener la racha. Cada 7 seguidas ganas un escudo, que cubre un día sin hacerla.", "5 minutes are enough to keep a streak. Every 7 in a row earns a shield, which covers one missed day."), 12).M(0, 10, 4, 6).Wide());
            streaks.Children.Add(streakScroll = U.Scroll(col)); streakScroll.UpdateLayout(); streakScroll.ScrollToVerticalOffset(at);
        }
        void Edit(Habit h) { editing = h; FillStreaks(); U.SlideIn(streaks, 0, 40); }

        FrameworkElement LevelCard()
        {
            int l = brain.Level, wins = D.WinsDay == Clock.Today ? D.WinsToday : 0;
            var bar = Meter(Math.Max(.01, brain.LevelPart), "Well", "Accent", 4).M(0, 8, 0, 7);
            var c = U.Col(U.Cols("* auto").With(new BubbleText(Lang.T("Nivel ", "Level ") + l, 27, "Ink"), U.Text(Lang.En ? wins + " completed today" : wins == 1 ? "1 completada hoy" : wins + " completadas hoy", 13, "Soft").At(1)), bar,
                U.Text(brain.PointsLeft, 13, "Soft"));
            return U.Block(c, "Card", "CardEdge", 22, new Thickness(14, 9, 12, 7), 6).M(0, 0, 2, 0);
        }

        FrameworkElement HabitCard(Habit h)
        {
            var now = Clock.Now.Date; bool due = h.Due(now), on = D.FocusHabit == h.Id && brain.Focusing;
            var name = U.Text(h.Title, 15, "Ink"); name.ToolTip = h.Title;
            var top = U.Cols("auto * auto auto").M(-6, 0, 0, 0).With(HabitCheck(h), name.At(1).M(4, 0, 6, 0), Flame(h, 18).At(2), U.Bare(U.Icon("pencil", 17, "Soft", 2.4), Lang.T("Editar ", "Edit ") + h.Title, () => Edit(h), 32).At(3).M(4, 0, 0, 0));
            // Los ultimos siete dias; el anillo es hoy
            var dots = U.Row();
            for (int i = 6; i >= 0; i--)
            {
                var d = now.AddDays(-i); bool k = h.Kept(d), sh = h.Shielded.Contains(Clock.DayKey(d));
                var dot = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10 * Theme.Round), BorderThickness = new Thickness(i == 0 ? 1.6 : 0) }.Res(Border.BorderBrushProperty, "Now").Res(Border.BackgroundProperty, k ? "Plan" : "Well");
                if (k && h.Full(d)) dot.Child = U.Icon("check", 13, "OnEdge", 3); else if (k) dot.Child = new Ellipse { Width = 8, Height = 8 }.Res(Shape.FillProperty, "OnEdge"); else if (sh) dot.Child = U.Icon("shield", 12, "Ink", 1); if (!h.Due(d) && !k) dot.Opacity = .35;
                var dc = U.Col(dot, U.Text(Lang.Letter(d.DayOfWeek), 11, "Soft").M(0, 1, 0, 0)); ((TextBlock)dc.Children[1]).HorizontalAlignment = HorizontalAlignment.Center;
                dc.ToolTip = Cap(d.ToString("dddd", Es)) + ": " + (k ? h.Full(d) ? Lang.T("hecha", "done") : Lang.T("hecha en parte, cuenta", "partly done, counts") : sh ? Lang.T("cubierta por un escudo", "covered by a shield") : h.Due(d) ? i == 0 ? Lang.T("pendiente", "pending") : Lang.T("sin hacer", "not done") : Lang.T("no tocaba", "not scheduled")); dots.Children.Add(dc.M(0, 0, 5, 0));
            }
            FrameworkElement act = h.Minutes > 0 && !h.Full(now) && !on ? U.TextBtn(Lang.T("Empezar", "Start"), "Card", "CardEdge", "Ink", () => { brain.StartHabit(h); Go(today); }, 30, 13) : (FrameworkElement)U.Text(on ? Lang.T("En curso", "In progress") : "", 13, "Soft");
            var extra = string.Join(", ", new[] { due ? "" : Lang.T("hoy no toca", "not scheduled today"), Goal(h), h.At, h.Shields == 0 ? "" : Lang.N(h.Shields, "escudo", "escudos", "shield", "shields") }.Where(x => x != ""));
            var c = U.Col(top, U.Cols("* auto").M(0, 7, 0, 0).With(dots, act.At(1))); if (extra != "") c.Children.Add(U.Text(extra, 12, "Soft").M(0, 6, 0, 0));
            return U.Block(c, "Card", "CardEdge", 18, new Thickness(8, 7, 9, 8), 5).M(0, 0, 2, 0);
        }

        FrameworkElement HabitEditor(Habit h)
        {
            bool isNew = !D.Habits.Contains(h); int min = h.Minutes; var days = new List<int>(h.Days);
            var name = new TextBox { Text = h.Title, MaxLength = 40 }; var nameBox = U.Input(name, Lang.T("Nombre de la rutina", "Routine name")); ((UIElement)nameBox.Children[1]).Visibility = h.Title == "" ? Visibility.Visible : Visibility.Collapsed;
            var hour = new TextBox { Text = h.At, MaxLength = 5 }; var hourBox = U.Input(hour, Lang.T("Hora (ej: 19:00)", "Time (e.g. 19:00)")); ((UIElement)hourBox.Children[1]).Visibility = h.At == "" ? Visibility.Visible : Visibility.Collapsed;
            var msg = U.Wrap("", 13, "Ink"); int[] order = { 1, 2, 3, 4, 5, 6, 0 };
            Action close = () => { editing = null; FillStreaks(); };
            Action save = () =>
            {
                TimeSpan ts; var hs = hour.Text.Trim().Replace('.', ':'); if (hs != "" && !hs.Contains(":")) hs += ":00";
                if (name.Text.Trim() == "") { msg.Text = Lang.T("Escribe un nombre.", "Enter a name."); name.Focus(); U.Bump(nameBox, 1.03); return; }
                if (hs != "" && (!TimeSpan.TryParse(hs, out ts) || ts.TotalHours >= 24 || ts < TimeSpan.Zero)) { msg.Text = Lang.T("Escribe la hora como 19:00 o déjala vacía.", "Enter the time as 19:00 or leave it empty."); hour.Focus(); U.Bump(hourBox, 1.03); return; }
                if (days.Count == 0) { msg.Text = Lang.T("Elige al menos un día.", "Choose at least one day."); return; }
                hs = hs == "" ? "" : TimeSpan.Parse(hs).ToString(@"hh\:mm"); if (hs != h.At) h.Reminded = "";
                h.Title = name.Text.Trim(); h.SetMinutes(min); h.At = hs; h.Days = days; editing = null; brain.SaveHabit(h); Sound.Play("listo", D.S.Tone, D.S.Volume);
            };
            foreach (var tb in new[] { name, hour }) tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) save(); if (e.Key == Key.Escape) { e.Handled = true; close(); } };
            var btns = U.Row(U.TextBtn(Lang.T("Guardar", "Save"), "Act", "ActEdge", "OnAct", save, 42), U.TextBtn(Lang.T("Cancelar", "Cancel"), "Card", "CardEdge", "Ink", close, 42).M(8, 0, 0, 0)).M(0, 10, 0, 0);
            if (!isNew)
            {
                Button del = null; del = U.TextBtn(Lang.T("Borrar", "Delete"), "Card", "CardEdge", "Ink", () => { if ((string)del.CommandParameter == "si") { editing = null; brain.DeleteHabit(h); return; } del.CommandParameter = "si"; ((TextBlock)del.Content).Text = Lang.T("Sí, borrar", "Yes, delete"); msg.Text = Lang.T("Se borran la rutina y su historial. No se puede deshacer.", "The routine and its history will be deleted. This can't be undone."); U.Bump(del); }, 42); btns.Children.Add(del.M(8, 0, 0, 0));
            }
            Dispatcher.BeginInvoke(new Action(() => { if (h.Title == "") name.Focus(); }), DispatcherPriority.Loaded);
            return Section(isNew ? Lang.T("Nueva rutina", "New routine") : Lang.T("Editar rutina", "Edit routine"), nameBox, U.Text(Lang.T("Duración", "Duration"), 14).M(0, 10, 0, 5),
                U.Chips(new[] { Lang.T("Sin duración", "No duration"), "5 min", "10", "15", "20", "30", "45", "60", "90" }, i => min == new[] { 0, 5, 10, 15, 20, 30, 45, 60, 90 }[i], i => min = new[] { 0, 5, 10, 15, 20, 30, 45, 60, 90 }[i]),
                U.Text(Lang.T("Días", "Days"), 14).M(0, 6, 0, 5), U.Chips(Lang.Week, i => days.Contains(order[i]), i => { if (!days.Remove(order[i])) days.Add(order[i]); }),
                U.Text(Lang.T("Recordatorio (opcional)", "Reminder (optional)"), 14).M(0, 6, 0, 5), hourBox, msg.M(0, 6, 0, 0), btns);
        }

        // ================= APARIENCIA =================
        string role = ""; ContentControl lookHost, shapeHost;
        FrameworkElement LookSection()
        {
            lookHost = new ContentControl { Focusable = false }; shapeHost = new ContentControl { Focusable = false }; FillLook();
            return Section(Lang.T("Colores", "Colors"), lookHost);
        }
        void Repaint() { Theme.Apply(D.S); PaintColors(); PaintTheme(); ThemeChanged(); pie.InvalidateVisual(); ribbon.InvalidateVisual(); }
        void FillLook()
        {
            Action keep = () => Store.Save(D);
            var pal = U.Chips(Lang.Show(Theme.Palettes), i => D.S.Palette == Theme.Palettes[i], i =>
            {
                var p = Theme.Palettes[i];
                if (p == "Propio" && D.S.Custom.Light.Count == 0) { D.S.Custom.Light = Theme.Base(D.S, false); D.S.Custom.Dark = Theme.Base(D.S, true); }   // parte del que tenias
                D.S.Palette = p; role = ""; Repaint(); keep(); Dispatcher.BeginInvoke(new Action(FillLook));
            });
            var c = U.Col(pal);
            if (D.S.Palette == "Propio")
            {
                c.Children.Add(U.Text(Lang.T("Modo que se edita", "Mode being edited"), 13, "Soft").M(0, 4, 0, 5));
                c.Children.Add(U.Chips(new[] { Lang.T("Claro", "Light"), Lang.T("Oscuro", "Dark") }, i => D.S.Dark == (i == 1), i => { D.S.Dark = i == 1; Repaint(); keep(); Dispatcher.BeginInvoke(new Action(FillLook)); }));
                var mine = D.S.Dark ? D.S.Custom.Dark : D.S.Custom.Light; var cur = Theme.Base(D.S, D.S.Dark); var w = new WrapPanel(); var warn = U.Wrap("", 12, "Ink");
                Action check = () => { Color a, b; var now_ = Theme.Base(D.S, D.S.Dark); Theme.TryHex(now_["Ink"], out a); Theme.TryHex(now_["Card"], out b); Color f; Theme.TryHex(now_["Water"], out f); warn.Text = Math.Min(Theme.Contrast(a, b), Theme.Contrast(a, f)) < 4.5 ? Lang.T("Poco contraste entre el texto y el fondo: puede costar leer.", "Low contrast between text and background: it may be hard to read.") : ""; };
                for (int i = 0; i < Theme.Roles.Length; i++)
                {
                    var k = Theme.Roles[i]; Color col; Theme.TryHex(cur[k], out col); bool on = role == k;
                    var sw = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10 * Math.Max(.4, Theme.Round)), Background = new SolidColorBrush(col), BorderThickness = new Thickness(2) }.Res(Border.BorderBrushProperty, "Hint");
                    var b = U.Btn(U.Row(sw, U.Text(Theme.RoleNames[i], 13, "Ink").M(6, 0, 0, 0)), on ? "Sel" : "Card", "Line", () => { role = role == k ? "" : k; FillLook(); }, 12, 36).Named(Lang.T("Color de ", "Color: ") + Theme.RoleNames[i]); b.Padding = new Thickness(8, 0, 10, 0); b.Tag = new CornerRadius(12 * Theme.Round); w.Children.Add(b.M(0, 0, 6, 6)); if (on) curSwatch = sw;
                }
                c.Children.Add(w);
                if (role != "") { var k = role; c.Children.Add(U.ColorPicker(cur[k], hex => { mine[k] = hex; Color n; Theme.TryHex(hex, out n); curSwatch.Background = new SolidColorBrush(n); Repaint(); check(); saveSoon(); })); }
                c.Children.Add(warn); check();
            }
            lookHost.Content = c; c = new StackPanel();
            c.Children.Add(U.Text(Lang.T("Letra", "Font"), 14).M(0, 0, 0, 5)); var fonts = Theme.Fonts.Keys.ToList(); bool other = !fonts.Contains(D.S.Font);
            c.Children.Add(U.Chips(Lang.Show(fonts).Concat(new[] { other ? D.S.Font : Lang.T("Otra...", "Other...") }), i => i < fonts.Count ? D.S.Font == fonts[i] : other, i =>
            {
                if (i < fonts.Count) D.S.Font = fonts[i];
                else using (var f = new System.Windows.Forms.FontDialog { ShowEffects = false, AllowVerticalFonts = false, AllowScriptChange = false }) { if (other) try { f.Font = new System.Drawing.Font(D.S.Font, 12); } catch (ArgumentException) { } try { if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; } catch (ArgumentException) { return; } D.S.Font = f.Font.FontFamily.Name; }
                Restyle();
            }));
            c.Children.Add(U.Text(Lang.T("Forma", "Shape"), 14).M(0, 4, 0, 5)); c.Children.Add(U.Chips(Lang.Show(Theme.Shapes), i => D.S.Shape == Theme.Shapes[i], i => { D.S.Shape = Theme.Shapes[i]; Restyle(); }));
            c.Children.Add(U.Toggle(Lang.T("Modo cristal", "Glass mode"), Lang.T("Transparente hasta que pasas el cursor", "Transparent until you hover over it"), D.S.Glass, v => { D.S.Glass = v; keep(); if (!v) SetGlass(false); }));
            var sl = new Slider { Minimum = 0, Maximum = 100, Value = 100 - D.S.GlassPct, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true }.Named(Lang.T("Transparencia", "Transparency")); sl.ValueChanged += (s, e) => { D.S.GlassPct = 100 - (int)Math.Round(sl.Value); peek = Clock.Now.AddSeconds(1.2); SetGlass(true); saveSoon(); };
            c.Children.Add(U.Cols("auto *").With(U.Text(Lang.T("Transparencia", "Transparency"), 14).M(0, 0, 10, 0), sl.At(1)));
            c.Children.Add(U.Toggle(Lang.T("Desenfocar el fondo", "Blur the background"), Lang.T("Desactivado, el fondo se ve nítido", "When off, the background stays sharp"), D.S.Frost, v => { D.S.Frost = v; keep(); if (D.S.Glass) { peek = Clock.Now.AddSeconds(1.8); SetGlass(true); } }));
            shapeHost.Content = c;
        }
        Border curSwatch; DispatcherTimer lazy;
        void saveSoon() { if (lazy != null) lazy.Stop(); lazy = After(500, () => Store.Save(D)); }
        void Restyle() { Store.Save(D); Theme.Apply(D.S); Dispatcher.BeginInvoke(new Action(() => Rebuild())); }

        // ================= VIDRIO =================
        /// Pinceles propios de la ventana: los de la aplicacion quedan congelados y estos se animan.
        void PaintColors()
        {
            foreach (var kv in Theme.All(D.S, D.S.Dark))
            {
                var b = Resources[kv.Key] as SolidColorBrush;
                if (b == null)
                {
                    b = new SolidColorBrush(kv.Value); Resources[kv.Key] = b;
                    System.Windows.Data.BindingOperations.SetBinding(b, Brush.TransformProperty, new System.Windows.Data.Binding { Source = Transform.Identity });   // con un enlace, WPF no puede congelarlo
                }
                else { b.BeginAnimation(SolidColorBrush.ColorProperty, null); b.Color = kv.Value; }
            }
            if (glass) { glass = false; SetGlass(true); }
        }
        readonly Border rim = new Border { IsHitTestVisible = false, Opacity = 0, Margin = new Thickness(0), BorderThickness = new Thickness(1) };
        bool glass; DateTime leftAt = DateTime.MinValue, peek = DateTime.MinValue; Native.Blur blur; public bool Glassy { get { return glass; } }
        void WatchGlass()
        {
            double r = Rad * Theme.Round, d = 8 * Theme.Depth; rim.CornerRadius = new CornerRadius(r); rim.Margin = new Thickness(0, 0, 0, d);
            // Filo de luz: brilla arriba a la izquierda y vuelve abajo a la derecha, como el borde de un vidrio grueso
            rim.BorderBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1), GradientStops = { new GradientStop(Color.FromArgb(150, 255, 255, 255), 0), new GradientStop(Color.FromArgb(50, 255, 255, 255), .32), new GradientStop(Color.FromArgb(25, 255, 255, 255), .68), new GradientStop(Color.FromArgb(110, 255, 255, 255), 1) } };
            rim.Background = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(.35, 1), GradientStops = { new GradientStop(Color.FromArgb(38, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), .22), new GradientStop(Color.FromArgb(0, 255, 255, 255), .85), new GradientStop(Color.FromArgb(28, 255, 255, 255), 1) } };
            if (!Desktop) return; Behind = Wallpaper;
            blur = new Native.Blur(this); LocationChanged += (s, e) => blur.Follow(r, d);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; t.Tick += (s, e) => StepGlass(); t.Start(); MouseEnter += (s, e) => StepGlass(); Closed += (s, e) => t.Stop();
            leftAt = Clock.Now;
        }
        void StepGlass()
        {
            if (!D.S.Glass) { if (glass) SetGlass(false); return; }
            if (Clock.Now < peek) return;
            bool busy = IsMouseOver || Mouse.Captured != null || (IsActive && Keyboard.FocusedElement is TextBox);
            if (busy) { leftAt = Clock.Now; if (glass) SetGlass(false); } else if (!glass && (Clock.Now - leftAt).TotalMilliseconds > 700) SetGlass(true);
            if (blur != null && glass) blur.Follow(Rad * Theme.Round, 8 * Theme.Depth);
        }
        /// Que tan claro es el fondo de escritorio detras del panel, de 0 a 1.
        public Func<double> Behind = () => .5; string paperKey = ""; double[] paper; const int PW = 48, PH = 27;
        double Wallpaper()
        {
            try
            {
                var f = Native.Wallpaper(); var c = SystemColors.DesktopColor; double flat = (.299 * c.R + .587 * c.G + .114 * c.B) / 255; if (f == "" || !System.IO.File.Exists(f)) return flat;
                var key = f + System.IO.File.GetLastWriteTimeUtc(f).Ticks;
                if (key != paperKey)
                {
                    var i = new System.Windows.Media.Imaging.BitmapImage(); i.BeginInit(); i.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; i.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache; i.DecodePixelWidth = PW; i.DecodePixelHeight = PH; i.UriSource = new Uri(f); i.EndInit();
                    var g = new System.Windows.Media.Imaging.FormatConvertedBitmap(i, PixelFormats.Gray8, null, 0); var px = new byte[PW * PH]; g.CopyPixels(px, PW, 0); paper = px.Select(v => v / 255.0).ToArray(); paperKey = key;
                }
                double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight; if (Left < 0 || Left >= w || Top >= h) return paper.Average();   // otro monitor: el promedio alcanza
                int x0 = (int)(Left / w * PW), x1 = Math.Min(PW - 1, (int)((Left + ActualWidth) / w * PW)), y0 = Math.Max(0, (int)(Top / h * PH)), y1 = Math.Min(PH - 1, (int)((Top + ActualHeight) / h * PH)); double sum = 0; int n = 0;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { sum += paper[y * PW + x]; n++; }
                return n == 0 ? .5 : sum / n;
            }
            catch (Exception) { return .5; }      // formato raro o archivo tomado: se queda con el modo elegido
        }
        public void SetGlass(bool on)
        {
            glass = on; double p = Math.Max(0, Math.Min(1, D.S.GlassPct / 100.0)), ms = on ? 650 : 170; var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Action<string, double> op = (k, v) => { var b = (SolidColorBrush)Resources[k]; b.BeginAnimation(Brush.OpacityProperty, new DoubleAnimation(on ? v : 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease }); };
            // Todo baja junto hasta casi cero, y los bordes mas rapido que las caras: son lo que mas marca
            op("Water", p * p); op("Card", .03 + .97 * p); op("White", .06 + .94 * p); foreach (var k in new[] { "Well", "Sel", "Line", "Hint" }) op(k, .4 + .6 * p);
            foreach (var k in new[] { "WaterEdge", "CardEdge" }) op(k, p * p * p);
            foreach (var k in new[] { "Pink", "Yellow", "Teal" }) { op(k, .1 + .9 * p); op(k + "Edge", .04 + .96 * p * p * p); }
            // Sobre un fondo de escritorio oscuro la letra va clara, y al reves, aunque el modo sea el otro
            bool dark = D.S.Dark; if (on && p < .75) { var l = Behind(); if (l < .4) dark = true; else if (l > .6) dark = false; }
            var all = Theme.All(D.S, D.S.Dark); var pal = Theme.All(D.S, dark);
            Action<string, Color> to = (k, c) => ((SolidColorBrush)Resources[k]).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(ms)));
            foreach (var k in new[] { "Water", "WaterEdge", "Card", "CardEdge", "Well", "Sel", "Line", "Ink", "Accent", "Act", "ActEdge", "OnAct", "Plan", "OnEdge", "Now", "Soft", "Hint" }) to(k, on ? pal[k] : all[k]);
            // Sobre un relleno a medio desvanecer, la letra que mejor se lea de las dos
            foreach (var k in new[] { "Pink", "Yellow", "Teal" }) { var under = Theme.Blend(pal["Water"], all[k], .1 + .9 * p); to("On" + k, on && Theme.Contrast(pal["Ink"], under) > Theme.Contrast(all["On" + k], under) ? pal["Ink"] : all["On" + k]); }
            to("White", on ? pal["Card"] : all["White"]);
            rim.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? p * (1 - p) * 2 : 0, TimeSpan.FromMilliseconds(ms)));
            if (blur == null) return;
            if (on && D.S.Frost) { blur.Tint(pal["Water"], p * .5); blur.Show(true); blur.Follow(Rad * Theme.Round, 8 * Theme.Depth); } else if (on) blur.Show(false); else After(ms + 60, () => { if (!glass) blur.Show(false); });
        }
    }
}
