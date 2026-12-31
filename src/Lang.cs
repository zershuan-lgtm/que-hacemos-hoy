using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace QueHacemosHoy
{
    /// Idioma de la interfaz. Cada texto se escribe una vez, con sus dos versiones juntas: asi no puede faltar una traduccion.
    static class Lang
    {
        public static readonly string[] Ids = { "es", "en" }, Names = { "Español", "English" };
        public static bool En { get; private set; }
        public static CultureInfo Culture { get; private set; }
        static Lang() { Culture = new CultureInfo("es-ES"); }

        /// "" sigue el idioma de Windows; los que no son español ven inglés.
        public static void Set(string id) { En = id == "" ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es" : id == "en"; Culture = new CultureInfo(En ? "en-US" : "es-ES"); }
        public static string Now { get { return En ? "en" : "es"; } }
        /// Antes de abrir los datos: hace falta para los mensajes del arranque.
        public static void Peek(string dir)
        {
            var id = ""; try { var f = Path.Combine(dir, "datos.json"); if (File.Exists(f)) { var m = Regex.Match(File.ReadAllText(f), "\"Lang\":\"(\\w*)\""); id = m.Success ? m.Groups[1].Value : "es"; } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Set(id);
        }

        public static string T(string es, string en) { return En ? en : es; }
        /// Cantidad con su palabra: "1 día", "3 días".
        public static string N(int n, string es1, string es, string en1, string en) { return n + " " + (En ? n == 1 ? en1 : en : n == 1 ? es1 : es); }
        public static string Pct(double n) { return Math.Round(n) + (En ? "%" : " %"); }

        // ---------- Fechas ----------
        /// "29 dic" o "Dec 29"
        public static string Short(DateTime d) { return d.ToString(En ? "MMM d" : "d MMM", Culture).Replace(".", ""); }
        /// "lunes 5" o "Mon, Jan 5"
        public static string Day(DateTime d) { return d.ToString(En ? "ddd, MMM d" : "dddd d", Culture); }
        public static string LongDay(DateTime d) { return d.ToString(En ? "dddd, MMMM d" : "dddd d 'de' MMMM", Culture); }
        public static string Date(DateTime d) { return d.ToString(En ? "MMMM d" : "d 'de' MMMM", Culture); }
        /// De lunes a domingo, para elegir dias.
        public static string[] Week { get { return En ? new[] { "M", "T", "W", "T", "F", "S", "S" } : new[] { "L", "M", "X", "J", "V", "S", "D" }; } }
        public static string Letter(DayOfWeek d) { return (En ? "SMTWTFS" : "DLMXJVS").Substring((int)d, 1); }

        // ---------- Valores guardados ----------
        // Lo que se guarda en datos.json no cambia con el idioma; solo cambia como se muestra.
        static readonly Dictionary<string, string[]> Shown = new Dictionary<string, string[]> {
            { "Bosque", new[] { "Bosque", "Forest" } }, { "Lavanda", new[] { "Lavanda", "Lavender" } }, { "Papel", new[] { "Papel", "Paper" } }, { "Propio", new[] { "Propio", "Custom" } },
            { "Inflada", new[] { "Inflada", "Puffy" } }, { "Minimalista", new[] { "Minimalista", "Minimal" } }, { "Fina", new[] { "Fina", "Thin" } }, { "Técnica", new[] { "Técnica", "Technical" } }, { "A mano", new[] { "A mano", "Handwritten" } },
            { "Juguete", new[] { "Juguete", "Toy" } }, { "Suave", new[] { "Suave", "Soft" } }, { "Recta", new[] { "Recta", "Square" } },
            { "Arpa", new[] { "Arpa", "Harp" } }, { "Vibráfono", new[] { "Vibráfono", "Vibraphone" } }, { "Campanas de mano", new[] { "Campanas de mano", "Handbells" } },
            { "Ctrl + Alt + Espacio", new[] { "Ctrl + Alt + Espacio", "Ctrl + Alt + Space" } }, { "Ctrl + Shift + Espacio", new[] { "Ctrl + Shift + Espacio", "Ctrl + Shift + Space" } }, { "Apagado", new[] { "Ninguno", "None" } } };
        public static string Show(string id) { string[] v; return Shown.TryGetValue(id, out v) ? v[En ? 1 : 0] : id; }
        public static IEnumerable<string> Show(IEnumerable<string> ids) { return ids.Select(Show); }
    }
}
