using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("¿Qué hacemos hoy?")]
[assembly: AssemblyProduct("¿Qué hacemos hoy?")]
[assembly: AssemblyVersion("3.4.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace QueHacemosHoy
{
    class App : Application
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "QueHacemosHoy";
        Data data; Agenda agenda; Brain brain; WidgetWindow widget; ToastWindow toast; CoverWindow cover; Watch watch; HotKey hot; QuickWindow quick; bool hotOk = true; WF.NotifyIcon tray; WF.ContextMenuStrip menu; bool quitting;
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        static string dest;     // --destino: instalar en otra carpeta (pruebas)
        static string InstallDir { get { return dest ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "QueHacemosHoy"); } }
        static string InstalledExe { get { return Path.Combine(InstallDir, "Que hacemos hoy.exe"); } }

        [STAThread]
        static void Main(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++) { if (args[i] == "--datos") Store.Dir = args[i + 1]; if (args[i] == "--destino") dest = args[i + 1]; }
            bool first; var m = new Mutex(true, "QueHacemosHoy-" + Store.Dir.ToLowerInvariant().GetHashCode(), out first);
            if (!first)
            {
                // Tras instalar, la version nueva espera a que cierre la anterior.
                bool got = false; if (args.Contains("--instalada")) try { got = m.WaitOne(8000); } catch (AbandonedMutexException) { got = true; }
                if (!got) { Upgrade(m); return; }
            }
            new App().Run();
            GC.KeepAlive(m);
        }

        /// Abrieron una copia nueva con otra andando: ofrece reemplazarla.
        static void Upgrade(Mutex m)
        {
            var old = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(InstalledExe)).Where(p => { try { return p.Id != Process.GetCurrentProcess().Id && (dest == null || string.Equals(p.MainModule.FileName, InstalledExe, StringComparison.OrdinalIgnoreCase)); } catch (Exception) { return false; } }).ToDictionary(p => p, p => { try { return p.MainModule.FileName; } catch (Exception) { return ""; } });
            if (old.Count == 0 || old.Values.Any(f => string.Equals(f, Exe, StringComparison.OrdinalIgnoreCase))) return;
            if (MessageBox.Show("Ya tienes abierta otra versión. ¿La reemplazo por esta?\n\nTus tareas, tu calendario y tus ajustes se conservan.", "¿Qué hacemos hoy?", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                bool installed = old.Values.Any(f => string.Equals(f, InstalledExe, StringComparison.OrdinalIgnoreCase));
                foreach (var p in old.Keys) { try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { /* ya se habia cerrado */ } }
                try { m.WaitOne(5000); } catch (AbandonedMutexException) { }
                if (installed) File.Copy(Exe, InstalledExe, true);
                m.ReleaseMutex(); Process.Start(installed ? InstalledExe : Exe, "--instalada" + Extra);
            }
            catch (Exception x) { Log(x); MessageBox.Show("No pude reemplazarla: " + x.Message, "¿Qué hacemos hoy?"); }
        }
        static string Extra { get { return dest == null ? "" : " --datos \"" + Store.Dir + "\" --destino \"" + dest + "\""; } }

        protected override void OnStartup(StartupEventArgs e)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, x) => { Log(x.Exception); x.Handled = true; };
            try { data = Store.Load(); }
            catch (IOException x) { Log(x); MessageBox.Show("Otro programa tiene ocupado el archivo con tus tareas. No abro la app para no pisarlas: prueba de nuevo en un momento.\n\n" + Store.Dir, "¿Qué hacemos hoy?"); Environment.Exit(1); }
            Store.Async = true; Theme.Apply(data.S);
            agenda = new Agenda(data); brain = new Brain(data, agenda);
            brain.Sound += w => Sound.Play(w, data.S.Tone, data.S.Volume);
            brain.OpenLink = u => { Uri x; if (Uri.TryCreate(u, UriKind.Absolute, out x) && x.Scheme == "https") Process.Start(x.AbsoluteUri); };
            brain.OpenWidget = () => widget.OpenToday(); brain.OpenSettings = () => widget.OpenSettings(); brain.OpenProjects = () => widget.OpenProject(); brain.OpenActivity = (v, d) => widget.OpenActivity(v, d);
            hot = new HotKey(Quick); hotOk = hot.Set(data.S.Shortcut); BuildMenu(); NewWidget(); NewToast();
            watch = new Watch(s => { brain.Act.Now = s; }) { Cover = () => cover == null ? IntPtr.Zero : cover.Handle }; SystemEvents.SessionEnding += (s, x) => Dispatcher.Invoke(new Action(() => { brain.Act.Save(); Store.Save(data); Store.Flush(); }));

            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            tick.Tick += (s, x) => { brain.Act.Idle = Native.IdleSeconds; brain.UserAway = brain.Act.Idle > 180; brain.FullScreen = Native.FullScreen; if (data.Track) watch.Look(); else brain.Act.Now = null; brain.Tick(); Pause(); var ms = data.Running ? 500 : 1000; if (tick.Interval.TotalMilliseconds != ms) tick.Interval = TimeSpan.FromMilliseconds(ms); };
            tick.Start(); Later(3, () => Updater.Clean(Exe));
            if (widget.InstallMe != null && File.Exists(InstalledExe) && Version.Parse(FileVersionInfo.GetVersionInfo(InstalledExe).FileVersion) < Assembly.GetExecutingAssembly().GetName().Version)
                brain.Show(new Notice { Key = "version", Kind = Kind.Timer, Title = "¡Versión nueva!", Body = "¿Actualizo la que tienes instalada? Tus datos se conservan.", MaxLevel = 1 }.Add("Actualizar", Install).Add("Ahora no", () => { }));
            if (dest == null && Array.IndexOf(Environment.GetCommandLineArgs(), "--datos") < 0 && AutoRun) AutoRun = true;       // refresca la ruta si se movio el exe
        }
        static void Log(Exception x) { try { Directory.CreateDirectory(Store.Dir); var f = Path.Combine(Store.Dir, "errores.log"); if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now + " " + x + "\r\n"); } catch (IOException) { } }

        void NewWidget()
        {
            widget = new WidgetWindow(brain) { GetAutoRun = () => AutoRun, SetAutoRun = v => AutoRun = v };
            if (!string.Equals(Exe, InstalledExe, StringComparison.OrdinalIgnoreCase)) widget.InstallMe = Install;
            // Si se reinicia el Explorador se lleva la ventana: la volvemos a crear.
            bool swap = false; var me = widget;
            // Fuente o forma nuevas: panel nuevo en el mismo lugar y en la misma pagina.
            me.Rebuild = () => { var at = me.SettingsAt; swap = true; NewWidget(); widget.ShowPage("ajustes"); widget.SettingsAt = at; me.Close(); };
            me.QuickAdd = Quick; me.InstallUpdate = Update; me.ShortcutOk = hotOk; me.SetShortcut = s => hotOk = hot.Set(s);
            me.Closed += (s, e) => { if (!quitting && !swap) Later(2, NewWidget); };
            me.Show();
        }
        /// La ventana de pausa se crea la primera vez que hace falta.
        void Pause() { if (cover == null) { if (brain.Act.Block == null) return; cover = new CoverWindow(brain); cover.Closed += (s, e) => cover = null; } cover.Sync(); }
        void Quick() { if (quick != null) { quick.Grab(); return; } quick = new QuickWindow(brain); quick.Closed += (s, e) => quick = null; quick.Show(); }
        void NewToast()
        {
            toast = new ToastWindow(brain); toast.Closed += (s, e) => { if (!quitting) Later(1, NewToast); };
            toast.OnNotice();      // por si ya habia un aviso esperando
        }
        static void Later(double sec, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }

        void BuildMenu()
        {
            menu = new WF.ContextMenuStrip { ShowImageMargin = false, Font = new System.Drawing.Font("Segoe UI", 10f) };
            menu.Opening += (s, e) => FillMenu(); FillMenu();
            tray = new WF.NotifyIcon { Text = "¿Qué hacemos hoy?", Visible = true, ContextMenuStrip = menu, Icon = System.Drawing.Icon.ExtractAssociatedIcon(Exe) };
            tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) widget.Reveal(); };
        }
        void FillMenu()
        {
            menu.Items.Clear();
            Action<string, Action> add = (t, a) => menu.Items.Add(t, null, (s, e) => a());
            add("Mostrar el panel", () => widget.Reveal());
            add(data.S.Compact ? "Panel completo" : "Modo compacto", () => { widget.SetCompact(!data.S.Compact); widget.Reveal(); });
            add("Anotar algo" + (hotOk && data.S.Shortcut != HotKey.Off ? "  (" + data.S.Shortcut + ")" : ""), Quick);
            add(data.Running ? "Pausar" : data.Phase == Phase.Idle ? "Empezar foco" : "Seguir", () => brain.PlayPause());
            menu.Items.Add(new WF.ToolStripSeparator());
            if (brain.Quiet) add("Volver a avisarme (silencio hasta " + brain.QuietUntil.ToString("HH:mm") + ")", () => brain.Hush(0));
            else { add("Silencio por 30 min", () => brain.Hush(30)); add("Silencio por 2 horas", () => brain.Hush(120)); }
            menu.Items.Add(new WF.ToolStripSeparator());
            add("Ajustes", () => widget.OpenSettings());
            add("Buscar actualizaciones", () => widget.OpenUpdates());
            add("Salir", Quit);
        }
        void Quit() { quitting = true; hot.Dispose(); brain.Act.Save(); Store.Save(data); Store.Flush(); tray.Visible = false; tray.Dispose(); Shutdown(); }

        static bool AutoRun
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue(RunName, "\"" + (File.Exists(InstalledExe) ? InstalledExe : Exe) + "\""); else k.DeleteValue(RunName, false); }
        }

        public static void Shortcut(string lnk, string target)
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l = sh.CreateShortcut(lnk); l.TargetPath = target; l.WorkingDirectory = Path.GetDirectoryName(target); l.Save();
        }

        async void Update(Release r, Action<double> progress, Action<string> failed)
        {
            try { await Updater.Install(r, Exe, progress); }
            catch (InvalidOperationException x) { failed(x.Message); return; }
            catch (Exception x) { Log(x); failed("No pude instalarla: " + x.Message); return; }
            var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Where(a => a != "--instalada").Select(a => a.StartsWith("--") ? a : "\"" + a + "\""));
            Process.Start(Exe, ("--instalada " + args).Trim()); Quit();
        }

        void Install()
        {
            try
            {
                Directory.CreateDirectory(InstallDir); File.Copy(Exe, InstalledExe, true);
                if (dest == null) foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs })
                    Shortcut(Path.Combine(Environment.GetFolderPath(f), "Que hacemos hoy.lnk"), InstalledExe);
                if (dest == null && AutoRun) using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(RunName, "\"" + InstalledExe + "\"");
                Process.Start(InstalledExe, "--instalada" + Extra); Quit();
            }
            catch (Exception x) { Log(x); MessageBox.Show("No pude instalarla: " + x.Message, "¿Qué hacemos hoy?"); }
        }
    }
}
