using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QueHacemosHoy
{
    /// El dia hora por hora: cada barra es una hora, llena si la pasaste entera en pantalla.
    class HourBars : FrameworkElement
    {
        public int[] Hours = new int[24]; public int NowHour = -1;
        protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? 280 : s.Width, 58); }
        protected override void OnRender(DrawingContext d)
        {
            Func<string, Brush> b = k => (Brush)FindResource(k); int a = 7, z = 22; for (int i = 0; i < 24; i++) if (Hours[i] >= 60) { a = Math.Min(a, i); z = Math.Max(z, i); }
            int n = z - a + 1; double step = ActualWidth / n, w = Math.Max(3, Math.Min(16, step - 3)), H = 40;
            for (int i = 0; i < n; i++)
            {
                double x = i * step + (step - w) / 2, v = Math.Min(1, Hours[a + i] / 3600.0) * H; double r = Math.Min(3, w / 2);
                d.DrawRoundedRectangle(b("PinkEdge"), null, new Rect(x, 0, w, H), r, r); if (v >= 1) d.DrawRoundedRectangle(b(a + i == NowHour ? "White" : "Teal"), null, new Rect(x, H - Math.Max(3, v), w, Math.Max(3, v)), r, r);
                if ((a + i) % 3 != 0) continue; var t = new FormattedText((a + i).ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(U.Body, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11, b("OnPink"), 1.0);
                d.DrawText(t, new Point(Math.Max(0, Math.Min(ActualWidth - t.Width, x + w / 2 - t.Width / 2)), H + 4));
            }
        }
    }

    /// La seccion Actividad: en que se fue el tiempo y cuanto quieres darle a cada cosa.
    partial class WidgetWindow
    {
        readonly Grid activity = new Grid(); ScrollViewer actScroll; string actView = "dia", openUse = "", openLimit = "", limitDraft = "", limitMsg = "", actKey = ""; DateTime actDay = Clock.Now.Date; bool allUse, eraseAsk;
        readonly Grid useHost = new Grid(); string useKey = ""; Activity Act { get { return brain.Act; } }
        static readonly string[] KindIds = { "sirve", "", "distrae" }, KindNames = { "Me sirve", "Neutral", "Me distrae" };
        static readonly int[] Caps = { 0, 15, 30, 45, 60, 120, -1 }; static readonly string[] CapNames = { "Nada", "15 min", "30 min", "45 min", "1 h", "2 h", "Sin tope" };
        static readonly string[] ModeIds = { "aviso", "pausa", "firme" }, ModeNames = { "Solo avisa", "Pausa", "Firme" };
        static readonly string[] ModeHelp = { "Un aviso al llegar, y otro cada 10 minutos. No tapa nada.", "Tapa la ventana. Puedes pedir 5 minutos más, después de una espera corta.", "Tapa la ventana sin minutos extra. Si cambias de idea, se suelta al día siguiente." };

        public void OpenActivity(string view, DateTime day) { Reveal(); actView = view; actDay = day; openUse = ""; if (page == activity) FillActivity(); else Go(activity); }
        void OnActivity() { useKey = actKey = ""; if (page != activity) return; if (activity.IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox) return; FillActivity(); }
        void TickActivity(DateTime now)
        {
            TickUse(now); if (page != activity || !D.Track) return; var k = Clock.DayKey(now) + Act.Day(now).Total / 60; if (k == actKey) return;
            if (actKey != "" && (activity.IsMouseOver || activity.IsKeyboardFocusWithin)) return; FillActivity();      // no se mueve nada bajo el cursor
        }

        void FillActivity()
        {
            double at = actScroll == null ? 0 : actScroll.VerticalOffset; var now = Clock.Now; actKey = Clock.DayKey(now) + Act.Day(now).Total / 60; activity.Children.Clear(); var col = new Masonry();
            if (!D.Track && Act.Log.Days.Count == 0 && D.Limits.Count == 0) FillStart(col);
            else
            {
                if (!D.Track) col.Children.Add(U.Block(U.Cols("* auto").With(U.Wrap("El registro está apagado. Los límites también.", 13, "Ink"), Plain("Prender", TrackOn, "Yellow", "OnYellow").At(1).M(8, 0, 0, 0)), "Card", "CardEdge", 18, new Thickness(12, 8, 10, 8), 5).M(0, 0, 0, 8).Wide());
                bool week = actView == "semana"; var from = week ? Activity.Monday(actDay) : actDay.Date; int days = week ? 7 : 1; col.Children.Add(Heading(week, from)); var sum = Act.Sum(from, days);
                col.Children.Add(week ? WeekCard(from, sum) : DayCard(from, sum)); if (sum.Count > 0) col.Children.Add(UseList(sum)); col.Children.Add(LimitsCard()); if (D.Limits.Any(l => l.InWork && l.Mode != "aviso")) col.Children.Add(WorkCard()); col.Children.Add(KeepCard());
            }
            activity.Children.Add(actScroll = U.Scroll(col)); actScroll.UpdateLayout(); actScroll.ScrollToVerticalOffset(at);
        }
        void TrackOn() { D.Track = true; if (D.WeekSaid == "") D.WeekSaid = Clock.DayKey(Activity.Monday(Clock.Now)); brain.Touch(); brain.Save(); }

        void FillStart(Panel col)
        {
            col.Children.Add(U.Block(U.Col(Big("¿En qué se va el tiempo?", 21, "OnPink"), U.Wrap("Mira cuánto pasas en cada programa y página, y ponle un tope a lo que te atrapa.", 14, "OnPink").M(0, 7, 0, 12), Left_(U.TextBtn("Empezar a registrar", "Yellow", "YellowEdge", "OnYellow", TrackOn, 42))), "Pink", "PinkEdge", 24, new Thickness(18, 15, 18, 16), 6).M(0, 0, 2, 10));
            col.Children.Add(Section("Qué guarda", Tip("1", "El nombre del programa o de la página, y cuántos minutos."), Tip("2", "No guarda títulos, direcciones completas ni lo que escribes."), Tip("3", "Todo queda en esta PC. Lo apagas o lo borras cuando quieras.")));
        }

        // ---------- Dia y semana ----------
        FrameworkElement Heading(bool week, DateTime from)
        {
            var now = Clock.Now.Date; int step = week ? 7 : 1; bool last = from.AddDays(step) > now; bool first = !Act.Log.Days.Keys.Any(k => string.CompareOrdinal(k, Clock.DayKey(from)) < 0);
            var name = week ? from == Activity.Monday(now) ? "Esta semana" : from.AddDays(7) == Activity.Monday(now) ? "La pasada" : "Desde el " + from.ToString("d MMM", Es).Replace(".", "") : from == now ? "Hoy" : from.AddDays(1) == now ? "Ayer" : Short(from);
            Action<int> go = d => { actDay = from.AddDays(d * step); openUse = ""; FillActivity(); }; var prev = U.Bare(U.Icon("back", 15, "Ink"), week ? "Semana anterior" : "Día anterior", () => go(-1), 28); var next = U.Bare(new Border { Child = U.Icon("back", 15, "Ink"), RenderTransform = new ScaleTransform(-1, 1), RenderTransformOrigin = new Point(.5, .5) }, week ? "Semana siguiente" : "Día siguiente", () => go(1), 28);
            prev.IsEnabled = !first; prev.Opacity = first ? .3 : 1; next.IsEnabled = !last; next.Opacity = last ? .3 : 1;
            var tabs2 = U.Row(); foreach (var v in new[] { "dia", "semana" }) { var id = v; bool on = actView == id; var b = Plain(id == "dia" ? "Día" : "Semana", () => { actView = id; if (id == "dia" && actDay > now) actDay = now; openUse = ""; FillActivity(); }, on ? "Yellow" : "Card", on ? "OnYellow" : "Ink", 30).Named((id == "dia" ? "Ver el día" : "Ver la semana") + (on ? ", elegido" : "")); tabs2.Children.Add(b.M(4, 0, 0, 0)); }
            var h = U.Cols("auto * auto auto").M(0, 0, 0, 7).Wide().With(prev, U.Text(name, 16, "Ink", true).At(1).M(4, 0, 0, 0), next.At(2), tabs2.At(3)); h.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); h.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            h.SizeChanged += (o, e) => { bool two = e.NewSize.Width < 270; Grid.SetRow(tabs2, two ? 1 : 0); Grid.SetColumn(tabs2, two ? 0 : 3); Grid.SetColumnSpan(tabs2, two ? 4 : 1); tabs2.M(two ? -4 : 0, two ? 5 : 0, 0, 0); }; return h;
        }
        FrameworkElement DayCard(DateTime day, List<KeyValuePair<string, int>> sum)
        {
            var d = Act.Day(day); int avg = Act.Average(day), off = d.Total - avg; bool now = day == Clock.Now.Date;
            // Un dia a medias no se compara con uno entero.
            var say = d.Total < 60 ? now ? "Recién empiezo a contar." : "Sin registro ese día." : avg == 0 ? "" : now ? "Tu promedio es " + Activity.Dur(avg) + "." : Math.Abs(off) < 900 ? "Parecido a tu promedio." : Activity.Dur(Math.Abs(off)) + (off > 0 ? " más" : " menos") + " que tu promedio.";
            var c = U.Col(new BubbleText(Total(d.Total), 32, "OnPink")); if (say != "") c.Children.Add(U.Text(say, 13, "OnPink")); if (d.Total >= 60) { c.Children.Add(new HourBars { Hours = d.Hours, NowHour = now ? Clock.Now.Hour : -1, ToolTip = "Cada barra es una hora." }.M(0, 9, 0, 0)); c.Children.Add(Split(sum)); }
            return U.Block(c, "Pink", "PinkEdge", 20, new Thickness(14, 8, 14, 11), 6).M(0, 0, 0, 8);
        }
        static string Total(int secs) { return secs < 60 ? "0 min" : Activity.Dur(secs); }
        FrameworkElement WeekCard(DateTime from, List<KeyValuePair<string, int>> sum)
        {
            int total = sum.Sum(x => x.Value); var days = Enumerable.Range(0, 7).Select(i => from.AddDays(i)).ToList(); int used = days.Count(x => Act.Day(x).Total >= 60), was = Act.Sum(from.AddDays(-7), 7).Sum(x => x.Value); bool done = from.AddDays(7) <= Clock.Now.Date;
            var say = used == 0 ? "Sin registro esa semana." : Activity.Dur(total / used) + " por día."; if (done && was >= 3600 && Math.Abs(total - was) >= 1800) say += " " + Activity.Dur(Math.Abs(total - was)) + (total > was ? " más" : " menos") + " que la anterior.";
            var g = new Grid { Height = 92, Margin = new Thickness(0, 8, 0, 0) }; double max = Math.Max(3600, days.Max(x => Act.Day(x).Total));
            for (int i = 0; i < 7; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition()); var x = days[i]; int t = Act.Day(x).Total, bad = Act.Day(x).Secs.Where(s => Act.KindOf(s.Key) == "distrae").Sum(s => s.Value); double h = 62 * t / max;
                var bar = new Grid { Height = 62, Width = 20 }.With(new Border { CornerRadius = new CornerRadius(4) }.Res(Border.BackgroundProperty, "PinkEdge"), new Border { CornerRadius = new CornerRadius(4), Height = t < 60 ? 0 : Math.Max(4, h), VerticalAlignment = VerticalAlignment.Bottom }.Res(Border.BackgroundProperty, "Teal"), new Border { CornerRadius = new CornerRadius(4), Height = bad < 60 ? 0 : Math.Max(3, h * bad / t), VerticalAlignment = VerticalAlignment.Bottom }.Res(Border.BackgroundProperty, "Yellow"));
                var name = U.Text("LMXJVSD".Substring(i, 1), 12, "OnPink", x == Clock.Now.Date); name.HorizontalAlignment = HorizontalAlignment.Center;
                var b = new Button { Content = U.Col(bar, name.M(0, 4, 0, 0)), Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, IsEnabled = t >= 60, ToolTip = Cap(x.ToString("dddd d", Es)) + ": " + Total(t) + (bad >= 60 ? ", " + Activity.Dur(bad) + " en lo que te distrae" : "") }.Named("Ver " + x.ToString("dddd d", Es)); b.Click += (s, e) => { actView = "dia"; actDay = x; FillActivity(); }; g.Children.Add(b.At(i));
            }
            return U.Block(U.Col(new BubbleText(Total(total), 32, "OnPink"), U.Wrap(say, 13, "OnPink"), g, Split(sum)), "Pink", "PinkEdge", 20, new Thickness(14, 8, 14, 11), 6).M(0, 0, 0, 8);
        }
        /// Cuanto sirvio y cuanto distrajo, solo si hay algo etiquetado.
        FrameworkElement Split(List<KeyValuePair<string, int>> sum)
        {
            int good = sum.Where(x => Act.KindOf(x.Key) == "sirve").Sum(x => x.Value), bad = sum.Where(x => Act.KindOf(x.Key) == "distrae").Sum(x => x.Value); var t = new List<string>(); if (good >= 60) t.Add(Activity.Dur(good) + " en lo que te sirve"); if (bad >= 60) t.Add(Activity.Dur(bad) + " en lo que te distrae");
            var x_ = U.Wrap(t.Count == 0 ? "" : Cap(string.Join(", ", t)) + ".", 13, "OnPink").M(0, 6, 0, 0); x_.Visibility = t.Count == 0 ? Visibility.Collapsed : Visibility.Visible; return x_;
        }

        // ---------- En que se fue ----------
        FrameworkElement UseList(List<KeyValuePair<string, int>> sum)
        {
            var c = new StackPanel(); var l = sum.Where(x => x.Value >= 60).ToList(); if (l.Count == 0) l = sum.Take(3).ToList(); double max = l.Max(x => x.Value); foreach (var x in l.Take(allUse ? 200 : 6)) c.Children.Add(UseRow(x.Key, x.Value, max));
            if (l.Count > 6) c.Children.Add(Left_(Plain(allUse ? "Ver menos" : "Ver los " + l.Count, () => { allUse = !allUse; FillActivity(); }, "Well", "Ink", 30).M(0, 5, 0, 0)));
            return Section("En qué se fue", c);
        }
        FrameworkElement UseRow(string key, int secs, double max)
        {
            bool open = openUse == key; var kind = Act.KindOf(key); var name = U.Text(Act.NameOf(key), 14); name.ToolTip = key.Substring(4); var tag = U.Text(kind == "" ? "" : kind, 12, "Soft").M(6, 1, 8, 0);
            var face = U.Col(U.Cols("auto * auto").With(new Grid { MaxWidth = 170 }.With(name), tag.At(1), U.Text(Activity.Dur(secs), 13, "Ink", true).At(2)), Meter(secs / max, "Well", kind == "distrae" ? "Accent" : kind == "sirve" ? "Teal" : "Hint", 5).M(0, 3, 0, 0));
            var b = new Button { Content = face, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null }.Named((open ? "Cerrar " : "Abrir ") + Act.NameOf(key)); b.Click += (s, e) => { openUse = open ? "" : key; FillActivity(); }; var r = U.Col(b).M(0, 4, 0, 5); if (!open) return r;
            var lim = D.Limits.FirstOrDefault(x => x.Key == key); r.Children.Add(U.Chips(KindNames, i => Act.KindOf(key) == KindIds[i], i => Act.Mark(key, KindIds[i])).M(0, 8, 0, 0));
            r.Children.Add(Left_(Plain(lim == null ? "Ponerle un límite" : "Ver su límite", () => { var x = Act.AddLimit(key); if (x == null) { limitMsg = "A ese no se le puede poner límite: Windows lo necesita."; FillActivity(); return; } openUse = ""; openLimit = x.Id; FillActivity(); ShowLimits(); }, "Yellow", "OnYellow", 32))); return r;
        }

        // ---------- Limites ----------
        FrameworkElement limitsCard;
        void ShowLimits() { Dispatcher.BeginInvoke(new Action(() => { if (page == activity && limitsCard != null) actScroll.ScrollToVerticalOffset(actScroll.VerticalOffset + limitsCard.TranslatePoint(new Point(), actScroll).Y - 2); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        FrameworkElement LimitsCard()
        {
            var c = new StackPanel(); foreach (var l in D.Limits) c.Children.Add(LimitRow(l));
            if (D.Limits.Count == 0) c.Children.Add(U.Wrap("Un juego, una red social, lo que quieras medir. Al llegar al tope, la ventana queda en pausa.", 13).M(0, 0, 0, 6));
            Action add = () => { var k = Act.Resolve(limitDraft); if (k == "") { limitMsg = "No lo reconozco. Escribe la dirección de la página, o abre el programa una vez y vuelve a probar."; FillActivity(); return; } var l = Act.AddLimit(k); if (l == null) { limitMsg = "A ese no se le puede poner límite: Windows lo necesita."; FillActivity(); return; } limitDraft = limitMsg = ""; openLimit = l.Id; Keyboard.ClearFocus(); FillActivity(); };
            c.Children.Add(U.Cols("* auto").M(0, 6, 0, 0).With(Box("Página o programa", limitDraft, 80, t => limitDraft = t, add, 38), U.Btn(U.Icon("plus", 19, "OnYellow", 3.6), "Yellow", "YellowEdge", add, 13, 38, 40).Named("Agregar límite").At(1).M(7, 0, 0, 0)));
            if (limitMsg != "") { c.Children.Add(U.Wrap(limitMsg, 13, "Ink").M(0, 6, 0, 0)); limitMsg = ""; }
            // Sugerencias: lo que te distrae y todavia no tiene tope.
            var tips = Act.Sum(Clock.Now.Date.AddDays(-6), 7).Where(x => x.Value >= 300 && Act.KindOf(x.Key) == "distrae").Select(x => x.Key).Concat(new[] { "web:instagram.com", "web:tiktok.com", "web:youtube.com" }).Distinct().Where(k => D.Limits.All(l => l.Key != k)).Take(3).ToList();
            var w = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) }; foreach (var t in tips) { var k = t; w.Children.Add(Plain(Act.NameOf(k), () => { var l = Act.AddLimit(k); if (l != null) openLimit = l.Id; FillActivity(); }, "Well", "Ink", 30).Named("Limitar " + Act.NameOf(k)).M(0, 0, 6, 4)); } if (tips.Count > 0) c.Children.Add(w);
            return limitsCard = Section("Límites", c);
        }
        string LimitSays(Limit l) { int u = Act.Used(l); return l.Min > 0 ? Math.Min(u / 60, 5999) + " de " + Activity.Dur(l.Min * 60) : l.Min == 0 ? "Cerrado" : u < 60 ? "Sin tope" : Activity.Dur(u) + " hoy"; }
        FrameworkElement LimitRow(Limit l)
        {
            bool open = openLimit == l.Id, locked = Act.Locked(l); var why = Act.Closed(l); var name = U.Text(l.Name, 14, "Ink", true); name.ToolTip = l.Key.Substring(4); var head = U.Cols("* auto auto").With(name, U.Text(LimitSays(l), 13, "Soft").At(1).M(6, 0, 6, 0), U.Icon(open ? "up" : "down", 13, "Ink").At(2));
            var face = U.Col(head); if (l.Min > 0) face.Children.Add(Meter(Act.Used(l) / (l.Min * 60.0), "Well", "Accent", 5).M(0, 3, 0, 0)); if (why != "" && l.Min != 0) face.Children.Add(U.Wrap(why, 12).M(0, 3, 0, 0));
            var b = new Button { Content = face, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null }.Named((open ? "Cerrar" : "Cambiar") + " límite de " + l.Name); b.Click += (s, e) => { openLimit = open ? "" : l.Id; FillActivity(); }; var r = U.Col(b).M(0, 3, 0, 8); if (!open) return r;
            if (locked)
            {
                r.Children.Add(U.Wrap(l.FreeDay != "" ? "Mañana pasa a Pausa y lo puedes cambiar." : "Es firme y ahora está cerrado. Lo cambias cuando se libere, o lo sueltas para mañana.", 13, "Ink").M(0, 7, 0, 6)); if (l.FreeDay == "") r.Children.Add(Left_(Plain("Soltar mañana", () => Act.Release(l), "Well", "Ink", 32))); return r;
            }
            Action save = () => { l.Warned = ""; brain.Save(); }; bool soft = l.Mode == "aviso"; Func<string, FrameworkElement> label = t => U.Text(t, 12.5, "Soft").M(0, 8, 0, 4); var caps = Enumerable.Range(0, Caps.Length).Where(i => !soft || Caps[i] > 0).ToList();
            r.Children.Add(label("Cuánto por día")); r.Children.Add(U.Chips(caps.Select(i => CapNames[i]), i => l.Min == Caps[caps[i]], i => { l.Min = Caps[caps[i]]; save(); }));
            r.Children.Add(label("Cuando se acaba")); r.Children.Add(U.Chips(ModeNames, i => l.Mode == ModeIds[i], i => { l.Mode = ModeIds[i]; if (l.Mode == "aviso" && l.Min <= 0) l.Min = 30; save(); })); r.Children.Add(U.Wrap(ModeHelp[Array.IndexOf(ModeIds, l.Mode)], 12.5));
            if (!soft) { r.Children.Add(U.Toggle("Cerrado mientras hago foco", "", l.InFocus, v => { l.InFocus = v; save(); }).Pad(6)); r.Children.Add(U.Toggle("Cerrado en mi horario de trabajo", "", l.InWork, v => { l.InWork = v; save(); })); }
            r.Children.Add(Left_(Plain("Quitar límite", () => { D.Limits.Remove(l); openLimit = ""; brain.Save(); }, "Well", "Ink", 32).M(0, 6, 0, 0))); return r;
        }
        FrameworkElement WorkCard()
        {
            var ds = new[] { "L", "M", "X", "J", "V", "S", "D" }; Action save = () => { Store.Save(D); OnTick(); };
            return Section("Mi horario de trabajo", U.Chips(ds, i => D.WorkDays.Contains(WeekOrder[i]), i => { if (!D.WorkDays.Remove(WeekOrder[i])) D.WorkDays.Add(WeekOrder[i]); save(); }),
                U.Stepper("Desde", " h", () => D.WorkFrom, v => { D.WorkFrom = Math.Min(v, D.WorkTo - 1); save(); }, 1, 0, 23), U.Stepper("Hasta", " h", () => D.WorkTo, v => { D.WorkTo = Math.Max(v, D.WorkFrom + 1); save(); }, 1, 1, 24));
        }
        FrameworkElement KeepCard()
        {
            var c = U.Col(U.Toggle("Registrar mi actividad", "Al apagarlo, los límites también descansan", D.Track, v => { if (v) TrackOn(); else { D.Track = false; Act.Now = null; Act.Save(); brain.Save(); } }), U.Wrap("Guarda nombres y minutos de los últimos 90 días, solo en esta PC. Las páginas se leen en Chrome, Edge, Firefox, Brave y Opera.", 12.5).M(0, 5, 0, 7));
            if (Act.Log.Days.Count > 0) c.Children.Add(Left_(Plain(eraseAsk ? "Sí, borrar todo el registro" : "Borrar el registro", () => { if (!eraseAsk) { eraseAsk = true; FillActivity(); After(6000, () => { if (!eraseAsk) return; eraseAsk = false; if (page == activity) FillActivity(); }); return; } eraseAsk = false; Act.Erase(); }, eraseAsk ? "Yellow" : "Well", eraseAsk ? "OnYellow" : "Ink", 32)));
            return Section("Registro", c);
        }

        // ---------- La parte de Hoy ----------
        /// El limite que mas cerca esta de cumplirse entre los que ya usaste.
        string NearLimit() { var l = D.Limits.Where(x => x.Min > 0 && Act.Used(x) >= 60).OrderByDescending(x => Act.Used(x) / (double)x.Min).FirstOrDefault(); return l == null ? "" : l.Name + ": " + LimitSays(l); }
        string UseSays(DateTime now) { if (!D.Track) return "Registro apagado"; var n = NearLimit(); if (n != "") return n; var t = Act.Sum(now.Date, 1).FirstOrDefault(); return t.Key == null || t.Value < 60 ? "Recién empiezo a contar" : Act.NameOf(t.Key) + ": " + Activity.Dur(t.Value); }
        void TickUse(DateTime now)
        {
            if (!D.S.Modules.Contains("actividad")) return; var k = Clock.DayKey(now) + Act.Day(now).Total / 60 + D.Track + D.Limits.Count; if (k == useKey) return; useKey = k; useHost.Children.Clear();
            var c = U.Cols("* auto").With(U.Col(U.Text("Actividad", 15, "Ink", true), U.Text(UseSays(now), 12.5, "Soft").M(0, 1, 8, 0)), new BubbleText(D.Track ? Total(Act.Day(now).Total) : "", 20, "Ink") { VerticalAlignment = VerticalAlignment.Center }.At(1));
            var face = U.Block(c, "Card", "CardEdge", 18, new Thickness(12, 7, 12, 8), 5); var b = new Button { Content = face, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null }.Named("Ver mi actividad"); b.Click += (s, e) => { actView = "dia"; actDay = Clock.Now.Date; Go(activity); }; useHost.Children.Add(b);
        }
    }
}
