using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    /// La pausa: tapa la ventana que llego a su limite. No la cierra, asi no se pierde nada, y las pestanas quedan a la vista.
    class CoverWindow : Window
    {
        readonly Brain brain; readonly Grid host = new Grid(); readonly DispatcherTimer follow = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        Seen target; Limit limit; string key = ""; DateTime since; Button more; Native.Box at; TaskItem next;
        public FrameworkElement Root { get { return host; } } public bool Desktop = true; public Action<IntPtr> Leave = Native.Minimize;
        public IntPtr Handle { get { return IsVisible ? new WindowInteropHelper(this).Handle : IntPtr.Zero; } }

        public CoverWindow(Brain b)
        {
            brain = b; Title = Lang.T("Pausa", "Pause"); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Left = Top = -4000; Width = Height = 200;
            FontFamily = U.Body; UseLayoutRounding = true; Content = host; host.Res(Panel.BackgroundProperty, "Water"); this.Res(BackgroundProperty, "Water");
            SourceInitialized += (s, e) => Native.ToolWindow(this, false); follow.Tick += (s, e) => Sync(); Closed += (s, e) => follow.Stop();
        }

        /// Se llama en cada tic, y mas seguido mientras esta puesta para acompanar a la ventana.
        public void Sync()
        {
            var act = brain.Act; var l = act.Block; var s = act.Now;
            if (l == null && target != null && Desktop)
            {
                // Pasaste a otra ventana: sigue tapada mientras no le estorbe a la que usas.
                string why; if (act.Find(target, out why) == limit && limit != null && Native.OnScreen(target.H) && !Native.Overlaps(Native.Front(), at, Handle)) { l = limit; s = target; }
            }
            if (l == null || s == null) { Lift(); return; }
            var k = l.Id + (act.Closed(l)) + s.H; bool fresh = k != key; if (fresh) { key = k; target = s; limit = l; since = Clock.Now; Fill(act.Closed(l)); } target = s;
            if (Desktop)
            {
                var b = Native.Edges(s.H); int top = s.Host != "" ? Math.Min(s.Top, b.H - 120) : 0; top = Math.Max(0, top); b.T += top; b.H -= top; if (b.W < 60 || b.H < 60) { Lift(); return; }
                if (!IsVisible) { Show(); at = new Native.Box(); follow.Start(); if (s.Host == "") { Activate(); Native.SetForegroundWindow(new WindowInteropHelper(this).Handle); } }      // sobre una pagina no roba el teclado: puedes cambiar de pestana
                if (b.L != at.L || b.T != at.T || b.W != at.W || b.H != at.H) { at = b; Native.Move(this, b.L, b.T, b.W, b.H); }
                if (fresh) Native.ToTopMost(this);
            }
            else if (!IsVisible) Show();
            Count();
        }
        void Lift() { if (key == "") return; key = ""; target = null; limit = null; follow.Stop(); Hide(); host.Children.Clear(); }

        void Count()
        {
            if (more == null) return; int left = brain.Act.WaitSecs(limit) - (int)(Clock.Now - since).TotalSeconds; bool ok = left <= 0; if (more.IsEnabled != ok) more.IsEnabled = ok;
            var t = ok ? Lang.T("5 min más", "5 more min") : Lang.T("5 min más, en ", "5 more min, in ") + left + " s"; var x = (TextBlock)more.Content; if (x.Text != t) { x.Text = t; more.Named(t); }
        }
        void Fill(string why)
        {
            host.Children.Clear(); more = null; bool web = target.Host != ""; next = brain.TopTask; var h = target.H; var t = next; var l = limit;
            var head = U.Wrap(l.Name + Lang.T(" está en pausa", " is paused"), 28, "Ink"); head.FontFamily = U.Fat; head.FontWeight = U.FatW;
            var c = U.Col(head, U.Wrap(why, 15, "Ink").M(0, 8, 0, 0)); c.MaxWidth = 430; c.Margin = new Thickness(24); c.VerticalAlignment = VerticalAlignment.Center;
            if (t != null && !brain.Focusing) c.Children.Add(U.Wrap(Lang.T("Siguiente tarea: ", "Next task: ") + (t.Next == null ? t.Title : t.Next.Title), 15, "Soft").M(0, 4, 0, 0));
            var row = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) }; Action<Button> add = b => row.Children.Add(b.M(0, 0, 8, 8)); Action away = () => { Leave(h); brain.Act.Now = null; brain.Touch(); };
            if (t != null && !brain.Focusing) { add(U.TextBtn(Lang.T("Empezar 5 min", "Start 5 min"), "Yellow", "YellowEdge", "OnYellow", () => { away(); brain.FocusOn(t, 5); }, 42)); add(U.TextBtn(Lang.T("Minimizar", "Minimize"), "Card", "CardEdge", "Ink", away, 42)); }
            else add(U.TextBtn(Lang.T("Minimizar", "Minimize"), "Yellow", "YellowEdge", "OnYellow", away, 42));
            if (l.Mode != "firme") { more = U.TextBtn(Lang.T("5 min más", "5 more min"), "Card", "CardEdge", "Ink", () => brain.Act.Pass(l), 42); more.MinWidth = 160; more.IsEnabled = false; add(more); }
            c.Children.Add(row); c.Children.Add(U.Wrap(web ? Lang.T("Minimiza todo el navegador. También puedes cambiar de pestaña.", "This minimizes the whole browser. You can also switch tabs.") : Lang.T("Minimizar no cierra el programa.", "Minimizing doesn't close the app."), 13).M(0, 4, 0, 0));
            var sc = U.Scroll(c); sc.VerticalAlignment = VerticalAlignment.Center; sc.HorizontalAlignment = HorizontalAlignment.Center; host.Children.Add(sc); Count(); if (IsVisible) U.PopIn(c, 0, .95);
        }
    }
}
