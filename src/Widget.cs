using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    partial class WidgetWindow : Window
    {
        static CultureInfo Es { get { return Lang.Culture; } }
        readonly Brain brain; readonly Data D;
        readonly Grid root = new Grid();
        readonly Confetti confetti = new Confetti();
        readonly TextBlock date = U.Text("", 14, "Ink");
        readonly Grid pageHost = new Grid();
        readonly Grid today, week, streaks, settings;
        readonly Button tabToday, tabWeek, tabStreaks, tabProjects, tabActivity, tuneBtn, themeBtn;
        readonly Border tabBlob; readonly Grid tabs, tabGrid, head, body;
        Border themeIcon;
        Grid page;
        public bool Desktop = true;            // false en las capturas de prueba
        public Action<bool> SetAutoRun = b => { }; public Func<bool> GetAutoRun = () => false;
        public Action InstallMe;               // null si ya esta instalada
        public Action ThemeChanged = () => { };

        public WidgetWindow(Brain b)
        {
            brain = b; D = b.D;
            Title = Lang.T("¿Qué hacemos hoy?", "What are we doing today?"); WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; FontFamily = U.Body;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            // Cabecera: fecha, nivel y botones. De ahi se arrastra la ventana.
            themeIcon = new Border();
            themeBtn = U.Bare(themeIcon, Lang.T("Modo claro u oscuro", "Light or dark mode"), FlipTheme, 30);
            var miniBtn = U.Bare(U.Icon("mini", 18, "Ink", 2.4), Lang.T("Modo compacto", "Compact mode"), () => SetCompact(true), 30);
            tuneBtn = U.Bare(U.Icon("tune", 18, "Ink", 2.6), Lang.T("Ajustes", "Settings"), () => Go(page == settings ? Home : settings), 30);
            var buttons = U.Row(BuildLevel().M(0, 0, 4, 0), themeBtn, miniBtn, tuneBtn).M(0, 0, -5, 0);
            

            // Pestanas
            tabBlob = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform() }.Res(Border.BackgroundProperty, "Ink");
            tabToday = U.Bare(U.Text(Lang.T("Hoy", "Today"), 13, "Ink"), Lang.T("Hoy", "Today"), () => Go(today)); tabWeek = U.Bare(U.Text(Lang.T("Semana", "Week"), 13, "Soft"), Lang.T("Semana", "Week"), () => Go(week)); tabStreaks = U.Bare(U.Text(Lang.T("Rachas", "Streaks"), 13, "Soft"), Lang.T("Rachas", "Streaks"), () => { if (page == streaks && editing != null) { editing = null; FillStreaks(); } else Go(streaks); }); tabProjects = U.Bare(U.Text(Lang.T("Proyectos", "Projects"), 13, "Soft"), Lang.T("Proyectos", "Projects"), () => { if (page == projects && projView != "") ShowProj(""); else Go(projects); }); tabActivity = U.Bare(U.Text(Lang.T("Actividad", "Activity"), 13, "Soft"), Lang.T("Actividad", "Activity"), () => Go(activity));
            foreach (var t in TabBtns) { t.Template = U.TabT; t.Width = double.NaN; t.Height = 29; t.VerticalAlignment = VerticalAlignment.Top; t.ToolTip = null; var me = t; t.MouseEnter += (s, e) => ((TextBlock)me.Content).Res(TextBlock.ForegroundProperty, "Ink"); t.MouseLeave += (s, e) => PaintTabs(); }
            tabGrid = U.Cols("auto auto auto auto auto").With(tabBlob, tabToday, tabWeek.At(1), tabStreaks.At(2), tabProjects.At(3), tabActivity.At(4)); Grid.SetColumnSpan(tabBlob, 5); tabGrid.SizeChanged += (s, e) => { if (page != null) MoveBlob(false); };
            tabs = new Grid { Height = 34 }.With(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom }.Res(Border.BackgroundProperty, "Line"), tabGrid);

            head = U.Cols("* auto auto").M(0, 0, 0, 14).With(date, tabs, buttons.At(2)); head.Background = Brushes.Transparent; head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body = new Grid { Background = Brushes.Transparent }; body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition());
            body.With(head, pageHost.At(0, 1));
            // En compacto se arrastra de cualquier lugar vacio; doble clic lo agranda.
            body.MouseLeftButtonDown += (s, e) => { if (e.Handled || !Compact && e.GetPosition(head).Y > head.ActualHeight) return; if (e.ClickCount == 2 && Compact) { SetCompact(false); return; } Drag(); };
            root.Children.Add(U.Block(body, "Water", "WaterEdge", Rad, new Thickness(0), 8)); BuildGrips();
            root.Children.Add(rim); root.Children.Add(confetti); root.Children.Add(grips); PaintColors();
            frame.LayoutTransform = zoom; frame.Children.Add(root); root.SizeChanged += (s, e) => { if (e.WidthChanged) LayHead(); }; pageHost.SizeChanged += (s, e) => { if (page == today) Reflow(); };
            SizeChanged += OnResized; WatchZoom(); MouseEnter += (s, e) => ShowTools(true); MouseLeave += (s, e) => ShowTools(false);
            Content = frame;

            today = BuildToday(); foreach (var x in parts.Values.Concat(new[] { todoTop })) x.SizeChanged += (s, e) => { if (page == today && e.HeightChanged) Reflow(); }; week = new Grid(); streaks = new Grid(); settings = new Grid();
            Go(Home, false);

            brain.Changed += OnChanged; brain.Ticked += OnTick; brain.Gained += FlyPoints; brain.Sky.Changed += OnSky; brain.Agenda.Changed += OnAgenda; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnScreens;
            Closed += (s, e) => { brain.Changed -= OnChanged; brain.Ticked -= OnTick; brain.Gained -= FlyPoints; brain.Sky.Changed -= OnSky; brain.Agenda.Changed -= OnAgenda; Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnScreens; if (blur != null) blur.Dispose(); };
            Loaded += (s, e) => { Place(); LayHead(); WatchGlass(); };
            PreviewMouseDown += (s, e) => brain.Touch();
            PreviewKeyDown += (s, e) => { brain.Touch(); if (e.Key == Key.Escape && !renaming && Back()) e.Handled = true; };
            Deactivated += (s, e) => { if (Desktop && !D.S.OnTop) Native.ToBottom(this); };
            OnChanged();
        }

        /// Cambio de monitor o de resolucion: espera a que Windows termine y vuelve a un lugar visible.
        void OnScreens(object s, EventArgs e) { Dispatcher.BeginInvoke(new Action(() => After(1000, () => { if (IsLoaded) Place(); }))); }
        void Place()
        {
            if (!Desktop) return;
            Fit(); UpdateLayout(); var wa = SystemParameters.WorkArea; double w = ActualWidth, h = ActualHeight;
            double x = Compact ? D.S.MiniX ?? double.NaN : D.S.X, y = Compact ? D.S.MiniY ?? double.NaN : D.S.Y;
            // Si la posicion guardada quedo fuera (otro monitor), vuelve a su esquina.
            bool visible = !double.IsNaN(x) && !double.IsNaN(y) && x > SystemParameters.VirtualScreenLeft - w / 2 && y > SystemParameters.VirtualScreenTop - 40
                && x < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 && y < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80;
            Left = visible ? x : wa.Right - w - 28; Top = visible ? y : wa.Top + (wa.Height - h) / 2; if (visible) Inside(Left, Top, new Size(w, h));
            Native.ToolWindow(this, false); ApplyLayer();
        }
        public void ApplyLayer()
        {
            if (!Desktop) return;
            Topmost = D.S.OnTop; Native.StickToDesktop(this, !D.S.OnTop);
            if (!D.S.OnTop) Native.ToBottom(this);
        }
        public void Reveal() { Show(); Topmost = true; Topmost = D.S.OnTop; Activate(); Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); }
        public void OpenSettings() { Reveal(); Go(settings); }
        /// Abrir no cambia la vista elegida: en compacto o con una sola tarea, se queda ahi.
        public void OpenToday() { Reveal(); Go(Home); if (page == today) entry.Focus(); }
        /// Esc retrocede un paso: primero cierra lo abierto dentro de la pagina y despues vuelve al inicio.
        bool Back()
        {
            if (page == streaks && editing != null) { editing = null; FillStreaks(); return true; }
            if (page == projects && projView != "") { ShowProj(""); return true; }
            if (page == Home || page == today && openTask != "") return false; Go(Home); return true;
        }
        /// Lo que no se puede deshacer pide un segundo clic en el mismo lugar.
        Button Twice(double icon, string name, Action act, double size = 30)
        {
            Button b = null; int at = 0; bool sure = false; b = U.Bare(U.Icon("x", icon, "Ink"), name, () =>
            {
                if (sure) { if (unchecked(Environment.TickCount - at) > 350) act(); return; }      // un doble clic no confirma
                sure = true; at = Environment.TickCount; var ask = Lang.T("Confirmar: ", "Confirm: ") + name; b.Width = double.NaN; b.Content = U.Text(name.Split(' ')[0], 12.5, "Ink").M(8, 0, 8, 0); b.Named(ask).ToolTip = ask;
                After(4000, () => { sure = false; b.Width = size; b.Content = U.Icon("x", icon, "Ink"); b.Named(name).ToolTip = name; });
            }, size); return b;
        }
        public void ShowPage(string p) { Go(p == "semana" ? week : p == "rachas" ? streaks : p == "proyectos" ? projects : p == "actividad" ? activity : p == "clima" ? forecast : p == "ajustes" ? settings : p == "solo" ? solo : p == "compacto" ? mini : today, false); }
        public Grid Root { get { return root; } }

        void Go(Grid p, bool anim = true)
        {
            if (p == page) return;
            var was = page; if (was == streaks) editing = null; bool side = Index(p) >= 0 && was != null && Index(was) >= 0; int dir = side ? Index(p) < Index(was) ? -1 : 1 : 0;
            if (p == today || p == solo || p == mini) { bool one = p == solo, small = p == mini; if (D.S.Solo != one || D.S.Compact != small) { D.S.Solo = one; D.S.Compact = small; if (one) openTask = ""; Store.Save(D); } }
            bool jump = was != null && (p == mini) != (was == mini); if (jump) KeepPlace();
            page = p; pageHost.Children.Clear(); bool c = p == mini; head.Visibility = c ? Visibility.Collapsed : Visibility.Visible; tabs.Visibility = p == solo ? Visibility.Collapsed : Visibility.Visible;
            body.Margin = c ? new Thickness(15, 11, 15, 12) : new Thickness(15, 10, 15, 14); foreach (Border g in grips.Children) { var id = (string)g.Tag; g.Visibility = (c || p == solo) && (id == "T" || id == "B") ? Visibility.Collapsed : Visibility.Visible; }
            Fit(); pageHost.Children.Add(p);
            if (p == solo) FillSolo(); if (p == mini) FillMini();
            if (p == week) FillWeek(); if (p == streaks) FillStreaks(); if (p == projects) FillProjects(); if (p == activity) FillActivity(); if (p == settings) FillSettings(); if (p == forecast) FillForecast(); if (p == today) Reflow();
            if (jump && Desktop && IsLoaded) { UpdateLayout(); var x = c ? D.S.MiniX : D.S.X; var y = c ? D.S.MiniY : D.S.Y; if (x.HasValue && y.HasValue && !double.IsNaN(x.Value) && !double.IsNaN(y.Value)) Inside(x.Value, y.Value, new Size(ActualWidth, ActualHeight)); }
            if (anim) U.SlideIn(p, dir * 26, dir == 0 ? 12 : 0);
            bool on = Index(p) >= 0; bool blobWas = tabBlob.Visibility == Visibility.Visible; tabBlob.Visibility = on ? Visibility.Visible : Visibility.Hidden; if (on) MoveBlob(anim && blobWas && side);
            PaintTabs();
            tuneBtn.Content = U.Icon(p == settings ? "x" : "tune", 18, "Ink", 2.6);
        }

        void PaintTabs() { int i = Index(page), k = 0; foreach (var b in TabBtns) ((TextBlock)b.Content).Res(TextBlock.ForegroundProperty, i == k++ || b.IsMouseOver ? "Ink" : "Soft"); }
        int Index(Grid p) { return p == today ? 0 : p == week ? 1 : p == streaks ? 2 : p == projects ? 3 : p == activity ? 4 : -1; }

        void FlipTheme()
        {
            // Foto del modo anterior, que se va abriendo en circulo desde el boton.
            var shot = new RenderTargetBitmap((int)(root.ActualWidth * 1.5), (int)(root.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); shot.Render(root);
            D.S.Dark = !D.S.Dark; Theme.Apply(D.S); PaintColors(); Store.Save(D); ThemeChanged(); PaintTheme(); OnTick();
            pie.InvalidateVisual(); ribbon.InvalidateVisual();
            if (!U.Motion) return;
            var hole = new EllipseGeometry(themeIcon.TranslatePoint(new Point(9, 9), root), 0, 0);
            var img = new Image { Source = shot, Width = root.ActualWidth, Height = root.ActualHeight, IsHitTestVisible = false, Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, root.ActualWidth, root.ActualHeight)), hole) };
            root.Children.Add(img);
            var a = U.Anim(0, root.ActualWidth + root.ActualHeight, 420, new CubicEase { EasingMode = EasingMode.EaseInOut }); a.Completed += (s, e) => root.Children.Remove(img);
            hole.BeginAnimation(EllipseGeometry.RadiusXProperty, a); hole.BeginAnimation(EllipseGeometry.RadiusYProperty, a);
            U.Bump(themeIcon, 1.5);
        }
        void PaintTheme() { themeIcon.Child = U.Icon(D.S.Dark ? "sun" : "moon", 18, "Ink", 2.2); }

        // ================= HOY =================
        readonly DayRibbon ribbon = new DayRibbon { Height = 40 };
        readonly Grid nextHost = new Grid();
        BubbleText whenText; TextBlock whatText; Button joinBtn; Ev shownEv; string nextMode = "";
        readonly PieClock pie = new PieClock { Width = 104, Height = 104 };
        readonly BubbleText digits = new BubbleText("25:00", 42, "OnPink");
        readonly TextBlock phase = U.Text("", 13, "OnPink");
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly ContentControl under = new ContentControl { Focusable = false, MinHeight = 28 };
        readonly BubbleText miniDigits = new BubbleText("25:00", 26, "Ink"); readonly ContentControl miniUnder = new ContentControl { Focusable = false }; FrameworkElement timerBig, timerMini;
        readonly ContentControl controls = new ContentControl { Focusable = false };
        readonly StackPanel list = new StackPanel();
        readonly TextBox entry = new TextBox { MaxLength = 160 };
        readonly TextBlock count = U.Text("", 13, "Soft");
        string ribbonKey = "", pieKey = "", controlsKey = "", underKey = "", dotsKey = "", justAdded = "";
        Border undoHost = new Border();
        DispatcherTimer undoTimer;

        Grid BuildToday()
        {
            var g = new Grid();
            
            var timerRight = U.Col(U.Cols("auto * auto").With(phase, dots.At(2)), digits.M(0, 0, 0, 0), under, controls).M(12, 0, 0, 0);
            timerBig = U.Block(U.Cols("auto *").With(pie, timerRight.At(1)), "Pink", "PinkEdge", 20, new Thickness(14, 12, 14, 12), 6); timerBig.Visibility = Visibility.Collapsed;
            // Arrancar es lo que mas cuesta: Lang.T("Solo 5", "Just 5") es una puerta chiquita.
            Action<double> begin = m => { var fh = brain.FocusHabit; if (brain.FocusPart != null) brain.StartPart(brain.FocusPart, m); else if (fh != null) brain.StartHabit(fh, m); else brain.StartPhase(Phase.Focus, m); };
            var five = U.TextBtn(Lang.T("Solo 5", "Just 5"), "Card", "CardEdge", "Ink", () => begin(5), 30, 13).Named(Lang.T("Solo 5 minutos", "Just 5 minutes")); five.Padding = new Thickness(10, 0, 10, 0); five.ToolTip = Lang.T("Empieza un foco de 5 minutos", "Starts a 5-minute focus");
            var play = U.Btn(U.Icon("play", 15, "OnAct", 2), "Act", "ActEdge", () => brain.PlayPause(), 12, 32, 38).Named(Lang.T("Empezar", "Start")); play.ToolTip = Lang.T("Empezar foco", "Start focus");
            Func<string, string, int, Button> tiny = (t, n, m) => { var b = U.Btn(U.Text(t, 13, "Soft"), "Card", "CardEdge", () => brain.AddMinutes(m), 10, 30, 30, "").Named(n); b.ToolTip = n; return b; };
            var less = tiny("−5", Lang.T("Restar 5 minutos", "Remove 5 minutes"), -5); var plus = tiny("+5", Lang.T("Sumar 5 minutos", "Add 5 minutes"), 5);
            timerMini = U.Block(U.Col(U.Cols("auto * auto auto auto").With(play, miniDigits.At(1).M(10, 3, 0, 0), less.At(2), plus.At(3).M(5, 0, 0, 0), five.At(4).M(8, 0, 0, 0)), miniUnder), "Card", "CardEdge", 18, new Thickness(), 6);
            miniDigits.VerticalAlignment = VerticalAlignment.Center; var timer = new Grid().With(timerMini, timerBig);
            timer.SizeChanged += (s, e) => { double w = e.NewSize.Width; pie.Visibility = w < 280 ? Visibility.Collapsed : Visibility.Visible; less.Visibility = plus.Visibility = w < 285 ? Visibility.Collapsed : Visibility.Visible; };

            Action add = () =>
            {
                var t = brain.AddTask(entry.Text);
                if (t == null) { U.Bump(entry, 1.03); return; }
                entry.Clear(); entry.Focus();
            };
            entry.KeyDown += (s, e) => { if (e.Key == Key.Enter) { justAdded = "?"; add(); } };
            var addRow = new Grid().M(0, 4, 0, 7).With(U.Input(entry, Lang.T("Nueva tarea (ej: llamar a Ana 18:30)", "New task (e.g. call Ana 18:30)"), 38), Right(U.Bare(U.Icon("plus", 17, "Ink", 2.2), Lang.T("Agregar tarea", "Add task"), () => { justAdded = "?"; add(); }, 30)).M(0, 0, 4, 0));
            entry.Padding = new Thickness(10, 0, 38, 0); ((FrameworkElement)((Grid)addRow.Children[0]).Children[1]).M(13, 0, 38, 0);
            diceBtn = U.Bare(U.Icon("dice", 16, "Soft", 2), Lang.T("Elegir una tarea al azar", "Pick a random task"), Roll, 30);
            var one = U.Bare(U.Icon("one", 16, "Soft", 2), Lang.T("Ver una sola tarea", "Show one task only"), () => Go(solo), 30);
            var todoHead = U.Cols("auto * auto auto").With(U.Text(Lang.T("Tareas", "Tasks"), 15, "Ink", true), count.At(1).M(8, 1, 0, 0), diceBtn.At(2), one.At(3));
            var top = U.Col(todoHead, addRow);
            parts["reloj"] = clockHost; parts["clima"] = skyHost; parts["agenda"] = nextHost; parts["pomodoro"] = timer; parts["actividad"] = useHost; todoTop = top; todoScroll = U.Scroll(list);
            return g;
        }

        void OnChanged()
        {
            PaintTheme(); PaintLevel(); LayoutToday(); if (!renaming) FillTasks(); OnTick();
            if (page == week) FillWeek(); if (page == streaks && editing == null) FillStreaks(); OnProjects(); OnActivity();
            if (page == settings) PaintCalendars(); if (page == solo) FillSolo(); if (page == mini) { FillMiniTasks(); TickMini(Clock.Now); }
        }

        /// Llego el calendario: las tareas no cambiaron, no hace falta rehacerlas.
        void OnAgenda() { OnTick(); if (page == week) FillWeek(); if (page == settings) PaintCalendars(); }
        bool renaming;

        void OnTick()
        {
            var now = Clock.Now;
            PaintDate();
            TickClock(now); TickSky(); TickNext(now); TickTimer(now); TickSolo(now); TickProjects(); TickActivity(now); TickMini(now);
        }

        void TickNext(DateTime now)
        {
            var ag = brain.Agenda;
            var cur = ag.Current(now); var nx = ag.Next(now);
            // Lo que esta por empezar pesa mas que lo que ya esta en curso.
            var ev = nx != null && (cur == null || (nx.Start - now).TotalMinutes <= 15) ? nx : cur ?? nx;
            string mode = !ag.Connected && ag.Events.Count == 0 ? "cta" : ev == null ? "libre" : "ev";
            if (mode != nextMode)
            {
                nextMode = mode; nextHost.Children.Clear(); shownEv = null;
                UIElement c;
                if (mode == "cta")
                    c = U.Cols("* auto").With(U.Col(U.Text(Lang.T("Próximo evento", "Next event"), 15, "Ink", true), U.Text(Lang.T("Conecta tu calendario", "Connect your calendar"), 13, "Soft")), U.TextBtn(Lang.T("Conectar", "Connect"), "Act", "ActEdge", "OnAct", () => Go(settings), 32, 13).Named(Lang.T("Conectar calendario", "Connect calendar")).At(1).M(8, 0, 0, 0));
                else
                {
                    whenText = new BubbleText("", 21, "Ink"); whatText = U.Text("", 13, "Soft");
                    joinBtn = U.TextBtn(Lang.T("Entrar", "Join"), "Act", "ActEdge", "OnAct", () => { if (shownEv != null) brain.OpenLink(shownEv.Link); }, 34, 13);
                    var parent = ribbon.Parent as Panel; if (parent != null) parent.Children.Remove(ribbon);
                    c = U.Col(U.Cols("* auto").With(U.Col(whenText, whatText.M(0, 1, 6, 0)), joinBtn.At(1)), ribbon.M(0, 9, 0, 0));
                }
                nextHost.Children.Add(U.Block(c, "Card", "CardEdge", 18, new Thickness(12, 8, 12, 7), 6));
            }
            if (mode == "cta") return;
            shownEv = ev;
            if (ev == null)
            {
                whenText.Set(Lang.T("Sin eventos", "No events")); whatText.Text = ag.Error != "" ? ag.Error : ag.LastSync == null && ag.Connected ? Lang.T("Cargando...", "Loading...") : Lang.T("No hay próximos eventos con hora.", "No upcoming timed events.");
                whatText.ToolTip = ag.Error == "" ? null : ag.Error; joinBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                bool on = ev.Start <= now; var mins = (ev.Start - now).TotalMinutes;
                whenText.Set(on ? Lang.T("Ahora", "Now") : When(ev, now));
                whatText.Text = ev.Start.ToString("HH:mm") + Lang.T(" a ", " to ") + ev.End.ToString("HH:mm") + "  " + ev.Title; whatText.ToolTip = ev.Title + (ev.Place == "" ? "" : "\n" + ev.Place) + (ag.Error == "" ? "" : "\n" + ag.Error);
                joinBtn.Visibility = ev.Link != "" && mins < 15 ? Visibility.Visible : Visibility.Collapsed;
            }
            var evs = ag.Day(now); ribbon.Visibility = evs.Any(e => !e.AllDay) ? Visibility.Visible : Visibility.Collapsed; var rk = now.ToString("dHHmm") + string.Join(",", evs.Select(e => e.Key + e.End.Ticks));
            if (rk != ribbonKey) { ribbonKey = rk; ribbon.Events = evs; ribbon.Now = now; ribbon.InvalidateVisual(); }
        }
        static string Cap(string s) { return s == "" ? s : char.ToUpper(s[0], Es) + s.Substring(1); }

        void TickTimer(DateTime now)
        {
            var left = brain.SecondsLeft; int s = (int)Math.Ceiling(left - 0.001); bool idle = D.Phase == Phase.Idle;
            // Quieto ocupa un renglon y deja lugar a las tareas; en marcha se agranda.
            if ((timerBig.Visibility == Visibility.Visible) == idle) { timerBig.Visibility = idle ? Visibility.Collapsed : Visibility.Visible; timerMini.Visibility = idle ? Visibility.Visible : Visibility.Collapsed; }
            var clock = (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); miniDigits.ToolTip = Lang.N(D.PomosToday, "pomodoro hoy", "pomodoros hoy", "pomodoro today", "pomodoros today");
            if (idle) miniDigits.Set(clock); else digits.Set(clock, D.Running && s % 60 == 59);
            var nx = brain.Agenda.Next(now);
            var evIn = nx == null ? double.NaN : (nx.Start - now).TotalMinutes; bool rest = D.Phase == Phase.Short || D.Phase == Phase.Long;
            var pk = s / 5 + "|" + Math.Round(evIn, 1) + rest;     // solo redibuja si se nota
            if (!idle && pk != pieKey) { pieKey = pk; pie.Show(left / 60, evIn, rest); }
            phase.Text = !D.Running ? Lang.T("En pausa", "Paused") : D.Phase == Phase.Focus ? Lang.T("Foco", "Focus") : D.Phase == Phase.Short ? Lang.T("Descanso", "Break") : Lang.T("Descanso largo", "Long break");

            var dk = D.Cycle % Math.Max(1, D.S.LongEvery) + "/" + D.S.LongEvery + "/" + D.PomosToday;
            if (dk != dotsKey)
            {
                dotsKey = dk; dots.Children.Clear(); dots.ToolTip = miniDigits.ToolTip;
                for (int i = 0; i < Math.Min(8, D.S.LongEvery); i++)
                    dots.Children.Add(new Rectangle { Width = 9, Height = 3, Margin = new Thickness(3, 0, 0, 0) }.Res(Shape.FillProperty, i < D.Cycle % Math.Max(1, D.S.LongEvery) ? "Yellow" : "PinkEdge"));
            }

            var clash = brain.Clash(); var ft = brain.FocusTask; var fh = brain.FocusHabit;
            var uk = (clash != null ? "c" + clash.Key + (int)(clash.Start - now).TotalMinutes : "t" + (ft == null ? "" : ft.Id + ft.Title + (ft.Next == null ? "" : ft.Next.Title)) + (fh == null ? "" : fh.Id + fh.Title) + (brain.FocusPart == null ? "" : brain.FocusPart.Id + brain.FocusPart.Title)) + D.Phase;
            if (uk != underKey)
            {
                bool pop = clash != null && !underKey.StartsWith("c"); underKey = uk; miniUnder.Content = under.Content = null;
                if (clash != null)
                {
                    var m = (int)Math.Floor((clash.Start - now).TotalMinutes - 2);
                    var b = U.TextBtn((idle ? Lang.T("Empezar ", "Start ") : Lang.T("Acortar a ", "Shorten to ")) + m + " min", "Card", "CardEdge", idle ? "Ink" : "OnPink", () => brain.FitBefore(clash), 28, 12); b.HorizontalAlignment = HorizontalAlignment.Left;
                    b.ToolTip = "\"" + clash.Title + Lang.T("\" empieza antes de que termine el foco. Así terminas 2 minutos antes.", "\" starts before the focus ends. This way you finish 2 minutes earlier.");
                    if (idle) miniUnder.Content = b.M(0, 8, 0, 0); else under.Content = b.M(0, 0, 0, 6); if (pop) U.PopIn(b);
                }
                else if (!idle) { var on = U.Text(D.Phase != Phase.Focus ? "" : brain.FocusPart != null ? brain.FocusPart.Title : fh != null ? fh.Title : ft != null ? ft.Next != null ? ft.Next.Title : ft.Title : "", 13, "OnPink"); if (on.Text != "") on.ToolTip = on.Text; under.Content = on; }
            }

            var ck = D.Phase + "" + D.Running;
            if (!idle && ck != controlsKey)
            {
                controlsKey = ck; var row = U.Row();
                row.Children.Add(U.Btn(U.Icon(D.Running ? "pause" : "play", 17, "OnYellow", 2.6), "Yellow", "YellowEdge", () => brain.PlayPause(), 13, 34, 46).Named(D.Running ? Lang.T("Pausar", "Pause") : Lang.T("Continuar", "Resume")));
                row.Children.Add(Small("+5", Lang.T("Sumar 5 minutos", "Add 5 minutes"), () => brain.AddMinutes(5)));
                bool focus = D.Phase == Phase.Focus, stop = !focus || !D.Running;
                row.Children.Add(U.Btn(U.Icon(stop ? "stop" : "skip", 16, "OnPink", 2), "Card", "CardEdge", () => { if (stop) brain.Stop(); else brain.Skip(); }, 12, 34, 38, "OnPink").Named(!focus ? Lang.T("Terminar descanso", "End break") : stop ? Lang.T("Cancelar", "Cancel") : Lang.T("Ir al descanso", "Skip to break")).M(7, 0, 0, 0));
                foreach (Button b in row.Children) b.ToolTip = System.Windows.Automation.AutomationProperties.GetName(b);
                controls.Content = row; if (IsLoaded) U.PopIn(row, 0, .96);
            }
        }
        Button Small(string t, string name, Action a) { return U.Btn(U.Text(t, 13, "OnPink"), "Card", "CardEdge", a, 12, 34, 38, "OnPink").Named(name).M(7, 0, 0, 0); }

        void FillTasks()
        {
            bool typing = stepBox != null && stepBox.IsKeyboardFocused; int caret = typing ? stepBox.CaretIndex : 0; stepBox = null;
            var was = new Dictionary<object, double>(); if (U.Motion && IsLoaded && page == today && list.IsVisible) foreach (FrameworkElement r in list.Children) if (r.Tag != null) was[r.Tag] = r.TranslatePoint(new Point(), list).Y;
            var all = brain.Visible(); list.Children.Clear(); foreach (var t in rowsKept.Keys.Where(t => !all.Contains(t)).ToList()) rowsKept.Remove(t); if (all.All(t => t.Id != openTask)) openTask = "";
            int done = all.Count(t => t.Done);
            count.Text = all.Count == 0 ? "" : done == all.Count && !Pending ? Lang.T("Todo hecho", "All done") : done + Lang.T(" de ", " of ") + all.Count;
            if (all.Count == 0 && D.Habits.Count == 0 && !ProjectToday) list.Children.Add(U.Wrap(Lang.T("Sin tareas para hoy.", "No tasks for today."), 14).M(4, 4, 4, 0));
            diceBtn.Visibility = all.Count(t => !t.Done) > 1 ? Visibility.Visible : Visibility.Collapsed;
            var habits = brain.DueToday;
            var proj = brain.Active; if (ProjectToday && proj.Done(Clock.Now) < proj.Mins) list.Children.Add(ProjectRow(proj));
            foreach (var h in habits.Where(h => !h.Full(Clock.Now))) list.Children.Add(HabitRow(h));
            foreach (var t in all)
            {
                var row = SameRow(t); list.Children.Add(row);
                if (justAdded == "?" && t == D.Tasks.Last()) { U.PopIn(row, 0, .7); justAdded = ""; var r = row; Dispatcher.BeginInvoke(new Action(() => r.BringIntoView()), DispatcherPriority.Loaded); }
            }
            foreach (var h in habits.Where(h => h.Full(Clock.Now))) list.Children.Add(HabitRow(h));
            if (ProjectToday && proj.Done(Clock.Now) >= proj.Mins) list.Children.Add(ProjectRow(proj));
            // Cada renglon viaja desde donde estaba en lugar de saltar.
            if (was.Count > 0) { list.UpdateLayout(); foreach (FrameworkElement r in list.Children) { double y; if (r.Tag == null || !was.TryGetValue(r.Tag, out y)) continue; y -= r.TranslatePoint(new Point(), list).Y; if (Math.Abs(y) > 1 && Math.Abs(y) < 900) U.Glide(r, y); } }
            if (typing) FocusStep(Math.Min(caret, stepDraft.Length));       // llego un cambio mientras escribias
        }

        /// Queda alguna rutina o el proyecto de hoy, aunque las tareas esten hechas.
        bool Pending { get { var p = brain.Active; return brain.DueToday.Any(h => !h.Full(Clock.Now)) || ProjectToday && (p.Over || p.Next == null || p.Done(Clock.Now) < p.Mins); } }
        /// El renglon que no cambio se vuelve a usar: rehacerlo es lo caro de la lista.
        readonly Dictionary<TaskItem, KeyValuePair<string, FrameworkElement>> rowsKept = new Dictionary<TaskItem, KeyValuePair<string, FrameworkElement>>();
        FrameworkElement SameRow(TaskItem t)
        {
            if (openTask == t.Id) { rowsKept.Remove(t); return TaskRow(t); }
            var k = string.Join("\n", t.Title, t.Done, t.At, t.Pomos, t.Day, Clock.Today, t.Id == D.FocusTask, brain.Focusing, string.Join("\n", t.Steps.Select(s => s.Done + s.Title))); KeyValuePair<string, FrameworkElement> was;
            if (rowsKept.TryGetValue(t, out was) && was.Key == k) return was.Value; var row = TaskRow(t); rowsKept[t] = new KeyValuePair<string, FrameworkElement>(k, row); return row;
        }
        FrameworkElement TaskRow(TaskItem t)
        {
            bool isFocus = t.Id == D.FocusTask && !t.Done;
            string ink = t.Done ? "Hint" : "Ink";
            var name = U.Text(t.Title, 14, ink); if (isFocus) name.FontWeight = FontWeights.Bold; name.ToolTip = t.Title; name.Margin = new Thickness(4, 0, 4, 0);
            if (t.Done) name.TextDecorations = TextDecorations.Strikethrough;
            var chk = TaskCheck(t, name, isFocus);
            var info = U.Row(); info.VerticalAlignment = VerticalAlignment.Center;
            if (t.At != "" && !t.Done) info.Children.Add(U.Text(t.At, 12, "Soft").M(0, 0, 5, 0));
            for (int i = 0; i < Math.Min(5, t.Pomos); i++) info.Children.Add(new Rectangle { Width = 8, Height = 3, Margin = new Thickness(0, 0, 3, 0) }.Res(Shape.FillProperty, "Soft"));
            if (t.Steps.Count > 0 && !t.Done) info.Children.Add(U.Text(t.Steps.Count(x => x.Done) + "/" + t.Steps.Count, 12, "Soft").M(2, 0, 5, 0));
            if (t.Pomos > 0) info.ToolTip = Lang.N(t.Pomos, "pomodoro", "pomodoros", "pomodoro", "pomodoros");
            if (!t.Done && t.Day != "" && string.CompareOrdinal(t.Day, Clock.Today) < 0) info.Children.Add(U.Text(t.Day == Clock.DayKey(Clock.Now.AddDays(-1)) ? Lang.T("de ayer", "yesterday") : Lang.T("de antes", "earlier"), 11, "Soft").M(2, 0, 4, 0));
            var del = U.Bare(U.Icon("x", 16, ink, 3), Lang.T("Borrar ", "Delete ") + t.Title, () => Delete(t), 28);
            // Al pasar el cursor, las herramientas tapan los datos y la punta del nombre: en reposo el nombre usa todo el ancho.
            bool open = openTask == t.Id && !t.Done; var split = U.Bare(U.Icon("steps", 17, ink, 2.8), (open ? Lang.T("Cerrar pasos de ", "Close steps of ") : Lang.T("Dividir en pasos: ", "Split into steps: ")) + t.Title, () => OpenSteps(t), 28);
            var tools = U.Row(); if (!t.Done) tools.Children.Add(split); tools.Children.Add(del);
            var over = new Border { Child = tools, HorizontalAlignment = HorizontalAlignment.Right }.Res(Border.BackgroundProperty, "Water");
            var g = U.Cols("auto * auto auto").With(chk, name.At(1), info.At(2), over.At(1)); Grid.SetColumnSpan(over, 2);
            info.HorizontalAlignment = tools.HorizontalAlignment = HorizontalAlignment.Right;
            if (!t.Done && !(isFocus && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 15, "Ink"), Lang.T("Empezar: ", "Start: ") + t.Title, () => brain.FocusOn(t), 32).At(3));

            var body = U.Col(g); var steps = StepsPanel(t, ink, open); if (steps != null) body.Children.Add(steps);
            var block = U.Block(body, "Card", "", 15, new Thickness(0, 1, 0, 1), 4).M(-6, 0, 0, 2);
            block.Tag = t;
            Action<bool> hover = v => { over.Opacity = v ? 1 : 0; over.IsHitTestVisible = v; info.Opacity = v ? 0 : 1; }; hover(open);
            block.MouseEnter += (s, e) => hover(true); block.MouseLeave += (s, e) => hover(open); tools.GotKeyboardFocus += (s, e) => hover(true); tools.LostKeyboardFocus += (s, e) => hover(open || block.IsMouseOver);
            name.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount != 2) return;
                var tb = new TextBox { Text = Brain.WithAt(t), FontSize = 14, FontFamily = U.Body, BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center }.Res(TextBox.ForegroundProperty, ink).Res(TextBox.CaretBrushProperty, ink).Named(Lang.T("Editar tarea", "Edit task"));
                bool closed = false; Action<bool> end = ok => { if (closed) return; closed = true; renaming = false; rowsKept.Remove(t); if (ok) brain.Rename(t, tb.Text); else FillTasks(); };
                tb.KeyDown += (a, k) => { if (k.Key == Key.Enter) end(true); if (k.Key == Key.Escape) { k.Handled = true; end(false); } };
                tb.LostKeyboardFocus += (a, k) => end(true);
                renaming = true; g.Children.Remove(name); g.Children.Add(tb.At(1)); tb.Focus(); tb.SelectAll(); e.Handled = true;
            };
            return block;
        }

        /// La casilla de una tarea: festeja y despues reordena.
        Button TaskCheck(TaskItem t, TextBlock name, bool isFocus)
        {
            var box = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(8 * Theme.Round), BorderThickness = new Thickness(isFocus ? 2.2 : 1.6) }
                .Res(Border.BorderBrushProperty, t.Done ? "Plan" : isFocus ? "Now" : "Hint").Res(Border.BackgroundProperty, t.Done ? "Plan" : "Card");
            if (t.Done) box.Child = U.Icon("check", 14, "OnEdge", 3);
            bool busy = false;
            var chk = U.Bare(box, (t.Done ? Lang.T("Desmarcar ", "Uncheck ") : Lang.T("Completar ", "Complete ")) + t.Title, null, 32); chk.ToolTip = null;
            chk.Click += (s, e) =>
            {
                if (busy) return; busy = true;
                if (t.Done) { brain.Toggle(t); return; }
                box.Res(Border.BackgroundProperty, "Plan").Res(Border.BorderBrushProperty, "Plan"); box.Child = U.Icon("check", 14, "OnEdge", 3);
                U.Bump(box, 1.35); Sound.Play("listo", D.S.Tone, D.S.Volume);
                name.TextDecorations = TextDecorations.Strikethrough;
                Party(box);
                After(620, () => { if (!t.Done && D.Tasks.Contains(t)) brain.Toggle(t); });     // deja ver el festejo antes de reordenar
            };
            return chk;
        }

        /// Papelitos solo cuando se marca lo ultimo que quedaba del dia.
        void Party(FrameworkElement from)
        {
            int left = brain.Visible().Count(t => !t.Done) + brain.DueToday.Count(h => !h.Full(Clock.Now)); if (left <= 1) confetti.Burst(from.TranslatePoint(new Point(10, 10), confetti), 60, 1.4);
        }

        void Delete(TaskItem t)
        {
            int i = D.Tasks.IndexOf(t); brain.Delete(t);
            var bar = U.Block(U.Cols("* auto").With(U.Text(Lang.T("Borrada: ", "Deleted: ") + t.Title, 13), U.TextBtn(Lang.T("Deshacer", "Undo"), "Card", "CardEdge", "Ink", () => { undoHost.Child = null; brain.Restore(t, i); }, 32, 12).At(1).M(8, 0, 0, 0)), "Card", "CardEdge", 14, new Thickness(12, 5, 6, 3), 4).M(0, 4, 0, 0);
            undoHost.Child = bar; U.SlideIn(bar, 0, 30);
            if (undoTimer != null) undoTimer.Stop();
            undoTimer = After(6000, () => undoHost.Child = null);
        }
        static DispatcherTimer After(double ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); return t;
        }

        // ================= SEMANA =================
        void FillWeek()
        {
            var was = week.Children.Count > 0 ? week.Children[0] as ScrollViewer : null; double at = was == null ? 0 : was.VerticalOffset;
            week.Children.Clear(); var col = new Masonry { Gap = 8 }; var now = Clock.Now; var ag = brain.Agenda;
            if (!ag.Connected && ag.Events.Count == 0 && brain.Active == null)
            {
                week.Children.Add(U.Block(U.Col(U.Text(Lang.T("Próximos 7 días", "Next 7 days"), 18, "Ink", true), U.Wrap(Lang.T("Conecta tu calendario para ver aquí tus eventos.", "Connect your calendar to see your events here."), 13, "Ink").M(0, 4, 0, 10),
                    U.TextBtn(Lang.T("Conectar calendario", "Connect calendar"), "Act", "ActEdge", "OnAct", () => Go(settings), 38).M(0, 0, 70, 0)), "Card", "CardEdge", 24, new Thickness(16, 12, 16, 14), 6).M(0, 0, 0, 0));
                ((FrameworkElement)week.Children[0]).VerticalAlignment = VerticalAlignment.Top; return;
            }
            for (int i = 0; i < 7; i++)
            {
                var day = now.Date.AddDays(i); var evs = ag.Day(day);
                var busy = Busy(evs, day);
                var left = U.Col(new BubbleText(day.Day.ToString(), 22, i == 0 ? "Now" : "Ink"), U.Text(i == 0 ? Lang.T("Hoy", "Today") : i == 1 ? Lang.T("Mañana", "Tomorrow") : Cap(day.ToString("dddd", Es)), 12, "Soft")); left.Width = 78;
                var right = new StackPanel { VerticalAlignment = VerticalAlignment.Top }.M(0, 3, 0, 0);
                var pr = brain.Active; if (pr != null && pr.To == day) { var fin = U.Text(Lang.T("Termina ", "Ends: ") + Label(pr), 14); fin.ToolTip = fin.Text; right.Children.Add(U.Cols("50 *").M(0, 0, 0, 1).With(new Border { Child = U.Icon("flag", 14, "Now", 1), HorizontalAlignment = HorizontalAlignment.Left }, fin.At(1))); }
                else if (evs.Count == 0) right.Children.Add(U.Text(Lang.T("Libre", "Free"), 14, "Soft"));
                foreach (var e in evs.Take(5))
                {
                    bool past = !e.AllDay && e.End <= now; var name = U.Text(e.Title, 14); name.ToolTip = e.Title + (e.Place == "" ? "" : "\n" + e.Place);
                    var r = U.Cols("50 *").M(0, 0, 0, 4).With(U.Text(e.AllDay ? Lang.T("día", "all day") : e.Start < day ? Lang.T("sigue", "cont.") : e.Start.ToString("HH:mm"), 13, "Soft"), name.At(1)); if (past) r.Opacity = .55;
                    right.Children.Add(r);
                }
                if (evs.Count > 5) right.Children.Add(U.Text(Lang.En ? evs.Count - 5 + " more" : "y " + (evs.Count - 5) + " más", 12, "Soft").M(50, 0, 0, 0));
                // La linea que separa los dias tambien mide: el tramo grueso es lo ocupado (8 h = toda).
                var load = new Grid { Height = 3, ToolTip = Brain.Ago(busy * 60) + Lang.T(" ocupadas", " busy") }.With(new Border { Height = i == 0 ? 0 : 1, VerticalAlignment = VerticalAlignment.Top }.Res(Border.BackgroundProperty, "Line"), Share(busy / 8, new Border().Res(Border.BackgroundProperty, "Plan")));
                col.Children.Add(U.Col(load, U.Cols("auto *").M(0, 7, 0, evs.Count > 1 ? 8 : 12).With(left, right.At(1))));
            }
            var sc = U.Scroll(col); week.Children.Add(sc); if (at > 0) { sc.UpdateLayout(); sc.ScrollToVerticalOffset(at); }
        }
        /// Horas ocupadas; lo que se pisa cuenta una sola vez.
        public static double Busy(IEnumerable<Ev> evs, DateTime day)
        {
            double h = 0; var till = day;
            foreach (var e in evs.Where(e => !e.AllDay).OrderBy(e => e.Start)) { var a = Max(e.Start, till); var b = Min(e.End, day.AddDays(1)); if (b > a) { h += (b - a).TotalHours; till = b; } }
            return h;
        }
        static DateTime Min(DateTime a, DateTime b) { return a < b ? a : b; }
        static DateTime Max(DateTime a, DateTime b) { return a > b ? a : b; }

        // ================= AJUSTES =================
        StackPanel cals, calAdd; Button calMore;
        public static bool More;           // mas opciones abiertas; sobrevive a rehacer el panel
        public Func<string, bool> SetShortcut = x => true; public bool ShortcutOk = true;
        Grid Section(string t, params UIElement[] kids)
        {
            var c = U.Col(U.Text(t, 15, "Ink", true).M(0, 0, 0, 7)).With(kids);
            return U.Block(c, "Card", "CardEdge", 18, new Thickness(12, 9, 12, 11), 5).M(0, 0, 0, 6);
        }
        public Action LangChanged = () => { };
        FrameworkElement LangSection()
        {
            // El titulo va en los dos idiomas: quien no entiende el actual lo encuentra igual.
            return Section("Idioma / Language", U.Chips(Lang.Names, i => Lang.Now == Lang.Ids[i], i => { if (Lang.Now == Lang.Ids[i]) return; D.S.Lang = Lang.Ids[i]; Lang.Set(D.S.Lang); LangChanged(); Restyle(); }));
        }
        void FillSettings()
        {
            settings.Children.Clear(); cals = new StackPanel();
            var url = new TextBox(); var msg = U.Wrap("", 13, "Ink").M(0, 6, 0, 0); msg.Visibility = Visibility.Collapsed;
            Button go = null;
            Action connect = async () =>
            {
                if (url.Text.Trim() == "" || !go.IsEnabled) return;
                go.IsEnabled = false; msg.Visibility = Visibility.Visible; msg.Text = Lang.T("Comprobando el enlace...", "Checking the link...");
                var err = await brain.Agenda.Add(url.Text);
                go.IsEnabled = true;
                if (err == "") { url.Clear(); calAdd.Tag = null; PaintCalendars(); msg.Text = Lang.T("Calendario conectado.", "Calendar connected."); confetti.Burst(go.TranslatePoint(new Point(50, 10), confetti), 40, 1.2); Sound.Play("listo", D.S.Tone, D.S.Volume); }
                else { msg.Text = err; U.Bump(msg, 1.05); }
            };
            go = U.TextBtn(Lang.T("Conectar", "Connect"), "Act", "ActEdge", "OnAct", connect, 40); go.HorizontalAlignment = HorizontalAlignment.Left; go.M(0, 8, 0, 0);
            url.KeyDown += (s, e) => { if (e.Key == Key.Enter) connect(); };
            var how = U.Col(
                U.Wrap(Lang.T("1. Abre la configuración de Google Calendar.", "1. Open Google Calendar settings."), 13),
                U.Wrap(Lang.T("2. A la izquierda, elige tu calendario.", "2. On the left, choose your calendar."), 13),
                U.Wrap(Lang.T("3. Baja hasta \"Dirección secreta en formato iCal\", cópiala y pégala aquí.", "3. Scroll down to \"Secret address in iCal format\", copy it and paste it here."), 13)).M(0, 0, 0, 7);
            var open = U.TextBtn(Lang.T("Abrir Google Calendar", "Open Google Calendar"), "Card", "CardEdge", "Ink", () => brain.OpenLink("https://calendar.google.com/calendar/u/0/r/settings"), 36, 13); open.HorizontalAlignment = HorizontalAlignment.Left;

            Action save = () => { Store.Save(D); OnTick(); };
            var leads = new[] { 60, 30, 15, 10, 5, 0 };
            var vol = new Slider { Minimum = 0, Maximum = 100, Value = D.S.Volume, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true }.Named(Lang.T("Volumen", "Volume"));
            vol.ValueChanged += (s, e) => D.S.Volume = (int)vol.Value;
            vol.PreviewMouseUp += (s, e) => { save(); Sound.Play("aviso", D.S.Tone, D.S.Volume); };
            vol.LostKeyboardFocus += (s, e) => save();

            calAdd = U.Col(how, open, U.Input(url, Lang.T("Dirección secreta", "Secret address")).M(0, 8, 0, 0), go); calAdd.Tag = null;
            calMore = U.TextBtn(Lang.T("Agregar otro calendario", "Add another calendar"), "Card", "CardEdge", "Ink", () => { calAdd.Tag = "abierto"; PaintCalendars(); url.Focus(); }, 36, 13); calMore.HorizontalAlignment = HorizontalAlignment.Left;
            var hotMsg = U.Wrap("", 12); Action hotSay = () => hotMsg.Text = ShortcutOk ? Lang.T("Abre una ventana para agregar una tarea sin cambiar de programa.", "Opens a window to add a task without switching apps.") : Lang.T("Otro programa ya usa esa combinación. Elige otra.", "Another app already uses that shortcut. Choose another one."); hotSay();

            var col = new Masonry().With(
                Section("Google Calendar", cals, calAdd, calMore, msg,
                    U.Wrap(Lang.T("El enlace se guarda cifrado en esta PC y solo permite leer el calendario.", "The link is stored encrypted on this PC and only allows reading the calendar."), 12).M(0, 8, 0, 0)),
                ModSection(),
                MiniSection(),
                SizeSection(),
                LookSection(),
                Section(Lang.T("Insistencia de los avisos", "Alert persistence"),
                    U.Chips(new[] { Lang.T("Baja", "Low"), Lang.T("Media", "Medium"), Lang.T("Alta", "High") }, i => D.S.Intensity == i, i => { D.S.Intensity = i; save(); })),
                Section(Lang.T("Ventana", "Window"),
                    U.Toggle(Lang.T("Abrir al iniciar Windows", "Open when Windows starts"), "", GetAutoRun(), v => SetAutoRun(v)),
                    U.Toggle(Lang.T("Siempre visible", "Always on top"), Lang.T("Desactivado, queda detrás de las ventanas", "When off, it stays behind other windows"), D.S.OnTop, v => { D.S.OnTop = v; save(); ApplyLayer(); })),
                LangSection());
            var more = new Masonry().Wide().With(
                Section(Lang.T("Atajo para agregar tareas", "Shortcut to add tasks"),
                    U.Chips(Lang.Show(HotKey.Names), i => D.S.Shortcut == HotKey.Names[i], i => { D.S.Shortcut = HotKey.Names[i]; ShortcutOk = SetShortcut(D.S.Shortcut); hotSay(); save(); }), hotMsg),
                Section(Lang.T("Letra, forma y cristal", "Font, shape and glass"), shapeHost),
                Section(Lang.T("Avisos antes de un evento", "Alerts before an event"),
                    U.Chips(leads.Select(l => l == 0 ? Lang.T("Al empezar", "At start") : l == 60 ? "1 h" : l + " min"), i => D.S.Leads.Contains(leads[i]), i => { if (!D.S.Leads.Remove(leads[i])) D.S.Leads.Add(leads[i]); save(); })),
                Section(Lang.T("Sonido", "Sound"),
                    U.Chips(Lang.Show(Sound.Tones), i => Sound.Pick(D.S.Tone) == Sound.Tones[i], i => { D.S.Tone = Sound.Tones[i]; save(); Sound.Play("alarma", D.S.Tone, D.S.Volume); }),
                    U.Cols("auto *").With(U.Text(Lang.T("Volumen", "Volume"), 14).M(0, 0, 10, 0), vol.At(1)), U.Wrap(Lang.T("Grabaciones de la colección VCSL (licencia CC0).", "Recordings from the VCSL collection (CC0 license)."), 12).M(0, 8, 0, 0)),
                Section("Pomodoro",
                    U.Stepper(Lang.T("Foco", "Focus"), " min", () => D.S.FocusMin, v => { D.S.FocusMin = v; save(); }, 5, 5, 120),
                    U.Stepper(Lang.T("Descanso", "Break"), " min", () => D.S.ShortMin, v => { D.S.ShortMin = v; save(); }, 1, 1, 30),
                    U.Stepper(Lang.T("Descanso largo", "Long break"), " min", () => D.S.LongMin, v => { D.S.LongMin = v; save(); }, 5, 5, 60),
                    U.Stepper(Lang.T("Largo después de", "Long break after"), Lang.T(" focos", " rounds"), () => D.S.LongEvery, v => { D.S.LongEvery = v; save(); }, 1, 2, 8),
                    U.Toggle(Lang.T("Continuar automáticamente", "Continue automatically"), Lang.T("Pasa de foco a descanso, y al revés, sin preguntar", "Goes from focus to break, and back, without asking"), D.S.AutoStart, v => { D.S.AutoStart = v; save(); })),
                Section(Lang.T("Tu día", "Your day"),
                    U.Stepper(Lang.T("Empieza", "Starts"), ":00", () => D.S.DayFrom, v => { D.S.DayFrom = v; save(); }, 1, 5, 12),
                    U.Stepper(Lang.T("Termina", "Ends"), ":00", () => D.S.DayTo, v => { D.S.DayTo = v; save(); }, 1, 18, 24)),
                Section(Lang.T("Puntos", "Points"), U.Toggle(Lang.T("Puntos y niveles", "Points and levels"), Lang.T("Las rachas funcionan igual sin puntos", "Streaks work the same without points"), D.S.Game, v => { D.S.Game = v; brain.Save(); })));
            Button moreBtn = null; Action showMore = () => { more.Visibility = More ? Visibility.Visible : Visibility.Collapsed; var t = More ? Lang.T("Menos opciones", "Fewer options") : Lang.T("Más opciones", "More options"); ((TextBlock)moreBtn.Content).Text = t; moreBtn.Named(t); };
            moreBtn = U.TextBtn(Lang.T("Más opciones", "More options"), "Card", "CardEdge", "Ink", () => { More = !More; showMore(); if (More) U.SlideIn(more, 0, 40); }, 36); showMore(); moreBtn.Wide();
            col.Children.Add(moreBtn.M(0, 0, 0, 9)); col.Children.Add(more);
            if (InstallMe != null) col.Children.Add(Section(Lang.T("Instalar", "Install"), U.Wrap(Lang.T("Copia la app a tu usuario y crea accesos en el escritorio y el menú Inicio.", "Copies the app to your user folder and adds shortcuts to the desktop and the Start menu."), 13).M(0, 0, 0, 8), Left_(U.TextBtn(Lang.T("Instalar en esta PC", "Install on this PC"), "Act", "ActEdge", "OnAct", () => InstallMe(), 40))));
            col.Children.Add(UpdateSection());
            settings.Children.Add(settingsScroll = U.Scroll(col));
            PaintCalendars();
        }
        static UIElement Left_(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        void PaintCalendars()
        {
            if (cals == null) return;
            cals.Children.Clear(); var ag = brain.Agenda; bool adding = !ag.Connected || (string)calAdd.Tag == "abierto"; calAdd.Visibility = adding ? Visibility.Visible : Visibility.Collapsed; calMore.Visibility = adding ? Visibility.Collapsed : Visibility.Visible;
            foreach (var c in D.S.Calendars.ToList())
            {
                var cc = c;
                cals.Children.Add(new Border { Margin = new Thickness(0, 0, 0, 4),
                    Child = U.Cols("* auto").With(U.Text(c.Name, 14), Twice(16, Lang.T("Desconectar ", "Disconnect ") + c.Name, () => brain.Agenda.Remove(cc), 28).At(1)) });
            }
            if (ag.Connected)
                cals.Children.Add(U.Cols("* auto").M(0, 0, 0, 8).With(U.Wrap(ag.Error != "" ? ag.Error : ag.LastSync == null ? Lang.T("Cargando...", "Loading...") : Lang.T("Actualizado a las ", "Updated at ") + ag.LastSync.Value.ToString("HH:mm"), 12),
                    U.Bare(U.Icon("sync", 18, "Ink"), Lang.T("Actualizar ahora", "Refresh now"), () => ag.Sync()).At(1)));
        }
    }
}
