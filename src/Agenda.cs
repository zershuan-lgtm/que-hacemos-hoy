using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace QueHacemosHoy
{
    /// Trae los calendarios y guarda en memoria los proximos dias.
    public class Agenda
    {
        public List<Ev> Events = new List<Ev>();
        public DateTime? LastSync;
        public string Error = "";
        public bool Busy;
        public event Action Changed;
        readonly Data data;
        readonly Dictionary<string, List<Ev>> perLink = new Dictionary<string, List<Ev>>();
        DateTime nextTry = DateTime.MinValue;

        public Agenda(Data d) { data = d; }
        public bool Connected { get { return data.S.Calendars.Count > 0; } }

        public List<Ev> Day(DateTime day)
        {
            var a = day.Date; var b = a.AddDays(1);
            return Events.Where(e => e.Start < b && (e.End > a || e.Start >= a)).OrderByDescending(e => e.AllDay).ThenBy(e => e.Start).ToList();
        }
        /// Evento con hora que esta pasando ahora.
        public Ev Current(DateTime now) { return Events.Where(e => !e.AllDay && e.Start <= now && e.End > now).OrderByDescending(e => e.Start).FirstOrDefault(); }
        public Ev Next(DateTime now) { return Events.Where(e => !e.AllDay && e.Start > now).OrderBy(e => e.Start).FirstOrDefault(); }

        public void Poll() { if (Connected && !Busy && Clock.Now >= nextTry) Sync(); }

        public static string CleanUrl(string s)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s.Substring(9);
            Uri u;
            if (!Uri.TryCreate(s, UriKind.Absolute, out u)) throw new FormatException("Eso no parece un enlace. Copia la dirección completa, empieza con https://");
            if (u.Scheme != "https" && !u.IsLoopback) throw new FormatException("El enlace tiene que empezar con https://");
            if (u.Host == "calendar.google.com" && !u.AbsolutePath.EndsWith(".ics"))
                throw new FormatException("Ese es otro enlace de Google. Busca el que dice \"Dirección secreta en formato iCal\" y termina en .ics");
            return u.AbsoluteUri;
        }

        static string Fetch(string url)
        {
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.Timeout = 20000; rq.ReadWriteTimeout = 20000;
            rq.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            rq.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            rq.UserAgent = "ical-client";
            using (var rs = rq.GetResponse())
            using (var rd = new StreamReader(rs.GetResponseStream(), Encoding.UTF8))
            {
                var sb = new StringBuilder(); var buf = new char[65536]; int n;
                while ((n = rd.Read(buf, 0, buf.Length)) > 0)
                {
                    sb.Append(buf, 0, n);
                    if (sb.Length > 60000000) throw new InvalidDataException("El calendario es demasiado grande");
                }
                return sb.ToString();
            }
        }

        static string Explain(Exception e)
        {
            if (e is AggregateException) e = e.InnerException;
            var w = e as WebException;
            if (w != null)
            {
                var r = w.Response as HttpWebResponse;
                if (r != null && (int)r.StatusCode >= 400 && (int)r.StatusCode < 500)
                    return "Google no reconoce ese enlace. Vuelve a copiar la dirección secreta.";
                return "Sin conexión con el calendario. Vuelvo a probar en un minuto.";
            }
            if (e is System.Security.Cryptography.CryptographicException) return "Este enlace se guardó en otra cuenta de Windows. Desconecta el calendario y vuelve a conectarlo.";
            if (e is FormatException) return "Ese enlace no devuelve un calendario. Tiene que terminar en .ics";
            return "No pude leer el calendario: " + e.Message;
        }

        /// Prueba un enlace nuevo antes de guardarlo. Devuelve el error o "".
        public async Task<string> Add(string raw)
        {
            try
            {
                var url = CleanUrl(raw);
                if (data.S.Calendars.Any(c => Same(c, url))) return "Ese calendario ya está conectado.";
                var text = await Task.Run(() => Fetch(url));
                var from = Clock.Now.Date.AddDays(-1);
                await Task.Run(() => Ics.Read(text, from, from.AddDays(2), 0));
                var name = Ics.CalendarName(text);
                data.S.Calendars.Add(new CalLink { Name = name == "" ? "Mi calendario" : name, Secret = Store.Protect(url) });
                Store.Save(data);
            }
            catch (FormatException e) { return e.Message == "No es un calendario" ? Explain(e) : e.Message; }
            catch (Exception e) { return Explain(e); }
            while (Busy) await Task.Delay(100);      // si ya estaba leyendo, esa vuelta no incluye al nuevo
            await SyncAsync();
            return "";
        }

        static bool Same(CalLink c, string url) { try { return Store.Unprotect(c.Secret) == url; } catch (Exception) { return false; } }
        public void Remove(CalLink c) { data.S.Calendars.Remove(c); perLink.Remove(c.Secret); Store.Save(data); Merge(); }
        public void Sync() { var _ = SyncAsync(); }

        async Task SyncAsync()
        {
            if (Busy) return;
            Busy = true; nextTry = Clock.Now.AddMinutes(5);
            var err = "";
            var from = Clock.Now.Date.AddDays(-1);
            foreach (var c in data.S.Calendars.ToList())
            {
                try
                {
                    var url = Store.Unprotect(c.Secret);
                    var list = await Task.Run(() => Ics.Read(Fetch(url), from, from.AddDays(10), 0));
                    if (data.S.Calendars.Contains(c)) perLink[c.Secret] = list;
                    LastSync = Clock.Now;
                }
                catch (Exception e) { err = Explain(e); nextTry = Clock.Now.AddMinutes(1); }  // conservamos lo ultimo que vimos
            }
            Error = err; Busy = false; Merge();
        }

        void Merge()
        {
            var all = new List<Ev>();
            for (int i = 0; i < data.S.Calendars.Count; i++)
            {
                List<Ev> l;
                if (!perLink.TryGetValue(data.S.Calendars[i].Secret, out l)) continue;
                foreach (var e in l) { e.Cal = i; all.Add(e); }
            }
            // La misma reunion puede estar en dos calendarios.
            Events = all.GroupBy(e => e.Key).Select(g => g.First()).OrderBy(e => e.Start).ToList();
            if (Changed != null) Changed();
        }
    }
}
