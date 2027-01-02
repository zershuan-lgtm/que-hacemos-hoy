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

[assembly: AssemblyTitle("Enfoca")]
[assembly: AssemblyProduct("Enfoca")]
[assembly: AssemblyVersion("3.7.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace QueHacemosHoy
{
    class App : Application
    {
        public const string Name = "Enfoca";
        // El nombre anterior sigue en la carpeta de datos y en el inicio con Windows: asi no se pierde nada al actualizar.
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "QueHacemosHoy";
        Data data; Agenda agenda; Brain brain; WidgetWindow widget; ToastWindow toast; CoverWindow cover; Watch watch; HotKey hot; QuickWindow quick; bool hotOk = true; WF.NotifyIcon tray; WF.ContextMenuStrip menu; bool quitting;
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        static string dest;     // --destino: instalar en otra carpeta (pruebas)
        static string InstallDir { get { return dest ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name); } }
        static string OldDir { get { return dest != null ? Path.Combine(dest, "QueHacemosHoy") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "QueHacemosHoy"); } }
        static string OldExe { get { return Path.Combine(OldDir, "Que hacemos hoy.exe"); } }
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static string InstalledExe { get { return Path.Combine(InstallDir, Name + ".exe"); } }

        [STAThread]
        static void Main(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++) { if (args[i] == "--datos") Store.Dir = args[i + 1]; if (args[i] == "--destino") dest = args[i + 1]; }
            Lang.Peek(Store.Dir);
            bool first; var m = new Mutex(true, "QueHacemosHoy-" + Store.Dir.ToLowerInvariant().GetHashCode(), out first);
            if (!first)
            {
                // Tras instalar, la version nueva espera a que cierre la anterior.
                bool got = false; if (args.Contains("--instalada")) try { got = m.WaitOne(8000); } catch (AbandonedMutexException) { got = true; }
                if (!got) { Upgrade(m); return; }
            }
            if (Same(Exe, OldExe) && Move(m, args)) return;
            new App().Run();
            GC.KeepAlive(m);
        }

        /// La actualizacion deja el programa nuevo en la carpeta del nombre anterior: se muda a la suya. Si no puede, sigue desde ahi.
        static bool Move(Mutex m, string[] args)
        {
            try
            {
                Directory.CreateDirectory(InstallDir); File.Copy(Exe, InstalledExe, true);
                m.ReleaseMutex();
                try { Process.Start(InstalledExe, "--instalada " + string.Join(" ", args.Where(a => a != "--instalada").Select(a => a.StartsWith("--") ? a : "\"" + a + "\""))); }
                catch { m.WaitOne(5000); throw; }
                return true;
            }
            catch (Exception x) { Log(x); return false; }
        }
        /// Ya en su carpeta: pasa los accesos directos al nombre nuevo y borra el programa anterior, no los datos.
        static void Tidy()
        {
            if (!Same(Exe, InstalledExe) || !File.Exists(OldExe)) return;
            try
            {
                if (dest == null)
                {
                    foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }) Relink(Environment.GetFolderPath(f), OldExe, InstalledExe);
                    Relink(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"), OldExe, InstalledExe, true);
                }
                File.Delete(OldExe); File.Delete(OldExe + ".viejo"); if (!Same(OldDir, InstallDir) && !Directory.EnumerateFileSystemEntries(OldDir).Any()) Directory.Delete(OldDir);
            }
            catch (Exception x) { Log(x); }      // queda para la proxima vez que se abra
        }
        /// Los anclados a la barra de tareas conservan su archivo: si no, Windows los suelta.
        public static void Relink(string dir, string from, string to, bool keep = false)
        {
            if (!Directory.Exists(dir)) return; dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (var f in Directory.GetFiles(dir, "*.lnk"))
            {
                dynamic l = sh.CreateShortcut(f); if (!Same((string)l.TargetPath, from)) continue;
                if (keep || !Same(Path.GetFileName(f), "Que hacemos hoy.lnk")) { l.TargetPath = to; l.WorkingDirectory = Path.GetDirectoryName(to); l.Save(); }
                else { Shortcut(Path.Combine(dir, Name + ".lnk"), to); File.Delete(f); }
            }
        }

        /// Abrieron una copia nueva con otra andando: ofrece reemplazarla.
        static void Upgrade(Mutex m)
        {
            var old = new[] { OldExe, InstalledExe }.SelectMany(f => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(f))).Where(p => { try { return p.Id != Process.GetCurrentProcess().Id && (dest == null || Same(p.MainModule.FileName, InstalledExe) || Same(p.MainModule.FileName, OldExe)); } catch (Exception) { return false; } }).ToDictionary(p => p, p => { try { return p.MainModule.FileName; } catch (Exception) { return ""; } });
            if (old.Count == 0 || old.Values.Any(f => string.Equals(f, Exe, StringComparison.OrdinalIgnoreCase))) return;
            if (MessageBox.Show(Lang.T("Hay otra versión abierta. ¿Reemplazarla por esta?\n\nTus tareas, tu calendario y tus ajustes se conservan.", "Another version is open. Replace it with this one?\n\nYour tasks, calendar and settings are kept."), Name, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                bool installed = old.Values.Any(f => Same(f, InstalledExe) || Same(f, OldExe));
                foreach (var p in old.Keys) { try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { /* ya se habia cerrado */ } }
                try { m.WaitOne(5000); } catch (AbandonedMutexException) { }
                if (installed) { Directory.CreateDirectory(InstallDir); File.Copy(Exe, InstalledExe, true); }
                m.ReleaseMutex(); Process.Start(installed ? InstalledExe : Exe, "--instalada" + Extra);
            }
            catch (Exception x) { Log(x); MessageBox.Show(Lang.T("No se pudo reemplazar: ", "Couldn't replace it: ") + x.Message, Name); }
        }
        static string Extra { get { return dest == null ? "" : " --datos \"" + Store.Dir + "\" --destino \"" + dest + "\""; } }

        protected override void OnStartup(StartupEventArgs e)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, x) => { Log(x.Exception); x.Handled = true; };
            try { data = Store.Load(); }
            catch (IOException x) { Log(x); MessageBox.Show(Lang.T("Otro programa está usando el archivo de tus tareas. La app no se abrió para no dañarlo. Prueba de nuevo en un momento.\n\n", "Another program is using your tasks file. The app didn't open, to avoid damaging it. Try again in a moment.\n\n") + Store.Dir, Name); Environment.Exit(1); }
            if (data.S.Lang == "" && data.Welcomed) data.S.Lang = "es";      // ya la usabas en español: no cambia sola
            Lang.Set(data.S.Lang); Store.Async = true; Theme.Apply(data.S);
            agenda = new Agenda(data); brain = new Brain(data, agenda);
            brain.Sound += w => Sound.Play(w, data.S.Tone, data.S.Volume);
            brain.OpenLink = u => { Uri x; if (Uri.TryCreate(u, UriKind.Absolute, out x) && x.Scheme == "https") Process.Start(x.AbsoluteUri); };
            brain.OpenWidget = () => widget.OpenToday(); brain.AddNow = Quick; brain.OpenSettings = () => widget.OpenSettings(); brain.OpenProjects = () => widget.OpenProject(); brain.OpenActivity = (v, d) => widget.OpenActivity(v, d);
            hot = new HotKey(Quick); hotOk = hot.Set(data.S.Shortcut); BuildMenu(); NewWidget(); NewToast();
            watch = new Watch(s => { brain.Act.Now = s; }) { Cover = () => cover == null ? IntPtr.Zero : cover.Handle }; SystemEvents.SessionEnding += (s, x) => Dispatcher.Invoke(new Action(() => { brain.Act.Save(); Store.Save(data); Store.Flush(); }));

            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            tick.Tick += (s, x) => { brain.Act.Idle = Native.IdleSeconds; brain.UserAway = brain.Act.Idle > 180; brain.FullScreen = Native.FullScreen; if (data.Track) watch.Look(); else brain.Act.Now = null; brain.Tick(); Pause(); var ms = data.Running ? 500 : 1000; if (tick.Interval.TotalMilliseconds != ms) tick.Interval = TimeSpan.FromMilliseconds(ms); };
            tick.Start(); Later(3, () => { Updater.Clean(Exe); Tidy(); });
            var mine = File.Exists(InstalledExe) ? InstalledExe : OldExe;
            if (widget.InstallMe != null && File.Exists(mine) && Version.Parse(FileVersionInfo.GetVersionInfo(mine).FileVersion) < Assembly.GetExecutingAssembly().GetName().Version)
                brain.Show(new Notice { Key = "version", Kind = Kind.Timer, Title = Lang.T("Versión nueva", "New version"), Body = Lang.T("Se puede actualizar la que está instalada. Tus datos se conservan.", "The installed one can be updated. Your data is kept."), MaxLevel = 1 }.Add(Lang.T("Actualizar", "Update"), Install).Add(Lang.T("Ahora no", "Not now"), () => { }));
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
            me.LangChanged = () => { tray.Text = Name; if (agenda.Error != "") agenda.Sync(); if (brain.Sky.Error != "") { var _ = brain.Sky.Sync(); } };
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
            tray = new WF.NotifyIcon { Text = Name, Visible = true, ContextMenuStrip = menu, Icon = TrayIcon() };
            tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) widget.Reveal(); };
        }
        /// Con el dibujo de su tamaño: reducir el de 32 lo deja borroso.
        static System.Drawing.Icon TrayIcon() { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icono.ico")) return new System.Drawing.Icon(s, WF.SystemInformation.SmallIconSize); }
        void FillMenu()
        {
            menu.Items.Clear();
            Action<string, Action> add = (t, a) => menu.Items.Add(t, null, (s, e) => a());
            add(Lang.T("Mostrar panel", "Show panel"), () => widget.Reveal());
            add(data.S.Compact ? Lang.T("Panel completo", "Full panel") : Lang.T("Modo compacto", "Compact mode"), () => { widget.SetCompact(!data.S.Compact); widget.Reveal(); });
            add(Lang.T("Agregar tarea", "Add task") + (hotOk && data.S.Shortcut != HotKey.Off ? "  (" + Lang.Show(data.S.Shortcut) + ")" : ""), Quick);
            add(data.Running ? Lang.T("Pausar", "Pause") : data.Phase == Phase.Idle ? Lang.T("Empezar foco", "Start focus") : Lang.T("Continuar", "Resume"), () => brain.PlayPause());
            menu.Items.Add(new WF.ToolStripSeparator());
            if (brain.Quiet) add(Lang.T("Reactivar avisos, en silencio hasta las ", "Turn alerts back on, muted until ") + brain.QuietUntil.ToString("HH:mm"), () => brain.Hush(0));
            else { add(Lang.T("Silenciar avisos 30 min", "Mute alerts for 30 min"), () => brain.Hush(30)); add(Lang.T("Silenciar avisos 2 h", "Mute alerts for 2 h"), () => brain.Hush(120)); }
            menu.Items.Add(new WF.ToolStripSeparator());
            add(Lang.T("Ajustes", "Settings"), () => widget.OpenSettings());
            add(Lang.T("Buscar actualizaciones", "Check for updates"), () => widget.OpenUpdates());
            add(Lang.T("Salir", "Exit"), Quit);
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
            catch (Exception x) { Log(x); failed(Lang.T("No se pudo instalar: ", "Couldn't install it: ") + x.Message); return; }
            var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Where(a => a != "--instalada").Select(a => a.StartsWith("--") ? a : "\"" + a + "\""));
            Process.Start(Exe, ("--instalada " + args).Trim()); Quit();
        }

        void Install()
        {
            try
            {
                Directory.CreateDirectory(InstallDir); File.Copy(Exe, InstalledExe, true);
                if (dest == null) foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs })
                    Shortcut(Path.Combine(Environment.GetFolderPath(f), Name + ".lnk"), InstalledExe);
                if (dest == null && AutoRun) using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(RunName, "\"" + InstalledExe + "\"");
                Process.Start(InstalledExe, "--instalada" + Extra); Quit();
            }
            catch (Exception x) { Log(x); MessageBox.Show(Lang.T("No se pudo instalar: ", "Couldn't install it: ") + x.Message, Name); }
        }
    }
}
