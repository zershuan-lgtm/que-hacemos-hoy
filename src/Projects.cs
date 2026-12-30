using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace QueHacemosHoy
{
    /// Un pedazo de proyecto. Extra = solo si sobra tiempo.
    public class Part
    {
        public string Id = Guid.NewGuid().ToString("N"), Title = "", DoneDay = "";
        public int Size = 60, Xp;              // minutos calculados
        public double Spent;                   // minutos reales
        public bool Extra, Done;
        /// Lo que falta. Si ya se paso de lo calculado, todavia queda un resto.
        [ScriptIgnore] public double Left { get { return Done ? 0 : Math.Max(Size * .2, Size - Spent); } }
    }

    /// El tiempo esta fijo; lo que se achica es el proyecto.
    public class Project
    {
        public string Id = Guid.NewGuid().ToString("N"), Title = "", Goal = "", At = "";
        public string State = "borrador";      // borrador, espera, activo, listo, chico, dejado
        public string Start = "", End = "", Closed = "", Reminded = "", Review = "", EndDay = "";
        public int Limit = 14, Mins = 45, Version = 1; public bool Crunched;
        public List<int> Days = new List<int> { 1, 2, 3, 4, 5 };
        public List<Part> Parts = new List<Part>(), Later = new List<Part>();
        public Dictionary<string, int> Log = new Dictionary<string, int>();     // minutos por dia

        public static DateTime Date(string s) { DateTime d; return DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d : Clock.Now.Date; }
        [ScriptIgnore] public DateTime From { get { return Start == "" ? Clock.Now.Date : Date(Start); } }
        [ScriptIgnore] public DateTime To { get { return End == "" ? From.AddDays(Limit - 1) : Date(End); } }
        public int Done(DateTime d) { int v; return Log.TryGetValue(Clock.DayKey(d), out v) ? v : 0; }
        public bool Due(DateTime d) { return Days.Contains((int)d.DayOfWeek); }
        /// Todos los minutos que le diste, de punta a punta.
        [ScriptIgnore] public int Budget { get { int n = 0; for (var d = From; d <= To; d = d.AddDays(1)) if (Due(d)) n += Mins; return n; } }
        /// Los que quedan desde hoy.
        [ScriptIgnore] public int TimeLeft
        {
            get { int n = 0; var t = Clock.Now.Date; for (var d = t > From ? t : From; d <= To; d = d.AddDays(1)) if (Due(d)) n += d == t ? Math.Max(0, Mins - Done(d)) : Mins; return n; }
        }
        [ScriptIgnore] public int DaysLeft { get { return (To - Clock.Now.Date).Days + 1; } }     // hoy cuenta
        [ScriptIgnore] public bool Over { get { return State == "activo" && DaysLeft <= 0; } }
        [ScriptIgnore] public double TimeUsed { get { int b = Budget; return b == 0 ? 0 : 1 - TimeLeft / (double)b; } }
        [ScriptIgnore] public double WorkDone { get { double all = Parts.Sum(p => p.Size); return all == 0 ? 0 : Parts.Sum(p => p.Size - p.Left) / all; } }
        public double Need(bool extras) { return Parts.Where(p => extras || !p.Extra).Sum(p => p.Left); }
        /// La que toca: primero lo imprescindible.
        [ScriptIgnore] public Part Next { get { return Parts.Where(p => !p.Done).OrderBy(p => p.Extra).FirstOrDefault(); } }
        [ScriptIgnore] public int Spent { get { return Log.Values.Sum(); } }
        [ScriptIgnore] public bool Complete { get { return Parts.Count > 0 && Parts.All(p => p.Extra || p.Done); } }
    }

    public enum Pace { Good, Core, Tight, Cut, Ready }

    public partial class Brain
    {
        public const int MaxParts = 7, MaxDays = 21;
        public static readonly int[] Sizes = { 60, 120, 240 };
        public Action OpenProjects = () => { };

        public Project Active { get { return D.Projects.FirstOrDefault(p => p.State == "activo"); } }
        public Part FocusPart { get { var a = Active; return a == null || D.FocusPart == "" ? null : a.Parts.FirstOrDefault(p => p.Id == D.FocusPart && !p.Done); } }
        public Part NextPart { get { return FocusPart ?? (Active == null ? null : Active.Next); } }

        /// Cuanto tardas de verdad por cada hora que calculas, segun lo ya cerrado. 0 = todavia no se sabe.
        public double Habitual
        {
            get
            {
                var l = D.Projects.Where(p => p.Closed != "").SelectMany(p => p.Parts).Where(p => p.Done && p.Spent >= 10).ToList();
                return l.Count < 3 ? 0 : Math.Max(.5, Math.Min(3, l.Sum(p => p.Spent) / l.Sum(p => p.Size)));
            }
        }
        /// Solo corrige hacia arriba: es mejor que sobre.
        public double Factor { get { return Math.Max(1, Habitual); } }

        public Pace PaceOf(Project p)
        {
            if (p.Complete) return Pace.Ready;
            double left = p.TimeLeft, must = p.Need(false) * Factor, all = p.Need(true) * Factor;
            return must > left ? Pace.Cut : must > left * .85 ? Pace.Tight : all > left ? Pace.Core : Pace.Good;
        }
        public string PaceText(Project p)
        {
            switch (PaceOf(p))
            {
                case Pace.Ready: return p.Parts.All(x => x.Done) ? "Está todo hecho." : "Lo imprescindible está hecho.";
                case Pace.Good: return "Vas bien: llegas con todo.";
                case Pace.Core: return "Llegas con lo imprescindible.";
                case Pace.Tight: return "Vas justo. No sumes nada.";
                default: return p.Over ? "Se terminó el tiempo." : "Hay que recortar " + Ago(p.Need(false) * Factor - p.TimeLeft) + ".";
            }
        }

        // ---------- Planear ----------
        /// "" si el plan se puede empezar; si no, que falta.
        public string PlanProblem(Project p)
        {
            if (p.Title.Trim() == "") return "Ponle un nombre.";
            if (p.Goal.Trim() == "") return "Escribe cómo se ve terminado.";
            if (p.Days.Count == 0) return "Elige al menos un día.";
            var clean = new Project { Limit = p.Limit, Mins = p.Mins, Days = p.Days };       // desde hoy, aunque este en espera
            if (clean.Budget == 0) return "En ese plazo no cae ninguno de tus días.";
            if (p.Parts.Count < 2) return "Divídelo en 2 partes o más.";
            if (p.Parts.All(x => x.Extra)) return "Marca al menos una parte como imprescindible.";
            double over = p.Parts.Where(x => !x.Extra).Sum(x => x.Size) * Factor - clean.Budget;
            return over > 0 ? "Lo imprescindible se pasa por " + Ago(over) + "." : "";
        }
        /// Con otro andando queda en espera: uno a la vez.
        public bool Launch(Project p)
        {
            if (PlanProblem(p) != "") return false;
            if (!D.Projects.Contains(p)) D.Projects.Add(p);
            if (D.Draft == p) D.Draft = null;
            if (Active != null) { p.State = "espera"; Touch(); Save(); return true; }
            p.Limit = Math.Min(MaxDays, p.Limit); p.State = "activo"; p.Start = Clock.Today; p.End = Clock.DayKey(Clock.Now.Date.AddDays(p.Limit - 1)); p.Review = Clock.Today; p.Crunched = false;
            Touch(); Save(); return true;
        }
        public void Discard(Project p) { D.Projects.Remove(p); if (D.Draft == p) D.Draft = null; Touch(); Save(); }

        // ---------- Avanzar ----------
        public void StartPart(Part x, double minutes = 0)
        {
            Credit(); D.Phase = Phase.Idle; D.FocusHabit = ""; D.FocusTask = ""; D.FocusPart = x.Id; StartPhase(Phase.Focus, minutes);
        }
        /// Lo trabajado lejos de la PC tambien cuenta.
        public void AddTime(Part x, int minutes) { LogPart(x, minutes); Touch(); Save(); }
        void LogPart(Part x, int m)
        {
            var p = D.Projects.FirstOrDefault(q => q.Parts.Contains(x)); if (p == null || m == 0) return;
            int was = p.Done(Clock.Now); m = Math.Max(m, -was); x.Spent = Math.Max(0, x.Spent + m); p.Log[Clock.Today] = was + m; if (p.Log[Clock.Today] == 0) p.Log.Remove(Clock.Today);
            Dismiss("p:" + p.Id);
        }
        public void TogglePart(Part x)
        {
            if (!x.Done && D.FocusPart == x.Id) { Credit(); D.FocusPart = ""; if (D.Phase == Phase.Focus) { D.Phase = Phase.Idle; D.Running = false; } }
            x.Done = !x.Done; x.DoneDay = x.Done ? Clock.Today : "";
            if (x.Done) { x.Xp = 15 + x.Size / 12; Win(1); Gain(x.Xp); } else { Win(-1); Gain(-x.Xp); x.Xp = 0; }
            var p = Active;
            if (x.Done && p != null && p.Parts.Contains(x) && p.Parts.All(q => q.Done)) Show(new Notice { Key = "pfin", Title = "¡Está terminado!", Body = p.Title + ". Ciérralo antes de que se te ocurra algo más.", MaxLevel = 1 }.Add("Cerrarlo", () => OpenProjects()));
            else Dismiss("pfin");
            Touch(); Save();
        }

        // ---------- Limites ----------
        public void AddIdea(Project p, string s) { if (string.IsNullOrWhiteSpace(s)) return; p.Later.Add(new Part { Title = s.Trim() }); Touch(); Save(); }
        /// Sacar siempre se puede.
        public void Cut(Project p, Part x)
        {
            if (!p.Parts.Remove(x)) return; if (D.FocusPart == x.Id) Stop();
            x.Extra = false; p.Later.Insert(0, x); Touch(); Save();
        }
        public void CutExtras(Project p) { foreach (var x in p.Parts.Where(x => x.Extra && !x.Done).ToList()) Cut(p, x); }
        /// Hacerla mas simple: la mitad de grande.
        public static int Simpler(Part x) { return x.Size > 120 ? 120 : x.Size > 60 ? 60 : x.Size > 30 ? 30 : 0; }
        public void Simplify(Part x) { int s = Simpler(x); if (s > 0) x.Size = s; Touch(); Save(); }
        /// Lo que puede salir a cambio de una idea de ese tamano.
        public List<Part> Swappable(Project p, int size) { return p.Parts.Where(x => !x.Done && x.Left >= size).ToList(); }
        public bool Swap(Project p, Part idea, Part gone)
        {
            if (!p.Later.Contains(idea) || !Swappable(p, idea.Size).Contains(gone)) return false;
            if (D.FocusPart == gone.Id) Stop();
            int i = p.Parts.IndexOf(gone); p.Later.Remove(idea); idea.Extra = gone.Extra; p.Parts[i] = idea; gone.Extra = false; p.Later.Add(gone); Touch(); Save(); return true;
        }

        // ---------- Cerrar ----------
        public void Close(Project p, string how)
        {
            if (FocusPart != null) Stop();
            foreach (var x in p.Parts.Where(x => !x.Done).ToList()) { p.Parts.Remove(x); x.Extra = false; p.Later.Add(x); }
            p.State = how; p.Closed = Clock.Today; Dismiss("p:" + p.Id); Dismiss("pfin"); D.Snoozes.Remove("p:" + p.Id);
            Win(1); Gain(how == "listo" ? 100 : how == "chico" ? 80 : 15); Touch(); Save();
        }
        /// Seguir es otro proyecto, con su propio limite.
        public Project NextVersion(Project p)
        {
            var n = new Project { Title = p.Title, Version = p.Version + 1, Limit = p.Limit, Mins = p.Mins, Days = p.Days.ToList(), At = p.At };
            foreach (var x in p.Later.Take(MaxParts)) n.Parts.Add(new Part { Title = x.Title, Size = Sizes.OrderBy(s => Math.Abs(s - x.Size)).First() });
            D.Draft = n; Save(); return n;
        }

        // ---------- Avisos ----------
        void ShowProject(Project p)
        {
            var x = NextPart; if (x == null) return;
            Show(new Notice { Key = "p:" + p.Id, Kind = Kind.Timer, Title = p.Title, Body = "Toca: " + x.Title + ". " + (p.DaysLeft == 1 ? "Es el último día." : "Quedan " + p.DaysLeft + " días."), Expires = Clock.Now.AddHours(3) }
                .Add("Empezar", () => StartPart(x)).Add("Solo 5", () => StartPart(x, 5)).Add("En 10 min", () => Snooze("p:" + p.Id, 10)));
        }
        void RemindProject()
        {
            var p = Active; if (p == null || UserAway) return;
            var now = Clock.Now; bool free = Current == null && !Calm && !D.Running && now.Hour >= 9 && now.Hour < 22;
            if (p.Over)
            {
                if (p.EndDay == day || !free) return; p.EndDay = day; Store.Save(D);
                Show(new Notice { Key = "p:" + p.Id, Title = "Se terminó el tiempo", Body = p.Title + ". Ciérralo como está: lo que falta queda para la próxima versión.", MaxLevel = 2 }.Add("Cerrarlo", () => OpenProjects()).Add("Más tarde", () => { }));
                return;
            }
            if (p.Reminded != day && p.Due(now) && p.Next != null && p.Done(now) < p.Mins && FocusPart == null)
            {
                bool hit = p.At == "" ? free && now.Hour >= 17 && p.Done(now) == 0 : Hit(p.At, now, 180);
                if (hit) { p.Reminded = day; Store.Save(D); ShowProject(p); return; }
            }
            if (!free || p.Complete) return;
            var pace = PaceOf(p);
            // Cerca del final, lo que era "si sobra tiempo" sale primero.
            if (!p.Crunched && p.DaysLeft <= Math.Max(2, p.Limit / 4) && pace != Pace.Good)
            {
                p.Crunched = true; p.Review = day; Store.Save(D); bool extras = p.Parts.Any(x => x.Extra && !x.Done);
                var n = new Notice { Key = "p:" + p.Id, Title = p.DaysLeft == 1 ? "Último día" : "Quedan " + p.DaysLeft + " días", Body = p.Title + ". " + (pace == Pace.Cut ? PaceText(p) : "Llegas con lo imprescindible" + (extras ? ", sin los extras." : ".")), MaxLevel = 1 };
                if (extras) n.Add("Sacar los extras", () => CutExtras(p)); Show(n.Add("Ver el proyecto", () => OpenProjects())); return;
            }
            if ((now.Date - Project.Date(p.Review)).Days >= 7 && p.DaysLeft > 2 && now.Hour >= 10)
            {
                p.Review = day; Store.Save(D); bool none = p.Parts.All(x => !x.Done);
                Show(new Notice { Key = "p:" + p.Id, Title = "Revisión de la semana", Body = p.Title + ". " + (none ? "Todavía no hay nada para mostrar: termina la parte más chica." : PaceText(p)), MaxLevel = 1 }.Add("Revisar", () => OpenProjects()).Add("Seguimos", () => { }));
            }
        }
    }
}
