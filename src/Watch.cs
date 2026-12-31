using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace QueHacemosHoy
{
    /// Mira que ventana esta al frente. En un navegador lee la barra de direcciones, y se queda solo con el sitio.
    class Watch
    {
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr p);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        static readonly HashSet<string> Browsers = new HashSet<string> { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe" };
        static readonly HashSet<string> Skip = new HashSet<string> { "lockapp.exe", "logonui.exe", "shellexperiencehost.exe", "startmenuexperiencehost.exe", "searchhost.exe", "searchapp.exe", "textinputhost.exe" };
        static readonly uint Mine = (uint)Process.GetCurrentProcess().Id;
        static readonly Dictionary<string, string> names = new Dictionary<string, string>();

        readonly Action<Seen> found; public Func<IntPtr> Cover = () => IntPtr.Zero;
        IntPtr hwnd; uint pid; string title = ""; Seen last; bool reading; int readAt; readonly StringBuilder buf = new StringBuilder(512);
        IntPtr barOf; AutomationElement bar;      // solo los toca una lectura por vez
        public Watch(Action<Seen> f) { found = f; }

        string Text(IntPtr h) { buf.Length = 0; GetWindowText(h, buf, 512); return buf.ToString(); }
        string Class(IntPtr h) { buf.Length = 0; GetClassName(h, buf, 512); return buf.ToString(); }

        /// Barato si nada cambio: dos preguntas a Windows.
        public void Look()
        {
            var h = GetForegroundWindow(); if (h == IntPtr.Zero) { Set(null); return; } if (h == Cover()) return;      // con la pausa al frente, sigue valiendo lo de atras
            uint p; GetWindowThreadProcessId(h, out p); if (p == Mine) { hwnd = IntPtr.Zero; Set(null); return; }
            var t = Text(h); bool same = h == hwnd && p == pid;
            if (same && t == title && (last == null || !Browsers.Contains(last.App) || unchecked(Environment.TickCount - readAt) < 4000)) return;
            if (!same) { hwnd = h; pid = p; var s = Who(h, p, t); if (s == null || !Browsers.Contains(s.App)) { title = t; Set(s); return; } last = s; }
            else if (last == null || !Browsers.Contains(last.App)) { title = t; return; }
            if (reading) return; title = t; reading = true; readAt = Environment.TickCount; var app = last;
            var ui = TaskScheduler.FromCurrentSynchronizationContext(); bool shut = Private(t);
            Task.Run(() => Read(h, app)).ContinueWith(r => { reading = false; if (hwnd != h) return; var n = r.Status == TaskStatus.RanToCompletion ? r.Result : app; n.Private = shut; Set(n); }, ui);
        }
        void Set(Seen s) { last = s; found(s); }
        static bool Private(string t) { foreach (var w in new[] { "Incógnito", "Incognito", "InPrivate", "navegación privada", "Private Browsing" }) if (t.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

        Seen Who(IntPtr h, uint p, string t)
        {
            var c = Class(h); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return null;       // escritorio y barra de tareas
            var f = PathOf(p); if (f.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            { uint real = 0; EnumChildWindows(h, (k, z) => { uint q; GetWindowThreadProcessId(k, out q); if (q == p) return true; real = q; return false; }, IntPtr.Zero); if (real != 0) f = PathOf(real); }      // apps de la tienda
            if (f == "") return null; var exe = Path.GetFileName(f).ToLowerInvariant(); if (Skip.Contains(exe)) return null;
            if ((exe == "javaw.exe" || exe == "java.exe") && t.StartsWith("Minecraft")) return new Seen { App = "minecraft.exe", Name = "Minecraft", H = h };
            return new Seen { App = exe, Name = Named(f), H = h };
        }
        static string PathOf(uint p)
        {
            var h = OpenProcess(0x1000, false, p); if (h == IntPtr.Zero) return ""; try { int n = 1024; var s = new StringBuilder(n); return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); }
        }
        static string Named(string f)
        {
            string n; if (names.TryGetValue(f, out n)) return n; n = ""; try { var v = FileVersionInfo.GetVersionInfo(f); n = (v.FileDescription ?? "").Trim(); if (n == "") n = (v.ProductName ?? "").Trim(); } catch (FileNotFoundException) { }
            if (n == "" || n.Length > 40) n = Path.GetFileNameWithoutExtension(f); return names[f] = n;
        }

        // ---------- Barra de direcciones (en otro hilo) ----------
        Seen Read(IntPtr h, Seen app)
        {
            var r = new Seen { App = app.App, Name = app.Name, H = h, Host = app.Host, Top = app.Top };
            for (int again = 0; again < 2; again++) try
                {
                    if (barOf != h || bar == null) { bar = FindBar(AutomationElement.FromHandle(h)); barOf = h; } if (bar == null) { r.Host = ""; r.Top = 0; return r; }
                    var v = ((ValuePattern)bar.GetCurrentPattern(ValuePattern.Pattern)).Current.Value; var box = bar.Current.BoundingRectangle; bool full = box.IsEmpty || bar.Current.IsOffscreen;
                    if (!(bar.Current.HasKeyboardFocus && v != "")) r.Host = Activity.HostOf(v);      // a medio escribir no es una pagina
                    r.Top = full ? 0 : Math.Max(0, (int)box.Bottom + 8 - Native.Edges(h).T); return r;
                }
                catch (Exception) { bar = null; }      // el navegador rehizo su barra: se busca de nuevo una vez
            return r;
        }
        /// Por niveles y sin entrar a la pagina: ahi puede haber miles de elementos y otras cajas de texto.
        static AutomationElement FindBar(AutomationElement root)
        {
            var q = new Queue<KeyValuePair<AutomationElement, int>>(); q.Enqueue(new KeyValuePair<AutomationElement, int>(root, 0)); int seen = 0;
            var ask = new CacheRequest(); ask.Add(AutomationElement.ControlTypeProperty); ask.Add(AutomationElement.IsValuePatternAvailableProperty);
            while (q.Count > 0 && seen < 400)
            {
                var e = q.Dequeue(); AutomationElementCollection kids; using (ask.Activate()) kids = e.Key.FindAll(TreeScope.Children, Condition.TrueCondition);
                foreach (AutomationElement k in kids)
                {
                    seen++; var t = k.Cached.ControlType; if (t == ControlType.Document) continue;
                    if (t == ControlType.Edit && (bool)k.GetCachedPropertyValue(AutomationElement.IsValuePatternAvailableProperty)) return k;
                    if (e.Value < 14) q.Enqueue(new KeyValuePair<AutomationElement, int>(k, e.Value + 1));
                }
            }
            return null;
        }
    }
}
