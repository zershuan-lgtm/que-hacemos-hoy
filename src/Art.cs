using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QueHacemosHoy
{
    /// Prendas y clima dibujados con una sola linea, en la tinta del panel. Caja de 64.
    static class Art
    {
        const string Cloud = "M18,46 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z", HighCloud = "M18,38 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z";
        // color|grosor (0 = relleno)|dibujo
        static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]> {
            { "camiseta", new[] { "#FFC52B|0|M22,10 L8,18 L13,31 L20,27 V54 H44 V27 L51,31 L56,18 L42,10 C40,18 24,18 22,10 Z", "#D99700|3|M23,11 C26,19 38,19 41,11" } },
            { "shorts", new[] { "#4E8DE8|0|M15,14 H49 L53,48 H36 L32,31 L28,48 H11 Z", "#2F66B8|4|M16,17 H48", "#FFFFFF|2.5|M32,20 V28" } },
            { "sueter", new[] { "#F2718C|0|M23,10 L11,17 L5,46 L15,49 L19,33 V55 H45 V33 L49,49 L59,46 L53,17 L41,10 C39,17 25,17 23,10 Z", "#FFE1EA|3.5|M20,36 H44 M20,43 H44", "#C24A66|3.5|M21,53 H43 M24,11 C27,18 37,18 40,11" } },
            { "chaqueta", new[] { "#3E77C9|0|M22,9 L10,16 L4,46 L15,49 L18,33 V55 H46 V33 L49,49 L60,46 L54,16 L42,9 L32,15 Z", "#234E92|3|M32,16 V54 M23,40 H28 M36,40 H41", "#FFC52B|3.5|M22,10 L32,18 L42,10", "#FFC52B|3|M32,24 V28" } },
            { "abrigo", new[] { "#B5713C|0|M22,6 L10,14 L5,45 L16,48 L18,34 L14,60 H50 L46,34 L48,48 L59,45 L54,14 L42,6 L32,13 Z", "#7E4820|3|M23,8 L32,26 L41,8 M32,26 V59", "#FFE3B8|5|M26,36 h.1 M26,45 h.1", "#7E4820|3|M37,44 H43" } },
            { "bufanda", new[] { "#C22053|0|M34,34 L48,32 L52,58 H39 Z", "#E8396F|13|M14,22 C20,36 44,36 50,22", "#FFE1EA|3|M22,27 L18,36 M32,29 V38 M42,27 L46,36 M41,50 L50,49" } },
            { "gorro", new[] { "#2CCBB4|0|M12,42 C9,12 55,12 52,42 Z", "#12907E|3|M24,21 V38 M32,19 V38 M40,21 V38", "#FFF4DC|9|M13,44 H51", "#FFC52B|0|M25,13 a7,7 0 1 0 14,0 a7,7 0 1 0 -14,0 Z" } },
            { "guantes", new[] { "#7B5BD6|0|M21,48 V37 C14,37 9,30 12,25 C15,21 20,24 23,28 V20 C23,7 46,7 46,22 V48 Z", "#5A3FB0|3|M31,14 V24 M38,15 V25", "#FFE1EA|8|M22,51 H45" } },
            { "paraguas", new[] { "#FFC52B|4|M32,30 V50 C32,59 43,59 43,51", "#7B5BD6|0|M6,34 C6,6 58,6 58,34 C53,28 46,28 41,34 C37,28 27,28 23,34 C18,28 11,28 6,34 Z", "#B7A3F2|2.5|M23,33 C24,24 28,17 32,14 C36,17 40,24 41,33" } },
            { "lentes", new[] { "#14284B|0|M7,25 H29 V32 C29,46 9,46 7,32 Z M35,25 H57 V32 C55,46 35,46 35,32 Z", "#14284B|4|M5,25 H59", "#2CCBB4|3|M12,31 L17,31 M40,31 L45,31" } },
            { "botas", new[] { "#2F9A63|0|M18,8 H38 V36 C48,37 56,42 56,52 H18 Z", "#1F6B44|5|M18,54 H56", "#BDF0D3|3|M19,14 H37" } },
            { "sol", new[] { "#FFB020|5|M32,5 V11 M32,53 V59 M5,32 H11 M53,32 H59 M13,13 L17,17 M47,47 L51,51 M13,51 L17,47 M47,17 L51,13", "#FFC52B|0|M17,32 a15,15 0 1 0 30,0 a15,15 0 1 0 -30,0 Z", "#FFE58F|4|M24,29 A9,9 0 0 1 31,23" } },
            { "luna", new[] { "#C9B8FF|0|M42,46 A21,21 0 1 1 30,9 A17,17 0 0 0 42,46 Z", "#FFC52B|4|M47,17 h.1 M53,29 h.1 M44,28 h.1" } },
            { "nube", new[] { "#A9BDD6|0|" + Cloud, "#DCE7F3|4|M17,30 C20,26 26,28 27,24" } },
            { "parcial", new[] { "#FFB020|4.5|M42,4 V8 M58,20 H62 M54,8 L57,5 M26,8 L29,11", "#FFC52B|0|M29,20 a13,13 0 1 0 26,0 a13,13 0 1 0 -26,0 Z", "#C4D3E6|0|M18,54 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z" } },
            { "parcialnoche", new[] { "#C9B8FF|0|M56,25 A14,14 0 1 1 45,4 A11,11 0 0 0 56,25 Z", "#9FB2CC|0|M18,54 a11,11 0 0 1 0,-22 a15,15 0 0 1 28,-3 a12.5,12.5 0 0 1 1,25 Z" } },
            { "lluvia", new[] { "#8FA8C6|0|" + HighCloud, "#3E8DF0|5|M20,45 L17,54 M33,45 L30,54 M46,45 L43,54" } },
            { "tormenta", new[] { "#7487A6|0|" + HighCloud, "#FFC52B|0|M34,34 L22,49 H30 L26,61 L42,44 H33 L39,34 Z" } },
            { "nieve", new[] { "#A9BDD6|0|" + HighCloud, "#5FB4F5|6|M19,46 h.1 M32,46 h.1 M45,46 h.1 M25,55 h.1 M39,55 h.1" } },
            { "niebla", new[] { "#A9BDD6|0|" + HighCloud, "#8FA8C6|5|M14,47 H50 M22,56 H44" } } };
        public static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]> { { "camiseta", new[] { "Camiseta", "T-shirt" } }, { "shorts", new[] { "Shorts", "Shorts" } }, { "sueter", new[] { "Suéter", "Sweater" } }, { "chaqueta", new[] { "Chaqueta", "Jacket" } }, { "abrigo", new[] { "Abrigo", "Coat" } }, { "bufanda", new[] { "Bufanda", "Scarf" } }, { "gorro", new[] { "Gorro", "Hat" } }, { "guantes", new[] { "Guantes", "Gloves" } }, { "paraguas", new[] { "Paraguas", "Umbrella" } }, { "lentes", new[] { "Lentes", "Sunglasses" } }, { "botas", new[] { "Botas", "Boots" } } };
        public static string Name(string id) { return Names[id][Lang.En ? 1 : 0]; }

        static readonly Dictionary<string, Geometry[]> lines = new Dictionary<string, Geometry[]>();
        /// De cada dibujo: contornos y detalles. Lo que esta detras se recorta y lo grueso se vuelve contorno.
        static Geometry[] Lines(string name)
        {
            Geometry[] g; if (lines.TryGetValue(name, out g)) return g; var shape = new List<Geometry>(); var fine = new GeometryGroup();
            foreach (var s in D[name])
            {
                var q = s.Split('|'); double w = double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture); var x = Geometry.Parse(q[2]);
                if (w > 0 && w < 8) { fine.Children.Add(x); continue; }
                if (w > 0) x = x.GetWidenedPathGeometry(new Pen(Brushes.Black, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }).GetOutlinedPathGeometry();
                for (int i = 0; i < shape.Count; i++) shape[i] = Geometry.Combine(shape[i], x, GeometryCombineMode.Exclude, null); shape.Add(x);
            }
            var all = new GeometryGroup(); foreach (var x in shape) all.Children.Add(x); all.Freeze(); fine.Freeze(); return lines[name] = new Geometry[] { all, fine };
        }
        public static FrameworkElement Draw(string name, double size)
        {
            var g = Lines(name); double w = Math.Max(2.2, 1.5 * 64 / size); var all = new Canvas { Width = 64, Height = 64 }; foreach (var x in g) all.Children.Add(new Path { Data = x, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }.Res(Shape.StrokeProperty, "Ink"));
            if (Names.ContainsKey(name)) all.ToolTip = Name(name);
            return new Viewbox { Width = size, Height = size, Child = all, VerticalAlignment = VerticalAlignment.Center };
        }
    }
}
