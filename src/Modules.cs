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
        public static readonly string[] Ids = { "reloj", "clima", "agenda", "pomodoro", "tareas" };
        static readonly string[] Names = { "Reloj", "Clima y abrigo", "Lo que se viene", "Pomodoro", "Para hoy" };
        public static string Name(string id) { return Names[Array.IndexOf(Ids, id)]; }
        /// Orden completo, prendidos o no; lo desconocido se descarta y lo nuevo va al final.
        public static List<string> Order(Settings s) { return s.ModOrder.Concat(Ids).Where(Ids.Contains).Distinct().ToList(); }
        public static List<string> On(Settings s) { return Order(s).Where(s.Modules.Contains).ToList(); }
        public static void Move(Settings s, string id, int by)
        {
            var o = Order(s); int i = o.IndexOf(id), j = i + by; if (i < 0 || j < 0 || j >= o.Count) return;
            o.RemoveAt(i); o.Insert(j, id); s.ModOrder = o;
        }
    }

    partial class WidgetWindow
    {
        readonly Dictionary<string, FrameworkElement> parts = new Dictionary<string, FrameworkElement>(); FrameworkElement todoTop, todoList; string modKey = "?"; readonly Grid forecast = new Grid();
        public Weather Sky { get { return brain.Sky; } }

        /// Acomoda las partes prendidas. Reloj y clima, si van seguidos, comparten renglon.
        void LayoutToday()
        {
            var on = Mods.On(D.S); var key = string.Join(",", on); if (key == modKey) return; modKey = key;
            today.Children.Clear(); today.RowDefinitions.Clear(); int row = 0; bool first = true;
            Action<UIElement, bool> add = (e, star) => { today.RowDefinitions.Add(new RowDefinition { Height = star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }); today.Children.Add(e.At(0, row++)); };
            foreach (var p in parts.Values.Concat(new[] { todoTop, todoList, undoHost })) { var g = p.Parent as Panel; if (g != null) g.Children.Remove(p); }
            for (int i = 0; i < on.Count; i++)
            {
                double gap = first ? 0 : 9; first = false;
                if (on[i] == "tareas") { add(todoTop.M(0, Math.Max(0, gap - 2), 0, 0), false); add(todoList, true); add(undoHost, false); continue; }
                bool pair = i + 1 < on.Count && (on[i] == "reloj" && on[i + 1] == "clima" || on[i] == "clima" && on[i + 1] == "reloj");
                if (on[i] == "reloj" || on[i] == "clima") { half = pair; clockKey = skyKey = ""; }
                if (pair) { add(U.Cols("* 9 *").With(parts[on[i]].At(0), parts[on[i + 1]].At(2)).M(0, gap, 0, 0), false); i++; }
                else add(parts[on[i]].At(0).M(0, gap, 0, 0), false);
            }
            if (!on.Contains("tareas")) add(on.Count > 0 ? (UIElement)new Border() : U.Wrap("Apagaste todas las partes. Puedes prenderlas desde Ajustes.", 14, "Ink").M(4, 8, 4, 0), true);
        }
        bool half; string clockKey = "", skyKey = ""; Grid clockHost = new Grid(), skyHost = new Grid();

        // ================= RELOJ =================
        /// Donde estas parado en tu dia: momento, dibujo, frase y cuanto llevas (0 a 1).
        public static string DayContext(DateTime now, int from, int to, out string part, out string art, out double done)
        {
            int h = now.Hour; part = h < 5 ? "Madrugada" : h < 12 ? "Mañana" : h < 14 ? "Mediodía" : h < 20 ? "Tarde" : "Noche"; art = h < 6 || h >= 20 ? "luna" : h < 8 || h >= 18 ? "parcial" : "sol";
            double m = now.TimeOfDay.TotalMinutes, left = to * 60 - m; done = Math.Max(0, Math.Min(1, (m - from * 60) / Math.Max(1, (to - from) * 60)));
            if (h < 5) { done = 1; return "Hora de dormir"; }
            if (m < from * 60) return "Tu día empieza en " + Brain.Ago(from * 60 - m);
            return left <= 0 ? "Hora de descansar" : left <= 60 ? "Ve cerrando: " + Brain.Ago(left) : "Quedan " + Brain.Ago(left);
        }
        void TickClock(DateTime now)
        {
            var k = now.ToString("HH:mm") + half + D.S.DayFrom + "-" + D.S.DayTo; if (k == clockKey) return;
            string part, art; double done; var say = DayContext(now, D.S.DayFrom, D.S.DayTo, out part, out art, out done);
            var old = clockHost.Children.Count > 0 ? clockHost.Tag as BubbleText : null; bool keep = clockKey != "" && old != null; clockKey = k;
            var time = new BubbleText(keep ? old.Text : now.ToString("HH:mm"), half ? 32 : 38, "Ink"); time.Set(now.ToString("HH:mm"));
            var line = U.Text(half ? say : part + ". " + say + " para las " + D.S.DayTo % 24 + ".", 12.5, "Soft"); if (say.StartsWith("Quedan") == false && !half) line.Text = part + ". " + say + ".";
            double w = half ? 142 : 320; var bar = new Grid { Height = 6, Margin = new Thickness(0, 5, 0, 0) }.With(new Border { CornerRadius = new CornerRadius(3) }.Res(Border.BackgroundProperty, "Well"), new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(6, w * done) }.Res(Border.BackgroundProperty, "Pink"));
            clockHost.Children.Clear(); clockHost.Tag = time;
            clockHost.Children.Add(U.Block(U.Col(U.Cols("* auto").With(time, Art.Draw(art, half ? 36 : 44).At(1)), line, bar), "Card", "CardEdge", 20, new Thickness(12, 7, 12, 9), 5));
            clockHost.ToolTip = part + ". " + say + ". Tu día va de " + D.S.DayFrom + " a " + D.S.DayTo % 24 + ", y se cambia en Ajustes.";
        }

        // ================= CLIMA =================
        void TickSky()
        {
            var s = Sky; var k = half + "|" + D.S.City + "|" + s.Error + "|" + (s.Ready ? s.LastSync.Value.Ticks : 0); if (k == skyKey) return; skyKey = k; skyHost.Children.Clear(); UIElement c;
            if (D.S.City == "") c = U.Cols("auto *").With(Art.Draw("parcial", 40), U.Col(U.Text("Clima", 15, "Ink", true), U.Wrap("Elige tu ciudad", 12.5)).At(1).M(9, 0, 0, 0));
            else if (!s.Ready) c = U.Cols("auto *").With(Art.Draw("nube", 40), U.Wrap(s.Error != "" ? half ? "Sin datos por ahora" : s.Error : "Leyendo el clima...", 12.5).At(1).M(9, 0, 0, 0));
            else
            {
                var a = s.Advice(); var items = U.Row(); foreach (var i in a.Items.Take(half ? (a.Items.Contains("paraguas") ? 2 : 1) : 4)) items.Children.Add(Art.Draw(i, half ? (a.Items.Contains("paraguas") ? 30 : 38) : 46));
                var t = U.Row(Art.Draw(Weather.Icon(s.Now.Code, s.Now.Sun), half ? 34 : 46), new BubbleText(Weather.Deg(s.Now.Temp), half ? 23 : 32, "Ink").M(4, 4, 0, 0));
                var line = U.Text(half ? a.Title : a.Title + ". Se sienten " + Weather.Deg(s.Now.Feels) + ".", 12.5, "Soft"); var warn = a.Later.FirstOrDefault();
                c = U.Col(U.Cols("* auto").With(t, items.At(1)), line.M(0, 2, 0, 0)); if (!half && warn != null) ((Panel)c).Children.Add(U.Text(warn, 12.5, "Soft"));
            }
            var face = U.Block(c, "Card", "CardEdge", 20, new Thickness(11, 7, 11, 8), 5); var b = new Button { Content = face, Template = U.PlainT, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch }.Named(D.S.City == "" ? "Elegir ciudad" : "Ver el clima"); b.ToolTip = s.Ready ? D.S.City + ". " + Weather.Say(s.Now.Code) + ". Toca para ver más." : null;
            b.Click += (o, e) => Go(forecast); skyHost.Children.Add(b);
        }
        void OnSky() { skyKey = ""; TickSky(); if (page == forecast) FillForecast(); }

        void FillForecast()
        {
            forecast.Children.Clear(); var col = new StackPanel(); var s = Sky;
            col.Children.Add(U.Cols("auto *").M(0, 0, 0, 8).With(U.Btn(U.Icon("back", 18, "Ink"), "Card", "CardEdge", () => Go(today), 12, 36, 38).Named("Volver"), U.Text(D.S.City == "" ? "El clima de tu ciudad" : D.S.City, 15, "Ink", true).At(1).M(10, 0, 0, 0)));
            if (D.S.City != "" && !s.Ready) col.Children.Add(U.Wrap(s.Error != "" ? s.Error : "Leyendo el clima...", 14, "Ink").M(4, 4, 4, 10));
            if (s.Ready)
            {
                var a = s.Advice(); var n = s.Now;
                col.Children.Add(U.Block(U.Cols("auto *").With(Art.Draw(Weather.Icon(n.Code, n.Sun), 86), U.Col(new BubbleText(Weather.Deg(n.Temp), 42, "OnTeal"), U.Text(Weather.Say(n.Code) + ". Se sienten " + Weather.Deg(n.Feels) + ".", 14, "OnTeal")).At(1).M(14, 0, 0, 0)), "Teal", "TealEdge", 22, new Thickness(14, 8, 14, 10), 6).M(0, 0, 2, 9));
                var wear = new WrapPanel(); foreach (var i in a.Items) { var nm = U.Text(Art.Names[i], 12.5, "Ink"); nm.HorizontalAlignment = HorizontalAlignment.Center; wear.Children.Add(U.Col(Art.Draw(i, 62), nm).M(0, 0, 12, 4)); }
                var pips = U.Row(U.Text("Abrigo", 13, "Soft").M(0, 0, 8, 0)); for (int i = 1; i <= 5; i++) pips.Children.Add(new Border { Width = 34, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 4, 0) }.Res(Border.BackgroundProperty, i <= a.Level ? "Pink" : "Well")); pips.ToolTip = a.Level + " de 5";
                var what = Section("Qué ponerte: " + char.ToLower(a.Title[0]) + a.Title.Substring(1), wear, pips.M(0, 4, 0, 0)); var box = (Panel)((Border)what.Children[what.Children.Count - 1]).Child; foreach (var l in a.Later) box.Children.Add(U.Wrap(l, 13.5, "Ink").M(0, 6, 0, 0)); col.Children.Add(what);
                var hs = new Grid(); var list = s.Hours.Where(h => h.T > n.T).Where((h, i) => i % 2 == 0).Take(6).ToList();
                for (int i = 0; i < list.Count; i++) { hs.ColumnDefinitions.Add(new ColumnDefinition()); var h = list[i]; var cell = U.Col(U.Text(h.T.Hour + " h", 12.5, "Soft"), Art.Draw(Weather.Icon(h.Code, h.Sun), 34), U.Text(Weather.Deg(h.Temp), 14, "Ink", true), U.Text(h.Rain >= 15 ? Math.Round(h.Rain) + " %" : "", 12, "Soft")); foreach (FrameworkElement x in cell.Children) x.HorizontalAlignment = HorizontalAlignment.Center; hs.Children.Add(cell.At(i)); }
                col.Children.Add(Section("Próximas horas", hs));
                var ds = new StackPanel(); foreach (var d in s.Days.Skip(1)) ds.Children.Add(U.Cols("* auto 58 auto").With(U.Text(Cap(d.Date.ToString("dddd", Es)), 14), Art.Draw(Weather.Icon(d.Code, true), 32).At(1), U.Text(d.Rain >= 15 ? Math.Round(d.Rain) + " %" : "", 12.5, "Soft").At(2).M(6, 0, 0, 0), U.Text(Weather.Deg(d.Min) + " a " + Weather.Deg(d.Max), 14, "Ink", true).At(3)));
                col.Children.Add(Section("Próximos días", ds));
            }
            var q = new TextBox { MaxLength = 60 }; var res = new StackPanel(); var msg = U.Wrap("", 13, "Ink"); Button go = null;
            Action find = async () =>
            {
                if (q.Text.Trim() == "" || !go.IsEnabled) return; go.IsEnabled = false; res.Children.Clear(); msg.Text = "Buscando...";
                try { var l = await Weather.Find(q.Text); msg.Text = l.Count == 0 ? "No encontré esa ciudad. Prueba con otro nombre." : "¿Cuál es?"; foreach (var x in l) { var p = x; var b = U.TextBtn(p.Name, "Well", "CardEdge", "Ink", () => Sky.Choose(p), 38, 13); res.Children.Add(b.M(0, 5, 0, 0)); } }
                catch (Exception) { msg.Text = "No pude buscar. Revisa tu internet y prueba de nuevo."; }
                go.IsEnabled = true;
            };
            go = U.TextBtn("Buscar", "Yellow", "YellowEdge", "OnYellow", find, 42); q.KeyDown += (o, e) => { if (e.Key == Key.Enter) find(); };
            col.Children.Add(Section(D.S.City == "" ? "¿En qué ciudad estás?" : "Cambiar de ciudad", U.Cols("* auto").With(U.Input(q, "Escribe tu ciudad"), go.At(1).M(8, 0, 0, 0)), msg.M(0, 6, 0, 0), res, U.Wrap("Datos de Open-Meteo.com (CC BY 4.0). Solo recibe el nombre que buscas y la ubicación aproximada de la ciudad.", 12).M(0, 8, 0, 0)));
            forecast.Children.Add(U.Scroll(col));
        }

        // ================= AJUSTES: PARTES Y ACTUALIZACIONES =================
        ContentControl modHost;
        FrameworkElement ModSection() { modHost = new ContentControl { Focusable = false }; FillMods(); return Section("Partes del panel", U.Wrap("Prende las que uses y ordénalas con las flechas.", 13).M(0, 0, 0, 4), modHost); }
        void FillMods(string moved = null)
        {
            var c = new StackPanel(); var o = Mods.Order(D.S);
            foreach (var x in o)
            {
                var id = x; int i = o.IndexOf(id); Action<int> go = by => { Mods.Move(D.S, id, by); brain.Save(); FillMods(id); };
                var up = U.Btn(U.Icon("up", 15, "Ink", 3.5), "Well", "CardEdge", () => go(-1), 10, 32, 32).Named("Subir " + Mods.Name(id)); var dn = U.Btn(U.Icon("down", 15, "Ink", 3.5), "Well", "CardEdge", () => go(1), 10, 32, 32).Named("Bajar " + Mods.Name(id)); up.IsEnabled = i > 0; dn.IsEnabled = i < o.Count - 1;
                var r = U.Cols("auto auto *").With(up, dn.At(1).M(5, 0, 10, 0), ((FrameworkElement)U.Toggle(Mods.Name(id), "", D.S.Modules.Contains(id), v => { D.S.Modules.Remove(id); if (v) D.S.Modules.Add(id); brain.Save(); })).At(2)); c.Children.Add(r); if (id == moved) U.PopIn(r, 0, .9);
            }
            modHost.Content = c;
        }

        public Action<Release, Action<double>, Action<string>> InstallUpdate = (r, p, e) => { }; FrameworkElement upSection; Action checkNow = () => { };
        public void OpenUpdates() { OpenSettings(); Dispatcher.BeginInvoke(new Action(() => { settingsScroll.ScrollToEnd(); checkNow(); }), System.Windows.Threading.DispatcherPriority.Loaded); }
        FrameworkElement UpdateSection()
        {
            var msg = U.Wrap("Tienes la versión " + Updater.Mine.ToString(3) + ".", 14, "Ink"); var notes = U.Wrap("", 13); notes.Visibility = Visibility.Collapsed; Release found = null; Button b = null; bool busy = false;
            Action<string> label = t => { ((TextBlock)b.Content).Text = t; b.Named(t); };
            Action act = async () =>
            {
                if (busy) return; busy = true; b.IsEnabled = false;
                if (found == null)
                {
                    msg.Text = "Buscando...";
                    try
                    {
                        found = await Updater.Check(Updater.Mine);
                        if (found == null) msg.Text = "Ya tienes la última versión (" + Updater.Mine.ToString(3) + ").";
                        else { msg.Text = "Hay una versión nueva: " + found.Name + "."; notes.Text = found.Notes.Replace("### ", "").Replace("\r", ""); notes.Visibility = Visibility.Visible; label("Instalar la " + found.Name); U.Bump(b, 1.12); }
                    }
                    catch (InvalidOperationException x) { msg.Text = x.Message; }
                    catch (Exception) { msg.Text = "No entendí la respuesta de GitHub. Prueba más tarde."; }
                    busy = false; b.IsEnabled = true; return;
                }
                msg.Text = "Descargando...";
                InstallUpdate(found, p => msg.Text = p < 1 ? "Descargando: " + Math.Round(p * 100) + " %" : "Instalando...", err => { msg.Text = err; busy = false; b.IsEnabled = true; });
            };
            b = U.TextBtn("Buscar actualizaciones", "Yellow", "YellowEdge", "OnYellow", act, 42); checkNow = () => { if (found == null) act(); };
            return upSection = Section("Actualizaciones", msg, notes.M(0, 6, 0, 0), Left_(b.M(0, 9, 0, 0)), U.Wrap("La app se cierra y vuelve a abrirse sola. Tus datos se conservan.", 12).M(0, 8, 0, 0));
        }
    }
}
