using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Enfoca
{
    /// Lo que esta al frente en este momento. App es el exe en minusculas; Host, la pagina si es un navegador.
    public class Seen
    {
        public string App = "", Name = "", Host = ""; public bool Private; public IntPtr H; public int Top;      // Top: alto de las pestanas, que nunca se tapan
        public string Key { get { return Host != "" ? "web:" + Host : "app:" + App; } }
    }

    /// Un dia: segundos por programa o pagina, por hora, y el total de cada navegador.
    public class UseDay
    {
        public Dictionary<string, int> Secs = new Dictionary<string, int>(), Browsers = new Dictionary<string, int>(); public int[] Hours = new int[24];
        [ScriptIgnore] public int Total { get { return Secs.Values.Sum(); } }
    }
    public class UseLog { public Dictionary<string, UseDay> Days = new Dictionary<string, UseDay>(); public Dictionary<string, string> Names = new Dictionary<string, string>(); }

    /// Tope de un programa o de una pagina.
    public class Limit
    {
        public string Id = Guid.NewGuid().ToString("N"), Key = "", Name = "", Mode = "pausa";      // aviso, pausa o firme
        public int Min = 30;                     // por dia; 0 = cerrado siempre, -1 = sin tope
        public bool InFocus = true, InWork;      // ademas, cerrado durante el foco o en el horario de trabajo
        public long PassUntil; public string PassDay = "", FreeDay = "", Warned = ""; public int Passes;
        public bool Fits(Seen s)
        {
            if (Key.StartsWith("app:")) return Key.Substring(4) == s.App;
            return Key.StartsWith("web:") && Under(s.Host, Key.Substring(4));
        }
        public static bool Under(string host, string site) { return host == site || host.EndsWith("." + site); }
    }

    /// Cuenta el tiempo de uso y decide cuando toca parar. No mira Windows: eso lo hace Watch.
    public class Activity
    {
        readonly Brain brain; readonly Data D; public UseLog Log; public Seen Now;
        public double Idle; public bool Dirty; double carry; DateTime last = Clock.Now, saved = Clock.Now;
        public Limit Block { get; private set; } public string Why { get; private set; }
        const int Keep = 90, IdleMax = 120, VideoMax = 1800;

        public Activity(Brain b) { brain = b; D = b.D; Why = ""; Log = Load(); }

        // ---------- Nombres ----------
        static readonly Dictionary<string, string> Sites = new Dictionary<string, string> {
            { "instagram.com", "Instagram" }, { "tiktok.com", "TikTok" }, { "facebook.com", "Facebook" }, { "x.com", "X" }, { "twitter.com", "Twitter" }, { "reddit.com", "Reddit" }, { "threads.net", "Threads" }, { "threads.com", "Threads" },
            { "youtube.com", "YouTube" }, { "netflix.com", "Netflix" }, { "twitch.tv", "Twitch" }, { "primevideo.com", "Prime Video" }, { "disneyplus.com", "Disney+" }, { "max.com", "Max" }, { "pinterest.com", "Pinterest" }, { "linkedin.com", "LinkedIn" },
            { "web.whatsapp.com", "WhatsApp" }, { "mail.google.com", "Gmail" }, { "docs.google.com", "Google Docs" }, { "drive.google.com", "Google Drive" }, { "calendar.google.com", "Google Calendar" }, { "google.com", "Google" }, { "github.com", "GitHub" } };
        static readonly string[] Social = { "instagram.com", "tiktok.com", "facebook.com", "x.com", "twitter.com", "reddit.com", "threads.net", "threads.com" }, Video = { "youtube.com", "netflix.com", "twitch.tv", "primevideo.com", "disneyplus.com", "max.com" };
        /// Tapar esto dejaria la PC sin salida.
        static readonly string[] Never = { "explorer.exe", "taskmgr.exe", "enfoca.exe", Before.Exe.ToLowerInvariant() };

        /// Sitio de una direccion, sin www ni m. "" si no es una pagina de internet.
        public static string HostOf(string url)
        {
            url = (url ?? "").Trim(); if (url == "" || url.Any(char.IsWhiteSpace)) return ""; if (url.IndexOf("://") < 0) { if (url.StartsWith("about:") || url.StartsWith("data:")) return ""; url = "https://" + url; }
            Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https" || u.HostNameType != UriHostNameType.Dns) return "";
            var h = u.Host.ToLowerInvariant().TrimEnd('.'); if (h.IndexOf('.') < 1) return ""; foreach (var p in new[] { "www.", "m." }) if (h.StartsWith(p) && h.IndexOf('.', p.Length) > 0) h = h.Substring(p.Length); return h;
        }
        public string NameOf(string key)
        {
            string n; var id = key.Substring(4); if (key.StartsWith("web:")) return Sites.TryGetValue(id, out n) ? n : id;
            return Log.Names.TryGetValue(key, out n) && n != "" ? n : id.EndsWith(".exe") ? id.Substring(0, id.Length - 4) : id;
        }
        /// De lo que escribiste a lo que es. "" si no lo reconozco.
        public string Resolve(string text)
        {
            text = (text ?? "").Trim(); if (text == "") return ""; var low = text.ToLowerInvariant(); if (low.EndsWith(".exe") && low.IndexOf('/') < 0) return Never.Contains(low) ? "" : "app:" + low;
            var h = HostOf(text); if (h != "") return "web:" + h;
            var all = Log.Days.Values.SelectMany(d => d.Secs.Keys.Concat(d.Browsers.Keys.Select(b => "app:" + b))).Distinct().Where(k => !Never.Contains(k.Substring(4))).ToList();
            var hit = all.FirstOrDefault(k => string.Equals(NameOf(k), text, StringComparison.OrdinalIgnoreCase)); if (hit != null) return hit;
            var site = Sites.FirstOrDefault(s => string.Equals(s.Value, text, StringComparison.OrdinalIgnoreCase)).Key; if (site != null) return "web:" + site;
            return low.Length < 3 ? "" : all.FirstOrDefault(k => NameOf(k).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) ?? "";
        }

        // ---------- Etiquetas: sirve, distrae o nada ----------
        public string KindOf(string key) { string v; if (D.Marks.TryGetValue(key, out v)) return v; return key.StartsWith("web:") && Social.Any(s => Limit.Under(key.Substring(4), s)) ? "distrae" : ""; }
        public void Mark(string key, string kind) { D.Marks[key] = kind; brain.Save(); }

        // ---------- Resumenes ----------
        public UseDay Day(DateTime d) { UseDay u; return Log.Days.TryGetValue(Clock.DayKey(d), out u) ? u : new UseDay(); }
        public static DateTime Monday(DateTime d) { return d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)); }
        public List<KeyValuePair<string, int>> Sum(DateTime from, int days)
        {
            var r = new Dictionary<string, int>(); for (int i = 0; i < days; i++) foreach (var x in Day(from.AddDays(i)).Secs) { int v; r.TryGetValue(x.Key, out v); r[x.Key] = v + x.Value; }
            return r.OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToList();
        }
        /// Promedio de los dias con registro, sin contar el que se mira. 0 si todavia no hay con que comparar.
        public int Average(DateTime day) { var l = Enumerable.Range(1, 14).Select(i => Day(day.AddDays(-i)).Total).Where(t => t >= 600).ToList(); return l.Count < 3 ? 0 : (int)l.Average(); }
        public static string Dur(double secs) { int m = (int)(secs / 60); return m < 1 ? Lang.T("menos de 1 min", "under 1 min") : m < 60 ? m + " min" : m / 60 + " h" + (m % 60 == 0 ? "" : " " + m % 60 + " min"); }

        // ---------- Limites ----------
        public int Used(Limit l)
        {
            var d = Day(Clock.Now); var id = l.Key.Substring(4); int v = 0, w = 0; if (l.Key.StartsWith("web:")) return d.Secs.Where(x => x.Key.StartsWith("web:") && Limit.Under(x.Key.Substring(4), id)).Sum(x => x.Value) + Unsaved(l);
            d.Secs.TryGetValue(l.Key, out v); d.Browsers.TryGetValue(id, out w); return v + w;
        }
        // Una ventana privada cuenta para el limite, pero la pagina no queda escrita.
        readonly Dictionary<string, int> hidden = new Dictionary<string, int>(); string hiddenDay = "";
        int Unsaved(Limit l) { return hiddenDay != Clock.Today ? 0 : hidden.Where(x => Limit.Under(x.Key, l.Key.Substring(4))).Sum(x => x.Value); }

        public bool AtWork { get { var n = Clock.Now; return D.WorkDays.Contains((int)n.DayOfWeek) && n.Hour >= D.WorkFrom && n.Hour < D.WorkTo; } }
        /// "" si se puede usar; si no, por que.
        public string Closed(Limit l)
        {
            if (l.Mode == "aviso" || l.PassUntil > Clock.Now.Ticks) return "";
            if (l.InFocus && brain.Focusing) return Lang.T("En foco hasta las ", "In focus until ") + new DateTime(D.EndTicks).ToString("HH:mm") + ".";
            if (l.InWork && AtWork) return Lang.T("Horario de trabajo hasta las ", "Work hours until ") + D.WorkTo % 24 + ":00.";
            if (l.Min == 0) return Lang.T("Bloqueado todo el día.", "Blocked all day.");
            return l.Min > 0 && Used(l) >= l.Min * 60 ? Lang.T("Llegaste al límite de hoy: ", "You reached today's limit: ") + Dur(l.Min * 60) + "." : "";
        }
        public Limit Find(Seen s, out string why)
        {
            why = ""; if (s == null || !D.Track) return null;
            foreach (var l in D.Limits.Where(l => l.Fits(s))) { why = Closed(l); if (why != "") return l; } return null;
        }
        public Limit AddLimit(string key)
        {
            var l = D.Limits.FirstOrDefault(x => x.Key == key); if (l != null) return l; if (key.Length < 5 || Never.Contains(key.Substring(4))) return null;
            l = new Limit { Key = key, Name = NameOf(key) }; D.Limits.Add(l); brain.Touch(); brain.Save(); return l;
        }
        /// Uno firme no se afloja en el momento de la tentacion: se suelta para manana.
        public bool Locked(Limit l) { return l.Mode == "firme" && Closed(l) != ""; }
        /// Mientras uno firme esta bloqueando tampoco vale rodearlo: apagar el registro, borrarlo o mover el horario.
        public bool Firm { get { return D.Track && D.Limits.Any(Locked); } }
        public bool FirmWork { get { return D.Track && AtWork && D.Limits.Any(l => l.Mode == "firme" && l.InWork && Locked(l)); } }
        public void Release(Limit l) { l.FreeDay = Clock.Today; brain.Save(); }
        /// Cada pedido de minutos extra en el dia hace esperar un poco mas.
        public int WaitSecs(Limit l) { return Math.Min(60, 10 + 10 * (l.PassDay == Clock.Today ? l.Passes : 0)); }
        public void Pass(Limit l, int minutes = 5)
        {
            if (l.Mode == "firme") return; if (l.PassDay != Clock.Today) { l.PassDay = Clock.Today; l.Passes = 0; } l.Passes++; l.PassUntil = Clock.Now.AddMinutes(minutes).Ticks; Judge(); brain.Save();
        }

        // ---------- Cada segundo ----------
        public void Tick()
        {
            var now = Clock.Now; double dt = Math.Max(0, (now - last).TotalSeconds); last = now; if (dt > 5) dt = 1;      // la PC dormia: ese rato no cuenta
            var today = Clock.Today; foreach (var l in D.Limits) if (l.FreeDay != "" && l.FreeDay != today) { l.FreeDay = ""; if (l.Mode == "firme") l.Mode = "pausa"; }
            if (!D.Track) { Block = null; Why = ""; return; }
            Judge(); var s = Now;
            bool here = Idle < IdleMax || brain.FullScreen || s != null && Idle < VideoMax && Video.Any(v => Limit.Under(s.Host, v));
            if (s != null && Block == null && here) { carry += dt; int n = (int)carry; if (n > 0) { carry -= n; Count(s, n, now); Warn(s); Judge(); } }
            if (Dirty && (now - saved).TotalSeconds >= 60) Save();
        }
        void Judge() { string why; Block = Find(Now, out why); Why = why; }
        void Count(Seen s, int n, DateTime now)
        {
            UseDay d; if (!Log.Days.TryGetValue(Clock.Today, out d)) { Trim(); Log.Days[Clock.Today] = d = new UseDay(); }
            var key = s.Private ? "app:" + s.App : s.Key; int v; d.Secs.TryGetValue(key, out v); d.Secs[key] = v + n; d.Hours[now.Hour] += n;
            if (s.Host != "" && !s.Private) { d.Browsers.TryGetValue(s.App, out v); d.Browsers[s.App] = v + n; }
            if (s.Host != "" && s.Private) { if (hiddenDay != Clock.Today) { hiddenDay = Clock.Today; hidden.Clear(); } hidden.TryGetValue(s.Host, out v); hidden[s.Host] = v + n; }
            if (s.Name != "") Log.Names["app:" + s.App] = s.Name; Dirty = true;
        }
        /// Avisa con tiempo de cerrar bien: guardar, terminar la partida, despedirse.
        void Warn(Seen s)
        {
            foreach (var l in D.Limits.Where(x => x.Min > 0 && x.Fits(s) && x.PassUntil <= Clock.Now.Ticks).ToList())
            {
                int left = l.Min * 60 - Used(l); string step = left <= 0 ? l.Mode == "aviso" ? "0-" + -left / 600 : "" : left <= 60 ? "1" : left <= 300 && l.Min >= 15 ? "5" : ""; var mark = Clock.Today + "|" + step; if (step == "" || l.Warned == mark) continue;
                l.Warned = mark; Store.Save(D); var n = new Notice { Key = "limite", Kind = Kind.Timer, MaxLevel = 0, AutoCloseSec = left <= 0 ? 60 : 20 };
                n.Title = left <= 0 ? Lang.T("Límite alcanzado", "Limit reached") : step == "1" ? Lang.T("Queda 1 minuto", "1 minute left") : Lang.T("Quedan 5 minutos", "5 minutes left"); n.Body = left <= 0 || l.Mode == "aviso" ? l.Name + ": " + Dur(Used(l)) + Lang.T(" de ", " of ") + Dur(l.Min * 60) + "." : l.Name + Lang.T(". Al llegar al límite se tapa la ventana.", ". The window is covered when the limit is reached."); brain.Show(n.Add(Lang.T("Entendido", "OK"), () => { }));
            }
        }

        // ---------- Resumen del dia y de la semana ----------
        string Tops(List<KeyValuePair<string, int>> l) { var t = l.Take(2).Where(x => x.Value >= 60).Select(x => NameOf(x.Key) + " (" + Dur(x.Value) + ")").ToList(); return t.Count == 0 ? "" : Lang.T(" Más usado: ", " Most used: ") + string.Join(Lang.T(" y ", " and "), t) + "."; }
        public string DaySays(DateTime d) { return Dur(Day(d).Total) + "." + Tops(Sum(d, 1)); }
        public string WeekSays(DateTime monday) { var l = Sum(monday, 7); int days = Enumerable.Range(0, 7).Count(i => Day(monday.AddDays(i)).Total >= 60); return Dur(l.Sum(x => x.Value)) + Lang.T(" en ", " in ") + Lang.N(days, "día", "días", "day", "days") + "." + Tops(l); }
        public void Summaries()
        {
            if (!D.Track || brain.UserAway || brain.Current != null || brain.Calm || D.Running) return; var now = Clock.Now; var mon = Monday(now);
            if (D.WeekSaid != Clock.DayKey(mon) && now.Hour >= 8)
            {
                D.WeekSaid = Clock.DayKey(mon); Store.Save(D); var was = mon.AddDays(-7);
                if (Sum(was, 7).Sum(x => x.Value) >= 3600) { brain.Show(new Notice { Key = "resumen", Title = Lang.T("Semana pasada en pantalla", "Last week on screen"), Body = WeekSays(was), MaxLevel = 1, AutoCloseSec = 120 }.Add(Lang.T("Ver semana", "View week"), () => brain.OpenActivity("semana", was)).Add(Lang.T("Cerrar", "Close"), () => { })); return; }
            }
            if (D.DaySaid != Clock.Today && now.Hour >= D.S.DayTo - 2 && now.Hour < D.S.DayTo && Day(now).Total >= 1200)
            {
                D.DaySaid = Clock.Today; Store.Save(D); brain.Show(new Notice { Key = "resumen", Title = Lang.T("Hoy en pantalla", "Today on screen"), Body = DaySays(now), MaxLevel = 1, AutoCloseSec = 120 }.Add(Lang.T("Ver día", "View day"), () => brain.OpenActivity("dia", now.Date)).Add(Lang.T("Cerrar", "Close"), () => { }));
            }
        }

        // ---------- Archivo aparte: se escribe seguido y no toca tus tareas ----------
        static string File_ { get { return Path.Combine(Store.Dir, "actividad.json"); } }
        static UseLog Load()
        {
            var l = new UseLog(); if (!File.Exists(File_)) return l;
            try
            {
                l = new JavaScriptSerializer { MaxJsonLength = 50000000 }.Deserialize<UseLog>(File.ReadAllText(File_, Encoding.UTF8)) ?? new UseLog(); if (l.Days == null) l.Days = new Dictionary<string, UseDay>(); if (l.Names == null) l.Names = new Dictionary<string, string>();
                foreach (var d in l.Days.Values) { if (d.Secs == null) d.Secs = new Dictionary<string, int>(); if (d.Browsers == null) d.Browsers = new Dictionary<string, int>(); if (d.Hours == null || d.Hours.Length != 24) d.Hours = new int[24]; }
                return l;
            }
            catch (Exception) { try { File.Copy(File_, Path.Combine(Store.Dir, "danado-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-actividad.json"), true); } catch (IOException) { } catch (UnauthorizedAccessException) { } return new UseLog(); }
        }
        public void Save()
        {
            saved = Clock.Now; if (!Dirty) return; Dirty = false; Store.Put(File_, new JavaScriptSerializer { MaxJsonLength = 50000000 }.Serialize(Log), false);
        }
        /// Al empezar un dia: se va lo muy viejo y los pasos fugaces.
        void Trim()
        {
            var old = Clock.DayKey(Clock.Now.AddDays(-Keep)); foreach (var k in Log.Days.Keys.Where(k => string.CompareOrdinal(k, old) < 0).ToList()) Log.Days.Remove(k);
            foreach (var d in Log.Days.Values) foreach (var k in d.Secs.Where(x => x.Value < 20).Select(x => x.Key).ToList()) d.Secs.Remove(k);
            var used = new HashSet<string>(Log.Days.Values.SelectMany(d => d.Secs.Keys.Concat(d.Browsers.Keys.Select(b => "app:" + b)))); foreach (var k in Log.Names.Keys.Where(k => !used.Contains(k)).ToList()) Log.Names.Remove(k);
        }
        public void Erase() { if (Firm) return; Log = new UseLog(); hidden.Clear(); Dirty = true; Save(); brain.Save(); }
    }
}
