using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QueHacemosHoy
{
    /// Las partes del panel de Hoy: se apagan y se reordenan desde Ajustes. Aqui viven tambien el reloj, el clima y las actualizaciones.
    static class Mods
    {
        public static readonly string[] Ids = { "reloj", "clima", "agenda", "pomodoro", "tareas", "actividad" };
        static string[] Names { get { return new[] { Lang.T("Reloj", "Clock"), Lang.T("Clima", "Weather"), Lang.T("Próximo evento", "Next event"), "Pomodoro", Lang.T("Tareas", "Tasks"), Lang.T("Actividad", "Activity") }; } }
        public static string Name(string id) { return Names[Array.IndexOf(Ids, id)]; }
        /// Orden completo, prendidos o no; lo desconocido se descarta y lo nuevo va al final.
        public static List<string> Order(Settings s) { return s.ModOrder.Concat(Ids).Where(Ids.Contains).Distinct().ToList(); }
        public static List<string> On(Settings s) { return Order(s).Where(s.Modules.Contains).ToList(); }
        public static List<string> MiniOrder(Settings s) { return s.MiniOrder.Concat(Ids).Where(Ids.Contains).Distinct().ToList(); }
        public static List<string> MiniOn(Settings s) { return MiniOrder(s).Where(s.MiniMods.Contains).ToList(); }
        public static void Move(Settings s, string id, int by, bool small = false)
        {
            var o = small ? MiniOrder(s) : Order(s); int i = o.IndexOf(id), j = i + by; if (i < 0 || j < 0 || j >= o.Count) return;
            o.RemoveAt(i); o.Insert(j, id); if (small) s.MiniOrder = o; else s.ModOrder = o;
        }
    }

    partial class WidgetWindow
    {
        readonly Dictionary<string, FrameworkElement> parts = new Dictionary<string, FrameworkElement>(); FrameworkElement todoTop; ScrollViewer todoScroll; string modKey = "?"; readonly Grid forecast = new Grid();
        public Weather Sky { get { return brain.Sky; } }

        bool half; string clockKey = "", skyKey = ""; Grid clockHost = new Grid(), skyHost = new Grid();

        // ================= RELOJ =================
        /// Donde estas parado en tu dia: momento, dibujo, frase y cuanto llevas (0 a 1).
        public static string DayContext(DateTime now, int from, int to, out string part, out string art, out double done)
        {
            int h = now.Hour; part = h < 5 ? Lang.T("Madrugada", "Night") : h < 12 ? Lang.T("Mañana", "Morning") : h < 14 ? Lang.T("Mediodía", "Midday") : h < 20 ? Lang.T("Tarde", "Afternoon") : Lang.T("Noche", "Evening"); art = h < 6 || h >= 20 ? "luna" : h < 8 || h >= 18 ? "parcial" : "sol";
            double m = now.TimeOfDay.TotalMinutes, left = to * 60 - m; done = Math.Max(0, Math.Min(1, (m - from * 60) / Math.Max(1, (to - from) * 60)));
            if (h < 5) { done = 1; return Lang.T("Tu día terminó", "Your day is over"); }
            if (m < from * 60) return Lang.T("Tu día empieza en ", "Your day starts in ") + Brain.Ago(from * 60 - m);
            int hours = (int)Math.Ceiling(left) / 60; return left <= 0 ? Lang.T("Tu día terminó", "Your day is over") : Lang.En ? Brain.Ago(left) + " left" : (hours == 1 ? "Queda " : "Quedan ") + Brain.Ago(left);
        }
        void TickClock(DateTime now)
        {
            var k = now.ToString("HH:mm") + half + D.S.DayFrom + "-" + D.S.DayTo; if (k == clockKey) return;
            string part, art; double done; var say = DayContext(now, D.S.DayFrom, D.S.DayTo, out part, out art, out done);
            var old = clockHost.Children.Count > 0 ? clockHost.Tag as BubbleText : null; bool keep = clockKey != "" && old != null; clockKey = k;
            var time = new BubbleText(keep ? old.Text : now.ToString("HH:mm"), half ? 29 : 36, "Ink"); time.Set(now.ToString("HH:mm"));
            var line = U.Wrap(half ? say : part + ". " + say + (now.Hour >= D.S.DayFrom && now.Hour < D.S.DayTo ? Lang.T(" para las ", " until ") + D.S.DayTo % 24 + ":00" : "") + ".", 12.5, "Soft");
            var bar = Meter(Math.Max(.02, done), "Well", "Accent", 5).M(0, 5, 0, 0);
            clockHost.Children.Clear(); clockHost.Tag = time;
            clockHost.Children.Add(U.Block(U.Col(U.Cols("* auto").With(time, Art.Draw(art, half ? 30 : 40).At(1)), line, bar), "Card", "CardEdge", 18, new Thickness(11, 6, 10, 9), 5));
            clockHost.ToolTip = part + ". " + say + Lang.T(". Tu día: de ", ". Your day: ") + D.S.DayFrom + Lang.T(":00 a ", ":00 to ") + D.S.DayTo % 24 + Lang.T(":00. Se cambia en Ajustes.", ":00. Change it in Settings.");
        }

        // ================= CLIMA =================
        void TickSky()
        {
            var s = Sky; var k = half + "|" + D.S.City + "|" + s.Error + "|" + (s.Ready ? s.LastSync.Value.Ticks : 0); if (k == skyKey) return; skyKey = k; skyHost.Children.Clear(); UIElement c;
            if (D.S.City == "") c = U.Cols("auto *").With(Art.Draw("parcial", 40), U.Col(U.Text(Lang.T("Clima", "Weather"), 15, "Ink", true), U.Wrap(Lang.T("Elige tu ciudad", "Choose your city"), 12.5)).At(1).M(9, 0, 0, 0));
            else if (!s.Ready) c = U.Cols("auto *").With(Art.Draw("nube", 40), U.Wrap(s.Error != "" ? half ? Lang.T("Sin datos", "No data") : s.Error : Lang.T("Cargando...", "Loading..."), 12.5).At(1).M(9, 0, 0, 0));
            else
            {
                var a = s.Advice(); var items = U.Row(); foreach (var i in a.Items.Take(half ? (a.Items.Contains("paraguas") && wear > 2 ? 2 : 1) : wear)) items.Children.Add(Art.Draw(i, half ? 29 : 42));
                var t = U.Row(Art.Draw(Weather.Icon(s.Now.Code, s.Now.Sun), half ? 31 : 42), new BubbleText(Weather.Deg(s.Now.Temp), half ? 22 : 30, "Ink").M(4, 4, 0, 0));
                var line = U.Text(half ? a.Title : a.Title + Lang.T(". Sensación: ", ". Feels like ") + Weather.Deg(s.Now.Feels) + ".", 12.5, "Soft"); line.TextWrapping = half ? TextWrapping.NoWrap : TextWrapping.Wrap; var warn = a.Later.FirstOrDefault();
                c = U.Col(U.Cols("* auto").With(t, items.At(1)), line.M(0, 2, 0, 0)); if (!half && warn != null) ((Panel)c).Children.Add(U.Wrap(warn, 12.5));
            }
            var face = U.Block(c, "Card", "CardEdge", 18, new Thickness(10, 6, 9, 7), 5); face.VerticalAlignment = VerticalAlignment.Stretch; var b = new Button { Content = face, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch }.Named(D.S.City == "" ? Lang.T("Elegir ciudad", "Choose city") : Lang.T("Ver clima", "View weather")); b.ToolTip = s.Ready ? D.S.City + ". " + Weather.Say(s.Now.Code) + "." : null;
            b.Click += (o, e) => Go(forecast); skyHost.Children.Add(b);
        }
        void OnSky() { skyKey = ""; TickSky(); if (page == forecast) FillForecast(); }

        void FillForecast()
        {
            forecast.Children.Clear(); var col = new Masonry(); var s = Sky;
            col.Children.Add(U.Cols("auto *").M(0, 0, 0, 8).Wide().With(U.Btn(U.Icon("back", 18, "Ink"), "Card", "CardEdge", () => Go(Home), 12, 34, 36).Named(Lang.T("Volver", "Back")), U.Text(D.S.City == "" ? Lang.T("Clima", "Weather") : D.S.City, 15, "Ink", true).At(1).M(10, 0, 0, 0)));
            if (D.S.City != "" && !s.Ready) col.Children.Add(U.Wrap(s.Error != "" ? s.Error : Lang.T("Cargando...", "Loading..."), 14, "Ink").M(4, 4, 4, 10));
            if (s.Ready)
            {
                var a = s.Advice(); var n = s.Now;
                col.Children.Add(U.Block(U.Cols("auto *").With(Art.Draw(Weather.Icon(n.Code, n.Sun), 86), U.Col(new BubbleText(Weather.Deg(n.Temp), 42, "OnTeal"), U.Text(Weather.Say(n.Code), 14, "OnTeal"), U.Text(Lang.T("Sensación: ", "Feels like ") + Weather.Deg(n.Feels), 13, "OnTeal")).At(1).M(14, 0, 0, 0)), "Teal", "TealEdge", 22, new Thickness(14, 8, 14, 10), 6).M(0, 0, 2, 9));
                var wear = new WrapPanel(); foreach (var i in a.Items) { var nm = U.Text(Art.Name(i), 12.5, "Ink"); nm.HorizontalAlignment = HorizontalAlignment.Center; wear.Children.Add(U.Col(Art.Draw(i, 62), nm).M(0, 0, 12, 4)); }
                var pips = U.Row(U.Text(Lang.T("Abrigo", "Warmth"), 13, "Soft").M(0, 0, 8, 0)); for (int i = 1; i <= 5; i++) pips.Children.Add(new Border { Width = 34, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 4, 0) }.Res(Border.BackgroundProperty, i <= a.Level ? "Accent" : "Well")); pips.ToolTip = a.Level + Lang.T(" de 5", " of 5");
                var what = Section(Lang.T("Qué ponerte: ", "What to wear: ") + char.ToLower(a.Title[0]) + a.Title.Substring(1), wear, pips.M(0, 4, 0, 0)); var box = (Panel)((Border)what.Children[what.Children.Count - 1]).Child; foreach (var l in a.Later) box.Children.Add(U.Wrap(l, 13.5, "Ink").M(0, 6, 0, 0)); col.Children.Add(what);
                var hs = new Grid(); var list = s.Hours.Where(h => h.T > n.T).Where((h, i) => i % 2 == 0).Take(6).ToList();
                for (int i = 0; i < list.Count; i++) { hs.ColumnDefinitions.Add(new ColumnDefinition()); var h = list[i]; var cell = U.Col(U.Text(h.T.Hour + ":00", 12.5, "Soft"), Art.Draw(Weather.Icon(h.Code, h.Sun), 34), U.Text(Weather.Deg(h.Temp), 14, "Ink", true), U.Text(h.Rain >= 15 ? Lang.Pct(h.Rain) : "", 12, "Soft")); foreach (FrameworkElement x in cell.Children) x.HorizontalAlignment = HorizontalAlignment.Center; hs.Children.Add(cell.At(i)); }
                col.Children.Add(Section(Lang.T("Próximas horas", "Next hours"), hs));
                var ds = new StackPanel(); foreach (var d in s.Days.Skip(1)) ds.Children.Add(U.Cols("* auto 58 auto").With(U.Text(Cap(d.Date.ToString("dddd", Es)), 14), Art.Draw(Weather.Icon(d.Code, true), 32).At(1), U.Text(d.Rain >= 15 ? Lang.Pct(d.Rain) : "", 12.5, "Soft").At(2).M(6, 0, 0, 0), U.Text(Weather.Deg(d.Min) + Lang.T(" a ", " to ") + Weather.Deg(d.Max), 14, "Ink", true).At(3)));
                col.Children.Add(Section(Lang.T("Próximos días", "Next days"), ds));
            }
            var q = new TextBox { MaxLength = 60 }; var res = new StackPanel(); var msg = U.Wrap("", 13, "Ink"); Button go = null;
            Action find = async () =>
            {
                if (q.Text.Trim() == "" || !go.IsEnabled) return; go.IsEnabled = false; res.Children.Clear(); msg.Text = Lang.T("Buscando...", "Searching...");
                try { var l = await Weather.Find(q.Text); msg.Text = l.Count == 0 ? Lang.T("No se encontró esa ciudad. Prueba con otro nombre.", "City not found. Try another name.") : Lang.T("Elige una:", "Choose one:"); foreach (var x in l) { var p = x; var b = U.TextBtn(p.Name, "Well", "CardEdge", "Ink", () => Sky.Choose(p), 38, 13); res.Children.Add(b.M(0, 5, 0, 0)); } }
                catch (Exception) { msg.Text = Lang.T("No se pudo buscar. Revisa tu internet y prueba de nuevo.", "Couldn't search. Check your internet and try again."); }
                go.IsEnabled = true;
            };
            go = U.TextBtn(Lang.T("Buscar", "Search"), "Yellow", "YellowEdge", "OnYellow", find, 42); q.KeyDown += (o, e) => { if (e.Key == Key.Enter) find(); };
            col.Children.Add(Section(D.S.City == "" ? Lang.T("Elegir ciudad", "Choose city") : Lang.T("Cambiar ciudad", "Change city"), U.Cols("* auto").With(U.Input(q, Lang.T("Ciudad", "City")), go.At(1).M(8, 0, 0, 0)), msg.M(0, 6, 0, 0), res, U.Wrap(Lang.T("Datos de Open-Meteo.com (CC BY 4.0). Recibe solo el nombre que buscas y la ubicación aproximada de la ciudad.", "Data from Open-Meteo.com (CC BY 4.0). It only receives the name you search and the city's approximate location."), 12).M(0, 8, 0, 0)));
            forecast.Children.Add(U.Scroll(col));
        }

        // ================= AJUSTES: PARTES Y ACTUALIZACIONES =================
        ContentControl modHost;
        FrameworkElement ModSection() { modHost = new ContentControl { Focusable = false }; FillPick(modHost, false); return Section(Lang.T("Secciones del panel", "Panel sections"), U.Wrap(Lang.T("Las flechas cambian el orden.", "Use the arrows to change the order."), 13).M(0, 0, 0, 4), modHost); }
        public Action<Release, Action<double>, Action<string>> InstallUpdate = (r, p, e) => { }; FrameworkElement upSection; Action checkNow = () => { };
        public void OpenUpdates() { OpenSettings(); Dispatcher.BeginInvoke(new Action(() => { settingsScroll.ScrollToEnd(); checkNow(); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        FrameworkElement UpdateSection()
        {
            var msg = U.Wrap(Lang.T("Versión ", "Version ") + Updater.Mine.ToString(3) + ".", 14, "Ink"); var notes = U.Wrap("", 13); notes.Visibility = Visibility.Collapsed; Release found = null; Button b = null; bool busy = false;
            Action<string> label = t => { ((TextBlock)b.Content).Text = t; b.Named(t); };
            Action act = async () =>
            {
                if (busy) return; busy = true; b.IsEnabled = false;
                if (found == null)
                {
                    msg.Text = Lang.T("Buscando...", "Searching...");
                    try
                    {
                        found = await Updater.Check(Updater.Mine);
                        if (found == null) msg.Text = Lang.T("Ya tienes la última versión: ", "You have the latest version: ") + Updater.Mine.ToString(3) + ".";
                        else { msg.Text = Lang.T("Hay una versión nueva: ", "New version available: ") + found.Name + "."; notes.Text = found.Notes.Replace("### ", "").Replace("\r", ""); notes.Visibility = Visibility.Visible; label(Lang.T("Instalar ", "Install ") + found.Name); U.Bump(b, 1.12); }
                    }
                    catch (InvalidOperationException x) { msg.Text = x.Message; }
                    catch (Exception) { msg.Text = Lang.T("La respuesta de GitHub no se pudo leer. Prueba más tarde.", "GitHub's response couldn't be read. Try again later."); }
                    busy = false; b.IsEnabled = true; return;
                }
                msg.Text = Lang.T("Descargando...", "Downloading...");
                InstallUpdate(found, p => msg.Text = p < 1 ? Lang.T("Descargando: ", "Downloading: ") + Lang.Pct(p * 100) : Lang.T("Instalando...", "Installing..."), err => { msg.Text = err; busy = false; b.IsEnabled = true; });
            };
            b = U.TextBtn(Lang.T("Buscar actualizaciones", "Check for updates"), "Yellow", "YellowEdge", "OnYellow", act, 42); checkNow = () => { if (found == null) act(); };
            return upSection = Section(Lang.T("Actualizaciones", "Updates"), msg, notes.M(0, 6, 0, 0), Left_(b.M(0, 9, 0, 0)), U.Wrap(Lang.T("Al instalar, la app se cierra y se vuelve a abrir. Tus datos se conservan.", "Installing closes and reopens the app. Your data is kept."), 12).M(0, 8, 0, 0));
        }
    }
}
