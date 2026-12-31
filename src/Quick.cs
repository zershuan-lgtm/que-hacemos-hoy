using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace QueHacemosHoy
{
    /// Atajo de teclado que funciona desde cualquier programa.
    class HotKey : IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        public const string Off = "Apagado";
        public static readonly string[] Names = { "Ctrl + Alt + Espacio", "Ctrl + Shift + Espacio", "Shift + F9", Off };
        static readonly uint[][] Keys = { new uint[] { 3, 0x20 }, new uint[] { 6, 0x20 }, new uint[] { 4, 0x78 } };
        readonly HwndSource src; readonly Action hit; bool on; public IntPtr Handle { get { return src.Handle; } }
        public HotKey(Action a)
        {
            hit = a; src = new HwndSource(new HwndSourceParameters("Atajo") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            src.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) => { if (m == 0x312) { done = true; hit(); } return IntPtr.Zero; });
        }
        /// false si otro programa ya usa esa combinacion.
        public bool Set(string name)
        {
            if (on) { UnregisterHotKey(src.Handle, 1); on = false; }
            int i = Array.IndexOf(Names, name); if (i < 0 || i >= Keys.Length) return true;
            return on = RegisterHotKey(src.Handle, 1, Keys[i][0] | 0x4000, Keys[i][1]);
        }
        public void Dispose() { Set(Off); src.Dispose(); }
    }

    /// Ventanita para sacarse una idea de la cabeza sin cambiar de programa.
    class QuickWindow : Window
    {
        public readonly TextBox Entry = new TextBox { MaxLength = 160 }; public FrameworkElement Root { get; private set; }
        bool closing;
        public QuickWindow(Brain brain)
        {
            Title = Lang.T("Agregar tarea", "Add task"); WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; FontFamily = U.Body; Topmost = true; ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            var help = U.Text(Lang.T("Enter guarda, Esc cierra. Con una hora (18:30) recibes un aviso.", "Enter saves, Esc closes. Include a time (18:30) to get an alert."), 12, "Soft");
            Root = new Grid { Width = 460, Margin = new Thickness(10) }.With(U.Block(U.Col(U.Text(Lang.T("Agregar tarea", "Add task"), 18, "Ink", true).M(2, 0, 0, 7), U.Input(Entry, Lang.T("Ej: llamar a Ana 18:30", "E.g. call Ana 18:30"), 46), help.M(3, 7, 0, 0)), "Water", "WaterEdge", 22, new Thickness(16, 12, 16, 13), 6));
            Content = Root;
            Entry.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter || closing) return;
                var t = brain.AddTask(Entry.Text); if (t == null) { Leave(); return; }
                closing = true; Entry.IsEnabled = false; help.Text = t.At == "" ? Lang.T("Guardada.", "Saved.") : (t.Reminded == "" ? Lang.T("Guardada. Aviso a las ", "Saved. Alert at ") : Lang.T("Guardada. Aviso mañana a las ", "Saved. Alert tomorrow at ")) + t.At + "."; help.Res(TextBlock.ForegroundProperty, "Ink");
                var w = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) }; w.Tick += (a, b) => { w.Stop(); closing = false; Leave(); }; w.Start();
            };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; closing = false; Leave(); } };
            Deactivated += (s, e) => { if (Entry.Text.Trim() == "") Leave(); };      // con algo escrito espera, para no perderlo
            SourceInitialized += (s, e) => Native.ToolWindow(this, false);
            Loaded += (s, e) => { var a = SystemParameters.WorkArea; Left = a.Left + (a.Width - ActualWidth) / 2; Top = a.Top + a.Height * .28; Grab(); };
        }
        public void Grab() { Activate(); Native.SetForegroundWindow(new WindowInteropHelper(this).Handle); Entry.Focus(); }
        bool gone; void Leave() { if (gone || closing) return; gone = true; Dispatcher.BeginInvoke(new Action(Close)); }
    }
}
