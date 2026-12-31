using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    /// Tarjeta de avisos: aparece abajo a la derecha cuando hay algo que decir y se va al responder.
    class ToastWindow : Window
    {
        readonly Brain brain; readonly Grid host = new Grid { Width = 320, Margin = new Thickness(10) };
        readonly DispatcherTimer top = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        Notice shown; int level; TextBlock head; List<NoticeAction> buttons;
        public FrameworkElement Root { get { return host; } }

        public ToastWindow(Brain b)
        {
            brain = b; Title = Lang.T("Aviso", "Alert"); WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; FontFamily = U.Body;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Content = host; Left = -4000; Top = -4000;
            SourceInitialized += (s, e) => Native.ToolWindow(this, true);
            SizeChanged += (s, e) => Place();
            top.Tick += (s, e) => { Place(); Native.ToTopMost(this); };
            brain.NoticeChanged += OnNotice; Closed += (s, e) => { top.Stop(); brain.NoticeChanged -= OnNotice; };
        }

        void Place() { var a = SystemParameters.WorkArea; Left = a.Right - ActualWidth - 6; Top = a.Bottom - ActualHeight - 6; }

        /// Muestra el aviso actual, si hay. Cuando insiste, la tarjeta da un saltito.
        public void OnNotice()
        {
            var n = brain.Current;
            if (n == null) { shown = null; host.Children.Clear(); top.Stop(); Hide(); return; }
            if (n != shown)
            {
                shown = n; level = 0; host.Children.Clear(); var c = Card(n); host.Children.Add(c);
                if (!IsVisible) Show(); UpdateLayout(); Place(); Native.ToTopMost(this); top.Start(); U.PopIn(c, 0, .8);
            }
            else
            {
                if (buttons != n.Actions) { host.Children.Clear(); host.Children.Add(Card(n)); } else if (head.Text != n.Title) head.Text = n.Title;
                if (n.Level > level) U.Bump(host, 1.05);
            }
            level = n.Level;
        }

        FrameworkElement Card(Notice n)
        {
            // Reunion y temporizador piden atencion: van con relleno. El resto usa el fondo del panel.
            bool loud = n.Kind == Kind.Meeting || n.Kind == Kind.Timer; string bg = loud ? "Pink" : "Water", edge = loud ? "PinkEdge" : "WaterEdge", on = loud ? "OnPink" : "Ink";
            buttons = n.Actions; head = U.Text(n.Title, 20, on, true); head.TextWrapping = TextWrapping.Wrap; head.M(0, 0, 26, 2);
            var txt = U.Text(n.Body, 14, on); txt.TextWrapping = TextWrapping.Wrap; txt.MaxHeight = 76; txt.ToolTip = n.Body; if (n.Body == "") txt.Visibility = Visibility.Collapsed;
            var c = U.Col(head, txt);
            if (n.Actions.Count > 0)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                for (int i = 0; i < n.Actions.Count; i++)
                {
                    var a = n.Actions[i];
                    row.Children.Add(U.TextBtn(a.Label, i > 0 ? "Card" : loud ? "Yellow" : "Act", i > 0 ? "CardEdge" : loud ? "YellowEdge" : "ActEdge", i > 0 ? on : loud ? "OnYellow" : "OnAct", () => brain.Answer(n, a), 34, 13).M(0, 0, 7, 7));
                }
                c.Children.Add(row);
            }
            var close = U.Bare(U.Icon("x", 14, on, 3.4), Lang.T("Cerrar aviso", "Close alert"), () => brain.Answer(n, null), 26); close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top; close.M(0, 8, 9, 0);
            return new Grid().With(U.Block(c, bg, edge, 20, new Thickness(18, 12, 16, n.Actions.Count > 0 ? 6 : 13), 6), close);
        }
    }
}
