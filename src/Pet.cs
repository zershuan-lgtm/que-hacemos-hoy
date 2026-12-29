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
    /// Ventana de la mascota: camina por el piso, nada para ir a buscarte y levanta el cartel.
    class PetWindow : Window
    {
        double W, H, FX, FY, S;                              // ventana, pies dentro de ella y tamano del dibujo: los fija Resize
        const double Sole = 6;                               // suela y contorno blanco, por debajo de los pies
        readonly Brain brain; Critter ax; string look = ""; readonly Random rnd = new Random();
        readonly Canvas root = new Canvas(), behind = new Canvas(), body = new Canvas(), bits = new Canvas { IsHitTestVisible = false };
        readonly Grid signHost = new Grid(); readonly RotateTransform signR = new RotateTransform(); readonly TranslateTransform signT = new TranslateTransform();
        readonly Rectangle stickL = Stick(), stickR = Stick();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        public bool Live = true; public Action Menu = () => { }, DoubleClick = () => { };

        // Mundo, en pixeles fisicos
        double px, py, vx, vy, tx, ty; bool goal, placed; double homeX;
        double dpi = 1, t, nextWander = 25, nextBlink = 2, blinkT = -1, happyT, hopV, hop, squashV, signA, signV, nextBit, armUp, bored, lastTopT, lastX, lastY;
        double nextSay; int says; long last; bool drag, pressed, hover; Point grab, pressAt; System.Drawing.Rectangle area;
        Notice shown;

        static Rectangle Stick() { return new Rectangle { Width = 7, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromRgb(0xB9, 0x6B, 0x2E)), Stroke = Brushes.White, StrokeThickness = 0 }; }

        public PetWindow(Brain b)
        {
            brain = b; Title = "Mascota"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Content = root; Left = -2000; Top = -2000;
            signHost.VerticalAlignment = VerticalAlignment.Bottom;
            signPos = new Grid { RenderTransformOrigin = new Point(.5, 1) }; signPos.Children.Add(signHost);
            signPos.RenderTransform = new TransformGroup { Children = { signR, signT } };
            var pos = new TransformGroup { Children = { petS, petT } };
            behind.RenderTransform = body.RenderTransform = pos; body.Cursor = behind.Cursor = Cursors.Hand; root.Children.Add(behind);
            foreach (var s in new[] { stickL, stickR }) { s.RenderTransform = new TransformGroup { Children = { signR, signT } }; s.Visibility = Visibility.Hidden; root.Children.Add(s); }
            stickL.RenderTransformOrigin = stickR.RenderTransformOrigin = new Point(.5, 1);
            Resize(); Dress();
            root.Children.Add(body); root.Children.Add(signPos); root.Children.Add(bits);

            MouseButtonEventHandler down = (s, e) => { if (e.ClickCount == 2) { pressed = false; DoubleClick(); return; } pressed = true; pressAt = Native.Cursor; grab = new Point(px - pressAt.X, py - pressAt.Y); body.CaptureMouse(); e.Handled = true; };
            body.MouseLeftButtonDown += down; behind.MouseLeftButtonDown += down;
            body.MouseLeftButtonUp += (s, e) => { body.ReleaseMouseCapture(); if (drag) Release(); else if (pressed) Petted(); pressed = drag = false; };
            body.LostMouseCapture += (s, e) => { if (drag) Release(); pressed = drag = false; };
            MouseRightButtonUp += (s, e) => Menu();
            MouseEnter += (s, e) => hover = true; MouseLeave += (s, e) => hover = false;

            brain.NoticeChanged += OnNotice; brain.Cheered += OnCheer; brain.Changed += Dress;
            Closed += (s, e) => { timer.Stop(); brain.NoticeChanged -= OnNotice; brain.Cheered -= OnCheer; brain.Changed -= Dress; };
            Loaded += (s, e) => { if (!Live) return; Native.ToolWindow(this, true); Settle(); timer.Start(); };
            timer.Interval = TimeSpan.FromMilliseconds(16); timer.Tick += (s, e) => Frame();
            OnNotice();
        }

        readonly ScaleTransform petS = new ScaleTransform(); readonly TranslateTransform petT = new TranslateTransform(); Grid signPos;
        /// Aplica el tamano elegido. El cartel no cambia: tiene que leerse igual.
        public void Resize()
        {
            S = .86 * Math.Max(60, Math.Min(200, brain.D.S.PetSize)) / 100; W = Math.Ceiling(Math.Max(300, 230 * S + 100)); H = Math.Ceiling(276 + 136 * S + Sole * S); FX = W / 2; FY = H - Sole * S;
            Width = root.Width = signHost.Width = signPos.Width = W; Height = root.Height = H; signPos.Height = FY - 136 * S;
            petS.ScaleX = petS.ScaleY = S; petT.X = FX; petT.Y = FY; lastX = double.NaN;
            foreach (var s in new[] { stickL, stickR }) { s.Height = 108 * S + 8; Canvas.SetTop(s, FY - 140 * S); }
            Canvas.SetLeft(stickL, FX - 46 * S - 3.5); Canvas.SetLeft(stickR, FX + 46 * S - 3.5);
        }

        /// Cambia de animal o de accesorio sin cerrar la ventana.
        void Dress()
        {
            var k = brain.D.S.Animal + "|" + (brain.D.S.Game ? brain.D.S.Wear : ""); if (k == look) return;
            bool first = look == ""; look = k; ax = new Critter(brain.D.S.Animal, brain.D.S.Game ? brain.D.S.Wear : "");
            behind.Children.Clear(); body.Children.Clear();
            behind.Children.Add(ax.Outline); behind.Children.Add(ax.Back); body.Children.Add(ax.Front);
            if (!first) { happyT = 1.6; Hop(380); Emit("spark", 12); Say(); }
        }
        bool Swims { get { return ax.Kind == "ajolote" || ax.Kind == "tortuga"; } }
        double Pace { get { return ax.Kind == "tortuga" ? .6 : ax.Kind == "conejo" ? 1.25 : 1; } }
        /// Miau, guau... solo si las voces estan prendidas y no hay silencio.
        public void Say() { if (Live && brain.D.S.Voices && !brain.Quiet && !brain.FullScreen) Sound.Voice(ax.Kind, brain.D.S.Volume); }

        void Settle()
        {
            var src = PresentationSource.FromVisual(this); if (src != null) dpi = src.CompositionTarget.TransformToDevice.M11;
            area = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            if (!placed) { placed = true; px = homeX = area.Right - (384 + 28 + 150) * dpi; py = area.Bottom + 200 * dpi; vy = -900 * dpi; }
        }

        // ---------- Reacciones ----------
        void Petted()
        {
            brain.Pet(); happyT = 1.6; Hop(250); Emit("heart", 6);
            if (brain.D.S.Voices && !brain.Quiet) Say(); else Sound.Play("pop", brain.D.S.Tone, brain.D.S.Volume);
        }
        void OnCheer() { happyT = 2.4; Hop(420); Emit("spark", 14); }
        void Hop(double v) { if (hop <= 0) { hopV = v; squashV -= 2.5; } }
        void Release() { homeX = px; goal = false; brain.Touch(); vx *= .3; }

        void OnNotice()
        {
            var n = brain.Current;
            if (n != shown)
            {
                shown = n; signHost.Children.Clear();
                stickL.Visibility = stickR.Visibility = n == null ? Visibility.Hidden : Visibility.Visible;
                if (n != null) { var s = BuildSign(n); signHost.Children.Add(s); U.PopIn(s, 0, .2); signV = 90; Hop(330); says = 0; nextSay = t + 14; if (n.MaxLevel > 0) Say(); }
                goal = false; nextWander = t + 6;
            }
            else if (n != null && n.Level > 0) { signV += 160; Hop(300 + 60 * n.Level); Say(); }
        }

        FrameworkElement BuildSign(Notice n)
        {
            string bg = n.Kind == Kind.Meeting ? "Teal" : n.Kind == Kind.Timer ? "Yellow" : "White", edge = n.Kind == Kind.Meeting ? "TealEdge" : n.Kind == Kind.Timer ? "YellowEdge" : "Hint";
            string on = n.Kind == Kind.Meeting ? "OnTeal" : n.Kind == Kind.Timer ? "OnYellow" : "Dark"; var head = U.Text(n.Title, 20, on, true); head.TextWrapping = TextWrapping.Wrap; head.TextAlignment = TextAlignment.Center;
            var txt = U.Text(n.Body, 14, on); txt.TextWrapping = TextWrapping.Wrap; txt.TextAlignment = TextAlignment.Center; txt.MaxHeight = 60; txt.ToolTip = n.Body;
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) };
            for (int i = 0; i < n.Actions.Count; i++)
            {
                var a = n.Actions[i];
                row.Children.Add(U.TextBtn(a.Label, i == 0 ? "Pink" : "White", i == 0 ? "PinkEdge" : "Hint", i == 0 ? "OnPink" : "Dark", () => { happyT = 1.2; brain.Answer(n, a); }, 38, 13).M(3, 0, 3, 0));
            }
            var c = U.Col(head, txt); if (n.Actions.Count > 0) c.Children.Add(row);
            var close = U.Bare(U.Icon("x", 14, on, 3.4), "Cerrar aviso", () => brain.Answer(n, null), 24); close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top; close.M(0, 7, 9, 0);
            // Borde blanco de sticker, igual que la mascota
            var g = new Grid { MaxWidth = 272, MinWidth = 190, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(24), Background = Brushes.White });
            g.Children.Add(U.Block(c, bg, edge, 20, new Thickness(24, 11, 24, 10), 6).M(4, 4, 4, 4)); g.Children.Add(close);
            return g;
        }

        // ---------- Particulas ----------
        class Bit { public UIElement E; public double X, Y, VX, VY, Life, Max; }
        readonly List<Bit> live = new List<Bit>();
        void Emit(string kind, int n)
        {
            if (!U.Motion) return;
            for (int i = 0; i < n; i++)
            {
                double s = 8 + rnd.NextDouble() * 9; FrameworkElement e;
                if (kind == "z") { var z = new BubbleText("z", 14 + rnd.Next(8), "White"); foreach (Path q in z.Children) { q.Fill = new SolidColorBrush(Color.FromRgb(0x14, 0x28, 0x4B)); q.Stroke = Brushes.White; q.StrokeThickness = 1.2; } e = z; }
                else
                {
                    string d = kind == "heart" ? "M12,21 C4,14 2,10 2,7 C2,1 9,1 12,6 C15,1 22,1 22,7 C22,10 20,14 12,21 Z" : kind == "bubble" ? "M2,12 a10,10 0 1 0 20,0 a10,10 0 1 0 -20,0 Z" : "M12,1 L15,9 L23,12 L15,15 L12,23 L9,15 L1,12 L9,9 Z";
                    e = new Path { Data = Geometry.Parse(d), Stretch = Stretch.Uniform, Width = s * (kind == "bubble" ? .7 : 1.25), Stroke = Brushes.White, StrokeThickness = kind == "bubble" ? 2 : 1.5,
                        Fill = kind == "bubble" ? new SolidColorBrush(Color.FromArgb(150, 0x7F, 0xDD, 0xEA)) : new SolidColorBrush(kind == "heart" ? Color.FromRgb(0xE3, 0x26, 0x62) : i % 2 == 0 ? Color.FromRgb(0xFF, 0xCB, 0x2E) : Color.FromRgb(0x2C, 0xCB, 0xB4)) };
                }
                bool spark = kind == "spark"; double an = rnd.NextDouble() * Math.PI * 2;
                bits.Children.Add(e);
                live.Add(new Bit { E = e, X = FX + (spark ? 0 : rnd.Next(-45, 45)), Y = FY - (kind == "bubble" ? 60 : 90) * S - hop, VX = spark ? Math.Cos(an) * 150 : rnd.Next(-18, 18), VY = spark ? Math.Sin(an) * 150 - 40 : -45 - rnd.Next(40), Max = kind == "z" ? 2.2 : 1.1 + rnd.NextDouble() * .5 });
            }
        }

        // ---------- Movimiento ----------
        double Floor { get { return area.Bottom - Sole * S * dpi; } }   // apoya la suela, no el centro del pie
        void Seek(double x, double y) { tx = x; ty = y; goal = true; }

        void Think(double dt)
        {
            var c = Native.Cursor; var n = brain.Current;
            var scr = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)px, (int)Math.Min(py - 20, Math.Max(area.Bottom - 20, 0)))).WorkingArea; area = scr;
            if (drag) return;
            if (hover) { goal = false; return; }        // quieta para poder hacer clic
            int lvl = n == null ? 0 : n.Level;
            if (lvl >= 2 && !brain.UserAway)
            {
                // Te busca: se para al costado del cursor, sin taparlo.
                var cs = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)c.X, (int)c.Y)).WorkingArea;
                double d = Math.Sqrt(Math.Pow(c.X - px, 2) + Math.Pow(c.Y - (py - 90 * dpi), 2));
                if (!goal && d > (lvl == 2 ? 420 : 290) * dpi || goal && d > 230 * dpi)
                {
                    area = cs; double side = px < c.X ? -1 : 1; if (c.X + side * 210 * dpi < cs.Left + 150 * dpi || c.X + side * 210 * dpi > cs.Right - 150 * dpi) side = -side;
                    Seek(c.X + side * 210 * dpi, Math.Min(cs.Bottom - Sole * S * dpi, Math.Max(cs.Top + H * dpi, c.Y + 110 * dpi)));
                }
                else if (d <= 230 * dpi) goal = false;
                return;
            }
            if (lvl == 0 && py < Floor - 3 && !goal || n == null && py < Floor - 3) { Seek(homeX, Floor); return; }
            if (goal || brain.Focusing || brain.Quiet || brain.UserAway || brain.FullScreen) return;
            // Paseos: cuanto mas tiempo sin atencion, mas seguido y mas lejos.
            if (t > nextWander)
            {
                double range = (lvl == 1 ? 260 : 60 + 620 * bored) * dpi;
                nextWander = t + (lvl == 1 ? 1.5 : 45 - 38 * bored + rnd.NextDouble() * 12);
                Seek(Math.Max(area.Left + 80 * dpi, Math.Min(area.Right - 80 * dpi, homeX + (rnd.NextDouble() * 2 - 1) * range)), Floor);
                if (bored > .6 && rnd.Next(2) == 0) Hop(320);
            }
        }

        void Move(double dt)
        {
            if (drag)
            {
                var c = Native.Cursor; double nx = c.X + grab.X, ny = c.Y + grab.Y;
                vx = vx * .7 + (nx - px) / dt * .3; vy = 0; px = nx; py = ny; return;
            }
            bool swim = goal && (Math.Abs(ty - py) > 6 || py < Floor - 6); int lvl = shown == null ? 0 : shown.Level;
            double wantX = 0, wantY = 0;
            if (goal)
            {
                double dx = tx - px, dy = ty - py, d = Math.Sqrt(dx * dx + dy * dy);
                double max = (swim ? 420 + lvl * 90 : (95 + bored * 90 + lvl * 70) * Pace) * dpi, v = Math.Min(max, d * 3.2);
                if (d < 4) goal = false; else { wantX = dx / d * v; wantY = dy / d * v; }
            }
            double k = 1 - Math.Exp(-dt * 7); vx += (wantX - vx) * k; vy += (wantY - vy) * k; px += vx * dt; py += vy * dt;
            double m = (shown != null ? 150 : 81 * S) * dpi;
            px = Math.Max(area.Left + m, Math.Min(area.Right - m, px));
            if (py > Floor && vy >= -1) { py = Floor; vy = 0; }
            if (shown != null) py = Math.Max(area.Top + H * dpi * .98, py);
        }

        public void Frame()
        {
            var nowT = System.Diagnostics.Stopwatch.GetTimestamp();
            double dt = last == 0 ? .016 : Math.Min(.05, (nowT - last) / (double)System.Diagnostics.Stopwatch.Frequency); last = nowT;
            if (dt <= 0) return;
            if (pressed && !drag && (Native.Cursor - pressAt).Length > 6) { drag = true; brain.Touch(); }
            Think(dt); Move(dt); Animate(dt);
            double wx = Math.Round(px - FX * dpi), wy = Math.Round(py - FY * dpi);
            if (wx != lastX || wy != lastY) { lastX = wx; lastY = wy; Native.Move(this, wx, wy); }
            if (shown != null && shown.Level >= 2 && t > nextSay && says < 5 && !brain.UserAway) { says++; nextSay = t + 14; Say(); }
            if (t - lastTopT > 3) { lastTopT = t; Native.ToTopMost(this); var s = PresentationSource.FromVisual(this); if (s != null) dpi = s.CompositionTarget.TransformToDevice.M11; }
            // Quieta gasta menos cuadros que en movimiento.
            bool lively = goal || drag || hop > 0 || happyT > 0 || live.Count > 0 || Math.Abs(signV) > 8 || py < Floor - 2;
            var ms = lively ? 16 : ax.Mood == Mood.Sleep ? 100 : 50;
            if (timer.Interval.TotalMilliseconds != ms) timer.Interval = TimeSpan.FromMilliseconds(ms);
        }

        /// Todo el cuerpo sale de unos pocos numeros: velocidad, salto y un par de resortes.
        public void Animate(double dt)
        {
            t += dt; bored = brain.Boredom; int lvl = shown == null ? 0 : shown.Level;
            double sp = Math.Sqrt(vx * vx + vy * vy) / dpi; bool air = Live && py < Floor - 6 && !drag, walking = !air && !drag && sp > 14, swimming = air && sp > 40;
            bool asleep = brain.UserAway && shown == null && !goal;
            if (happyT > 0) happyT -= dt;
            ax.Mood = happyT > 0 ? Mood.Happy : asleep ? Mood.Sleep : lvl > 0 || drag ? Mood.Alert : Mood.Normal;
            ax.MouthOpen = lvl >= 1 || drag; ax.Headphones = brain.Focusing; ax.Shades = brain.Resting;

            // Salto con aplaste
            if (hopV != 0 || hop > 0) { hop += hopV * dt; hopV -= 1500 * dt; if (hop <= 0) { squashV += Math.Min(6, -hopV / 60); hop = 0; hopV = 0; } }
            squashV += (-ax.Squash * 260 - squashV * 13) * dt; ax.Squash += squashV * dt;
            ax.Squash = Math.Max(-.28, Math.Min(.3, ax.Squash));
            double breathe = Math.Sin(t * (asleep ? 1.4 : 2.4)) * .018;
            double step = t * (walking ? 7 + sp / 22 : swimming ? 13 : 0);
            if (Math.Abs(vx) > 20 * dpi) ax.Face = vx > 0 ? 1 : -1;
            ax.Lift = hop + (walking ? Math.Abs(Math.Sin(step)) * (ax.Kind == "conejo" ? 17 : 5) : air ? Math.Sin(t * 3) * 5 + 5 : 0);
            double tilt = swimming ? Math.Max(-26, Math.Min(26, vx / dpi * .06)) : walking ? Math.Sin(step) * 4 : drag ? Math.Max(-30, Math.Min(30, -vx / dpi * .03)) : lvl >= 2 ? Math.Sin(t * 14) * 4 : 0;
            ax.Tilt += (tilt - ax.Tilt) * Math.Min(1, dt * 12);
            ax.HeadTilt = Math.Sin(t * .9) * 2.5 + (asleep ? 5 : 0) + (brain.Focusing ? Math.Sin(t * 4.2) * 2.5 : 0); ax.HeadY = -breathe * 90 + (asleep ? 5 : 0) + ax.Squash * 10;
            ax.Gill = t * (swimming ? 13 : walking || lvl > 0 ? 7 : 2.6); ax.GillSpread = 3 + Math.Min(12, sp / 30) + (happyT > 0 ? 8 : 0);
            ax.Tail = Math.Sin(t * (swimming ? 14 : happyT > 0 ? 12 : ax.Kind == "perro" ? 9 : 3)) * (swimming ? 22 : ax.Kind == "perro" ? 16 : 9);
            ax.Wings = air && !Swims; ax.Flap = t * 19;
            ax.LegL = walking || swimming ? Math.Sin(step) * 34 : drag ? Math.Sin(t * 11) * 28 : 0; ax.LegR = -ax.LegL;
            // Brazos: colgando, o estirados sosteniendo los palos
            armUp += ((shown != null ? 1 : 0) - armUp) * Math.Min(1, dt * 12);
            ax.EarFold = armUp;
            double sway = walking ? Math.Sin(step) * 26 : Math.Sin(t * 2.4) * 5;
            ax.ArmL = (14 + sway) * (1 - armUp) + 100 * armUp + (drag ? 70 + Math.Sin(t * 12) * 20 : 0) * (1 - armUp);
            ax.ArmR = (-14 + sway) * (1 - armUp) - 100 * armUp - (drag ? 70 + Math.Sin(t * 12) * 20 : 0) * (1 - armUp);

            // Mirada y parpadeo
            if (Live)
            {
                var c = Native.Cursor; double lx = c.X - px, ly = c.Y - (py - 80 * dpi), l = Math.Max(160 * dpi, Math.Sqrt(lx * lx + ly * ly));
                ax.LookX += (lx / l - ax.LookX) * .15; ax.LookY += (ly / l - ax.LookY) * .15;
            }
            if (t > nextBlink) { blinkT = 0; nextBlink = t + 1.8 + rnd.NextDouble() * 4; }
            if (blinkT >= 0) { blinkT += dt; ax.Blink = blinkT > .16 ? 0 : Math.Sin(blinkT / .16 * Math.PI); if (blinkT > .16) blinkT = -1; }

            // El cartel se balancea con retraso
            double pull = -vx / dpi * .035 + (lvl >= 2 ? Math.Sin(t * 14) * 5 : lvl == 1 ? Math.Sin(t * 6) * 3 : Math.Sin(t * 1.6) * 1.2);
            signV += ((pull - signA) * 170 - signV * 9) * dt; signA = Math.Max(-13, Math.Min(13, signA + signV * dt)); signR.Angle = signA; signT.Y = -ax.Lift * S + ax.Squash * 40;

            if (t > nextBit) { nextBit = t + (swimming ? .12 : 1.5); if (swimming) Emit(Swims ? "bubble" : "spark1", 1); else if (asleep) Emit("z", 1); }
            foreach (var p in live.ToList())
            {
                p.Life += dt; p.X += p.VX * dt; p.Y += p.VY * dt; if (p.Life > p.Max) { bits.Children.Remove(p.E); live.Remove(p); continue; }
                Canvas.SetLeft(p.E, p.X - 8); Canvas.SetTop(p.E, p.Y); p.E.Opacity = Math.Min(1, (p.Max - p.Life) * 3);
            }
            double q = ax.Squash; ax.Squash += breathe; ax.Pose(); ax.Squash = q;
        }
        public void TestWings() { ax.Wings = true; ax.Flap = 1; ax.Tilt = 14; ax.Pose(); }
        public Canvas Root { get { return root; } }
        public string Where { get { return (int)px + "," + (int)py; } }
    }
}
