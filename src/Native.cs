using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace QueHacemosHoy
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint cb, time; }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);

        const uint NOSIZE = 1, NOMOVE = 2, NOZ = 4, NOACT = 16;
        static IntPtr H(Window w) { return new WindowInteropHelper(w).Handle; }

        public static double IdleSeconds
        {
            get { var l = new LASTINPUT { cb = 8 }; GetLastInputInfo(ref l); return unchecked((uint)Environment.TickCount - l.time) / 1000.0; }
        }
        /// Juego, video o presentacion a pantalla completa.
        public static bool FullScreen { get { int s; return SHQueryUserNotificationState(out s) == 0 && s >= 2 && s <= 4; } }

        public static void ToolWindow(Window w, bool noActivate)
        {
            SetLong(H(w), -20, new IntPtr(GetLong(H(w), -20).ToInt64() | (noActivate ? 0x08000080L : 0x80L)));
        }
        /// Cuelga la ventana del escritorio: asi sobrevive a Win+D.
        public static void StickToDesktop(Window w, bool stick) { SetLong(H(w), -8, stick ? FindWindow("Progman", null) : IntPtr.Zero); }
        public static void ToBottom(Window w) { SetWindowPos(H(w), new IntPtr(1), 0, 0, 0, 0, NOSIZE | NOMOVE | NOACT); }
        public static void ToTopMost(Window w) { SetWindowPos(H(w), new IntPtr(-1), 0, 0, 0, 0, NOSIZE | NOMOVE | NOACT); }

        // ---------- Mover y cambiar de tamano de una sola vez, en pixeles ----------
        public struct Box { public int L, T, W, H; }
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
        public static Point Mouse() { PT p; GetCursorPos(out p); return new Point(p.X, p.Y); }
        public static Box Bounds(Window w) { RECT r; GetWindowRect(H(w), out r); return new Box { L = r.L, T = r.T, W = r.R - r.L, H = r.B - r.T }; }
        public static void Move(Window w, int l, int t, int cx, int cy) { SetWindowPos(H(w), IntPtr.Zero, l, t, cx, cy, NOZ | NOACT); }

        // ---------- Ventanas de otros programas ----------
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", EntryPoint = "ShowWindowAsync")] static extern bool ShowLater(IntPtr h, int cmd);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int GetEdges(IntPtr h, int a, out RECT r, int size);
        /// Lo que se ve de una ventana, sin su sombra.
        public static Box Edges(IntPtr h) { RECT r; if (GetEdges(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return new Box { L = r.L, T = r.T, W = r.R - r.L, H = r.B - r.T }; }
        public static bool OnScreen(IntPtr h) { return IsWindowVisible(h) && !IsIconic(h); }
        public static IntPtr Front() { return GetForegroundWindow(); }
        public static void Minimize(IntPtr h) { ShowLater(h, 6); }
        public static bool Overlaps(IntPtr h, Box b, IntPtr self)
        {
            if (h == IntPtr.Zero || h == self) return false; var a = Edges(h); return a.L < b.L + b.W && b.L < a.L + a.W && a.T < b.T + b.H && b.T < a.T + a.H;
        }

        // ---------- Vidrio: ventana aparte, detras del panel, que desenfoca lo que haya debajo ----------
        [StructLayout(LayoutKind.Sequential)] struct Accent { public int State, Flags, Color, Anim; }
        [StructLayout(LayoutKind.Sequential)] struct AttrData { public int Attr; public IntPtr Data; public int Size; }
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref AttrData d);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool GetParam(int what, int size, System.Text.StringBuilder s, int flags);
        /// Archivo del fondo de escritorio, o "" si es un color liso.
        public static string Wallpaper() { var s = new System.Text.StringBuilder(520); return GetParam(0x73, 260, s, 0) ? s.ToString() : ""; }

        public class Blur : IDisposable
        {
            readonly HwndSource src; readonly Window over; bool shown;
            public Blur(Window o)
            {
                over = o; src = new HwndSource(new HwndSourceParameters("Vidrio") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080, Width = 10, Height = 10, PositionX = -4000 });
                src.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;
                int round = 2, none = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(src.Handle, 33, ref round, 4); DwmSetWindowAttribute(src.Handle, 34, ref none, 4);   // esquinas de Windows, sin borde
            }
            public void Tint(System.Windows.Media.Color c, double alpha)
            {
                var a = new Accent { State = 4, Flags = 0, Color = (int)Math.Max(1, alpha * 255) << 24 | c.B << 16 | c.G << 8 | c.R };
                var p = Marshal.AllocHGlobal(16); try { Marshal.StructureToPtr(a, p, false); var d = new AttrData { Attr = 19, Data = p, Size = 16 }; SetWindowCompositionAttribute(src.Handle, ref d); } finally { Marshal.FreeHGlobal(p); }
            }
            /// Justo debajo del panel, un pelo mas chica para que no asome.
            public void Follow(double radius, double bottom)
            {
                if (!shown || src.IsDisposed) return; var own = GetLong(H(over), -8); if (GetLong(src.Handle, -8) != own) SetLong(src.Handle, -8, own);   // mismo dueno: si no, quedaria detras del escritorio
                RECT r; GetWindowRect(H(over), out r); var k = PresentationSource.FromVisual(over); double s = k == null ? 1 : k.CompositionTarget.TransformToDevice.M11;
                // Windows solo redondea a 8: entra lo justo para que sus esquinas caigan dentro de la curva del panel.
                int m = (int)Math.Ceiling(s * Math.Max(1, (radius - 8) * .3)), nw = r.R - r.L - 2 * m, nh = r.B - r.T - 2 * m - (int)(bottom * s);
                SetWindowPos(src.Handle, H(over), r.L + m, r.T + m, nw, nh, NOACT);
            }
            public void Show(bool on) { if (on == shown || src.IsDisposed) return; shown = on; ShowWindow(src.Handle, on ? 8 : 0); }
            public void Dispose() { if (!src.IsDisposed) src.Dispose(); }
        }
    }
}
