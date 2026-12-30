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
            levelText = U.Text("", 13, "Ink", true); levelText.HorizontalAlignment = HorizontalAlignment.Center;
            levelFill = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left }.Res(Border.BackgroundProperty, "Pink");
            var bar = new Grid { Width = 48, Height = 6, Margin = new Thickness(0, 3, 0, 0) }.With(new Border { CornerRadius = new CornerRadius(3) }.Res(Border.BackgroundProperty, "Well"), levelFill);
            return levelBtn = U.Btn(U.Col(levelText, bar), "Card", "CardEdge", () => Go(streaks), 13, 38, 66).Named("Nivel y rachas");
        }
        void PaintLevel()
        {
            levelBtn.Visibility = D.S.Game ? Visibility.Visible : Visibility.Collapsed; levelText.Text = "Nivel " + brain.Level; levelBtn.Named("Nivel " + brain.Level);
            levelBtn.ToolTip = D.Xp + " puntos. Faltan " + (Brain.XpFor(brain.Level + 1) - D.Xp) + " para el próximo nivel.";
            double to = 48 * brain.LevelPart, from = double.IsNaN(levelFill.Width) ? 0 : levelFill.Width;
            levelFill.BeginAnimation(WidthProperty, U.Anim(from, to, 600, new CubicEase { EasingMode = EasingMode.EaseOut }));
        }
        /// "+15" que sube desde el nivel.
        void FlyPoints(int n)
        {
            if (!U.Motion || !IsLoaded) return;
            var t = new BubbleText("+" + n, 24, "Pink") { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top }; var at = levelBtn.TranslatePoint(new Point(12, 40), root); t.Margin = new Thickness(at.X, at.Y, 0, 0);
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
            var r = U.Row(U.Icon("flame", size, s == 0 ? "Hint" : today_ ? "Pink" : "YellowEdge", 1.5), U.Text(s.ToString(), size * .85, s == 0 ? "Hint" : "Ink", true).M(2, 0, 0, 0)); r.VerticalAlignment = VerticalAlignment.Center;
            r.ToolTip = s == 0 ? "Hoy puede empezar la racha." : (s == 1 ? "1 vez" : s + " seguidas") + (today_ ? ". Hoy ya está." : ". Hoy todavía no.") + " Tu mejor racha: " + Math.Max(h.Best, s) + "."; return r;
        }
        Button HabitCheck(Habit h)
        {
            bool full = h.Full(Clock.Now), kept = h.Kept(Clock.Now);
            var box = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(3) }.Res(Border.BorderBrushProperty, kept ? "TealEdge" : "Hint").Res(Border.BackgroundProperty, full ? "TealEdge" : "Card");
            if (full) box.Child = U.Icon("check", 18, "OnEdge", 4.5); else if (kept) box.Child = new Ellipse { Width = 10, Height = 10 }.Res(Shape.FillProperty, "TealEdge");
            bool busy = false; var b = U.Bare(box, (full ? "Desmarcar " : "Completar ") + h.Title, null, 34); b.ToolTip = full ? null : h.Minutes > 0 ? "Marcar como hecha" : null;
            b.Click += (s, e) =>
            {
                if (busy) return; busy = true; if (full) { brain.ToggleHabit(h); return; }
                box.Res(Border.BackgroundProperty, "TealEdge").Res(Border.BorderBrushProperty, "TealEdge"); box.Child = U.Icon("check", 18, "OnEdge", 4.5); U.Bump(box, 1.6);
                Sound.Play("listo", D.S.Tone, D.S.Volume); confetti.Burst(box.TranslatePoint(new Point(13, 13), confetti), 34, 1.1); After(620, () => { if (!h.Full(Clock.Now) && D.Habits.Contains(h)) brain.ToggleHabit(h); });
            };
            return b;
        }
        static string Goal(Habit h) { int m = h.Done(Clock.Now); return h.Minutes == 0 ? "" : m > 0 ? m + " de " + h.Minutes + " min" : h.Minutes + " min"; }
        FrameworkElement HabitRow(Habit h)
        {
            bool full = h.Full(Clock.Now), on = D.FocusHabit == h.Id;
            var name = U.Text(h.Title, 14, full ? "Hint" : "Ink"); name.ToolTip = h.Title; if (full) name.TextDecorations = TextDecorations.Strikethrough;
            var info = U.Text((h.At == "" ? "" : h.At + "  ") + Goal(h), 12, "Soft").M(6, 0, 7, 0);
            var g = U.Cols("auto * auto auto auto").With(HabitCheck(h), name.At(1).M(4, 0, 0, 0), info.At(2), Flame(h, 17).At(3).M(0, 0, 5, 0));
            if (h.Minutes > 0 && !full && !(on && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 18, "Pink"), "Hacer ahora: " + h.Title, () => brain.StartHabit(h), 32).At(4));
            var b = U.Block(g, "Card", on ? "Pink" : "TealEdge", 15, new Thickness(5, 3, 5, 3), 4).M(0, 0, 2, 6); return b;
        }

        Habit editing; ScrollViewer streakScroll;
        void FillStreaks()
        {
            double at = streakScroll == null ? 0 : streakScroll.VerticalOffset; streaks.Children.Clear(); var col = new StackPanel(); var now = Clock.Now;
            if (editing != null) { col.Children.Add(HabitEditor(editing)); streaks.Children.Add(streakScroll = U.Scroll(col)); return; }
            if (D.S.Game) col.Children.Add(LevelCard());
            foreach (var h in D.Habits) col.Children.Add(HabitCard(h));
            if (D.Habits.Count == 0) col.Children.Add(U.Wrap("Aquí van las cosas que quieres sostener. Elige una sola para empezar:", 14, "Ink").M(4, 6, 4, 8));
            if (D.Habits.Count < 3)
            {
                var ideas = new[] { new Habit { Title = "Dibujar", Minutes = 30 }, new Habit { Title = "Hacer ejercicio", Minutes = 20 }, new Habit { Title = "Ordenar un rato", Minutes = 10 }, new Habit { Title = "Tomar agua" } }.Where(x => D.Habits.All(h => h.Title != x.Title)).ToList();
                col.Children.Add(U.Chips(ideas.Select(x => x.Title + (x.Minutes > 0 ? " " + x.Minutes + " min" : "")), i => false, i => Edit(ideas[i])));
            }
            col.Children.Add(Left_(U.TextBtn("Nueva rutina", "Yellow", "YellowEdge", "OnYellow", () => Edit(new Habit { Minutes = 15 }), 42)));
            col.Children.Add(U.Wrap("Con 5 minutos la racha ya sigue. Cada 7 seguidas ganas un escudo, que cubre solo un día que no puedas.", 12).M(4, 10, 4, 6));
            streaks.Children.Add(streakScroll = U.Scroll(col)); streakScroll.UpdateLayout(); streakScroll.ScrollToVerticalOffset(at);
        }
        void Edit(Habit h) { editing = h; FillStreaks(); U.SlideIn(streaks, 0, 40); }

        FrameworkElement LevelCard()
        {
            int l = brain.Level, wins = D.WinsDay == Clock.Today ? D.WinsToday : 0;
            var fill = new Border { CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(12, 312 * brain.LevelPart) }.Res(Border.BackgroundProperty, "Yellow");
            var bar = new Grid { Height = 12, Margin = new Thickness(0, 6, 0, 5) }.With(new Border { CornerRadius = new CornerRadius(6) }.Res(Border.BackgroundProperty, "PinkEdge"), fill);
            var c = U.Col(U.Cols("* auto").With(new BubbleText("Nivel " + l, 27, "OnPink"), U.Text(wins == 0 ? "Hoy: a sumar la primera" : wins == 1 ? "1 cosa hecha hoy" : wins + " cosas hechas hoy", 13, "OnPink").At(1)), bar,
                U.Text("Faltan " + (Brain.XpFor(l + 1) - D.Xp) + " puntos para el nivel " + (l + 1), 13, "OnPink"));
            return U.Block(c, "Pink", "PinkEdge", 22, new Thickness(14, 9, 12, 7), 6).M(0, 0, 2, 9);
        }

        FrameworkElement HabitCard(Habit h)
        {
            var now = Clock.Now.Date; bool due = h.Due(now), on = D.FocusHabit == h.Id && brain.Focusing;
            var name = U.Text(h.Title, 16, "Ink", true); name.ToolTip = h.Title;
            var top = U.Cols("auto * auto auto").With(HabitCheck(h), name.At(1).M(4, 0, 6, 0), Flame(h, 25).At(2), U.Bare(U.Icon("pencil", 17, "Soft", 2.4), "Editar " + h.Title, () => Edit(h), 32).At(3).M(4, 0, 0, 0));
            // Los ultimos siete dias; el anillo es hoy
            var dots = U.Row();
            for (int i = 6; i >= 0; i--)
            {
                var d = now.AddDays(-i); bool k = h.Kept(d), sh = h.Shielded.Contains(Clock.DayKey(d));
                var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(i == 0 ? 2.5 : 0) }.Res(Border.BorderBrushProperty, "Ink").Res(Border.BackgroundProperty, k ? "TealEdge" : sh ? "Yellow" : "Well");
                if (k && h.Full(d)) dot.Child = U.Icon("check", 14, "OnEdge", 4.5); else if (k) dot.Child = new Ellipse { Width = 8, Height = 8 }.Res(Shape.FillProperty, "OnEdge"); else if (sh) dot.Child = U.Icon("shield", 13, "OnYellow", 1.5); if (!h.Due(d) && !k) dot.Opacity = .35;
                var dc = U.Col(dot, U.Text("DLMXJVS"[(int)d.DayOfWeek].ToString(), 11, "Soft").M(0, 1, 0, 0)); ((TextBlock)dc.Children[1]).HorizontalAlignment = HorizontalAlignment.Center;
                dc.ToolTip = Cap(d.ToString("dddd", Es)) + ": " + (k ? h.Full(d) ? "hecha" : "versión corta, cuenta igual" : sh ? "la cubrió un escudo" : h.Due(d) ? i == 0 ? "pendiente" : "no salió" : "no tocaba"); dots.Children.Add(dc.M(0, 0, 5, 0));
            }
            FrameworkElement act = h.Minutes > 0 && !h.Full(now) && !on ? U.TextBtn("Empezar", "Yellow", "YellowEdge", "OnYellow", () => { brain.StartHabit(h); Go(today); }, 36, 13) : (FrameworkElement)U.Text(on ? "En curso" : "", 13, "Soft");
            var extra = string.Join("  ·  ", new[] { due ? "" : "hoy no toca", Goal(h), h.At, h.Shields == 0 ? "" : h.Shields == 1 ? "1 escudo" : h.Shields + " escudos" }.Where(x => x != ""));
            var c = U.Col(top, U.Cols("* auto").M(4, 5, 0, 0).With(dots, act.At(1))); if (extra != "") c.Children.Add(U.Text(extra, 12, "Soft").M(4, 3, 0, 0));
            return U.Block(c, "Card", "CardEdge", 18, new Thickness(8, 7, 9, 8), 5).M(0, 0, 2, 8);
        }

        FrameworkElement HabitEditor(Habit h)
        {
            bool isNew = !D.Habits.Contains(h); int min = h.Minutes; var days = new List<int>(h.Days);
            var name = new TextBox { Text = h.Title, MaxLength = 40 }; var nameBox = U.Input(name, "¿Qué quieres sostener?"); ((UIElement)nameBox.Children[1]).Visibility = h.Title == "" ? Visibility.Visible : Visibility.Collapsed;
            var hour = new TextBox { Text = h.At, MaxLength = 5 }; var hourBox = U.Input(hour, "Hora (ej: 19:00)"); ((UIElement)hourBox.Children[1]).Visibility = h.At == "" ? Visibility.Visible : Visibility.Collapsed;
            var msg = U.Wrap("", 13, "Ink"); int[] order = { 1, 2, 3, 4, 5, 6, 0 };
            Action close = () => { editing = null; FillStreaks(); };
            Action save = () =>
            {
                TimeSpan ts; var hs = hour.Text.Trim().Replace('.', ':'); if (hs != "" && !hs.Contains(":")) hs += ":00";
                if (name.Text.Trim() == "") { msg.Text = "Ponle un nombre."; name.Focus(); U.Bump(nameBox, 1.03); return; }
                if (hs != "" && (!TimeSpan.TryParse(hs, out ts) || ts.TotalHours >= 24 || ts < TimeSpan.Zero)) { msg.Text = "Escribe la hora como 19:00, o déjala vacía."; hour.Focus(); U.Bump(hourBox, 1.03); return; }
                if (days.Count == 0) { msg.Text = "Elige al menos un día."; return; }
                hs = hs == "" ? "" : TimeSpan.Parse(hs).ToString(@"hh\:mm"); if (hs != h.At) h.Reminded = "";
                h.Title = name.Text.Trim(); h.SetMinutes(min); h.At = hs; h.Days = days; editing = null; brain.SaveHabit(h); Sound.Play("listo", D.S.Tone, D.S.Volume);
            };
            foreach (var tb in new[] { name, hour }) tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) save(); if (e.Key == Key.Escape) { e.Handled = true; close(); } };
            var btns = U.Row(U.TextBtn("Guardar", "Yellow", "YellowEdge", "OnYellow", save, 42), U.TextBtn("Cancelar", "Well", "CardEdge", "Ink", close, 42).M(8, 0, 0, 0)).M(0, 10, 0, 0);
            if (!isNew)
            {
                Button del = null; del = U.TextBtn("Borrar", "Well", "CardEdge", "Ink", () => { if ((string)del.CommandParameter == "si") { editing = null; brain.DeleteHabit(h); return; } del.CommandParameter = "si"; ((TextBlock)del.Content).Text = "¿Seguro?"; msg.Text = "Se borra la rutina con su historial."; U.Bump(del); }, 42); btns.Children.Add(del.M(8, 0, 0, 0));
            }
            Dispatcher.BeginInvoke(new Action(() => { if (h.Title == "") name.Focus(); }), DispatcherPriority.Loaded);
            return Section(isNew ? "Nueva rutina" : "Editar rutina", nameBox, U.Text("Cuánto", 14).M(0, 10, 0, 5),
                U.Chips(new[] { "Solo marcar", "5 min", "10", "15", "20", "30", "45", "60", "90" }, i => min == new[] { 0, 5, 10, 15, 20, 30, 45, 60, 90 }[i], i => min = new[] { 0, 5, 10, 15, 20, 30, 45, 60, 90 }[i]),
                U.Text("Qué días", 14).M(0, 6, 0, 5), U.Chips(new[] { "L", "M", "X", "J", "V", "S", "D" }, i => days.Contains(order[i]), i => { if (!days.Remove(order[i])) days.Add(order[i]); }),
                U.Text("Recordarme a las", 14).M(0, 6, 0, 5), hourBox, msg.M(0, 6, 0, 0), btns);
        }

        // ================= APARIENCIA =================
        string role = ""; ContentControl lookHost, shapeHost;
        FrameworkElement LookSection()
        {
            lookHost = new ContentControl { Focusable = false }; shapeHost = new ContentControl { Focusable = false }; FillLook();
            return Section("Colores", lookHost);
        }
        void Repaint() { Theme.Apply(D.S); PaintColors(); PaintTheme(); ThemeChanged(); pie.InvalidateVisual(); ribbon.InvalidateVisual(); }
        void FillLook()
        {
            Action keep = () => Store.Save(D);
            var pal = U.Chips(Theme.Palettes, i => D.S.Palette == Theme.Palettes[i], i =>
            {
                var p = Theme.Palettes[i];
                if (p == "Propio" && D.S.Custom.Light.Count == 0) { D.S.Custom.Light = Theme.Base(D.S, false); D.S.Custom.Dark = Theme.Base(D.S, true); }   // parte del que tenias
                D.S.Palette = p; role = ""; Repaint(); keep(); Dispatcher.BeginInvoke(new Action(FillLook));
            });
            var c = U.Col(pal);
            if (D.S.Palette == "Propio")
            {
                c.Children.Add(U.Text("Estás editando el modo", 13, "Soft").M(0, 4, 0, 5));
                c.Children.Add(U.Chips(new[] { "Claro", "Oscuro" }, i => D.S.Dark == (i == 1), i => { D.S.Dark = i == 1; Repaint(); keep(); Dispatcher.BeginInvoke(new Action(FillLook)); }));
                var mine = D.S.Dark ? D.S.Custom.Dark : D.S.Custom.Light; var cur = Theme.Base(D.S, D.S.Dark); var w = new WrapPanel(); var warn = U.Wrap("", 12, "Ink");
                Action check = () => { Color a, b; var now_ = Theme.Base(D.S, D.S.Dark); Theme.TryHex(now_["Ink"], out a); Theme.TryHex(now_["Card"], out b); Color f; Theme.TryHex(now_["Water"], out f); warn.Text = Math.Min(Theme.Contrast(a, b), Theme.Contrast(a, f)) < 4.5 ? "Las letras contrastan poco con el fondo: puede costar leerlas." : ""; };
                for (int i = 0; i < Theme.Roles.Length; i++)
                {
                    var k = Theme.Roles[i]; Color col; Theme.TryHex(cur[k], out col); bool on = role == k;
                    var sw = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10 * Math.Max(.4, Theme.Round)), Background = new SolidColorBrush(col), BorderThickness = new Thickness(2) }.Res(Border.BorderBrushProperty, "Hint");
                    var b = U.Btn(U.Row(sw, U.Text(Theme.RoleNames[i], 13, on ? "OnYellow" : "Ink").M(6, 0, 0, 0)), on ? "Yellow" : "Well", on ? "YellowEdge" : "CardEdge", () => { role = role == k ? "" : k; FillLook(); }, 12, 36).Named("Color de " + Theme.RoleNames[i]); b.Padding = new Thickness(8, 0, 10, 0); b.Tag = new CornerRadius(12 * Theme.Round); w.Children.Add(b.M(0, 0, 6, 6)); if (on) curSwatch = sw;
                }
                c.Children.Add(w);
                if (role != "") { var k = role; c.Children.Add(U.ColorPicker(cur[k], hex => { mine[k] = hex; Color n; Theme.TryHex(hex, out n); curSwatch.Background = new SolidColorBrush(n); Repaint(); check(); saveSoon(); })); }
                c.Children.Add(warn); check();
            }
            lookHost.Content = c; c = new StackPanel();
            c.Children.Add(U.Text("Letra", 14).M(0, 0, 0, 5)); var fonts = Theme.Fonts.Keys.ToList(); bool other = !fonts.Contains(D.S.Font);
            c.Children.Add(U.Chips(fonts.Concat(new[] { other ? D.S.Font : "Otra..." }), i => i < fonts.Count ? D.S.Font == fonts[i] : other, i =>
            {
                if (i < fonts.Count) D.S.Font = fonts[i];
                else using (var f = new System.Windows.Forms.FontDialog { ShowEffects = false, AllowVerticalFonts = false, AllowScriptChange = false }) { if (other) try { f.Font = new System.Drawing.Font(D.S.Font, 12); } catch (ArgumentException) { } try { if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; } catch (ArgumentException) { return; } D.S.Font = f.Font.FontFamily.Name; }
                Restyle();
            }));
            c.Children.Add(U.Text("Forma", 14).M(0, 4, 0, 5)); c.Children.Add(U.Chips(Theme.Shapes, i => D.S.Shape == Theme.Shapes[i], i => { D.S.Shape = Theme.Shapes[i]; Restyle(); }));
            c.Children.Add(U.Toggle("Modo cristal", "Transparente hasta que pasas el cursor", D.S.Glass, v => { D.S.Glass = v; keep(); if (!v) SetGlass(false); }));
            var sl = new Slider { Minimum = 0, Maximum = 100, Value = 100 - D.S.GlassPct, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true }.Named("Transparencia"); sl.ValueChanged += (s, e) => { D.S.GlassPct = 100 - (int)Math.Round(sl.Value); peek = Clock.Now.AddSeconds(1.2); SetGlass(true); saveSoon(); };
            c.Children.Add(U.Cols("auto *").With(U.Text("Transparencia", 14).M(0, 0, 10, 0), sl.At(1)));
            c.Children.Add(U.Toggle("Desenfocar lo de atrás", "Vidrio esmerilado. Apagado, se ve el fondo nítido", D.S.Frost, v => { D.S.Frost = v; keep(); if (D.S.Glass) { peek = Clock.Now.AddSeconds(1.8); SetGlass(true); } }));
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
            double r = 32 * Theme.Round, d = 8 * Theme.Depth; rim.CornerRadius = new CornerRadius(r); rim.Margin = new Thickness(0, 0, 0, d);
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
            if (blur != null && glass) blur.Follow(32 * Theme.Round, 8 * Theme.Depth);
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
            op("Water", p * p); op("Card", .03 + .97 * p); op("Well", .03 + .97 * p); op("White", .06 + .94 * p); op("Rose", .3 + .7 * p); op("Hint", .4 + .6 * p);
            foreach (var k in new[] { "WaterEdge", "CardEdge" }) op(k, p * p * p);
            foreach (var k in new[] { "Pink", "Yellow", "Teal" }) { op(k, .1 + .9 * p); op(k + "Edge", .04 + .96 * p * p * p); }
            // Sobre un fondo de escritorio oscuro la letra va clara, y al reves, aunque el modo sea el otro
            bool dark = D.S.Dark; if (on && p < .75) { var l = Behind(); if (l < .4) dark = true; else if (l > .6) dark = false; }
            var all = Theme.All(D.S, D.S.Dark); var pal = Theme.All(D.S, dark);
            Action<string, Color> to = (k, c) => ((SolidColorBrush)Resources[k]).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(ms)));
            foreach (var k in new[] { "Water", "WaterEdge", "Card", "CardEdge", "Well", "Ink" }) to(k, on ? pal[k] : all[k]);
            foreach (var k in new[] { "OnPink", "OnYellow", "OnTeal", "OnEdge", "Soft", "Hint", "Dark" }) to(k, on ? pal["Ink"] : all[k]);
            to("White", on ? pal["Card"] : all["White"]);
            rim.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? p * (1 - p) * 2 : 0, TimeSpan.FromMilliseconds(ms)));
            if (blur == null) return;
            if (on && D.S.Frost) { blur.Tint(pal["Water"], p * .5); blur.Show(true); blur.Follow(32 * Theme.Round, 8 * Theme.Depth); } else if (on) blur.Show(false); else After(ms + 60, () => { if (!glass) blur.Show(false); });
        }
    }
}
