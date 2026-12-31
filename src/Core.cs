using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace QueHacemosHoy
{
    /// Reloj reemplazable para poder probar el motor sin esperar.
    public static class Clock
    {
        public static Func<DateTime> Source = () => DateTime.Now;
        public static DateTime Now { get { return Source(); } }
        public static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd"); }
        public static string Today { get { return DayKey(Now); } }
    }

    public class Step { public string Title = ""; public bool Done; }

    public class TaskItem
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Title = "";
        public bool Done;
        public string Day = "";
        public string DoneDay = "";
        public int Pomos, Xp;
        public string At = "", Reminded = "";     // hora opcional "HH:mm" y dia en que ya aviso
        public List<Step> Steps = new List<Step>();
        [ScriptIgnore] public Step Next { get { return Steps.FirstOrDefault(s => !s.Done); } }     // el paso que toca
    }

    /// Rutina que se repite. Log guarda minutos por dia (o 1 si es solo marcar).
    public class Habit
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Title = "", At = "", Reminded = "", Rescued = "", Created = "", CheckedTo = "", XpDay = "", ShieldDay = "";
        public int Minutes, Best, Shields, XpToday;
        public List<int> Days = new List<int> { 0, 1, 2, 3, 4, 5, 6 };   // 0 = domingo
        public Dictionary<string, int> Log = new Dictionary<string, int>();
        public List<string> Shielded = new List<string>();

        /// Version mini: con 5 minutos la racha sigue viva.
        public int Mini { get { return Minutes == 0 ? 1 : Math.Min(5, Minutes); } }
        public int Done(DateTime d) { int v; return Log.TryGetValue(Clock.DayKey(d), out v) ? v : 0; }
        public bool Kept(DateTime d) { return Done(d) >= Mini; }
        public bool Full(DateTime d) { return Done(d) >= Math.Max(1, Minutes); }
        /// Cambia la meta sin borrar los dias ya ganados.
        public void SetMinutes(int m)
        {
            if (m == Minutes) return; int full = Math.Max(1, Minutes), mini = Mini, nm = m == 0 ? 1 : Math.Min(5, m);
            foreach (var k in Log.Keys.ToList()) if (k != Clock.Today || Log[k] >= mini) Log[k] = Log[k] >= full ? Math.Max(1, m) : Log[k] >= mini ? nm : 0;
            Minutes = m;
        }
        public bool Due(DateTime d) { return Days.Contains((int)d.DayOfWeek); }
        public int StreakAt(DateTime d)
        {
            int n = 0; d = d.Date;
            for (int i = 0; i < 3660 && string.CompareOrdinal(Clock.DayKey(d), Created) >= 0; i++, d = d.AddDays(-1))
            {
                if (Kept(d)) n++;
                else if (Due(d) && !Shielded.Contains(Clock.DayKey(d))) break;
            }
            return n;
        }
        /// Hoy sin hacer todavia no rompe nada.
        public int Streak { get { var t = Clock.Now.Date; return Kept(t) ? StreakAt(t) : StreakAt(t.AddDays(-1)); } }
    }

    /// Colores propios: nombre del color -> #RRGGBB, uno para claro y otro para oscuro.
    public class Scheme { public Dictionary<string, string> Light = new Dictionary<string, string>(), Dark = new Dictionary<string, string>(); }

    public class CalLink { public string Name = ""; public string Secret = ""; }

    public class Settings
    {
        public bool Dark = true;
        public int FocusMin = 25, ShortMin = 5, LongMin = 15, LongEvery = 4;
        public bool AutoStart;
        public List<int> Leads = new List<int> { 15, 5, 0 };
        public string Lang = "";           // "es" o "en"; vacio sigue a Windows
        public string Tone = "Arpa";
        public List<string> Modules = new List<string> { "reloj", "clima", "agenda", "pomodoro", "tareas" }, ModOrder = new List<string>();
        public int DayFrom = 8, DayTo = 23;
        public string City = ""; public double Lat, Lon;
        public bool Game = true;
        public string Palette = "Papel", Font = "Técnica", Shape = "Recta";
        public Scheme Custom = new Scheme();
        public bool Glass = true; public int GlassPct = 10;    // que tan solido queda sin el cursor: 0 es vidrio limpio
        public bool Frost;                 // desenfocar lo de atras
        public int Volume = 60;
        public int Intensity = 1;          // 0 tranqui, 1 normal, 2 intenso
        public bool OnTop;
        public bool Solo;                  // vista de una sola cosa
        public double WinW = 340, WinH = 620; public int Scale = 100;      // tamano del panel, sin contar la escala
        public bool Compact; public double MiniW = 268; public int MiniScale = 100, MiniTasks = 3; public double? MiniX, MiniY;
        public List<string> MiniMods = new List<string> { "reloj", "clima" }, MiniOrder = new List<string>();
        public string Shortcut = "Ctrl + Alt + Espacio";
        public List<CalLink> Calendars = new List<CalLink>();
        public double X = double.NaN, Y = double.NaN;
    }

    public enum Phase { Idle, Focus, Short, Long }

    public class Data
    {
        public Settings S = new Settings();
        public List<TaskItem> Tasks = new List<TaskItem>();
        public List<Habit> Habits = new List<Habit>();
        public List<Project> Projects = new List<Project>(); public Project Draft;    // el borrador no se pierde al cerrar
        public Dictionary<string, long> Snoozes = new Dictionary<string, long>();    // avisos pospuestos: clave -> cuando vuelven
        public bool Track;                 // registrar el uso: apagado hasta que lo prendas
        public List<Limit> Limits = new List<Limit>(); public Dictionary<string, string> Marks = new Dictionary<string, string>();     // clave -> sirve, distrae o nada
        public int WorkFrom = 9, WorkTo = 18; public List<int> WorkDays = new List<int> { 1, 2, 3, 4, 5 }; public string DaySaid = "", WeekSaid = "";
        public string FocusTask = "", FocusHabit = "", FocusPart = "";
        public int Xp, WinsToday; public string WinsDay = "", TipDay = "";
        public bool Welcomed;
        public string GreetedDay = "", TomorrowDay = "", PomoDay = "";
        public int PomosToday, Cycle;
        public Phase Phase = Phase.Idle;
        public bool Running;
        public long EndTicks;              // hora local a la que termina, si corre
        public double LeftSec;             // lo que falta, si esta en pausa
        public double TotalSec;
    }

    public static class Store
    {
        public static string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QueHacemosHoy");
        static string File_ { get { return Path.Combine(Dir, "datos.json"); } }

        class Dto { public Data D; public string X, Y; }
        public static volatile bool Failed;        // el ultimo guardado no pudo: se reintenta

        /// Un antivirus o una copia de seguridad pueden tener el archivo tomado un instante.
        static string Read(string f)
        {
            for (int i = 0; ; i++) try { return File.ReadAllText(f, Encoding.UTF8); } catch (IOException) { if (i == 20) throw; System.Threading.Thread.Sleep(100); }
        }

        /// Lanza IOException si los datos existen pero no se dejan leer: es mejor no abrir que pisarlos.
        public static Data Load()
        {
            foreach (var f in new[] { File_, File_ + ".bak" })
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    var dto = new JavaScriptSerializer().Deserialize<Dto>(Read(f));
                    if (dto == null || dto.D == null) continue;
                    var d = dto.D;
                    if (d.S == null) d.S = new Settings();
                    if (d.Tasks == null) d.Tasks = new List<TaskItem>();
                    if (d.Habits == null) d.Habits = new List<Habit>();
                    if (d.Projects == null) d.Projects = new List<Project>(); if (d.Snoozes == null) d.Snoozes = new Dictionary<string, long>();
                    if (d.Limits == null) d.Limits = new List<Limit>(); if (d.Marks == null) d.Marks = new Dictionary<string, string>(); if (d.WorkDays == null) d.WorkDays = new List<int>();
                    if (d.S.Custom == null) d.S.Custom = new Scheme();
                    if (d.S.Modules == null) d.S.Modules = Mods.Ids.ToList(); if (d.S.ModOrder == null) d.S.ModOrder = new List<string>(); if (d.S.City == null) d.S.City = ""; if (d.S.MiniMods == null) d.S.MiniMods = new Settings().MiniMods; if (d.S.MiniOrder == null) d.S.MiniOrder = new List<string>();
                    if (d.S.Leads == null) d.S.Leads = new List<int>();
                    if (d.S.Calendars == null) d.S.Calendars = new List<CalLink>();
                    d.S.X = Num(dto.X); d.S.Y = Num(dto.Y);
                    return d;
                }
                catch (IOException) { throw; }       // tampoco vale la copia: es mas vieja y terminaria pisando al original
                catch (UnauthorizedAccessException x) { throw new IOException(x.Message, x); }
                catch (Exception)      // archivo roto: lo guardamos aparte y probamos la copia
                {
                    try { File.Copy(f, Path.Combine(Dir, "danado-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Path.GetFileName(f)), true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            return new Data();
        }

        static double Num(string s)
        {
            double v;
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }

        public static void Save(Data d)
        {
            try { Directory.CreateDirectory(Dir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            double x = d.S.X, y = d.S.Y;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var dto = new Dto { D = d, X = double.IsNaN(x) ? "" : x.ToString(inv), Y = double.IsNaN(y) ? "" : y.ToString(inv) };
            string json;
            try { d.S.X = 0; d.S.Y = 0; json = new JavaScriptSerializer().Serialize(dto); } // JSON no tiene NaN
            finally { d.S.X = x; d.S.Y = y; }
            if (Async) Put(File_, json, true); else Failed = !Write(File_, json, true, Failed ? 1 : 4);
        }

        // ---------- Guardar en otro hilo: un clic no espera al disco. Si llegan varios seguidos, vale el ultimo. ----------
        public static bool Async; static readonly object gate = new object(); static readonly Dictionary<string, KeyValuePair<string, bool>> waiting = new Dictionary<string, KeyValuePair<string, bool>>(); static bool writing;
        public static void Put(string file, string text, bool bak)
        {
            if (!Async) { Write(file, text, bak); return; }
            lock (gate) { waiting[file] = new KeyValuePair<string, bool>(text, bak); if (writing) return; writing = true; }
            System.Threading.ThreadPool.QueueUserWorkItem(o =>
            {
                while (true)
                {
                    KeyValuePair<string, KeyValuePair<string, bool>> next; lock (gate) { if (waiting.Count == 0) { writing = false; System.Threading.Monitor.PulseAll(gate); return; } next = waiting.First(); waiting.Remove(next.Key); }
                    bool ok = false; try { ok = Write(next.Key, next.Value.Key, next.Value.Value, 4); } catch (Exception) { /* se avisa como disco con problemas y se reintenta */ }
                    if (next.Value.Value) Failed = !ok;
                }
            });
        }
        /// Antes de cerrar: espera a que todo este en el disco.
        public static void Flush() { var end = DateTime.UtcNow.AddSeconds(5); lock (gate) while (writing && DateTime.UtcNow < end) System.Threading.Monitor.Wait(gate, 200); }

        /// Escribe entero o no escribe: nunca deja un archivo por la mitad.
        public static bool Write(string file, string text, bool bak, int tries = 1)
        {
            for (int i = 1; ; i++)
                try
                {
                    var tmp = file + ".tmp"; Directory.CreateDirectory(Dir);
                    using (var s = File.Create(tmp)) { var b = Encoding.UTF8.GetBytes(text); s.Write(b, 0, b.Length); s.Flush(true); }   // en el disco, no solo en memoria
                    if (File.Exists(file)) File.Replace(tmp, file, bak ? file + ".bak" : null); else File.Move(tmp, file);
                    return true;
                }
                catch (Exception bad)
                {
                    if (!(bad is IOException || bad is UnauthorizedAccessException)) throw;
                    if (i >= tries) return false;
                    System.Threading.Thread.Sleep(40);
                }
        }

        // La direccion secreta del calendario se guarda cifrada con la cuenta de Windows.
        public static string Protect(string s)
        {
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
        }
        public static string Unprotect(string s)
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser));
        }
    }
}
