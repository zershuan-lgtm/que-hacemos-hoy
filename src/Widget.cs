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
        const double W = 384, H = 856;
        static readonly CultureInfo Es = new CultureInfo("es-ES");
        readonly Brain brain; readonly Data D;
        readonly Grid root = new Grid { Width = W, Height = H };
        readonly Confetti confetti = new Confetti();
        readonly BubbleText title = new BubbleText("¿Qué hacemos hoy?", 32, "Ink");
        readonly TextBlock date = U.Text("", 14, "Soft");
        readonly Grid pageHost = new Grid();
        readonly Grid today, week, streaks, settings;
        readonly Button tabToday, tabWeek, tabStreaks, tuneBtn;
        readonly Border tabBlob;
        Border themeIcon;
        Grid page;
        public bool Desktop = true;            // false en las capturas de prueba
        public Action<bool> SetAutoRun = b => { }; public Func<bool> GetAutoRun = () => false;
        public Action InstallMe;               // null si ya esta instalada
        public Action PetResized = () => { };
        public Action ThemeChanged = () => { };

        public WidgetWindow(Brain b)
        {
            brain = b; D = b.D;
            Title = "¿Qué hacemos hoy?"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; FontFamily = U.Body;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            // Cabecera
            themeIcon = new Border();
            var themeBtn = U.Btn(themeIcon, "Card", "CardEdge", FlipTheme, 13, 38, 38).Named("Cambiar modo claro u oscuro"); themeBtn.ToolTip = "Modo claro / oscuro";
            tuneBtn = U.Btn(U.Icon("tune", 20, "Ink"), "Card", "CardEdge", () => Go(page == settings ? today : settings), 13, 38, 38).Named("Ajustes"); tuneBtn.ToolTip = "Ajustes";
            var head = U.Cols("* auto auto auto").M(0, 5, 0, 9).With(date, BuildLevel().At(1).M(0, 0, 8, 0), themeBtn.At(2).M(0, 0, 8, 0), tuneBtn.At(3));
            var grab = new Border { Background = Brushes.Transparent, Child = title, Cursor = Cursors.SizeAll };
            grab.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { title.Wave(); return; } try { DragMove(); } catch (InvalidOperationException) { } D.S.X = Left; D.S.Y = Top; Store.Save(D); };
            title.MouseEnter += (s, e) => title.Wave();

            // Pestanas
            tabBlob = new Border { CornerRadius = new CornerRadius(13 * Theme.Round), Width = Tab, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4) }.Res(Border.BackgroundProperty, "Yellow");
            tabToday = U.Bare(U.Text("Hoy", 15, "OnYellow", true), "Hoy", () => Go(today)); tabWeek = U.Bare(U.Text("Semana", 15, "Ink", true), "Semana", () => Go(week)); tabStreaks = U.Bare(U.Text("Rachas", 15, "Ink", true), "Rachas", () => Go(streaks));
            foreach (var t in new[] { tabToday, tabWeek, tabStreaks }) { t.Width = Tab; t.Height = 40; t.ToolTip = null; }
            var tabs = new Grid { Height = 42 }.With(new Border { CornerRadius = new CornerRadius(17 * Theme.Round) }.Res(Border.BackgroundProperty, "Card"), tabBlob, U.Cols("* * *").With(tabToday, tabWeek.At(1), tabStreaks.At(2)));

            var body = new Grid { Margin = new Thickness(18, 14, 18, 16) };
            for (int i = 0; i < 4; i++) body.RowDefinitions.Add(new RowDefinition { Height = i == 3 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            body.With(grab, head.At(0, 1), tabs.At(0, 2), pageHost.At(0, 3).M(0, 12, 0, 0));
            pageHost.ClipToBounds = false;
            root.Children.Add(U.Block(body, "Water", "WaterEdge", 32, new Thickness(0), 8));
            root.Children.Add(rim); root.Children.Add(confetti); PaintColors();
            Content = root;

            today = BuildToday(); week = new Grid(); streaks = new Grid(); settings = new Grid();
            Go(today, false);

            brain.Changed += OnChanged; brain.Ticked += OnTick; brain.Gained += FlyPoints; brain.Sky.Changed += OnSky;
            Closed += (s, e) => { brain.Changed -= OnChanged; brain.Ticked -= OnTick; brain.Gained -= FlyPoints; brain.Sky.Changed -= OnSky; if (blur != null) blur.Dispose(); };
            Loaded += (s, e) => { Place(); title.Wave(); WatchGlass(); };
            PreviewMouseDown += (s, e) => brain.Touch();
            PreviewKeyDown += (s, e) => { brain.Touch(); if (e.Key == Key.Escape && page != today) Go(today); };
            Deactivated += (s, e) => { if (Desktop && !D.S.OnTop) Native.ToBottom(this); };
            OnChanged();
        }

        void Place()
        {
            if (!Desktop) return;
            var wa = SystemParameters.WorkArea;
            var k = Math.Min(1, (wa.Height - 24) / H);
            root.LayoutTransform = k < 1 ? new ScaleTransform(k, k) : null; UpdateLayout();
            var x = D.S.X; var y = D.S.Y;
            // Si la posicion guardada quedo fuera (otro monitor), vuelve a su esquina.
            bool visible = !double.IsNaN(x) && x > SystemParameters.VirtualScreenLeft - W / 2 && y > SystemParameters.VirtualScreenTop - 40
                && x < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 && y < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80;
            Left = visible ? x : wa.Right - W * k - 28; Top = visible ? y : wa.Top + (wa.Height - H * k) / 2;
            Native.ToolWindow(this, false); ApplyLayer();
        }
        public void ApplyLayer()
        {
            if (!Desktop) return;
            Topmost = D.S.OnTop; Native.StickToDesktop(this, !D.S.OnTop);
            if (!D.S.OnTop) Native.ToBottom(this);
        }
        public void Reveal() { Show(); Topmost = true; Topmost = D.S.OnTop; Activate(); Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); title.Wave(); }
        public void OpenSettings() { Reveal(); Go(settings); }
        public void OpenToday() { Reveal(); Go(today); entry.Focus(); }
        public void ShowPage(string p) { Go(p == "semana" ? week : p == "rachas" ? streaks : p == "clima" ? forecast : p == "ajustes" ? settings : today, false); }
        public Grid Root { get { return root; } }

        void Go(Grid p, bool anim = true)
        {
            if (p == page) return;
            int dir = p == settings || page == settings || p == forecast || page == forecast ? 0 : Index(p) < Index(page) ? -1 : 1;
            page = p; pageHost.Children.Clear();
            if (p == week) FillWeek(); if (p == streaks) FillStreaks(); if (p == settings) FillSettings(); if (p == forecast) FillForecast();
            pageHost.Children.Add(p);
            if (anim) U.SlideIn(p, dir * 70, dir == 0 ? 60 : 0);
            tabBlob.Visibility = p == settings || p == forecast ? Visibility.Hidden : Visibility.Visible;
            var t = tabBlob.RenderTransform as TranslateTransform; if (t == null) tabBlob.RenderTransform = t = new TranslateTransform();
            t.BeginAnimation(TranslateTransform.XProperty, U.Anim(t.X, p == settings || p == forecast ? 0 : Index(p) * Tab, 450, new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut }));
            ((TextBlock)tabToday.Content).Res(TextBlock.ForegroundProperty, p == today ? "OnYellow" : "Ink");
            ((TextBlock)tabWeek.Content).Res(TextBlock.ForegroundProperty, p == week ? "OnYellow" : "Ink"); ((TextBlock)tabStreaks.Content).Res(TextBlock.ForegroundProperty, p == streaks ? "OnYellow" : "Ink");
            tuneBtn.Content = U.Icon(p == settings ? "x" : "tune", 20, "Ink");
        }

        const double Tab = 340.0 / 3; int Index(Grid p) { return p == week ? 1 : p == streaks ? 2 : 0; }

        void FlipTheme()
        {
            // Foto del modo anterior, que se va abriendo en circulo desde el boton.
            var shot = new RenderTargetBitmap((int)(W * 1.5), (int)(H * 1.5), 144, 144, PixelFormats.Pbgra32); shot.Render(root);
            D.S.Dark = !D.S.Dark; Theme.Apply(D.S); PaintColors(); Store.Save(D); ThemeChanged(); PaintTheme(); OnTick();
            pie.InvalidateVisual(); ribbon.InvalidateVisual();
            if (!U.Motion) return;
            var hole = new EllipseGeometry(new Point(W - 90, 80), 0, 0);
            var img = new Image { Source = shot, Width = W, Height = H, IsHitTestVisible = false, Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, W, H)), hole) };
            root.Children.Add(img);
            var a = U.Anim(0, 900, 650, new CubicEase { EasingMode = EasingMode.EaseIn }); a.Completed += (s, e) => root.Children.Remove(img);
            hole.BeginAnimation(EllipseGeometry.RadiusXProperty, a); hole.BeginAnimation(EllipseGeometry.RadiusYProperty, a);
            U.Bump(themeIcon, 1.5);
        }
        void PaintTheme() { themeIcon.Child = U.Icon(D.S.Dark ? "sun" : "moon", 20, "Ink", 2.6); }

        // ================= HOY =================
        readonly DayRibbon ribbon = new DayRibbon { Height = 36 };
        readonly Grid nextHost = new Grid();
        BubbleText whenText; TextBlock whatText; Button joinBtn; Ev shownEv; string nextMode = "";
        readonly PieClock pie = new PieClock { Width = 122, Height = 122 };
        readonly BubbleText digits = new BubbleText("25:00", 44, "OnPink");
        readonly TextBlock phase = U.Text("", 14, "OnPink", true);
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly ContentControl under = new ContentControl { Focusable = false, Height = 30 };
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
            
            var timerRight = U.Col(U.Cols("auto * auto").With(phase, dots.At(2)), digits.M(0, 0, 0, 0), under, controls).M(14, 0, 0, 0);
            var timer = U.Block(U.Cols("auto *").With(pie, timerRight.At(1)), "Pink", "PinkEdge", 24, new Thickness(14, 13, 14, 12), 6);

            Action add = () =>
            {
                var t = brain.AddTask(entry.Text);
                if (t == null) { U.Bump(entry, 1.03); return; }
                entry.Clear(); entry.Focus();
            };
            entry.KeyDown += (s, e) => { if (e.Key == Key.Enter) { justAdded = "?"; add(); } };
            var addRow = U.Cols("* auto").M(0, 5, 0, 8).With(U.Input(entry, "Anota algo (ej: llamar a Ana 18:30)"), U.Btn(U.Icon("plus", 22, "OnYellow", 4), "Yellow", "YellowEdge", () => { justAdded = "?"; add(); }, 14, 44, 46).Named("Agregar tarea").At(1).M(8, 0, 0, 0));
            diceBtn = U.Btn(U.Row(U.Icon("dice", 17, "Ink", 2.4), U.Text("Elige por mí", 12, "Ink").M(5, 0, 0, 0)), "Card", "CardEdge", Roll, 11, 32).Named("Elige una tarea por mí"); diceBtn.Padding = new Thickness(9, 0, 9, 0); diceBtn.ToolTip = "Si no sabes por dónde empezar, saco una al azar.";
            var todoHead = U.Cols("auto * auto").M(2, 0, 0, 0).With(U.Text("Para hoy", 18, "Ink", true), count.At(1).M(9, 3, 0, 0), diceBtn.At(2));
            var top = U.Col(todoHead, addRow);
            parts["reloj"] = clockHost; parts["clima"] = skyHost; parts["agenda"] = nextHost; parts["pomodoro"] = timer; todoTop = top; todoList = U.Scroll(list);
            return g;
        }

        void OnChanged()
        {
            PaintTheme(); PaintLevel(); LayoutToday(); FillTasks(); OnTick();
            if (page == week) FillWeek(); if (page == streaks && editing == null) FillStreaks();
            if (page == settings) PaintCalendars();
        }

        void OnTick()
        {
            var now = Clock.Now;
            date.Text = now.ToString("dddd d 'de' MMMM", Es);
            TickClock(now); TickSky(); TickNext(now); TickTimer(now);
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
                    c = U.Col(U.Text("Lo que se viene", 18, "OnTeal", true), U.Wrap("Conecta tu Google Calendar y te muestro cuánto falta para cada cosa.", 13, "OnTeal").M(0, 3, 0, 9),
                        U.TextBtn("Conectar calendario", "Yellow", "YellowEdge", "OnYellow", () => Go(settings), 38).M(0, 0, 70, 0));
                else
                {
                    whenText = new BubbleText("", 27, "OnTeal"); whatText = U.Text("", 14, "OnTeal");
                    joinBtn = U.TextBtn("Entrar", "Yellow", "YellowEdge", "OnYellow", () => { if (shownEv != null) brain.OpenLink(shownEv.Link); }, 38);
                    var parent = ribbon.Parent as Panel; if (parent != null) parent.Children.Remove(ribbon);
                    c = U.Col(U.Cols("* auto").With(U.Col(whenText, whatText.M(0, 1, 6, 0)), joinBtn.At(1)), ribbon.M(0, 7, 0, 0));
                }
                nextHost.Children.Add(U.Block(c, "Teal", "TealEdge", 24, new Thickness(16, 11, 16, 8), 6));
            }
            if (mode == "cta") return;
            shownEv = ev;
            if (ev == null)
            {
                whenText.Set("Día libre"); whatText.Text = ag.Error != "" ? ag.Error : ag.LastSync == null && ag.Connected ? "Leyendo tu calendario..." : "No hay nada con hora por delante.";
                whatText.ToolTip = ag.Error == "" ? null : ag.Error; joinBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                bool on = ev.Start <= now; var mins = (ev.Start - now).TotalMinutes;
                var d = (ev.Start.Date - now.Date).Days;
                whenText.Set(on ? "Ahora" : d == 0 || mins < 180 ? "En " + Brain.Ago(mins) : d == 1 ? "Mañana" : Cap(ev.Start.ToString("dddd", Es)));
                whatText.Text = ev.Start.ToString("HH:mm") + " a " + ev.End.ToString("HH:mm") + "  " + ev.Title; whatText.ToolTip = ev.Title + (ev.Place == "" ? "" : "\n" + ev.Place) + (ag.Error == "" ? "" : "\n" + ag.Error);
                joinBtn.Visibility = ev.Link != "" && mins < 15 ? Visibility.Visible : Visibility.Collapsed;
            }
            var evs = ag.Day(now); var rk = now.ToString("dHHmm") + string.Join(",", evs.Select(e => e.Key + e.End.Ticks));
            if (rk != ribbonKey) { ribbonKey = rk; ribbon.Events = evs; ribbon.Now = now; ribbon.InvalidateVisual(); }
        }
        static string Cap(string s) { return s == "" ? s : char.ToUpper(s[0], Es) + s.Substring(1); }

        void TickTimer(DateTime now)
        {
            var left = brain.SecondsLeft; int s = (int)Math.Ceiling(left - 0.001);
            digits.Set((s / 60).ToString("00") + ":" + (s % 60).ToString("00"), D.Running && s % 60 == 59);
            var nx = brain.Agenda.Next(now);
            var evIn = nx == null ? double.NaN : (nx.Start - now).TotalMinutes; bool rest = D.Phase == Phase.Short || D.Phase == Phase.Long;
            var pk = s / 5 + "|" + Math.Round(evIn, 1) + rest;     // solo redibuja si se nota
            if (pk != pieKey) { pieKey = pk; pie.Show(left / 60, evIn, rest); }
            phase.Text = D.Phase == Phase.Idle ? "¿Arrancamos?" : !D.Running ? "En pausa" : D.Phase == Phase.Focus ? "A foco" : D.Phase == Phase.Short ? "Descanso" : "Descanso largo";

            var dk = D.Cycle % Math.Max(1, D.S.LongEvery) + "/" + D.S.LongEvery + "/" + D.PomosToday;
            if (dk != dotsKey)
            {
                dotsKey = dk; dots.Children.Clear(); dots.ToolTip = D.PomosToday + " pomodoros hoy";
                for (int i = 0; i < Math.Min(8, D.S.LongEvery); i++)
                    dots.Children.Add(new Ellipse { Width = 10, Height = 10, Margin = new Thickness(4, 0, 0, 0) }.Res(Shape.FillProperty, i < D.Cycle % Math.Max(1, D.S.LongEvery) ? "Yellow" : "PinkEdge"));
            }

            var clash = brain.Clash(); var ft = brain.FocusTask; var fh = brain.FocusHabit;
            var uk = clash != null ? "c" + clash.Key + (int)(clash.Start - now).TotalMinutes : "t" + (ft == null ? "" : ft.Id + ft.Title) + (fh == null ? "" : fh.Id + fh.Title) + D.Phase;
            if (uk != underKey)
            {
                bool pop = clash != null && !underKey.StartsWith("c"); underKey = uk;
                if (clash != null)
                {
                    var m = (int)Math.Floor((clash.Start - now).TotalMinutes - 2);
                    var b = U.TextBtn("Cortar a " + m + " min", "White", "PinkEdge", "Dark", () => brain.FitBefore(clash), 28, 12); b.HorizontalAlignment = HorizontalAlignment.Left;
                    b.ToolTip = "\"" + clash.Title + "\" empieza antes de que termines. Así cierras 2 minutos antes.";
                    under.Content = b; if (pop) U.PopIn(b);
                }
                else if (D.Phase == Phase.Idle)
                {
                    // Arrancar es lo que mas cuesta: una puerta chiquita.
                    var b = U.TextBtn("Solo 5 minutos", "White", "PinkEdge", "Dark", () => { if (fh != null) brain.StartHabit(fh, 5); else brain.StartPhase(Phase.Focus, 5); }, 28, 12); b.HorizontalAlignment = HorizontalAlignment.Left;
                    b.ToolTip = "Para cuando no sale arrancar. Después decides si sigues."; under.Content = b;
                }
                else under.Content = U.Text(D.Phase != Phase.Focus ? "Suelta la pantalla un rato" : fh != null ? fh.Title : ft != null ? ft.Title : "Una cosa a la vez", 13, "OnPink");
            }

            var ck = D.Phase + "" + D.Running;
            if (ck != controlsKey)
            {
                controlsKey = ck; var row = U.Row();
                row.Children.Add(U.Btn(U.Icon(D.Running ? "pause" : "play", 22, "OnYellow", 4.5), "Yellow", "YellowEdge", () => brain.PlayPause(), 15, 42, 58).Named(D.Running ? "Pausar" : "Empezar"));
                if (D.Phase == Phase.Idle)
                {
                    row.Children.Add(Small("−5", "Cinco minutos menos", () => brain.AddMinutes(-5))); row.Children.Add(Small("+5", "Cinco minutos más", () => brain.AddMinutes(5)));
                }
                else
                {
                    row.Children.Add(Small("+5", "Cinco minutos más", () => brain.AddMinutes(5)));
                    row.Children.Add(U.Btn(U.Icon(D.Phase == Phase.Focus ? "skip" : "stop", 18, "Dark"), "Rose", "PinkEdge", () => { if (D.Phase == Phase.Focus) brain.Skip(); else brain.Stop(); }, 14, 42, 44)
                        .Named(D.Phase == Phase.Focus ? "Ir al descanso" : "Terminar descanso").M(7, 0, 0, 0));
                    if (D.Phase == Phase.Focus && !D.Running) { row.Children.RemoveAt(2); row.Children.Add(U.Btn(U.Icon("stop", 18, "Dark"), "Rose", "PinkEdge", () => brain.Stop(), 14, 42, 44).Named("Cancelar").M(7, 0, 0, 0)); }
                }
                foreach (Button b in row.Children) b.ToolTip = System.Windows.Automation.AutomationProperties.GetName(b);
                controls.Content = row; if (IsLoaded) U.PopIn(row, 0, .8);
            }
        }
        Button Small(string t, string name, Action a) { return U.Btn(U.Text(t, 14, "Dark", true), "Rose", "PinkEdge", a, 14, 42, 44).Named(name).M(7, 0, 0, 0); }

        void FillTasks()
        {
            var all = brain.Visible(); list.Children.Clear();
            int done = all.Count(t => t.Done);
            count.Text = all.Count == 0 ? "" : done == all.Count ? "¡Todo listo!" : done + " de " + all.Count;
            if (all.Count == 0 && D.Habits.Count == 0) list.Children.Add(U.Wrap("Vacío por ahora. Con una o dos cosas ya es un buen día.", 14).M(4, 4, 4, 0));
            diceBtn.Visibility = all.Count(t => !t.Done) > 1 ? Visibility.Visible : Visibility.Collapsed;
            var habits = brain.DueToday;
            foreach (var h in habits.Where(h => !h.Full(Clock.Now))) list.Children.Add(HabitRow(h));
            foreach (var t in all)
            {
                var row = TaskRow(t); list.Children.Add(row);
                if (justAdded == "?" && t == D.Tasks.Last()) { U.PopIn(row, 0, .7); justAdded = ""; var r = row; Dispatcher.BeginInvoke(new Action(() => r.BringIntoView()), DispatcherPriority.Loaded); }
            }
            foreach (var h in habits.Where(h => h.Full(Clock.Now))) list.Children.Add(HabitRow(h));
        }

        FrameworkElement TaskRow(TaskItem t)
        {
            bool isFocus = t.Id == D.FocusTask && !t.Done;
            string ink = isFocus ? "OnYellow" : t.Done ? "Hint" : "Ink";
            var box = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(9 * Theme.Round), BorderThickness = new Thickness(3) }
                .Res(Border.BorderBrushProperty, t.Done ? "TealEdge" : isFocus ? "OnYellow" : "Hint").Res(Border.BackgroundProperty, t.Done ? "TealEdge" : isFocus ? "Yellow" : "Card");
            if (t.Done) box.Child = U.Icon("check", 18, "OnEdge", 4.5);
            bool busy = false;
            var chk = U.Bare(box, (t.Done ? "Desmarcar " : "Completar ") + t.Title, null, 34); chk.ToolTip = null;
            var name = U.Text(t.Title, 14, ink); name.ToolTip = t.Title; name.Margin = new Thickness(4, 0, 4, 0);
            if (t.Done) name.TextDecorations = TextDecorations.Strikethrough;
            chk.Click += (s, e) =>
            {
                if (busy) return; busy = true;
                if (t.Done) { brain.Toggle(t); return; }
                box.Res(Border.BackgroundProperty, "TealEdge").Res(Border.BorderBrushProperty, "TealEdge"); box.Child = U.Icon("check", 18, "OnEdge", 4.5);
                U.Bump(box, 1.6); Sound.Play("listo", D.S.Tone, D.S.Volume);
                name.TextDecorations = TextDecorations.Strikethrough;
                confetti.Burst(box.TranslatePoint(new Point(13, 13), confetti), 26);
                After(620, () => brain.Toggle(t));     // deja ver el festejo antes de reordenar
            };
            var info = U.Row(); info.VerticalAlignment = VerticalAlignment.Center;
            if (t.At != "" && !t.Done) info.Children.Add(U.Text(t.At, 12, isFocus ? "OnYellow" : "Soft", true).M(0, 0, 5, 0));
            for (int i = 0; i < Math.Min(5, t.Pomos); i++) info.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 3, 0) }.Res(Shape.FillProperty, "Pink"));
            if (t.Pomos > 0) info.ToolTip = t.Pomos + (t.Pomos == 1 ? " pomodoro" : " pomodoros");
            if (!t.Done && t.Day != "" && string.CompareOrdinal(t.Day, Clock.Today) < 0) info.Children.Add(U.Text(t.Day == Clock.DayKey(Clock.Now.AddDays(-1)) ? "de ayer" : "de antes", 11, isFocus ? "OnYellow" : "Soft").M(2, 0, 4, 0));
            var del = U.Bare(U.Icon("x", 16, ink, 3), "Borrar " + t.Title, () => Delete(t), 28);
            var g = U.Cols("auto * auto auto auto").With(chk, name.At(1), info.At(2), del.At(3));
            if (!t.Done && !(isFocus && brain.Focusing)) g.Children.Add(U.Bare(U.Icon("play", 18, isFocus ? "OnYellow" : "Pink"), "Hacer ahora: " + t.Title, () => brain.FocusOn(t), 32).At(4));

            var block = U.Block(g, isFocus ? "Yellow" : "Card", isFocus ? "YellowEdge" : "CardEdge", 15, new Thickness(5, 3, 5, 3), 4).M(0, 0, 2, 6);
            block.Tag = t;
            del.Opacity = 0; block.MouseEnter += (s, e) => del.Opacity = 1; block.MouseLeave += (s, e) => del.Opacity = 0; del.GotKeyboardFocus += (s, e) => del.Opacity = 1;
            name.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount != 2) return;
                var tb = new TextBox { Text = t.Title, FontSize = 14, FontFamily = U.Body, BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center }.Res(TextBox.ForegroundProperty, ink).Res(TextBox.CaretBrushProperty, ink).Named("Editar tarea");
                bool closed = false; Action<bool> end = ok => { if (closed) return; closed = true; if (ok) brain.Rename(t, tb.Text); else FillTasks(); };
                tb.KeyDown += (a, k) => { if (k.Key == Key.Enter) end(true); if (k.Key == Key.Escape) { k.Handled = true; end(false); } };
                tb.LostKeyboardFocus += (a, k) => end(true);
                g.Children.Remove(name); g.Children.Add(tb.At(1)); tb.Focus(); tb.SelectAll(); e.Handled = true;
            };
            return block;
        }

        void Delete(TaskItem t)
        {
            int i = D.Tasks.IndexOf(t); brain.Delete(t);
            var bar = U.Block(U.Cols("* auto").With(U.Text("Borrada: " + t.Title, 13), U.TextBtn("Deshacer", "Yellow", "YellowEdge", "OnYellow", () => { undoHost.Child = null; brain.Restore(t, i); }, 32, 12).At(1).M(8, 0, 0, 0)), "Card", "CardEdge", 14, new Thickness(12, 5, 6, 3), 4).M(0, 6, 0, 0);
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
            week.Children.Clear(); var col = new StackPanel(); var now = Clock.Now; var ag = brain.Agenda;
            if (!ag.Connected && ag.Events.Count == 0)
            {
                week.Children.Add(U.Block(U.Col(U.Text("Tu semana de un vistazo", 18, "OnTeal", true), U.Wrap("Con tu Google Calendar conectado, aquí ves los próximos siete días.", 13, "OnTeal").M(0, 4, 0, 10),
                    U.TextBtn("Conectar calendario", "Yellow", "YellowEdge", "OnYellow", () => Go(settings), 38).M(0, 0, 70, 0)), "Teal", "TealEdge", 24, new Thickness(16, 12, 16, 14), 6).M(0, 0, 0, 0));
                ((FrameworkElement)week.Children[0]).VerticalAlignment = VerticalAlignment.Top; return;
            }
            for (int i = 0; i < 7; i++)
            {
                var day = now.Date.AddDays(i); var evs = ag.Day(day);
                var busy = evs.Where(e => !e.AllDay).Sum(e => (Min(e.End, day.AddDays(1)) - Max(e.Start, day)).TotalHours);
                string bg = i == 0 ? "Yellow" : "Card", edge = i == 0 ? "YellowEdge" : "CardEdge", ink = i == 0 ? "OnYellow" : "Ink", soft = i == 0 ? "OnYellow" : "Soft";
                var left = U.Col(U.Text(i == 0 ? "Hoy" : i == 1 ? "Mañana" : Cap(day.ToString("dddd", Es)), 13, soft), new BubbleText(day.Day.ToString(), 26, ink)); left.Width = 78;
                var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                if (evs.Count == 0) right.Children.Add(U.Text("Libre", 14, soft));
                foreach (var e in evs.Take(5))
                {
                    bool past = !e.AllDay && e.End <= now;
                    var chip = new Border { Width = 8, Height = 18, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 1, 8, 1) }.Res(Border.BackgroundProperty, new[] { "Pink", "TealEdge", "YellowEdge", "Hint" }[e.Cal % 4]);
                    var name = U.Text(e.Title, 14, ink); name.ToolTip = e.Title + (e.Place == "" ? "" : "\n" + e.Place);
                    var r = U.Cols("auto 46 *").With(chip, U.Text(e.AllDay ? "día" : e.Start < day ? "sigue" : e.Start.ToString("HH:mm"), 13, soft).At(1), name.At(2)); if (past) r.Opacity = .55;
                    right.Children.Add(r);
                }
                if (evs.Count > 5) right.Children.Add(U.Text("y " + (evs.Count - 5) + " más", 12, soft).M(16, 2, 0, 0));
                // Barra de carga: que tan lleno viene el dia (8 h = llena).
                var load = new Grid { Height = 6, Margin = new Thickness(0, 8, 0, 0), ToolTip = Brain.Ago(busy * 60) + " ocupadas" }.With(
                    new Border { CornerRadius = new CornerRadius(3) }.Res(Border.BackgroundProperty, i == 0 ? "YellowEdge" : "Well"),
                    new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 316 * Math.Min(1, busy / 8) }.Res(Border.BackgroundProperty, "Pink"));
                var block = U.Block(U.Col(U.Cols("auto *").With(left, right.At(1)), load), bg, edge, 18, new Thickness(12, 8, 12, 9), 5).M(0, 0, 0, 8);
                col.Children.Add(block);
            }
            week.Children.Add(U.Scroll(col));
        }
        static DateTime Min(DateTime a, DateTime b) { return a < b ? a : b; }
        static DateTime Max(DateTime a, DateTime b) { return a > b ? a : b; }

        // ================= AJUSTES =================
        StackPanel cals;
        Grid Section(string t, params UIElement[] kids)
        {
            var c = U.Col(U.Text(t, 17, "Ink", true).M(0, 0, 0, 6)).With(kids);
            return U.Block(c, "Card", "CardEdge", 20, new Thickness(14, 10, 14, 12), 5).M(0, 0, 0, 9);
        }
        void FillSettings()
        {
            settings.Children.Clear(); cals = new StackPanel();
            var url = new TextBox(); var msg = U.Wrap("", 13, "Ink").M(0, 6, 0, 0); msg.Visibility = Visibility.Collapsed;
            Button go = null;
            Action connect = async () =>
            {
                if (url.Text.Trim() == "" || !go.IsEnabled) return;
                go.IsEnabled = false; msg.Visibility = Visibility.Visible; msg.Text = "Probando el enlace...";
                var err = await brain.Agenda.Add(url.Text);
                go.IsEnabled = true;
                if (err == "") { url.Clear(); msg.Text = "¡Conectado! Ya veo tus próximos días."; confetti.Burst(go.TranslatePoint(new Point(50, 10), confetti), 40, 1.2); Sound.Play("listo", D.S.Tone, D.S.Volume); }
                else { msg.Text = err; U.Bump(msg, 1.05); }
            };
            go = U.TextBtn("Conectar", "Pink", "PinkEdge", "OnPink", connect, 40); go.HorizontalAlignment = HorizontalAlignment.Left; go.M(0, 8, 0, 0);
            url.KeyDown += (s, e) => { if (e.Key == Key.Enter) connect(); };
            var how = U.Col(
                U.Wrap("1. Abre la configuración de Google Calendar.", 13),
                U.Wrap("2. A la izquierda, elige tu calendario.", 13),
                U.Wrap("3. Baja hasta \"Dirección secreta en formato iCal\", cópiala y pégala aquí.", 13)).M(0, 0, 0, 7);
            var open = U.TextBtn("Abrir Google Calendar", "Well", "CardEdge", "Ink", () => brain.OpenLink("https://calendar.google.com/calendar/u/0/r/settings"), 36, 13); open.HorizontalAlignment = HorizontalAlignment.Left;

            Action save = () => { Store.Save(D); OnTick(); };
            var leads = new[] { 60, 30, 15, 10, 5, 0 };
            var vol = new Slider { Minimum = 0, Maximum = 100, Value = D.S.Volume, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true }.Named("Volumen");
            vol.ValueChanged += (s, e) => D.S.Volume = (int)vol.Value;
            vol.PreviewMouseUp += (s, e) => { save(); Sound.Play("aviso", D.S.Tone, D.S.Volume); };
            vol.LostKeyboardFocus += (s, e) => save();
            var size = new Slider { Minimum = 60, Maximum = 200, Value = D.S.PetSize, SmallChange = 5, LargeChange = 20, TickFrequency = 5, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true }.Named("Tamaño de la mascota"); var sizeText = U.Text(D.S.PetSize + " %", 13); sizeText.Width = 44;
            size.ValueChanged += (s, e) => { D.S.PetSize = (int)size.Value; sizeText.Text = D.S.PetSize + " %"; PetResized(); saveSoon(); };
            var name = new TextBox { Text = D.S.PetName, MaxLength = 16 }; var nameBox = U.Input(name, "Nombre", 40);
            ((UIElement)nameBox.Children[1]).Visibility = D.S.PetName == "" ? Visibility.Visible : Visibility.Collapsed;
            name.TextChanged += (s, e) => { if (name.Text.Trim() != "") D.S.PetName = name.Text.Trim(); }; name.LostKeyboardFocus += (s, e) => save();

            var col = U.Col(
                Section("Google Calendar", cals, how, open, U.Input(url, "Pega aquí la dirección").M(0, 8, 0, 0), go, msg,
                    U.Wrap("Ese enlace es privado: queda cifrado en esta PC y solo sirve para leer.", 12).M(0, 8, 0, 0)),
                ModSection(),
                Section("Mascota", U.Chips(Critter.Names, i => D.S.Animal == Critter.Kinds[i], i => { D.S.Animal = Critter.Kinds[i]; brain.Save(); }), nameBox.M(0, 4, 0, 0),
                    U.Toggle("Que hable", "Miau, guau y otros sonidos cuando te busca", D.S.Voices, v => { D.S.Voices = v; save(); if (v) Sound.Voice(D.S.Animal, D.S.Volume); }), U.Cols("auto * auto").M(0, 5, 0, 0).With(U.Text("Tamaño", 14).M(0, 0, 10, 0), size.At(1), sizeText.At(2).M(8, 0, 0, 0)), U.Text("Cuánto insiste", 14).M(0, 6, 0, 6),
                    U.Chips(new[] { "Tranqui", "Normal", "Intenso" }, i => D.S.Intensity == i, i => { D.S.Intensity = i; save(); })),
                LookSection(),
                Section("Reloj",
                    U.Stepper("Mi día empieza", " h", () => D.S.DayFrom, v => { D.S.DayFrom = v; save(); }, 1, 5, 12),
                    U.Stepper("Mi día termina", " h", () => D.S.DayTo, v => { D.S.DayTo = v; save(); }, 1, 18, 24)),
                Section("Pomodoro",
                    U.Stepper("Foco", " min", () => D.S.FocusMin, v => { D.S.FocusMin = v; save(); }, 5, 5, 120),
                    U.Stepper("Descanso", " min", () => D.S.ShortMin, v => { D.S.ShortMin = v; save(); }, 1, 1, 30),
                    U.Stepper("Descanso largo", " min", () => D.S.LongMin, v => { D.S.LongMin = v; save(); }, 5, 5, 60),
                    U.Stepper("Largo cada", "", () => D.S.LongEvery, v => { D.S.LongEvery = v; save(); }, 1, 2, 8),
                    U.Toggle("Encadenar solo", "Pasa de foco a descanso sin preguntar", D.S.AutoStart, v => { D.S.AutoStart = v; save(); })),
                Section("Avisarme antes de un evento",
                    U.Chips(leads.Select(l => l == 0 ? "Al empezar" : l == 60 ? "1 h" : l + " min"), i => D.S.Leads.Contains(leads[i]), i => { if (!D.S.Leads.Remove(leads[i])) D.S.Leads.Add(leads[i]); save(); })),
                Section("Alarma",
                    U.Chips(Sound.Tones, i => Sound.Pick(D.S.Tone) == Sound.Tones[i], i => { D.S.Tone = Sound.Tones[i]; save(); Sound.Play("alarma", D.S.Tone, D.S.Volume); }),
                    U.Cols("auto *").With(U.Text("Volumen", 14).M(0, 0, 10, 0), vol.At(1)), U.Wrap("Instrumentos y voces grabados por personas, de Freesound (licencia CC0): hollandm, moodyfingers, DarkNightPrincess, qubodup, Caap y más.", 12).M(0, 8, 0, 0)),
                Section("Juego", U.Toggle("Puntos, niveles y premios", "Las rachas siguen aunque lo apagues", D.S.Game, v => { D.S.Game = v; brain.Save(); })),
                Section("Ventana",
                    U.Toggle("Abrir al prender la PC", "", GetAutoRun(), v => SetAutoRun(v)),
                    U.Toggle("Siempre por encima", "Si no, vive pegado al escritorio", D.S.OnTop, v => { D.S.OnTop = v; save(); ApplyLayer(); })));
            if (InstallMe != null) col.Children.Add(Section("Instalar", U.Wrap("Copia la app a tu usuario y crea accesos en el escritorio y el menú Inicio.", 13).M(0, 0, 0, 8), Left_(U.TextBtn("Instalar en esta PC", "Yellow", "YellowEdge", "OnYellow", () => InstallMe(), 40))));
            col.Children.Add(UpdateSection());
            settings.Children.Add(settingsScroll = U.Scroll(col));
            PaintCalendars();
        }
        static UIElement Left_(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        void PaintCalendars()
        {
            if (cals == null) return;
            cals.Children.Clear(); var ag = brain.Agenda;
            foreach (var c in D.S.Calendars.ToList())
            {
                var cc = c;
                cals.Children.Add(new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 5, 6, 5), Margin = new Thickness(0, 0, 0, 6),
                    Child = U.Cols("* auto").With(U.Text(c.Name, 14), U.Bare(U.Icon("x", 16, "Ink"), "Desconectar " + c.Name, () => brain.Agenda.Remove(cc)).At(1)) }.Res(Border.BackgroundProperty, "Well"));
            }
            if (ag.Connected)
                cals.Children.Add(U.Cols("* auto").M(0, 0, 0, 8).With(U.Wrap(ag.Error != "" ? ag.Error : ag.LastSync == null ? "Leyendo..." : "Actualizado a las " + ag.LastSync.Value.ToString("HH:mm"), 12),
                    U.Bare(U.Icon("sync", 18, "Ink"), "Actualizar ahora", () => ag.Sync()).At(1)));
        }
    }
}
