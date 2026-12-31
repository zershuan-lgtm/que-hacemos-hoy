using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QueHacemosHoy
{
    static class Net
    {
        static WebClient Client() { var c = new WebClient { Encoding = Encoding.UTF8 }; c.Headers[HttpRequestHeader.UserAgent] = "QueHacemosHoy"; return c; }
        public static double Stall = 30;
        public static async Task<string> Text(string url)
        {
            using (var c = Client())
            {
                var t = c.DownloadStringTaskAsync(url); if (await Task.WhenAny(t, Task.Delay(20000)) != t) { c.CancelAsync(); throw new WebException("tiempo"); }
                return await t;
            }
        }
        public static async Task Save(string url, string file, Action<double> progress)
        {
            using (var c = Client())
            {
                var alive = DateTime.UtcNow; c.DownloadProgressChanged += (s, e) => { alive = DateTime.UtcNow; progress(e.TotalBytesToReceive > 0 ? e.BytesReceived / (double)e.TotalBytesToReceive : 0); };
                var t = c.DownloadFileTaskAsync(url, file);
                // Si la red se cuelga sin cortar, no espera para siempre.
                while (await Task.WhenAny(t, Task.Delay(1000)) != t) if ((DateTime.UtcNow - alive).TotalSeconds > Stall) c.CancelAsync();
                await t;
            }
        }
    }

    public class Hour { public DateTime T; public double Temp, Feels, Rain, Uv, Gust; public int Code; public bool Sun; }
    public class DayCast { public DateTime Date; public double Min, Max, Rain; public int Code; }
    public class Place { public string Name = ""; public double Lat, Lon; }

    /// Que ponerse: prendas para ahora y lo que cambia mas tarde.
    public class Outfit { public int Level; public string Title = ""; public List<string> Items = new List<string>(); public List<string> Later = new List<string>(); }

    /// Clima de Open-Meteo.com (sin cuenta ni clave). Solo se le manda la ubicacion aproximada de la ciudad elegida.
    public class Weather
    {
        readonly Data data; public event Action Changed;
        public Hour Now; public List<Hour> Hours = new List<Hour>(); public List<DayCast> Days = new List<DayCast>();
        public DateTime? LastSync; public string Error = ""; DateTime nextTry = DateTime.MinValue; bool busy; int turn;
        public Weather(Data d) { data = d; }
        public bool Ready { get { return Now != null && LastSync.HasValue && (Clock.Now - LastSync.Value).TotalHours < 3; } }
        public void Poll() { if (data.S.City != "" && !busy && Clock.Now >= nextTry && (data.S.Modules.Contains("clima") || data.S.Compact && data.S.MiniMods.Contains("clima"))) { var _ = Sync(); } }
        void Fire() { if (Changed != null) Changed(); }

        static string N(double d) { return d.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }
        public async Task Sync()
        {
            busy = true; int mine = turn;
            try
            {
                var js = await Net.Text("https://api.open-meteo.com/v1/forecast?latitude=" + N(data.S.Lat) + "&longitude=" + N(data.S.Lon) +
                    "&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_gusts_10m&hourly=temperature_2m,apparent_temperature,precipitation_probability,weather_code,uv_index,is_day,wind_gusts_10m" +
                    "&daily=temperature_2m_min,temperature_2m_max,precipitation_probability_max,weather_code&forecast_days=4&timezone=auto");
                if (mine != turn) return;            // cambiaron de ciudad mientras bajaba
                Read(js); Error = "";
            }
            catch (Exception) { if (mine == turn) { Error = Lang.T("Clima no disponible. Se reintenta en unos minutos.", "Weather unavailable. Retrying in a few minutes."); nextTry = Clock.Now.AddMinutes(5); } }
            finally { busy = false; }
            Fire();
        }
        public void Read(string json)
        {
            var o = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            var c = (Dictionary<string, object>)o["current"]; var h = (Dictionary<string, object>)o["hourly"]; var d = (Dictionary<string, object>)o["daily"];
            Func<object, double> n = x => x == null ? 0 : Convert.ToDouble(x, System.Globalization.CultureInfo.InvariantCulture);
            Func<Dictionary<string, object>, string, int, double> at = (t, k, i) => n(((object[])t[k])[i]);
            Func<object, DateTime> when = x => DateTime.Parse((string)x, System.Globalization.CultureInfo.InvariantCulture);
            var hours = new List<Hour>(); var ht = (object[])h["time"];
            for (int i = 0; i < ht.Length; i++) hours.Add(new Hour { T = when(ht[i]), Temp = at(h, "temperature_2m", i), Feels = at(h, "apparent_temperature", i), Rain = at(h, "precipitation_probability", i), Code = (int)at(h, "weather_code", i), Uv = at(h, "uv_index", i), Sun = at(h, "is_day", i) > 0, Gust = at(h, "wind_gusts_10m", i) });
            var days = new List<DayCast>(); var dt = (object[])d["time"];
            for (int i = 0; i < dt.Length; i++) days.Add(new DayCast { Date = when(dt[i]), Min = at(d, "temperature_2m_min", i), Max = at(d, "temperature_2m_max", i), Rain = at(d, "precipitation_probability_max", i), Code = (int)at(d, "weather_code", i) });
            Now = new Hour { T = when(c["time"]), Temp = n(c["temperature_2m"]), Feels = n(c["apparent_temperature"]), Code = (int)n(c["weather_code"]), Sun = n(c["is_day"]) > 0, Gust = n(c["wind_gusts_10m"]) }; Hours = hours; Days = days; LastSync = Clock.Now; nextTry = Clock.Now.AddMinutes(30);
        }

        public static async Task<List<Place>> Find(string q)
        {
            var o = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(await Net.Text("https://geocoding-api.open-meteo.com/v1/search?count=5&language=" + Lang.Now + "&name=" + Uri.EscapeDataString(q.Trim())));
            var l = new List<Place>(); object r; if (!o.TryGetValue("results", out r)) return l;
            foreach (Dictionary<string, object> x in (object[])r)
            {
                Func<string, string> s = k => x.ContainsKey(k) ? x[k] as string ?? "" : "";
                l.Add(new Place { Name = string.Join(", ", new[] { s("name"), s("admin1"), s("country") }.Where(z => z != "").Distinct()), Lat = Convert.ToDouble(x["latitude"]), Lon = Convert.ToDouble(x["longitude"]) });
            }
            return l;
        }
        public void Choose(Place p) { data.S.City = p.Name; data.S.Lat = Math.Round(p.Lat, 2); data.S.Lon = Math.Round(p.Lon, 2); turn++; Now = null; Hours.Clear(); Days.Clear(); LastSync = null; Error = ""; Store.Save(data); Fire(); var _ = Sync(); }

        // ---------- lectura humana ----------
        public static string Icon(int code, bool sun)
        {
            if (code == 0) return sun ? "sol" : "luna"; if (code <= 2) return sun ? "parcial" : "parcialnoche"; if (code == 3) return "nube"; if (code <= 48) return "niebla";
            if (code >= 95) return "tormenta"; if (code >= 71 && code <= 77 || code == 85 || code == 86) return "nieve"; return "lluvia";
        }
        public static string Say(int code)
        {
            switch (Icon(code, true)) { case "sol": return Lang.T("Despejado", "Clear"); case "parcial": return Lang.T("Algo nublado", "Partly cloudy"); case "nube": return Lang.T("Nublado", "Cloudy"); case "niebla": return Lang.T("Niebla", "Fog"); case "tormenta": return Lang.T("Tormenta", "Storm"); case "nieve": return Lang.T("Nieve", "Snow"); default: return code < 60 ? Lang.T("Llovizna", "Drizzle") : Lang.T("Lluvia", "Rain"); }
        }
        public static int Level(double feels) { return feels >= 26 ? 0 : feels >= 20 ? 1 : feels >= 15 ? 2 : feels >= 9 ? 3 : feels >= 3 ? 4 : 5; }
        static string[] Titles { get { return new[] { Lang.T("Ropa fresca", "Light clothes"), Lang.T("Camiseta", "T-shirt"), Lang.T("Suéter liviano", "Light sweater"), Lang.T("Chaqueta", "Jacket"), Lang.T("Abrigo y bufanda", "Coat and scarf"), Lang.T("Abrigo y guantes", "Coat and gloves") }; } }
        static readonly string[][] Wear = { new[] { "camiseta", "shorts" }, new[] { "camiseta" }, new[] { "sueter" }, new[] { "chaqueta", "sueter" }, new[] { "abrigo", "bufanda", "sueter" }, new[] { "abrigo", "gorro", "bufanda", "guantes" } };
        static string[] Extra { get { return new[] { "", Lang.T("una camiseta", "a T-shirt"), Lang.T("un suéter", "a sweater"), Lang.T("una chaqueta", "a jacket"), Lang.T("un abrigo", "a coat"), Lang.T("abrigo, gorro y guantes", "a coat, hat and gloves") }; } }
        static string R(double t) { return Math.Round(t, MidpointRounding.AwayFromZero).ToString("0").Replace("-0", "0") + "°"; }
        public static string Deg(double t) { return R(t); }

        /// Mira ahora y las proximas 10 horas: te vistes para salir y tambien para volver.
        public Outfit Advice()
        {
            var o = new Outfit(); if (Now == null) return o;
            var next = Hours.Where(h => h.T > Now.T && h.T <= Now.T.AddHours(10)).ToList();
            o.Level = Level(Now.Feels); o.Title = Titles[o.Level]; o.Items.AddRange(Wear[o.Level]);
            var cold = next.OrderBy(h => h.Feels).FirstOrDefault(); var warm = next.OrderByDescending(h => h.Feels).FirstOrDefault();
            if (cold != null && Level(cold.Feels) > o.Level) o.Later.Add(Lang.T("Sensación a las ", "Feels like at ") + cold.T.Hour + ":00: " + R(cold.Feels) + Lang.T(". Lleva ", ". Bring ") + Extra[Level(cold.Feels)] + ".");
            else if (warm != null && o.Level - Level(warm.Feels) >= 2) o.Later.Add(Lang.T("Sensación a las ", "Feels like at ") + warm.T.Hour + ":00: " + R(warm.Feels) + Lang.T(". Mejor en capas.", ". Dress in layers."));
            var ic = Icon(Now.Code, true); bool wet = ic == "lluvia" || ic == "tormenta", snow = ic == "nieve" || next.Any(h => Icon(h.Code, true) == "nieve" && h.Rain >= 40);
            var rain = next.FirstOrDefault(h => h.Rain >= 40);
            if (snow) o.Items.Insert(1, "botas"); else if (wet || rain != null) o.Items.Insert(1, "paraguas");
            if (snow && ic != "nieve") o.Later.Add(Lang.T("Puede nevar.", "Snow possible.")); else if (!wet && rain != null && !snow) o.Later.Add(Lang.T("Puede llover desde las ", "Rain possible from ") + rain.T.Hour + ":00 (" + Lang.Pct(rain.Rain) + ").");
            if (next.Take(5).Any(h => h.Uv >= 5)) { o.Items.Add("lentes"); o.Later.Add(Lang.T("Sol fuerte: usa protector.", "Strong sun: wear sunscreen.")); }
            if (Now.Gust >= 45 || next.Take(5).Any(h => h.Gust >= 45)) o.Later.Add(Lang.T("Mucho viento", "Strong wind") + (o.Items.Contains("paraguas") ? Lang.T(": mejor capucha que paraguas.", ": a hood works better than an umbrella.") : "."));
            return o;
        }
        /// Una linea para el saludo de la manana.
        public string Line { get { if (!Ready) return ""; var a = Advice(); return R(Now.Temp) + ". " + a.Title + (a.Items.Contains("paraguas") ? Lang.T(", con paraguas.", ", with an umbrella.") : "."); } }
    }
}
