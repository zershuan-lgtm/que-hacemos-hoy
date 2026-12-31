using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace QueHacemosHoy
{
    public class Ev
    {
        public string Uid = "", Title = "", Place = "", Link = "";
        public DateTime Start, End;        // hora local
        public bool AllDay;
        public int Cal;
        public string Key { get { return (Uid == "" ? Title : Uid) + "|" + Start.Ticks; } }
    }

    /// Lector de iCalendar: zonas horarias, repeticiones, excepciones y cambios puntuales.
    public static class Ics
    {
        class Prop { public string Name, Value; public Dictionary<string, string> P = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
        class Comp { public string Name; public List<Prop> Props = new List<Prop>(); public List<Comp> Kids = new List<Comp>();
            public Dictionary<int, List<KeyValuePair<DateTime, Comp>>> Shifts = new Dictionary<int, List<KeyValuePair<DateTime, Comp>>>();   // zonas: cambios de hora ya calculados, por anio
            public Prop Get(string n) { return Props.FirstOrDefault(p => p.Name == n); }
            public string Val(string n) { var p = Get(n); return p == null ? "" : p.Value; } }

        /// Fecha de pared + como convertirla a UTC.
        struct Wall { public DateTime T; public bool Utc, Date; public string Tz; }

        public static string CalendarName(string text) { return Text(Parse(text).Val("X-WR-CALNAME")); }

        public static List<Ev> Read(string text, DateTime from, DateTime to, int cal)
        {
            var root = Parse(text);
            if (root.Name != "VCALENDAR") throw new FormatException("No es un calendario");
            var zones = root.Kids.Where(k => k.Name == "VTIMEZONE").GroupBy(k => k.Val("TZID")).ToDictionary(g => g.Key, g => g.First());
            var owner = Text(root.Val("X-WR-CALNAME"));
            var result = new List<Ev>();
            var events = root.Kids.Where(k => k.Name == "VEVENT" && k.Get("DTSTART") != null).ToList();

            // Instancias modificadas: reemplazan a la original de la serie.
            var overridden = new HashSet<string>();
            foreach (var e in events)
            {
                var r = e.Get("RECURRENCE-ID");
                try { if (r != null) overridden.Add(e.Val("UID") + "|" + ToLocal(ReadWall(r, r.Value), zones).Ticks); } catch (Exception) { }
            }
            foreach (var e in events)
            {
                try { Expand(e, zones, overridden, owner, from, to, cal, result); }
                catch (Exception) { }          // un evento raro no tumba al resto
            }
            return result.OrderBy(x => x.Start).ThenBy(x => x.Title).ToList();
        }

        static void Expand(Comp e, Dictionary<string, Comp> zones, HashSet<string> overridden, string owner,
            DateTime from, DateTime to, int cal, List<Ev> result)
        {
            if (e.Val("STATUS") == "CANCELLED") return;
            if (owner.Contains("@") && e.Props.Any(p => p.Name == "ATTENDEE" && p.P.ContainsKey("PARTSTAT")
                && p.P["PARTSTAT"] == "DECLINED" && p.Value.EndsWith(owner, StringComparison.OrdinalIgnoreCase))) return;

            var sp = e.Get("DTSTART");
            var start = ReadWall(sp, sp.Value);
            TimeSpan len = start.Date ? TimeSpan.FromDays(1) : TimeSpan.Zero;
            var ep = e.Get("DTEND");
            if (ep != null)
            {
                var end = ReadWall(ep, ep.Value);
                len = start.Date ? end.T - start.T : ToLocal(end, zones) - ToLocal(start, zones);
            }
            else if (e.Get("DURATION") != null) len = System.Xml.XmlConvert.ToTimeSpan(WeeksToDays(e.Val("DURATION")));
            if (len < TimeSpan.Zero) len = TimeSpan.Zero;

            var uid = e.Val("UID");
            var rule = e.Val("RRULE");
            bool isOverride = e.Get("RECURRENCE-ID") != null;
            var walls = new List<DateTime>();
            if (rule != "" && !isOverride)
            {
                DateTime? until = null;
                var parts = RuleParts(rule);
                if (parts.ContainsKey("UNTIL"))
                {
                    var u = ReadWall(sp, parts["UNTIL"]);
                    // UNTIL viene en UTC: lo llevo a la hora de pared de la serie.
                    until = u.Date ? u.T.AddDays(1).AddSeconds(-1) : u.Utc && !start.Utc ? u.T + OffsetFromUtc(u.T, start, zones) : u.T;
                }
                walls.AddRange(Occurrences(start.T, parts, until, from.AddDays(-2) - len, to.AddDays(2)));
            }
            else walls.Add(start.T);
            foreach (var rd in e.Props.Where(p => p.Name == "RDATE" && p.Value.IndexOf('/') < 0))
                foreach (var v in rd.Value.Split(',')) walls.Add(ReadWall(rd, v).T);

            var ex = new HashSet<long>();
            foreach (var xp in e.Props.Where(p => p.Name == "EXDATE"))
                foreach (var v in xp.Value.Split(',')) ex.Add(ToLocal(ReadWall(xp, v), zones).Ticks);

            foreach (var w in walls.Distinct())
            {
                var inst = start; inst.T = w;
                var s = ToLocal(inst, zones);
                if (!isOverride && (ex.Contains(s.Ticks) || overridden.Contains(uid + "|" + s.Ticks))) continue;
                var f = s + len;
                if (s >= to || (f <= from && !(len == TimeSpan.Zero && s >= from))) continue;
                result.Add(new Ev { Uid = uid, Title = Or(Text(e.Val("SUMMARY")), Lang.T("(Sin título)", "(No title)")), Place = Text(e.Val("LOCATION")),
                    Link = FindLink(e), Start = s, End = f, AllDay = start.Date, Cal = cal });
            }
        }

        static string Or(string a, string b) { return string.IsNullOrWhiteSpace(a) ? b : a.Trim(); }
        static string WeeksToDays(string d)
        {
            var m = Regex.Match(d, @"^P(\d+)W$");
            return m.Success ? "P" + int.Parse(m.Groups[1].Value) * 7 + "D" : d;
        }

        static readonly Regex Meet = new Regex(
            @"https://(meet\.google\.com|([\w-]+\.)?zoom\.us|teams\.microsoft\.com|teams\.live\.com|([\w-]+\.)?webex\.com)/[^\s""'<>\\]+", RegexOptions.IgnoreCase);
        static string FindLink(Comp e)
        {
            foreach (var n in new[] { "X-GOOGLE-CONFERENCE", "LOCATION", "URL", "DESCRIPTION" })
            {
                var m = Meet.Match(Text(e.Val(n)));
                if (m.Success) return m.Value.Replace("&amp;", "&");
            }
            return "";
        }

        // ---------- Repeticiones ----------
        static Dictionary<string, string> RuleParts(string r)
        {
            return r.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2)
                .GroupBy(x => x[0].ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First()[1].ToUpperInvariant());
        }
        static readonly string[] Days = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

        static IEnumerable<DateTime> Occurrences(DateTime start, Dictionary<string, string> r, DateTime? until, DateTime from, DateTime to)
        {
            Func<string, List<string>> list = k => r.ContainsKey(k) ? r[k].Split(',').ToList() : new List<string>();
            var freq = r.ContainsKey("FREQ") ? r["FREQ"] : "";
            int interval = r.ContainsKey("INTERVAL") ? Math.Max(1, int.Parse(r["INTERVAL"])) : 1;
            int count = r.ContainsKey("COUNT") ? int.Parse(r["COUNT"]) : int.MaxValue;
            var byDay = list("BYDAY").Select(x => new { N = x.Length > 2 ? int.Parse(x.Substring(0, x.Length - 2), CultureInfo.InvariantCulture) : 0,
                D = (DayOfWeek)Array.IndexOf(Days, x.Substring(x.Length - 2)) }).ToList();
            var byMonthDay = list("BYMONTHDAY").Select(int.Parse).ToList();
            var byMonth = list("BYMONTH").Select(int.Parse).ToList();
            var bySetPos = list("BYSETPOS").Select(int.Parse).ToList();
            int wkst = r.ContainsKey("WKST") ? Array.IndexOf(Days, r["WKST"]) : 1;
            var d0 = start.Date; var tod = start.TimeOfDay;
            int emitted = 0;

            Func<int, int, List<DateTime>> month = (y, m) =>
            {
                int dim = DateTime.DaysInMonth(y, m);
                var all = Enumerable.Range(1, dim).Select(d => new DateTime(y, m, d));
                if (byMonthDay.Count > 0) all = all.Where(d => byMonthDay.Contains(d.Day) || byMonthDay.Contains(d.Day - dim - 1));
                if (byDay.Count > 0) all = all.Where(d => byDay.Any(b => b.D == d.DayOfWeek &&
                    (b.N == 0 || b.N == (d.Day - 1) / 7 + 1 || b.N == -((dim - d.Day) / 7 + 1))));
                if (byMonthDay.Count == 0 && byDay.Count == 0) all = all.Where(d => d.Day == d0.Day);
                return all.ToList();
            };

            // Sin COUNT no hace falta contar desde el principio: una serie de hace anios arranca cerca de hoy.
            double days = freq == "DAILY" ? 1 : freq == "WEEKLY" ? 7 : freq == "MONTHLY" ? 31 : 366;
            int first = r.ContainsKey("COUNT") || from <= d0 ? 0 : (int)Math.Max(0, Math.Floor((from - d0).TotalDays / (days * interval)) - 2);
            for (int i = first; i < first + 40000; i++)
            {
                var set = new List<DateTime>();
                DateTime periodStart;
                if (freq == "DAILY")
                {
                    periodStart = d0.AddDays((double)i * interval);
                    if ((byDay.Count == 0 || byDay.Any(b => b.D == periodStart.DayOfWeek)) &&
                        (byMonthDay.Count == 0 || byMonthDay.Contains(periodStart.Day))) set.Add(periodStart);
                }
                else if (freq == "WEEKLY")
                {
                    var w0 = d0.AddDays(-(((int)d0.DayOfWeek - wkst + 7) % 7));
                    periodStart = w0.AddDays(7.0 * i * interval);
                    for (int k = 0; k < 7; k++)
                    {
                        var d = periodStart.AddDays(k);
                        if (byDay.Count == 0 ? d.DayOfWeek == d0.DayOfWeek : byDay.Any(b => b.D == d.DayOfWeek)) set.Add(d);
                    }
                }
                else if (freq == "MONTHLY")
                {
                    periodStart = new DateTime(d0.Year, d0.Month, 1).AddMonths(i * interval);
                    set = month(periodStart.Year, periodStart.Month);
                }
                else if (freq == "YEARLY")
                {
                    if (d0.Year + i * interval > 9000) yield break;
                    periodStart = new DateTime(d0.Year + i * interval, 1, 1);
                    foreach (var m in byMonth.Count > 0 ? byMonth : new List<int> { d0.Month }) set.AddRange(month(periodStart.Year, m));
                }
                else { yield return start; yield break; }

                if (byMonth.Count > 0) set = set.Where(d => byMonth.Contains(d.Month)).ToList();
                set.Sort();
                if (bySetPos.Count > 0 && set.Count > 0)
                    set = bySetPos.Select(p => p > 0 ? p - 1 : set.Count + p).Where(p => p >= 0 && p < set.Count).Distinct().OrderBy(p => p).Select(p => set[p]).ToList();

                foreach (var d in set)
                {
                    if (d < d0) continue;
                    var t = d + tod;
                    if (until.HasValue && t > until.Value) yield break;
                    if (++emitted > count) yield break;
                    if (t >= to) yield break;
                    if (t >= from) yield return t;
                }
                if (periodStart >= to) yield break;
            }
        }

        // ---------- Zonas horarias ----------
        static DateTime ToLocal(Wall w, Dictionary<string, Comp> zones)
        {
            if (w.Date) return w.T;
            if (w.Utc) return DateTime.SpecifyKind(w.T, DateTimeKind.Utc).ToLocalTime();
            Comp z;
            if (w.Tz != null && zones.TryGetValue(w.Tz, out z))
                return DateTime.SpecifyKind(w.T - Offset(w.T, z), DateTimeKind.Utc).ToLocalTime();
            return DateTime.SpecifyKind(w.T, DateTimeKind.Local);
        }
        static TimeSpan OffsetFromUtc(DateTime utc, Wall like, Dictionary<string, Comp> zones)
        {
            Comp z;
            if (like.Tz != null && zones.TryGetValue(like.Tz, out z)) { var o = Offset(utc, z); return Offset(utc + o, z); }
            return TimeZoneInfo.Local.GetUtcOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        }
        static TimeSpan Offset(DateTime wall, Comp zone)
        {
            List<KeyValuePair<DateTime, Comp>> shifts;
            if (!zone.Shifts.TryGetValue(wall.Year, out shifts))
            {
                shifts = new List<KeyValuePair<DateTime, Comp>>(); var a = new DateTime(wall.Year, 1, 1);
                foreach (var c in zone.Kids)
                {
                    var on = ReadWall(c.Get("DTSTART"), c.Val("DTSTART")).T; shifts.Add(new KeyValuePair<DateTime, Comp>(on, c));
                    var rule = c.Val("RRULE"); if (rule == "") continue;
                    var parts = RuleParts(rule); DateTime? until = null;
                    if (parts.ContainsKey("UNTIL")) until = ReadWall(c.Get("DTSTART"), parts["UNTIL"]).T.AddDays(1);
                    foreach (var o in Occurrences(on, parts, until, a.AddDays(-800), a.AddDays(367))) shifts.Add(new KeyValuePair<DateTime, Comp>(o, c));
                }
                zone.Shifts[wall.Year] = shifts;
            }
            DateTime best = DateTime.MinValue; Comp pick = null;
            foreach (var x in shifts) if (x.Key <= wall && (pick == null || x.Key > best)) { best = x.Key; pick = x.Value; }
            if (pick == null) pick = zone.Kids.FirstOrDefault(k => k.Name == "STANDARD") ?? zone.Kids.FirstOrDefault();
            if (pick == null) return TimeZoneInfo.Local.GetUtcOffset(wall);
            var v = pick.Val("TZOFFSETTO");
            var t = new TimeSpan(int.Parse(v.Substring(1, 2)), int.Parse(v.Substring(3, 2)), 0);
            return v[0] == '-' ? -t : t;
        }

        // ---------- Texto ----------
        static Wall ReadWall(Prop p, string v)
        {
            var w = new Wall();
            string tz; if (p.P.TryGetValue("TZID", out tz)) w.Tz = tz;
            v = v.Trim();
            if (v.Length == 8) { w.Date = true; w.T = DateTime.ParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture); return w; }
            if (v.EndsWith("Z")) { w.Utc = true; v = v.TrimEnd('Z'); }
            w.T = DateTime.ParseExact(v, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
            return w;
        }

        static string Text(string s)
        {
            return Regex.Replace(s, @"\\([nN,;\\])", m => m.Groups[1].Value.ToLowerInvariant() == "n" ? "\n" : m.Groups[1].Value);
        }

        static Comp Parse(string text)
        {
            var lines = new List<string>();
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
                if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t') && lines.Count > 0) lines[lines.Count - 1] += raw.Substring(1);
                else lines.Add(raw);
            var top = new Comp { Name = "" };
            var stack = new Stack<Comp>(); stack.Push(top);
            foreach (var l in lines)
            {
                // Separa nombre;PARAM="a:b":valor respetando comillas.
                bool q = false; int colon = -1; var cuts = new List<int>();
                for (int i = 0; i < l.Length; i++)
                {
                    if (l[i] == '"') q = !q;
                    else if (!q && l[i] == ';') cuts.Add(i);
                    else if (!q && l[i] == ':') { colon = i; break; }
                }
                if (colon < 0) continue;
                cuts.Add(colon);
                var p = new Prop { Name = l.Substring(0, cuts[0]).ToUpperInvariant(), Value = l.Substring(colon + 1) };
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    var kv = l.Substring(cuts[i] + 1, cuts[i + 1] - cuts[i] - 1); int eq = kv.IndexOf('=');
                    if (eq > 0) p.P[kv.Substring(0, eq)] = kv.Substring(eq + 1).Trim('"');
                }
                if (p.Name == "BEGIN") { var c = new Comp { Name = p.Value.Trim().ToUpperInvariant() }; stack.Peek().Kids.Add(c); stack.Push(c); }
                else if (p.Name == "END") { if (stack.Count > 1) stack.Pop(); }
                else stack.Peek().Props.Add(p);
            }
            return top.Kids.FirstOrDefault(k => k.Name == "VCALENDAR") ?? top;
        }
    }
}
