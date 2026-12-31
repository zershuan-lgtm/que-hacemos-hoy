using System;
using System.Collections.Generic;
using System.Linq;

namespace QueHacemosHoy
{
    public enum Kind { Info, Timer, Meeting }

    public class NoticeAction { public string Label; public Action Do; }

    public class Notice
    {
        public string Key = "", Title = "", Body = "";
        public Kind Kind;
        public List<NoticeAction> Actions = new List<NoticeAction>();
        public int MaxLevel = 3;               // hasta donde insiste
        public int AutoCloseSec;               // 0 = espera respuesta
        public DateTime? Expires;
        public DateTime? Shown;
        public int Level, Rings;
        public DateTime LastRing;
        public DateTime When;                  // reuniones: a que hora empieza
        public Action Refresh;                 // pone al dia un texto que envejece ("En 15 min")
        public Notice Add(string label, Action a) { Actions.Add(new NoticeAction { Label = label, Do = a }); return this; }
    }

    /// Todo lo que decide: pomodoro, recordatorios, avisos y cuanto insisten.
    public partial class Brain
    {
        public readonly Data D;
        public readonly Agenda Agenda;
        public readonly List<Notice> Queue = new List<Notice>();
        public DateTime LastTouch = Clock.Now;
        public DateTime QuietUntil = DateTime.MinValue;
        public bool UserAway, FullScreen;      // los informa la ventana
        public event Action Changed, Ticked, NoticeChanged;
        public event Action<int> Gained;       // puntos recien ganados
        public event Action<string> Sound;     // "aviso", "alarma", "listo", "pop"
        public Action OpenWidget = () => { }, OpenSettings = () => { };
        public Action<string> OpenLink = s => { };

        readonly HashSet<string> fired = new HashSet<string>();
        int nagBackoff = 1;
        bool breakWarned;
        string day = Clock.Today;

        public readonly Weather Sky; public readonly Activity Act; public Action<string, DateTime> OpenActivity = (v, d) => { };
        public Brain(Data d, Agenda a)
        {
            D = d; Agenda = a; Sky = new Weather(d); Act = new Activity(this);
            RollDay();
        }

        static void Fire(Action a) { if (a != null) a(); }
        void Ring(string s) { if (Sound != null) Sound(s); }
        public void Save() { Store.Save(D); Fire(Changed); }
        public bool Quiet { get { return Clock.Now < QuietUntil; } }
        public Notice Current { get { return Queue.FirstOrDefault(); } }

        // ---------- Tareas ----------
        public List<TaskItem> Visible()
        {
            return D.Tasks.Where(t => !t.Done).OrderByDescending(t => t.Id == D.FocusTask)
                .Concat(D.Tasks.Where(t => t.Done)).ToList();
        }
        public TaskItem FocusTask { get { return D.Tasks.FirstOrDefault(t => t.Id == D.FocusTask && !t.Done); } }
        public TaskItem TopTask { get { return Visible().FirstOrDefault(t => !t.Done); } }

        public TaskItem AddTask(string title)
        {
            title = (title ?? "").Trim();
            if (title == "") return null;
            var t = new TaskItem { Title = title, Day = Clock.Today };
            string name, at; if (SplitAt(title, out name, out at)) { t.Title = name; SetAt(t, at); }
            D.Tasks.Add(t); Touch(); Save();
            return t;
        }
        /// "llamar a Ana 18:30" o "... a las 18:30" ya trae su recordatorio. "plano 1:50" es una escala: a la 1 hay que decirle "a la 1:50".
        static bool SplitAt(string s, out string name, out string at)
        {
            name = s; at = ""; var m = System.Text.RegularExpressions.Regex.Match(s, @"^(.+?)\s+(a\s+las?\s+|at\s+)?([01]?\d|2[0-3]):([0-5]\d)$");
            if (!m.Success || m.Groups[3].Value == "1" && !m.Groups[2].Success) return false;
            name = m.Groups[1].Value; at = m.Groups[3].Value.PadLeft(2, '0') + ":" + m.Groups[4].Value; return true;
        }
        /// Una hora que hoy ya paso avisa desde manana.
        static void SetAt(TaskItem t, string at) { t.At = at; TimeSpan h; t.Reminded = at != "" && TimeSpan.TryParse(at, out h) && (Clock.Now.TimeOfDay - h).TotalMinutes >= 1 ? Clock.Today : ""; }
        public static string WithAt(TaskItem t) { return t.At == "" ? t.Title : t.Title + (t.At.StartsWith("01") ? Lang.T(" a la ", " at ") : " ") + t.At; }
        public void Toggle(TaskItem t)
        {
            t.Done = !t.Done; t.DoneDay = t.Done ? Clock.Today : "";
            if (t.Done && D.FocusTask == t.Id) D.FocusTask = "";
            Touch();
            if (t.Done) { t.Xp = 10 + 5 * Math.Min(4, t.Pomos); Win(1); Gain(t.Xp); } else { Win(-1); Gain(-t.Xp); t.Xp = 0; }
            Dismiss("t:" + t.Id);
            if (t.Done)
            {
                if (D.Tasks.All(x => x.Done) && D.Tasks.Count > 1)
                    Show(new Notice { Key = "todo", Title = Lang.T("Lista completa", "List complete"), Body = Lang.T("No quedan tareas para hoy.", "No tasks left for today."), MaxLevel = 0, AutoCloseSec = 15 });
            }
            Save();
        }
        public bool AddStep(TaskItem t, string s) { if (string.IsNullOrWhiteSpace(s)) return false; t.Steps.Add(new Step { Title = s.Trim() }); Touch(); Save(); return true; }
        public void ToggleStep(TaskItem t, Step s) { s.Done = !s.Done; Touch(); Save(); }
        public void RemoveStep(TaskItem t, Step s) { t.Steps.Remove(s); Touch(); Save(); }
        public void Delete(TaskItem t) { D.Tasks.Remove(t); if (D.FocusTask == t.Id) D.FocusTask = ""; Dismiss("t:" + t.Id); Touch(); Save(); }
        public void Restore(TaskItem t, int index) { D.Tasks.Insert(Math.Min(index, D.Tasks.Count), t); Save(); }
        /// Lo escrito manda: con otra hora cambia el aviso, sin hora lo quita.
        public void Rename(TaskItem t, string s)
        {
            s = (s ?? "").Trim(); if (s != "" && s != WithAt(t)) { string name, at; SplitAt(s, out name, out at); t.Title = name; if (at != t.At) { SetAt(t, at); D.Snoozes.Remove("t:" + t.Id); Dismiss("t:" + t.Id); } }
            Touch(); Save();
        }
        public void FocusOn(TaskItem t, double minutes = 0)
        {
            Credit(); D.FocusHabit = D.FocusPart = ""; D.FocusTask = t.Id; Touch();
            if (D.Phase == Phase.Focus && D.Running && minutes <= 0) Save(); else StartPhase(Phase.Focus, minutes);
        }
        /// Cuando elegir es lo que traba: una al azar.
        readonly Random dice = new Random();
        public TaskItem PickOne()
        {
            var l = D.Tasks.Where(t => !t.Done && t.Id != D.FocusTask).ToList(); if (l.Count == 0) l = D.Tasks.Where(t => !t.Done).ToList();
            if (l.Count == 0) return null;
            var p = l[dice.Next(l.Count)]; if (!Focusing) { D.FocusHabit = D.FocusPart = ""; D.FocusTask = p.Id; } Touch(); Save(); return p;
        }

        // ---------- Rutinas y rachas ----------
        public List<Habit> DueToday { get { return D.Habits.Where(h => h.Due(Clock.Now)).ToList(); } }
        public Habit FocusHabit { get { return D.Habits.FirstOrDefault(h => h.Id == D.FocusHabit); } }
        public void SaveHabit(Habit h)
        {
            if (!D.Habits.Contains(h)) { h.Created = Clock.Today; h.CheckedTo = Clock.DayKey(Clock.Now.AddDays(-1)); D.Habits.Add(h); }
            Touch(); Save();
        }
        public void DeleteHabit(Habit h) { D.Habits.Remove(h); if (D.FocusHabit == h.Id) D.FocusHabit = D.FocusPart = ""; Dismiss("h:" + h.Id); Touch(); Save(); }
        public void StartHabit(Habit h, double minutes = 0)
        {
            Credit(); D.Phase = Phase.Idle;       // lo hecho para otra cosa no se suma a la rutina
            int left = Math.Max(0, h.Minutes - h.Done(Clock.Now));
            D.FocusHabit = h.Id; D.FocusPart = ""; D.FocusTask = "";
            StartPhase(Phase.Focus, minutes > 0 ? minutes : left == 0 ? 0 : Math.Min(D.S.FocusMin, left));
        }
        /// Marcar a mano: completa lo que falte de hoy; otra vez, lo deshace.
        public void ToggleHabit(Habit h)
        {
            var now = Clock.Now;
            if (h.Full(now)) LogHabit(h, -h.Done(now)); else LogHabit(h, Math.Max(1, h.Minutes) - h.Done(now));
            Touch(); Save();
        }
        void LogHabit(Habit h, int amount)
        {
            var now = Clock.Now; var key = Clock.Today; bool kept = h.Kept(now);
            int v = Math.Max(0, h.Done(now) + amount); if (v == 0) h.Log.Remove(key); else h.Log[key] = v;
            if (h.XpDay != key) { h.XpDay = key; h.XpToday = 0; }
            int streak = h.Streak; h.Best = Math.Max(h.Best, streak);
            if (h.Kept(now) != kept) Win(kept ? -1 : 1);
            // Mini suma algo; completa suma mas, y un poco extra por racha.
            int want = h.Full(now) ? 15 + Math.Min(10, streak) : h.Kept(now) ? 8 : 0, diff = want - h.XpToday; h.XpToday = want; Gain(diff);
            if (!kept && h.Kept(now))
            {
                Dismiss("h:" + h.Id);
                if (streak % 7 == 0 && h.Shields < 2) { h.Shields++; h.ShieldDay = key; }
                if (streak == 3 || streak % 7 == 0)
                    Show(new Notice { Key = "racha", Title = streak + Lang.T(" seguidas", " in a row"), Body = h.Title + (h.ShieldDay == key ? Lang.T(". Ganaste un escudo: cubre un día sin hacerla.", ". You earned a shield: it covers one missed day.") : "."), MaxLevel = 0, AutoCloseSec = 20 });
            }
            else if (kept && !h.Kept(now)) { Dismiss("racha"); if (h.ShieldDay == key) { h.ShieldDay = ""; h.Shields = Math.Max(0, h.Shields - 1); } }
        }
        /// Suma a la rutina los minutos de foco ya hechos, aunque cortes antes.
        void Credit()
        {
            if (D.Phase != Phase.Focus) return;
            var h = FocusHabit; var fp = FocusPart; if (fp == null && (h == null || h.Minutes == 0)) return;
            double left = Math.Max(0, D.Running ? (new DateTime(D.EndTicks) - Clock.Now).TotalSeconds : D.LeftSec);
            int m = (int)Math.Floor((D.TotalSec - left) / 60 + .02);
            if (m > 0) { D.TotalSec -= m * 60; if (fp != null) LogPart(fp, m); else LogHabit(h, m); }
        }
        /// Los dias que faltaron gastan escudo, si alcanza para cubrirlos todos.
        void UseShields()
        {
            var y = Clock.Now.Date.AddDays(-1);
            foreach (var h in D.Habits)
            {
                DateTime from; if (!DateTime.TryParse(h.CheckedTo, out from)) { h.CheckedTo = Clock.DayKey(y); continue; }
                var miss = new List<string>(); int before = h.StreakAt(from);
                for (var d = from.AddDays(1); d <= y; d = d.AddDays(1)) if (h.Due(d) && !h.Kept(d)) miss.Add(Clock.DayKey(d));
                if (y > from) h.CheckedTo = Clock.DayKey(y);
                if (miss.Count == 0 || miss.Count > h.Shields || before == 0) continue;
                h.Shields -= miss.Count; h.Shielded.AddRange(miss);
            }
        }

        // ---------- Puntos y niveles ----------
        public static int XpFor(int level) { return (level - 1) * 60 + 15 * (level - 1) * (level - 2); }
        public int Level { get { int l = 1; while (D.Xp >= XpFor(l + 1)) l++; return l; } }
        public double LevelPart { get { int l = Level; return (D.Xp - XpFor(l)) / (double)(XpFor(l + 1) - XpFor(l)); } }
        public string PointsLeft { get { int l = Level, n = XpFor(l + 1) - D.Xp; return Lang.En ? n + (n == 1 ? " point" : " points") + " to level " + (l + 1) + "." : (n == 1 ? "Falta 1 punto" : "Faltan " + n + " puntos") + " para el nivel " + (l + 1) + "."; } }
        void Win(int n) { if (D.WinsDay != Clock.Today) { D.WinsDay = Clock.Today; D.WinsToday = 0; } D.WinsToday = Math.Max(0, D.WinsToday + n); }
        void Gain(int n)
        {
            if (n == 0) return;
            int was = Level; D.Xp = Math.Max(0, D.Xp + n);
            if (n > 0 && Gained != null && D.S.Game) Gained(n);
            int l = Level; if (l <= was || !D.S.Game) return;
            Show(new Notice { Key = "nivel", Title = Lang.T("Nivel ", "Level ") + l, Body = PointsLeft, MaxLevel = 1, AutoCloseSec = 60 }.Add(Lang.T("Entendido", "OK"), () => { }));
        }

        void RollDay()
        {
            day = Clock.Today;
            D.Tasks.RemoveAll(t => t.Done && t.DoneDay != day);   // lo hecho se despide; lo pendiente sigue
            if (D.PomoDay != day) { D.PomoDay = day; D.PomosToday = 0; if (D.Phase == Phase.Idle) D.Cycle = 0; }
            UseShields(); nagBackoff = 1;
        }

        // ---------- Pomodoro ----------
        public double Minutes(Phase p) { return p == Phase.Short ? D.S.ShortMin : p == Phase.Long ? D.S.LongMin : D.S.FocusMin; }
        public double SecondsLeft
        {
            get
            {
                if (D.Phase == Phase.Idle) return D.S.FocusMin * 60;
                return Math.Max(0, D.Running ? (new DateTime(D.EndTicks) - Clock.Now).TotalSeconds : D.LeftSec);
            }
        }
        public bool Focusing { get { return D.Phase == Phase.Focus && D.Running; } }
        public bool Resting { get { return (D.Phase == Phase.Short || D.Phase == Phase.Long) && D.Running; } }

        bool extra;      // los "5 min mas" de un foco ya contado
        public void StartPhase(Phase p, double minutes = 0)
        {
            extra = false; Credit(); if (minutes <= 0) minutes = Minutes(p);
            D.Phase = p; D.Running = true; D.TotalSec = Math.Round(minutes * 60);
            D.EndTicks = Clock.Now.AddMinutes(minutes).Ticks;
            breakWarned = minutes <= 2;
            Dismiss("timer"); Dismiss("nag");
            Touch(); Save();
        }
        public void PlayPause()
        {
            if (D.Phase == Phase.Idle) { StartPhase(Phase.Focus); return; }
            if (D.Running) { D.LeftSec = SecondsLeft; D.Running = false; }
            else { D.EndTicks = Clock.Now.AddSeconds(D.LeftSec).Ticks; D.Running = true; }
            Touch(); Save();
        }
        public void AddMinutes(int m)
        {
            if (D.Phase == Phase.Idle) D.S.FocusMin = Math.Max(5, Math.Min(120, D.S.FocusMin + m));
            else
            {
                D.TotalSec += m * 60;
                if (D.Running) D.EndTicks = new DateTime(D.EndTicks).AddMinutes(m).Ticks; else D.LeftSec += m * 60;
            }
            Touch(); Save();
        }
        /// Saltar no cuenta como pomodoro hecho.
        public void Skip()
        {
            if (D.Phase == Phase.Focus) StartPhase(Phase.Short);
            else Stop();
        }
        public void Stop() { Credit(); D.FocusHabit = D.FocusPart = ""; D.Phase = Phase.Idle; D.Running = false; Dismiss("timer"); Touch(); Save(); }

        /// Evento que cae antes de que termine el foco (o el que empezaria ahora).
        public Ev Clash()
        {
            if (D.Phase != Phase.Idle && D.Phase != Phase.Focus) return null;
            var n = Agenda.Next(Clock.Now);
            if (n == null) return null;
            var mins = (n.Start - Clock.Now).TotalMinutes;
            return mins >= 6 && mins * 60 < SecondsLeft - 30 ? n : null;
        }
        /// Acorta el foco para que termine 2 minutos antes de la reunion.
        public void FitBefore(Ev e)
        {
            var m = Math.Floor((e.Start - Clock.Now).TotalMinutes - 2);
            if (m >= 3) StartPhase(Phase.Focus, m);
        }

        /// Termino con la PC suspendida o la app cerrada: no tiene sentido avisarlo horas despues.
        void EndedAway(DateTime end)
        {
            if (D.Phase == Phase.Focus && Clock.DayKey(end) == Clock.Today)
            {
                Credit(); if (!extra) { D.Cycle++; D.PomosToday++; if (FocusHabit == null) Gain(10); var t = FocusTask; if (t != null) t.Pomos++; }
            }
            D.FocusHabit = D.FocusPart = ""; D.Phase = Phase.Idle; D.Running = false; D.LeftSec = 0; Save();
        }
        void PhaseEnded()
        {
            var was = D.Phase; bool again = extra; extra = false; bool chain = D.S.AutoStart && Act.Idle < 7200;     // sin nadie hace dos horas, no sigue solo
            bool tiny = !again && was == Phase.Focus && D.TotalSec <= 330 && D.S.FocusMin > 5;   // antes de Credit, que descuenta
            D.Running = false; D.LeftSec = 0; Credit();
            var part = FocusPart; var hb = FocusHabit; if (hb != null && was == Phase.Focus && hb.Full(Clock.Now)) { D.FocusHabit = D.FocusPart = ""; hb = null; }
            if (tiny)
            {
                // Lo dificil era arrancar: ofrece seguir en vez de cortar.
                D.Phase = Phase.Idle; if (FocusTask != null || part != null) Gain(5);
                int more = Math.Max(5, D.S.FocusMin - 5); if (hb != null) more = Math.Max(1, Math.Min(more, hb.Minutes - hb.Done(Clock.Now)));
                Show(new Notice { Key = "timer", Kind = Kind.Timer, Title = Lang.T("Se terminó el tiempo", "Time's up"), Body = part != null ? part.Title : hb != null ? hb.Title : FocusTask != null ? FocusTask.Title : Lang.T("Foco", "Focus") }.Add(Lang.T("Seguir ", "Continue ") + more + " min", () => StartPhase(Phase.Focus, more)).Add(Lang.T("Terminar", "Stop"), () => { D.FocusHabit = D.FocusPart = ""; Save(); }));
                Save(); return;
            }
            if (was == Phase.Focus)
            {
                if (!again) { D.Cycle++; D.PomosToday++; if (FocusHabit == null) Gain(10); var t = FocusTask; if (t != null) t.Pomos++; }
                var next = D.Cycle % Math.Max(1, D.S.LongEvery) == 0 ? Phase.Long : Phase.Short;
                var mins = (int)Minutes(next);
                D.Phase = Phase.Idle;
                if (chain) StartPhase(next);
                var n = new Notice { Key = "timer", Kind = Kind.Timer, Title = Lang.T("Fin del foco", "Focus finished"),
                    Body = (next == Phase.Long ? Lang.T("Descanso largo: ", "Long break: ") : Lang.T("Descanso: ", "Break: ")) + mins + " min." };
                if (chain) n.Add(Lang.T("Entendido", "OK"), () => { }); else n.Add(Lang.T("Descansar", "Start break"), () => StartPhase(next)).Add(Lang.T("5 min más", "5 more min"), () => { StartPhase(Phase.Focus, 5); extra = true; });
                Show(n);
            }
            else
            {
                D.Phase = Phase.Idle;
                var t = hb != null || part != null ? null : TopTask;
                if (chain) { if (t != null) D.FocusTask = t.Id; StartPhase(Phase.Focus); }
                var n = new Notice { Key = "timer", Kind = Kind.Timer, Title = Lang.T("Fin del descanso", "Break finished"), Body = part != null ? Lang.T("Sigue: ", "Next: ") + part.Title : hb != null ? Lang.T("Sigue: ", "Next: ") + hb.Title : t == null ? Lang.T("No quedan tareas pendientes.", "No pending tasks.") : Lang.T("Sigue: ", "Next: ") + Say(t) };
                if (chain) n.Add(Lang.T("Entendido", "OK"), () => { });
                else n.Add(Lang.T("Empezar", "Start"), () => { if (part != null && !part.Done) { StartPart(part); return; } if (hb != null) { StartHabit(hb); return; } if (t != null && !t.Done) D.FocusTask = t.Id; StartPhase(Phase.Focus); }).Add(Lang.T("5 min más", "5 more min"), () => StartPhase(Phase.Short, 5));
                Show(n);
            }
            Save();
        }

        // ---------- Avisos ----------
        public void Show(Notice n)
        {
            var top = Current;               // antes de sacar el repetido: si era el que se veia, hay que mostrar otro
            Queue.RemoveAll(q => q.Key == n.Key);
            Queue.Add(n); Sort();
            if (Current != top) Present();
        }
        void Sort()
        {
            // Entre reuniones, primero la proxima; las que ya empezaron ceden el lugar.
            var sorted = Queue.OrderByDescending(q => q.Kind).ThenBy(q => q.When != default(DateTime) && q.When < Clock.Now).ThenBy(q => q.When).ToList();
            Queue.Clear(); Queue.AddRange(sorted);
        }
        void Present()
        {
            var n = Current;
            if (n != null)
            {
                n.Shown = Clock.Now; n.Level = 0; n.Rings = 1; n.LastRing = Clock.Now;
                if (!Quiet) Ring(n.Kind == Kind.Info ? "aviso" : "alarma");
            }
            Fire(NoticeChanged);
        }
        public void Dismiss(string key)
        {
            var top = Current;
            if (Queue.RemoveAll(q => q.Key == key) > 0 && Current != top) Present();
        }
        public void Answer(Notice n, NoticeAction a)
        {
            Touch();
            Dismiss(n.Key);
            if (a != null && a.Do != null) a.Do();
        }
        public void Touch() { LastTouch = Clock.Now; }
        public void Hush(int minutes) { QuietUntil = minutes > 0 ? Clock.Now.AddMinutes(minutes) : DateTime.MinValue; Touch(); Fire(NoticeChanged); }
        void Snooze(string key, int min) { D.Snoozes[key] = Clock.Now.AddMinutes(min).Ticks; Store.Save(D); }
        /// Lo pospuesto vuelve a su hora, aunque en el medio se haya cerrado la app.
        void Wake()
        {
            foreach (var s in D.Snoozes.Where(x => x.Value <= Clock.Now.Ticks).ToList())
            {
                bool ev = s.Key.StartsWith("ev:"); if (ev ? Agenda.Connected && Agenda.LastSync == null && Agenda.Error == "" : UserAway) continue;     // espera al calendario, o a que vuelvas
                D.Snoozes.Remove(s.Key); Store.Save(D);
                var e = Agenda.Events.FirstOrDefault(x => "ev:" + x.Key == s.Key); if (e != null && Clock.Now < e.Start.AddMinutes(5)) ShowMeeting(e);
                var t = D.Tasks.FirstOrDefault(x => "t:" + x.Id == s.Key); if (t != null && !t.Done && !(t.Id == D.FocusTask && Focusing)) ShowTask(t);
                var p = Active; if (p != null && "p:" + p.Id == s.Key && !p.Over && FocusPart == null) ShowProject(p);
                var h = D.Habits.FirstOrDefault(x => "h:" + x.Id == s.Key); if (h != null && h.Due(Clock.Now) && !h.Kept(Clock.Now) && h.Id != D.FocusHabit) ShowHabit(h);
            }
        }

        public int NagAfterMin { get { return new[] { 50, 25, 12 }[D.S.Intensity]; } }
        /// 0 = recien le hiciste caso, 1 = toca preguntarte en que andas.
        public double Boredom { get { return Math.Max(0, Math.Min(1, (Clock.Now - LastTouch).TotalMinutes / (NagAfterMin * nagBackoff))); } }
        public bool Calm { get { return Focusing || Quiet || FullScreen || Agenda.Current(Clock.Now) != null; } }

        static readonly int[][] Steps = { new[] { 60, 150, 300 }, new[] { 20, 50, 100 }, new[] { 8, 22, 50 } };

        void Escalate()
        {
            var n = Current;
            if (n == null) return;
            if (Queue.Count > 1) { Sort(); if (Current != n) { Present(); return; } }     // la que ya empezo cede el lugar a la proxima
            var now = Clock.Now;
            if (n.Refresh != null) n.Refresh();
            var age = (now - n.Shown.Value).TotalSeconds;
            if ((n.AutoCloseSec > 0 && age > n.AutoCloseSec) || (n.Expires.HasValue && now > n.Expires))
            {
                if (n.Key == "nag") { nagBackoff = Math.Min(4, nagBackoff * 2); LastTouch = now; }
                Dismiss(n.Key); return;
            }
            int lvl = Steps[D.S.Intensity].Count(s => age >= s);
            lvl = Math.Min(lvl, Math.Min(n.MaxLevel, Quiet || FullScreen ? 0 : 3));
            bool up = lvl > n.Level;
            if (lvl != n.Level) { n.Level = lvl; Fire(NoticeChanged); }
            if (!Quiet && n.MaxLevel > 0 && n.Kind != Kind.Info && n.Rings < 6 && (up || (now - n.LastRing).TotalSeconds > 60))
            { n.Rings++; n.LastRing = now; Ring("alarma"); }
        }

        public static string Ago(double min)
        {
            int m = (int)Math.Ceiling(min);
            if (m < 60) return m + " min";
            return m / 60 + " h" + (m % 60 == 0 ? "" : " " + m % 60 + " min");
        }

        void Remind()
        {
            var now = Clock.Now;
            foreach (var e in Agenda.Events)
            {
                if (e.AllDay || now >= e.Start.AddMinutes(5)) continue;
                // El recordatorio mas cercano que ya toca; los anteriores se dan por hechos.
                var due = D.S.Leads.Where(l => e.Start.AddMinutes(-l) <= now).OrderBy(l => l).ToList();
                if (due.Count == 0 || fired.Contains(e.Key + due[0])) continue;
                bool fresh = !D.S.Leads.Any(l => fired.Contains(e.Key + l));
                foreach (var l in due) fired.Add(e.Key + l);
                if (fresh && D.Snoozes.ContainsKey("ev:" + e.Key)) continue;       // recien abierta y ya estaba pospuesto
                ShowMeeting(e);
            }
        }
        void ShowMeeting(Ev e)
        {
            var n = new Notice { Key = "ev:" + e.Key, Kind = Kind.Meeting, When = e.Start, Expires = e.Start.AddMinutes(10), Body = e.Title + " · " + e.Start.ToString("HH:mm") };
            bool? near = null;
            Action fill = () =>
            {
                var mins = (e.Start - Clock.Now).TotalMinutes;
                n.Title = mins > 0.7 ? Lang.T("En ", "In ") + Ago(mins - 0.3) : mins > -1 ? Lang.T("Empieza ahora", "Starting now") : Lang.T("Ya empezó", "Already started");
                if (near == mins <= 6) return;
                near = mins <= 6; n.Actions = new List<NoticeAction>();
                if (e.Link != "" && mins <= 6) n.Add(Lang.T("Entrar", "Join"), () => OpenLink(e.Link)); else n.Add(Lang.T("Entendido", "OK"), () => { });
                if (mins > 6) n.Add(Lang.T("Avisar en 5 min", "Remind in 5 min"), () => Snooze("ev:" + e.Key, 5));
                else if (e.Link != "") n.Add(Lang.T("Entendido", "OK"), () => { });
            };
            fill(); n.Refresh = () => { var t = n.Title; var a = n.Actions; fill(); if (t != n.Title || a != n.Actions) Fire(NoticeChanged); };
            Show(n);
        }

        static bool Hit(string at, DateTime now, int windowMin)
        {
            TimeSpan t; if (string.IsNullOrEmpty(at) || !TimeSpan.TryParse(at, out t)) return false;
            var m = (now.TimeOfDay - t).TotalMinutes; return m >= 0 && m < windowMin;
        }
        /// Tareas con hora, rutinas con hora y el rescate de rachas al final del dia.
        void RemindMine()
        {
            var now = Clock.Now; if (UserAway) return;      // si no estas, espera a que vuelvas
            foreach (var x in D.Tasks.Where(x => !x.Done && x.Reminded != day && Hit(x.At, now, 120)).ToList())
            {
                var t = x; t.Reminded = day; Store.Save(D); if (t.Id == D.FocusTask && Focusing) continue;
                ShowTask(t);
            }
            foreach (var x in DueToday.Where(x => !x.Kept(now) && x.Id != D.FocusHabit).ToList())
            {
                var h = x; int s = h.Streak;
                if (h.Reminded != day && Hit(h.At, now, 180))
                {
                    h.Reminded = day; Store.Save(D); ShowHabit(h);
                }
                else if (s >= 2 && h.Rescued != day && now.Hour >= Math.Min(20, D.S.DayTo - 2) && now.Hour < Math.Min(23, D.S.DayTo) && Current == null && !Calm && !D.Running)
                {
                    h.Rescued = day; Store.Save(D);
                    var n = new Notice { Key = "h:" + h.Id, Title = Lang.T("Racha: ", "Streak: ") + s, Body = h.Title + (h.Shields > 0 ? Lang.T(". Puedes hacerla hoy o dejar que la cubra un escudo.", ". Do it today or let a shield cover it.") : h.Minutes > 5 ? Lang.T(". Con 5 min se mantiene.", ". 5 min keeps it going.") : Lang.T(". Falta hacerla hoy.", ". Not done yet today.")), MaxLevel = 1, AutoCloseSec = 180 };
                    if (h.Minutes == 0) n.Add(Lang.T("Hecha", "Done"), () => { if (!h.Kept(Clock.Now)) ToggleHabit(h); }); else n.Add(Lang.T("Solo ", "Just ") + h.Mini + " min", () => StartHabit(h, h.Mini));
                    Show(n.Add(Lang.T("Hoy no", "Not today"), () => { }));
                }
            }
        }
        void ShowTask(TaskItem t)
        {
            Show(new Notice { Key = "t:" + t.Id, Kind = Kind.Timer, Title = (Clock.Now.Hour == 1 ? Lang.T("Es la ", "It's ") : Lang.T("Son las ", "It's ")) + Clock.Now.ToString("HH:mm"), Body = Say(t), Expires = Clock.Now.AddHours(2) }
                .Add(Lang.T("Empezar", "Start"), () => FocusOn(t)).Add(Lang.T("Avisar en 10 min", "Remind in 10 min"), () => Snooze("t:" + t.Id, 10)));
        }
        void ShowHabit(Habit h)
        {
            int s = h.Streak;
            var n = new Notice { Key = "h:" + h.Id, Kind = Kind.Timer, Title = h.Title, Body = (s > 0 ? Lang.T("Racha: ", "Streak: ") + s + ". " : "") + (h.Minutes > 5 ? Lang.T("Con 5 min cuenta.", "5 min is enough to count.") : s > 0 ? "" : Lang.T("Recordatorio de las ", "Reminder set for ") + h.At + "."), Expires = Clock.Now.AddHours(3) };
            if (h.Minutes == 0) n.Add(Lang.T("Hecha", "Done"), () => { if (!h.Kept(Clock.Now)) ToggleHabit(h); }); else { n.Add(Lang.T("Empezar", "Start"), () => StartHabit(h)); if (h.Minutes > 5) n.Add(Lang.T("Solo 5", "Just 5"), () => StartHabit(h, 5)); }
            Show(n.Add(Lang.T("Avisar en 10 min", "Remind in 10 min"), () => Snooze("h:" + h.Id, 10)));
        }
        /// Con pasos, nombra el que toca: es mas facil arrancar por ahi.
        static string Say(TaskItem t) { return t.Next == null ? t.Title : t.Title + Lang.T(". Primer paso pendiente: ", ". Next step: ") + t.Next.Title; }

        void Greet()
        {
            var now = Clock.Now;
            if (!D.Welcomed)
            {
                D.Welcomed = true; D.GreetedDay = day;
                Show(new Notice { Key = "hola", Title = Lang.T("¿Qué hacemos hoy?", "What are we doing today?"), Body = Lang.T("Conecta tu calendario para recibir un aviso antes de cada evento.", "Connect your calendar to get an alert before each event."), MaxLevel = 1 }
                    .Add(Lang.T("Conectar", "Connect"), () => OpenSettings()).Add(Lang.T("Ahora no", "Not now"), () => { }));
                Store.Save(D); return;
            }
            // Espera a la primera lectura del calendario para no saludar con datos incompletos.
            if (Agenda.Connected && Agenda.LastSync == null && Agenda.Error == "") return;
            if (D.GreetedDay != day && now.Hour >= 5 && !UserAway)
            {
                D.GreetedDay = day; Store.Save(D);
                var evs = Agenda.Day(now).Where(e => !e.AllDay && e.Start > now).ToList();
                var pend = D.Tasks.Count(t => !t.Done);
                var says = new List<string>(); if (Sky.Line != "") says.Add(Sky.Line);
                if (evs.Count > 0) says.Add(Lang.N(evs.Count, "evento", "eventos", "event", "events") + (evs.Count == 1 ? Lang.T(", a las ", ", at ") : Lang.T(", el primero a las ", ", the first at ")) + evs[0].Start.ToString("HH:mm") + "."); else if (Agenda.Connected && Agenda.Error == "") says.Add(Lang.T("Hoy no quedan eventos.", "No more events today."));
                says.Add(pend == 0 ? Lang.T("Sin tareas pendientes.", "No pending tasks.") : Lang.N(pend, "tarea pendiente", "tareas pendientes", "pending task", "pending tasks") + "."); var body = string.Join(" ", says);
                Show(new Notice { Key = "hola", Title = Lang.T("¿Qué hacemos hoy?", "What are we doing today?"), Body = body, MaxLevel = 1, AutoCloseSec = 120 }.Add(Lang.T("Abrir", "Open"), () => OpenWidget()));
            }
            if (D.TomorrowDay != day && now.Hour >= Math.Min(18, D.S.DayTo - 2) && now.Hour < Math.Min(23, D.S.DayTo) && !UserAway && Current == null && !Calm)
            {
                D.TomorrowDay = day; Store.Save(D);
                var tm = Agenda.Day(now.Date.AddDays(1));
                if (tm.Count > 0)
                {
                    var f = tm.FirstOrDefault(e => !e.AllDay) ?? tm[0];
                    Show(new Notice { Key = "manana", Title = Lang.T("Mañana: ", "Tomorrow: ") + Lang.N(tm.Count, "evento", "eventos", "event", "events"),
                        Body = f.Title + (f.AllDay ? Lang.T(" (todo el día)", " (all day)") : " · " + f.Start.ToString("HH:mm")), MaxLevel = 1, AutoCloseSec = 120 }.Add(Lang.T("Abrir", "Open"), () => OpenWidget()));
                }
            }
        }

        /// Una hora antes de que termine "Tu dia" ya no se propone empezar nada.
        int NightFrom { get { return Math.Min(22, D.S.DayTo - 1); } }
        public Action AddNow = () => { };
        bool warned;
        void Nag()
        {
            var h = Clock.Now.Hour;
            if (Current != null || Calm || UserAway || D.Running || h < D.S.DayFrom || h >= NightFrom || Boredom < 1) return;
            var t = TopTask;
            var n = new Notice { Key = "nag", Title = t == null ? Lang.T("Sin tareas para hoy", "No tasks for today") : Lang.T("Siguiente tarea", "Next task"), MaxLevel = 3, AutoCloseSec = 180 };
            if (t != null) { n.Body = Say(t); n.Add(Lang.T("Empezar 5 min", "Start 5 min"), () => FocusOn(t, 5)); }
            else n.Add(Lang.T("Agregar tarea", "Add task"), () => AddNow());
            n.Add(Lang.T("Ahora no", "Not now"), () => nagBackoff = Math.Min(4, nagBackoff * 2));
            Show(n);
        }

        DateTime lastTick = Clock.Now;
        /// Una o dos veces por segundo.
        public void Tick()
        {
            var gone = Clock.Now - lastTick; lastTick = Clock.Now;
            if (Store.Failed && !warned) { warned = true; Show(new Notice { Key = "disco", Title = Lang.T("No se pudo guardar", "Couldn't save"), Body = Lang.T("Se reintenta automáticamente. Revisa que haya espacio en el disco.", "Retrying automatically. Check that the disk has free space."), MaxLevel = 1 }.Add(Lang.T("Entendido", "OK"), () => { })); }
            if (Store.Failed) Store.Save(D); else warned = false;
            if (Clock.Today != day) { RollDay(); Save(); }
            if (UserAway && Current == null || gone.TotalMinutes > 2) LastTouch += gone;  // si no estas, o la PC dormia, no se aburre
            if (D.Running && D.Phase != Phase.Idle)
            {
                if (Resting && !breakWarned && SecondsLeft <= 60)
                {
                    breakWarned = true;
                    Show(new Notice { Key = "timer", Title = Lang.T("Queda 1 minuto", "1 minute left"), Body = Lang.T("Descanso", "Break"), MaxLevel = 0, AutoCloseSec = 15 });
                }
                if (SecondsLeft <= 0) { var end = new DateTime(D.EndTicks); if ((Clock.Now - end).TotalMinutes > 10) EndedAway(end); else PhaseEnded(); }
            }
            Remind(); RemindMine(); RemindProject();
            Wake();
            Act.Tick(); Greet(); Act.Summaries(); Nag(); Escalate();
            Agenda.Poll(); Sky.Poll();
            Fire(Ticked);
        }
    }
}
