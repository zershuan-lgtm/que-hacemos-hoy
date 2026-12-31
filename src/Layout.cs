using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace QueHacemosHoy
{
    /// Tarjetas en tantas columnas como entren; cada una va a la mas corta. Las "anchas" ocupan todo el renglon.
    class Masonry : Panel
    {
        public double Min = 280, Gap = 24;
        public static readonly DependencyProperty WideProperty = DependencyProperty.RegisterAttached("Wide", typeof(bool), typeof(Masonry), new FrameworkPropertyMetadata(false));
        Size Lay(double w, bool arrange)
        {
            int n = Math.Max(1, Math.Min(4, (int)((w + Gap) / (Min + Gap)))); double cw = (w - Gap * (n - 1)) / n; var h = new double[n];
            foreach (UIElement c in InternalChildren)
            {
                bool wide = n == 1 || (bool)c.GetValue(WideProperty); if (!arrange) c.Measure(new Size(wide ? w : cw, double.PositiveInfinity));
                if (arrange) U.Top(c, wide ? h.Max() < 1 : h.Min() < 1); if (wide) { double y = h.Max(); if (arrange) c.Arrange(new Rect(0, y, w, c.DesiredSize.Height)); y += c.DesiredSize.Height; for (int i = 0; i < n; i++) h[i] = y; continue; }
                int k = 0; for (int i = 1; i < n; i++) if (h[i] < h[k] - .5) k = i;
                if (arrange) c.Arrange(new Rect(k * (cw + Gap), h[k], cw, c.DesiredSize.Height)); h[k] += c.DesiredSize.Height;
            }
            return new Size(w, h.Max());
        }
        protected override Size MeasureOverride(Size s) { return Lay(double.IsInfinity(s.Width) ? Min : s.Width, false); }
        protected override Size ArrangeOverride(Size s) { Lay(s.Width, true); return s; }
    }

    /// Piezas en fila que bajan de renglon cuando no entran y se estiran para llenar el ancho. MinWidth de cada una manda.
    class Strip : Panel
    {
        public double Gap = 16, RowGap = 10;
        List<List<UIElement>> Rows(double w)
        {
            var rows = new List<List<UIElement>>(); double x = 0;
            foreach (UIElement c in InternalChildren) { double m = ((FrameworkElement)c).MinWidth; if (rows.Count == 0 || x + Gap + m > w) { rows.Add(new List<UIElement>()); x = m; } else x += Gap + m; rows.Last().Add(c); }
            return rows;
        }
        Size Lay(double w, bool arrange)
        {
            double y = 0; foreach (var r in Rows(w))
            {
                double sum = r.Sum(c => ((FrameworkElement)c).MinWidth), k = (w - Gap * (r.Count - 1)) / Math.Max(1, sum), x = 0;
                if (!arrange) foreach (FrameworkElement c in r) c.Measure(new Size(Math.Max(c.MinWidth, c.MinWidth * k), double.PositiveInfinity));
                double h = r.Max(c => c.DesiredSize.Height);
                if (arrange) foreach (FrameworkElement c in r) { c.Arrange(new Rect(x, y, c.MinWidth * k, h)); x += c.MinWidth * k + Gap; }
                y += h + RowGap;
            }
            return new Size(w, Math.Max(0, y - RowGap));
        }
        protected override Size MeasureOverride(Size s) { return Lay(double.IsInfinity(s.Width) ? 300 : s.Width, false); }
        protected override Size ArrangeOverride(Size s) { Lay(s.Width, true); return s; }
    }

    /// Tamano, escala y modo compacto.
    partial class WidgetWindow
    {
        const double MinW = 250, MinH = 220, MiniMin = 130, WideAt = 600, Rad = 26;
        readonly Grid frame = new Grid(), grips = new Grid(), mini = new Grid(); readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        bool Compact { get { return page == mini; } }
        bool Auto { get { return page == mini || page == solo; } }        // el alto lo decide el contenido
        double K { get { return Math.Max(.5, Math.Min(2, (Compact ? D.S.MiniScale : D.S.Scale) / 100.0)); } }

        /// Zona util del monitor donde esta el panel.
        Rect Area()
        {
            var src = PresentationSource.FromVisual(this); if (src == null || src.CompositionTarget == null) return SystemParameters.WorkArea;
            var a = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea; var m = src.CompositionTarget.TransformFromDevice;
            return new Rect(m.Transform(new Point(a.Left, a.Top)), m.Transform(new Point(a.Right, a.Bottom)));
        }
        /// Aplica el tamano y la escala guardados, sin pasarse de la pantalla.
        void Fit()
        {
            double w = Compact ? D.S.MiniW : page == solo ? Math.Min(420, D.S.WinW) : D.S.WinW, h = D.S.WinH, k = K; w = Math.Max(Compact ? MiniMin : MinW, w); h = Math.Max(MinH, h); root.MaxHeight = double.PositiveInfinity;
            if (Desktop && IsLoaded) { var a = Area(); w = Math.Min(w, (a.Width - 12) / k); h = Math.Min(h, (a.Height - 12) / k); root.MaxHeight = (a.Height - 12) / k; }
            zoom.ScaleX = zoom.ScaleY = k; root.Width = w; root.Height = Auto ? double.NaN : h;
        }
        /// Al cambiar de tamano se queda pegado a la esquina mas cercana de la pantalla.
        void OnResized(object s, SizeChangedEventArgs e)
        {
            if (!Desktop || !IsLoaded || edge != "" || e.PreviousSize.Width < 1) return; var a = Area(); var p = e.PreviousSize; var n = e.NewSize; double l = Left, t = Top;
            if (l + p.Width / 2 > a.Left + a.Width / 2) l += p.Width - n.Width; if (t + p.Height / 2 > a.Top + a.Height / 2) t += p.Height - n.Height;
            Inside(l, t, n);
        }
        void Inside(double l, double t, Size n)
        {
            var a = Area(); l = Math.Max(a.Left, Math.Min(a.Right - n.Width, l)); t = Math.Max(a.Top, Math.Min(a.Bottom - n.Height, t));
            if (Math.Abs(l - Left) > .5) Left = l; if (Math.Abs(t - Top) > .5) Top = t;
        }
        void KeepPlace() { if (!Desktop || !IsLoaded) return; if (Compact) { D.S.MiniX = Left; D.S.MiniY = Top; } else { D.S.X = Left; D.S.Y = Top; } }
        void Drag()
        {
            try { DragMove(); } catch (InvalidOperationException) { }
            KeepPlace(); Store.Save(D);
        }

        // ---------- Escala: Ctrl + rueda, Ctrl + mas, menos o cero ----------
        public void SetScale(int v)
        {
            v = Math.Max(60, Math.Min(180, v)); if (Compact) D.S.MiniScale = v; else D.S.Scale = v; Fit(); saveSoon();
        }
        int ScaleNow { get { return Compact ? D.S.MiniScale : D.S.Scale; } }
        void WatchZoom()
        {
            PreviewMouseWheel += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; SetScale(ScaleNow + (e.Delta > 0 ? 5 : -5)); };
            PreviewKeyDown += (s, e) =>
            {
                if (Keyboard.Modifiers != ModifierKeys.Control) return; int d = e.Key == Key.OemPlus || e.Key == Key.Add ? 10 : e.Key == Key.OemMinus || e.Key == Key.Subtract ? -10 : 0;
                if (d != 0) { e.Handled = true; SetScale(ScaleNow + d); } else if (e.Key == Key.D0 || e.Key == Key.NumPad0) { e.Handled = true; SetScale(100); }
            };
        }

        // ---------- Bordes que se arrastran ----------
        string edge = ""; Point from; Native.Box box0;
        void BuildGrips()
        {
            Action<string, HorizontalAlignment, VerticalAlignment, double, double, Cursor> add = (id, h, v, w, t, c) =>
            {
                var g = new Border { Tag = id, Background = Brushes.Transparent, HorizontalAlignment = h, VerticalAlignment = v, Width = w, Height = t, Cursor = c };
                g.MouseLeftButtonDown += (s, e) => { Grab(id); from = Native.Mouse(); g.CaptureMouse(); e.Handled = true; };
                g.MouseMove += (s, e) => { if (g.IsMouseCaptured) { var p = Native.Mouse(); Pull(p.X - from.X, p.Y - from.Y); } };
                g.MouseLeftButtonUp += (s, e) => g.ReleaseMouseCapture(); g.LostMouseCapture += (s, e) => LetGo();
                grips.Children.Add(g);
            };
            double n = double.NaN; var S = HorizontalAlignment.Stretch; var L = HorizontalAlignment.Left; var R = HorizontalAlignment.Right; var T = VerticalAlignment.Top; var B = VerticalAlignment.Bottom; var X = VerticalAlignment.Stretch;
            add("T", S, T, n, 5, Cursors.SizeNS); add("B", S, B, n, 6, Cursors.SizeNS); add("L", L, X, 6, n, Cursors.SizeWE); add("R", R, X, 6, n, Cursors.SizeWE);
            add("TL", L, T, 12, 12, Cursors.SizeNWSE); add("TR", R, T, 12, 12, Cursors.SizeNESW); add("BL", L, B, 14, 14, Cursors.SizeNESW); add("BR", R, B, 16, 16, Cursors.SizeNWSE);
        }
        public void Grab(string id)
        {
            edge = id; box0 = Native.Bounds(this); root.MaxHeight = double.PositiveInfinity; root.Width = double.NaN;
            if (Auto) SizeToContent = SizeToContent.Height; else { SizeToContent = SizeToContent.Manual; root.Height = double.NaN; }
        }
        /// dx y dy en pixeles de pantalla. Mueve y cambia el tamano de una sola vez: asi no tiembla.
        public void Pull(double dx, double dy)
        {
            if (edge == "") return; var src = PresentationSource.FromVisual(this); double px = src.CompositionTarget.TransformToDevice.M11 * K; var a = Area(); double dpi = px / K;
            int l = box0.L, t = box0.T, w = box0.W, h = box0.H, minW = (int)((Compact ? MiniMin : MinW) * px), minH = (int)(MinH * px);
            int maxW = Desktop ? (int)(a.Width * dpi) : 5000, maxH = Desktop ? (int)(a.Height * dpi) : 5000; Func<double, int, int, int> lim = (v, lo, hi) => (int)Math.Max(lo, Math.Min(hi, v));
            if (edge.Contains("R")) w = lim(w + dx, minW, maxW); if (edge.Contains("L")) { w = lim(w - dx, minW, maxW); l = box0.L + box0.W - w; }
            if (!Auto) { if (edge.Contains("B")) h = lim(h + dy, minH, maxH); if (edge.Contains("T")) { h = lim(h - dy, minH, maxH); t = box0.T + box0.H - h; } } else h = Native.Bounds(this).H;
            Native.Move(this, l, t, w, h);
        }
        public void LetGo()
        {
            if (edge == "") return; UpdateLayout(); double w = Math.Round(root.ActualWidth), h = Math.Round(root.ActualHeight);
            if (Compact) D.S.MiniW = w; else { D.S.WinW = w; if (!Auto) D.S.WinH = h; }
            Fit(); SizeToContent = SizeToContent.WidthAndHeight; UpdateLayout(); edge = ""; KeepPlace(); Store.Save(D); Reflow();
        }
        void ResetSize() { if (Compact) { D.S.MiniW = new Settings().MiniW; } else { var s = new Settings(); D.S.WinW = s.WinW; D.S.WinH = s.WinH; D.S.Scale = 100; } Fit(); Store.Save(D); }

        // ---------- Cabecera: en ancho, todo en un renglon ----------
        void LayHead()
        {
            double w = root.ActualWidth; if (w < 1) return; bool wide = w >= WideAt + 90;
            Grid.SetRow(tabs, wide ? 0 : 1); Grid.SetColumn(tabs, wide ? 1 : 0); Grid.SetColumnSpan(tabs, wide ? 1 : 3); tabs.Width = wide ? 390 : double.NaN; tabs.Margin = new Thickness(wide ? 8 : 0, wide ? 0 : 7, wide ? 10 : 0, 0);
            bool small = w < 310; themeBtn.Visibility = small ? Visibility.Collapsed : Visibility.Visible; levelBtn.Visibility = small || !D.S.Game ? Visibility.Collapsed : Visibility.Visible;
            foreach (var b in TabBtns) ((TextBlock)b.Content).FontSize = w < 290 ? 11 : 13; TabGap(w); PaintDate();
        }
        /// El texto de la primera arranca en el margen; el aire se reparte por igual a los dos lados de cada una.
        void TabGap(double w)
        {
            double free = Math.Min(w - 30, 390), text = 0; var all = TabBtns.ToList(); foreach (var b in all) { var t = (TextBlock)b.Content; t.Margin = new Thickness(); t.Measure(new Size(999, 99)); text += t.DesiredSize.Width; }
            double gap = Math.Max(3, Math.Min(20, (free - text) / 4 - .5)); foreach (var b in all) ((TextBlock)b.Content).Margin = new Thickness(gap / 2, 0, gap / 2, 0); tabGrid.Margin = new Thickness(-gap / 2, 0, -gap / 2, 0);
        }
        IEnumerable<Button> TabBtns { get { return new[] { tabToday, tabWeek, tabStreaks, tabProjects, tabActivity }; } }
        void PaintDate() { double w = root.ActualWidth; var t = w < 350 || w >= WideAt + 90 && w < 860 ? Short(Clock.Now) : Cap(Lang.LongDay(Clock.Now)); date.Text = t; }
        static string Short(DateTime d) { return Cap(d.ToString("dddd", Es).Substring(0, 3)) + " " + Lang.Short(d); }
        void MoveBlob(bool anim)
        {
            int i = Index(page); if (i < 0) return; var cols = tabGrid.ColumnDefinitions; double to = cols.Take(i).Sum(c => c.ActualWidth); var t = (TranslateTransform)tabBlob.RenderTransform; var lab = (TextBlock)TabBtns.ElementAt(i).Content; to += lab.Margin.Left; tabBlob.Width = Math.Max(0, cols[i].ActualWidth - lab.Margin.Left - lab.Margin.Right);
            if (anim && U.Motion && tabBlob.IsVisible) t.BeginAnimation(TranslateTransform.XProperty, U.Anim(t.X, to, 240, U.Soft)); else { t.BeginAnimation(TranslateTransform.XProperty, null); t.X = to; }
        }

        // ---------- Hoy: una o dos columnas, y si es bajo se desliza entero ----------
        bool asked;
        void Reflow() { if (asked) return; asked = true; Dispatcher.BeginInvoke(new Action(() => { asked = false; LayoutToday(); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        /// Lo que hay prendido, en renglones: reloj y clima seguidos comparten uno.
        List<string[]> Rows(List<string> on, double width)
        {
            var r = new List<string[]>();
            for (int i = 0; i < on.Count; i++)
            {
                bool pair = width >= 270 && i + 1 < on.Count && (on[i] == "reloj" && on[i + 1] == "clima" || on[i] == "clima" && on[i + 1] == "reloj");
                if (pair) { r.Add(new[] { on[i], on[i + 1] }); i++; } else r.Add(new[] { on[i] });
            }
            return r;
        }
        void LayoutToday()
        {
            double w = pageHost.ActualWidth, h = pageHost.ActualHeight; var on = Mods.On(D.S); bool todo = on.Contains("tareas"), wide = todo && on.Count > 1 && w >= WideAt - 20; double side = wide ? (w - 28) * .46 : w > 1 ? w : 300;
            var others = Rows(on.Where(x => !wide || x != "tareas").ToList(), side); double need = others.Sum(r => r.Max(x => x == "tareas" ? todoTop.DesiredSize.Height : parts[x].DesiredSize.Height));
            bool flow = page == today && !Auto && h > 1 && (wide || !todo ? need > h + 1 : h - need < 110);
            int fit = Math.Max(1, Math.Min(4, (int)((side - 150) / 46))); if (fit != wear) { wear = fit; skyKey = ""; }
            var key = string.Join(",", others.Select(r => string.Join("+", r))) + wide + flow; if (key == modKey) { TickSky(); return; } modKey = key;
            foreach (var p in parts.Values.Concat(new FrameworkElement[] { todoTop, list, undoHost, todoScroll })) { var g = p.Parent as Panel; if (g != null) g.Children.Remove(p); }
            ((Border)todoScroll.Content).Child = null; today.Children.Clear(); today.RowDefinitions.Clear(); today.ColumnDefinitions.Clear();

            half = others.Any(r => r.Length == 2); clockKey = skyKey = ""; var col = new Grid(); bool first = true; int row = 0;
            Action<Grid, UIElement, bool> add = (g, e, star) => { g.RowDefinitions.Add(new RowDefinition { Height = star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }); g.Children.Add(e.At(0, row++)); };
            Action<Grid, bool> tasks = (g, own) => { add(g, todoTop.M(0, first ? 0 : 10, 0, 0), false); if (own) { ((Border)todoScroll.Content).Child = list; add(g, todoScroll, true); } else add(g, list, false); add(g, undoHost, false); };
            foreach (var r in others)
            {
                double gap = first ? 0 : 6; foreach (var x in r) { var p = x == "tareas" ? null : parts[x] as Panel; if (p != null) foreach (UIElement c in p.Children) U.Top(c, first); }
                if (r[0] == "tareas") tasks(col, !flow);
                else if (r.Length == 2) add(col, U.Cols("* 16 *").With(parts[r[0]].M(0, 0, 0, 0).At(0), parts[r[1]].M(0, 0, 0, 0).At(2)).M(0, gap, 0, 0), false);
                else add(col, parts[r[0]].At(0).M(0, gap, 0, 0), false);
                first = false;
            }
            if (on.Count == 0) add(col, U.Wrap(Lang.T("No hay secciones activas. Actívalas en Ajustes.", "No sections are on. Turn them on in Settings."), 14, "Ink").M(4, 8, 4, 0), false);
            if (!todo || wide) add(col, new Border(), true);
            UIElement main = flow ? (UIElement)U.Scroll(col) : col;
            if (!wide) { today.Children.Add(main); TickClock(Clock.Now); TickSky(); return; }
            today.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.46, GridUnitType.Star) }); today.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); today.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.54, GridUnitType.Star) });
            today.Children.Add(main); var right = new Grid(); row = 0; first = true; tasks(right, true); today.Children.Add(right.At(2)); TickClock(Clock.Now); TickSky();
        }
        int wear = 4;

        // ================= MODO COMPACTO =================
        Strip miniRow; Border miniTools; string miniKey = "", miniSkyKey = "", miniEvKey = "", miniTimeKey = ""; public Action QuickAdd;
        ContentControl mSky, mTasks; BubbleText mTime, mDigits, mUse; TextBlock mUseSay, mDay, mEv, mEvWhat, mOn; Button mPlay; ContentControl mBar; Ev mShown;
        public void SetCompact(bool on) { Go(on ? mini : today); }
        public bool IsCompact { get { return D.S.Compact; } }

        void FillMini()
        {
            var on = Mods.MiniOn(D.S); mini.Children.Clear(); miniKey = miniSkyKey = miniEvKey = miniTimeKey = ""; miniRow = new Strip(); mTime = mDigits = mUse = null; mSky = mTasks = null; mEv = null;
            foreach (var id in on)
            {
                FrameworkElement c;
                if (id == "reloj") { mTime = new BubbleText("00:00", 38, "Ink"); mDay = U.Text("", 12.5, "Soft"); c = U.Col(mTime, mDay.M(1, -2, 0, 0)); c.MinWidth = 108; }
                else if (id == "clima") { mSky = new ContentControl { Focusable = false }; c = mSky; c.MinWidth = 108; }
                else if (id == "agenda") { mEv = U.Text("", 17, "Ink", true); mEvWhat = U.Text("", 12.5, "Soft"); c = U.Col(mEv, mEvWhat.M(0, 1, 0, 0)); c.MinWidth = 150; c.Cursor = Cursors.Hand; c.MouseLeftButtonUp += (s, e) => { if (mShown != null && mShown.Link != "" && (mShown.Start - Clock.Now).TotalMinutes < 15) brain.OpenLink(mShown.Link); }; }
                else if (id == "pomodoro")
                {
                    mDigits = new BubbleText("25:00", 25, "Ink") { VerticalAlignment = VerticalAlignment.Center }; mOn = U.Text("", 12, "Soft"); mBar = new ContentControl { Focusable = false };
                    mPlay = U.Btn(U.Icon("play", 15, "OnAct", 2), "Act", "ActEdge", () => brain.PlayPause(), 13, 34, 40); c = U.Cols("auto *").With(mPlay, U.Col(U.Cols("auto *").With(mDigits.M(0, 3, 0, 0), mOn.At(1).M(8, 3, 0, 0)), mBar).At(1).M(10, 0, 0, 0)); c.MinWidth = 180;
                }
                else if (id == "actividad") { mUse = new BubbleText("0 min", 25, "Ink"); mUseSay = U.Text("", 12.5, "Soft"); c = U.Col(mUse, mUseSay.M(1, 0, 0, 0)); c.MinWidth = 130; c.Cursor = Cursors.Hand; c.MouseLeftButtonUp += (s, e) => Go(activity); }
                else { mTasks = new ContentControl { Focusable = false }; c = mTasks; c.MinWidth = 200; }
                c.VerticalAlignment = VerticalAlignment.Center; miniRow.Children.Add(c);
            }
            if (on.Count == 0) miniRow.Children.Add(U.Wrap(Lang.T("Elige qué mostrar en Ajustes.", "Choose what to show in Settings."), 13, "Ink"));
            Func<string, string, Action, Button> tool = (ic, n, a) => U.Bare(U.Icon(ic, 16, "Ink", 2.6), n, a, 26);
            var t = U.Row(tool("plus", Lang.T("Agregar tarea", "Add task"), () => { if (QuickAdd != null) QuickAdd(); else SetCompact(false); }), tool("tune", Lang.T("Elegir qué mostrar", "Choose what to show"), () => { Go(settings); ShowMiniSection(); }), tool("grow", Lang.T("Panel completo", "Full panel"), () => SetCompact(false)));
            miniTools = new Border { Child = t, CornerRadius = new CornerRadius(10 * Theme.Round), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, -8, 0), Opacity = 0 }.Res(Border.BackgroundProperty, "Water");
            miniTools.GotKeyboardFocus += (s, e) => ShowTools(true); miniTools.LostKeyboardFocus += (s, e) => ShowTools(IsMouseOver);
            mini.Children.Add(miniRow); mini.Children.Add(miniTools); FillMiniTasks(); TickMini(Clock.Now); ShowTools(IsMouseOver);
        }
        void ShowTools(bool on) { if (miniTools == null) return; miniTools.IsHitTestVisible = on; miniTools.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(U.Motion ? 130 : 0))); }

        void FillMiniTasks()
        {
            if (mTasks == null) return; var c = new StackPanel(); var habits = brain.DueToday.Where(h => !h.Full(Clock.Now)).ToList(); var tasks = brain.Visible().Where(t => !t.Done).ToList(); int max = Math.Max(1, D.S.MiniTasks), n = 0;
            // La que esta en foco va primero; despues tareas y rutinas.
            foreach (var t in tasks) { if (n == max) break; n++; bool f = t.Id == D.FocusTask; var x = U.Text(t.Next != null ? t.Next.Title : t.Title, 14, "Ink", f); x.ToolTip = t.Title; c.Children.Add(U.Cols("auto * auto").With(TaskCheck(t, x, false), x.At(1).M(4, 0, 4, 0), U.Text(t.At, 12, "Soft").At(2))); }
            foreach (var h in habits) { if (n == max) break; n++; var x = U.Text(h.Title, 14, "Ink"); x.ToolTip = h.Title; c.Children.Add(U.Cols("auto * auto").With(HabitCheck(h), x.At(1).M(4, 0, 4, 0), U.Text(Goal(h), 12, "Soft").At(2))); }
            int left = tasks.Count + habits.Count - n; if (n == 0) c.Children.Add(U.Text(D.Tasks.Count == 0 && D.Habits.Count == 0 ? Lang.T("Sin tareas para hoy", "No tasks for today") : Lang.T("Todo hecho", "All done"), 14, "Ink")); if (left > 0) c.Children.Add(U.Text((Lang.En ? left + " more" : "y " + left + " más"), 12, "Soft").M(38, 1, 0, 0));
            mTasks.Content = c;
        }

        void TickMini(DateTime now)
        {
            if (page != mini || miniRow == null) return;
            var k = now.ToString("dHHmm"); if (mTime != null && k != miniKey) { miniKey = k; mTime.Set(now.ToString("HH:mm")); mDay.Text = Short(now); string p, a; double d; mDay.ToolTip = DayContext(now, D.S.DayFrom, D.S.DayTo, out p, out a, out d); }
            if (mUse != null) { var ut = D.Track ? Total(Act.Day(now).Total) : Lang.T("Apagado", "Off"); if (ut != mUse.Text || mUseSay.Text == "") { mUse.Set(ut, false); mUseSay.Text = UseSays(now); mUseSay.ToolTip = mUseSay.Text; } }
            if (mSky != null)
            {
                var s = Sky; var sk = D.S.City + s.Error + (s.Ready ? s.LastSync.Value.Ticks : 0);
                if (sk != miniSkyKey)
                {
                    miniSkyKey = sk; UIElement c; string tip = null;
                    if (s.Ready) { var ad = s.Advice(); var r = U.Row(Art.Draw(Weather.Icon(s.Now.Code, s.Now.Sun), 36), new BubbleText(Weather.Deg(s.Now.Temp), 26, "Ink").M(4, 4, 0, 0)); foreach (var i in ad.Items.Take(1)) r.Children.Add(Art.Draw(i, 25).M(3, 6, 0, 0)); c = U.Col(r, U.Text(ad.Title, 12.5, "Soft").M(1, 3, 0, 0)); tip = D.S.City + ". " + Weather.Say(s.Now.Code) + "."; }
                    else c = U.Cols("auto *").With(Art.Draw("parcial", 36), U.Wrap(D.S.City == "" ? Lang.T("Elige tu ciudad", "Choose your city") : s.Error != "" ? Lang.T("Sin datos", "No data") : Lang.T("Cargando...", "Loading..."), 12.5).At(1).M(7, 0, 0, 0));
                    var b = new Button { Content = c, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = tip }.Named(D.S.City == "" ? Lang.T("Elegir ciudad", "Choose city") : Lang.T("Ver clima", "View weather")); b.Click += (o, e) => Go(forecast); mSky.Content = b;
                }
            }
            if (mEv != null)
            {
                var ag = brain.Agenda; var cur = ag.Current(now); var nx = ag.Next(now); var ev = nx != null && (cur == null || (nx.Start - now).TotalMinutes <= 15) ? nx : cur ?? nx; mShown = ev;
                var ek = (ev == null ? "-" + ag.Connected : ev.Key) + now.ToString("dHHmm");
                if (ek != miniEvKey) { miniEvKey = ek; mEv.Text = ev == null ? ag.Connected || ag.Events.Count > 0 ? Lang.T("Sin eventos", "No events") : Lang.T("Sin calendario", "No calendar") : ev.Start <= now ? Lang.T("Ahora", "Now") : When(ev, now); mEvWhat.Text = ev == null ? ag.Connected ? Lang.T("No hay próximos eventos con hora", "No upcoming timed events") : Lang.T("Conéctalo en Ajustes", "Connect it in Settings") : ev.Start.ToString("HH:mm") + "  " + ev.Title; mEvWhat.ToolTip = ev == null ? null : ev.Title; }
            }
            if (mDigits != null)
            {
                int s = (int)Math.Ceiling(brain.SecondsLeft - .001); mDigits.Set((s / 60).ToString("00") + ":" + (s % 60).ToString("00"), false); bool idle = D.Phase == Phase.Idle;
                var tk = D.Phase + "" + D.Running + D.FocusTask + D.FocusHabit + D.FocusPart + (idle ? 0 : s / 15);
                if (tk != miniTimeKey)
                {
                    miniTimeKey = tk; mPlay.Content = U.Icon(D.Running ? "pause" : "play", 15, "OnAct", 2.4); mPlay.Named(D.Running ? Lang.T("Pausar", "Pause") : idle ? Lang.T("Empezar", "Start") : Lang.T("Continuar", "Resume")); mPlay.ToolTip = D.Running ? Lang.T("Pausar", "Pause") : idle ? Lang.T("Empezar foco", "Start focus") : Lang.T("Continuar", "Resume");
                    mOn.Text = idle ? "" : D.Phase != Phase.Focus ? Lang.T("Descanso", "Break") : brain.FocusPart != null ? brain.FocusPart.Title : brain.FocusHabit != null ? brain.FocusHabit.Title : brain.FocusTask != null ? brain.FocusTask.Title : D.Running ? Lang.T("Foco", "Focus") : Lang.T("En pausa", "Paused"); mOn.ToolTip = mOn.Text == "" ? null : mOn.Text;
                    mBar.Content = idle || D.TotalSec <= 0 ? null : Meter(1 - s / D.TotalSec, "Well", "Accent", 3).M(1, 3, 0, 0);
                }
            }
        }
        static string When(Ev ev, DateTime now)
        {
            var mins = (ev.Start - now).TotalMinutes; var d = (ev.Start.Date - now.Date).Days; return d == 0 || mins < 180 ? Lang.T("En ", "In ") + Brain.Ago(mins) : d == 1 ? Lang.T("Mañana", "Tomorrow") : Cap(ev.Start.ToString("dddd", Es));
        }

        // ---------- Ajustes de tamano y de modo compacto ----------
        FrameworkElement miniSection;
        void ShowMiniSection() { Dispatcher.BeginInvoke(new Action(() => { if (miniSection != null && page == settings) settingsScroll.ScrollToVerticalOffset(settingsScroll.VerticalOffset + miniSection.TranslatePoint(new Point(), settingsScroll).Y - 2); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        FrameworkElement MiniSection()
        {
            var host = new ContentControl { Focusable = false }; FillPick(host, true);
            return miniSection = Section(Lang.T("Modo compacto", "Compact mode"), U.Wrap(Lang.T("Muestra solo lo que elijas: en una fila si el panel es ancho, en una columna si es angosto.", "Shows only what you choose: in a row when the panel is wide, in a column when it's narrow."), 13).M(0, 0, 0, 4), host,
                U.Stepper(Lang.T("Tareas visibles", "Visible tasks"), "", () => D.S.MiniTasks, v => { D.S.MiniTasks = v; Store.Save(D); }, 1, 1, 10),
                Left_(U.TextBtn(Lang.T("Usar modo compacto", "Use compact mode"), "Act", "ActEdge", "OnAct", () => SetCompact(true), 36, 13).M(0, 7, 0, 0)));
        }
        FrameworkElement SizeSection()
        {
            return Section(Lang.T("Tamaño", "Size"), U.Wrap(Lang.T("Arrastra un borde para cambiar el ancho o el alto. Ctrl + rueda del ratón cambia la escala.", "Drag an edge to change the width or height. Ctrl + mouse wheel changes the scale."), 13).M(0, 0, 0, 4),
                U.Stepper(Lang.T("Escala", "Scale"), Lang.Pct(0).Substring(1), () => D.S.Scale, v => { if (page == settings) SetScale(v); }, 10, 60, 180),
                Left_(U.TextBtn(Lang.T("Volver al tamaño original", "Reset size"), "Card", "CardEdge", "Ink", () => { ResetSize(); FillSettings(); }, 34, 13).M(0, 6, 0, 0)));
        }
        /// Lista de partes con flechas e interruptor: sirve para Hoy y para el modo compacto.
        void FillPick(ContentControl host, bool small, string moved = null)
        {
            var c = new StackPanel(); var o = small ? Mods.MiniOrder(D.S) : Mods.Order(D.S); var on = small ? D.S.MiniMods : D.S.Modules; var tail = small ? Lang.T(" en compacto", " in compact mode") : "";
            foreach (var x in o)
            {
                var id = x; int i = o.IndexOf(id); Action<int> go = by => { Mods.Move(D.S, id, by, small); brain.Save(); FillPick(host, small, id); };
                var up = U.Bare(U.Icon("up", 14, "Ink", 3), Lang.T("Subir ", "Move up: ") + Mods.Name(id) + tail, () => go(-1), 28); var dn = U.Bare(U.Icon("down", 14, "Ink", 3), Lang.T("Bajar ", "Move down: ") + Mods.Name(id) + tail, () => go(1), 28); up.IsEnabled = i > 0; dn.IsEnabled = i < o.Count - 1; up.Opacity = i > 0 ? 1 : .3; dn.Opacity = i < o.Count - 1 ? 1 : .3;
                var tg = (Grid)U.Toggle(Mods.Name(id), "", on.Contains(id), v => { on.Remove(id); if (v) on.Add(id); brain.Save(); }); tg.Children[1].Named_(Mods.Name(id) + tail);
                var r = U.Cols("auto auto *").With(up, dn.At(1).M(0, 0, 8, 0), tg.At(2)); c.Children.Add(r); if (id == moved) U.PopIn(r, 0, .95);
            }
            host.Content = c;
        }
    }
}
