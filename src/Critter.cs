using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QueHacemosHoy
{
    enum Mood { Normal, Happy, Sleep, Alert }

    /// La mascota. Origen (0,0) = entre los pies. Un mismo cuerpo articulado; cada animal pone orejas, cola, cara y colores.
    /// Cada pieza tiene su copia blanca atras, como un sticker.
    class Critter
    {
        public static readonly string[] Kinds = { "gato", "perro", "conejo", "tortuga", "ajolote" };
        public static readonly string[] Names = { "Gato", "Perrito", "Conejo", "Tortuga", "Ajolote" };
        public readonly string Kind;
        public readonly Canvas Back = new Canvas(), Front = new Canvas(), Outline = new Canvas();
        // Lo que se mueve cuadro a cuadro
        public double Squash = 0, Tilt, HeadTilt, HeadY, Gill, GillSpread, Tail, LegL, LegR, ArmL, ArmR, Lift, LookX, LookY, Blink, EarFold, Flap; public int Face = 1;
        public Mood Mood; public bool Headphones, Shades, MouthOpen, Wings;

        readonly ScaleTransform rootS = new ScaleTransform(); readonly RotateTransform rootR = new RotateTransform(0, 0, -45); readonly TranslateTransform rootT = new TranslateTransform();
        readonly RotateTransform headR = new RotateTransform(0, 0, -50); readonly TranslateTransform headT = new TranslateTransform();
        class Ear { public RotateTransform R; public double Phase, Amp, Spread, Fold; }
        readonly List<Ear> ears = new List<Ear>(); readonly RotateTransform tail = new RotateTransform(), legL, legR, armL, armR, wingL = new RotateTransform(0, -22, -44), wingR = new RotateTransform(0, 22, -44);
        readonly TranslateTransform eyes = new TranslateTransform(); readonly ScaleTransform lid = new ScaleTransform(1, 1, 0, -78);
        readonly List<UIElement> openEyes = new List<UIElement>(), happyEyes = new List<UIElement>(), sleepEyes = new List<UIElement>(), phones = new List<UIElement>(), shades = new List<UIElement>(), wings = new List<UIElement>(), hat = new List<UIElement>();
        readonly Path smile, open, tongue;
        const string Ink = "#2A1F36";

        static Brush B(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        static string F(string f, params object[] a) { return string.Format(System.Globalization.CultureInfo.InvariantCulture, f, a); }
        static string Oval(double x, double y, double rx, double ry) { return F("M{0},{1} a{2},{3} 0 1 0 {4},0 a{2},{3} 0 1 0 -{4},0 Z", x - rx, y, rx, ry, rx * 2); }

        /// width > 0: es un trazo redondo en vez de un relleno.
        Path Add(Canvas layer, string data, string color, bool outline, bool head, double width, params Transform[] local)
        {
            var g = new TransformGroup(); foreach (var t in local) g.Children.Add(t);
            if (head) { g.Children.Add(headR); g.Children.Add(headT); }
            g.Children.Add(rootS); g.Children.Add(rootR); g.Children.Add(rootT);
            var geo = Geometry.Parse(data);
            if (outline) Outline.Children.Add(Round(new Path { Data = geo, Fill = width > 0 ? null : Brushes.White, Stroke = Brushes.White, StrokeThickness = width + 9, RenderTransform = g }));
            var p = Round(new Path { Data = geo, RenderTransform = g }); if (width > 0) { p.Stroke = B(color); p.StrokeThickness = width; } else p.Fill = B(color);
            layer.Children.Add(p); return p;
        }
        static Path Round(Path p) { p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; return p; }
        Path Fill(string d, string c, bool outline = false, params Transform[] t) { return Add(Front, d, c, outline, true, 0, t); }
        Path Line(string d, string c, double w, params Transform[] t) { return Add(Front, d, c, false, true, w, t); }

        /// Oreja (o branquia) en su lugar, girada, y espejada para el otro lado.
        void Ears(Canvas layer, double x, double y, double angle, double amp, double spread, double fold, double phase, params string[] parts)
        {
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                var r = new RotateTransform(); ears.Add(new Ear { R = r, Amp = amp, Spread = spread, Fold = fold, Phase = phase + (sx < 0 ? 0 : .5) });
                var place = new TransformGroup { Children = { new RotateTransform(angle), new ScaleTransform(sx, 1), new TranslateTransform(x * sx, y) } };
                foreach (var p in parts) { var q = p.Split('|'); Add(layer, q[1], q[0], q.Length > 2 && q[2] == "o", true, q.Length > 3 ? double.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture) : 0, r, place); }
            }
        }

        public Critter(string kind = "gato", string wear = "")
        {
            Kind = kind = Kinds.Contains(kind) ? kind : "gato";
            legL = new RotateTransform(0, -14, -15); legR = new RotateTransform(0, 14, -15); armL = new RotateTransform(0, -23, -46); armR = new RotateTransform(0, 23, -46);
            string skin, belly, limb, cheek, iris, shine;
            switch (kind)
            {
                case "perro": skin = "#F0BE82"; belly = "#FFF3E2"; limb = "#E2AA6A"; cheek = "#FF9C8A"; iris = "#9A5B2B"; shine = "#FAD9AE"; break;
                case "conejo": skin = "#F1DCD3"; belly = "#FFFAF6"; limb = "#E4C8BC"; cheek = "#FF9FB5"; iris = "#C2456F"; shine = "#FFF0EA"; break;
                case "tortuga": skin = "#9BD98C"; belly = "#FBE9B4"; limb = "#82C673"; cheek = "#FF9E86"; iris = "#2C7A4B"; shine = "#C3EDB7"; break;
                case "ajolote": skin = "#FFA9C6"; belly = "#FFE1EA"; limb = "#FF8DB3"; cheek = "#FF7DA6"; iris = "#7A2A5C"; shine = "#FFD3E1"; break;
                default: skin = "#A3ACBC"; belly = "#EEF1F6"; limb = "#8F99AB"; cheek = "#FF9DB0"; iris = "#3FA38A"; shine = "#C3CAD6"; break;
            }

            // Alitas: aparecen cuando vuela a buscarte (la tortuga y el ajolote nadan)
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                var mir = new TransformGroup { Children = { new ScaleTransform(1.35, 1.35, 20, -44), new ScaleTransform(sx, 1) } }; var w = sx < 0 ? wingL : wingR;
                int o = Outline.Children.Count;
                wings.Add(Add(Back, "M20,-44 C30,-74 54,-84 76,-78 C78,-70 74,-64 68,-62 C74,-60 72,-50 62,-50 C66,-46 60,-38 50,-40 C40,-34 26,-34 20,-44 Z", "#D9F1FF", true, false, 0, mir, w)); wings.Add(Outline.Children[o]);
                wings.Add(Add(Back, "M34,-52 C44,-62 54,-66 64,-68 M36,-47 C46,-52 52,-54 58,-55", "#A5D8F5", false, false, 3, mir, w));
            }

            // Cola
            if (kind == "gato")
            {
                tail.CenterX = 20; tail.CenterY = -16;
                Add(Back, "M18,-16 C44,-8 62,-18 60,-38 C58,-52 68,-60 76,-56", skin, true, false, 14, tail);
                Add(Back, "M52,-20 L58,-14 M54,-33 L65,-31 M57,-47 L67,-42", "#7B8597", false, false, 6, tail);
            }
            else if (kind == "perro") { tail.CenterX = 22; tail.CenterY = -22; Add(Back, "M20,-22 C38,-22 48,-34 44,-48", skin, true, false, 14, tail); Add(Back, "M46,-42 L44,-48", belly, false, false, 14, tail); }
            else if (kind == "conejo") { tail.CenterX = 24; tail.CenterY = -20; Add(Back, "M26,-20 a11,11 0 1 0 22,0 a11,11 0 1 0 -22,0 Z M34,-28 a8,8 0 1 0 16,0 a8,8 0 1 0 -16,0 Z", belly, true, false, 0, tail); }
            else if (kind == "tortuga")
            {
                tail.CenterX = 34; tail.CenterY = -10; Add(Back, "M34,-14 C44,-14 52,-10 56,-4 C48,-2 40,-4 34,-6 Z", skin, true, false, 0, tail);
                Add(Back, "M0,-76 C34,-76 52,-54 52,-32 C52,-12 30,-6 0,-6 C-30,-6 -52,-12 -52,-32 C-52,-54 -34,-76 0,-76 Z", "#C07A45", true, false, 0);
                Add(Back, "M-46,-42 L-34,-34 L-40,-16 M46,-42 L34,-34 L40,-16 M-34,-34 H-26 M34,-34 H26", "#8E5228", false, false, 4);
                Add(Back, "M-46,-20 C-48,-28 -48,-34 -44,-44", "#DDA06B", false, false, 4);
            }
            else
            {
                tail.CenterX = 12; tail.CenterY = -14;
                Add(Back, "M8,-28 C30,-40 44,-62 66,-60 C80,-58 78,-36 64,-22 C48,-6 24,-4 8,-8 Z", "#FF7FAB", true, false, 0, tail);
                Add(Back, "M8,-26 C26,-32 40,-46 58,-48 C68,-46 60,-30 50,-22 C38,-12 22,-8 8,-10 Z", skin, false, false, 0, tail);
            }

            // Orejas que van detras de la cabeza
            if (kind == "gato") Ears(Back, 35, -104, 16, 3, .5, 10, 0, skin + "|M-22,6 C-20,-14 -10,-32 0,-36 C10,-32 21,-12 22,8 Z|o", "#FFB3C1|M-12,4 C-11,-10 -5,-21 0,-24 C6,-20 12,-8 12,6 Z");
            if (kind == "conejo") Ears(Back, 21, -112, 10, 4, .8, 42, 0, skin + "|M-13,6 C-18,-20 -15,-62 0,-66 C15,-62 18,-20 13,6 Z|o", "#FFB9C8|M-6,4 C-9,-18 -8,-48 0,-52 C8,-48 9,-18 6,4 Z");
            if (kind == "ajolote")
            {
                double[] a = { 34, 66, 98 }; double[,] at = { { 38, -108 }, { 50, -92 }, { 51, -72 } };
                for (int i = 0; i < 3; i++) Ears(Back, at[i, 0], at[i, 1], a[i], 7, i - 1, 0, -i * .7,
                    "#EE2D74|M-7,4 C-12,-4 -16,-6 -13,-12 C-17,-15 -16,-21 -11,-23 C-13,-29 -9,-34 -4,-33 C-3,-41 3,-41 4,-33 C9,-34 13,-29 11,-23 C16,-21 17,-15 13,-12 C16,-6 12,-4 7,4 Z|o", "#FF7FAB|M0,0 L0,-27 M0,-11 L-7,-15 M0,-11 L7,-15 M0,-20 L-6,-24 M0,-20 L6,-24|-|3.4");
            }

            // Patas, cuerpo, panza
            foreach (var L in new[] { legL, legR }) { double x = L == legL ? -14 : 14; Add(Front, F("M{0},-20 h18 v13 a9,8 0 0 1 -18,0 Z", x - 9), limb, true, false, 0, L); if (kind == "gato") Add(Front, F("M{0},-9 h18 v2 a9,8 0 0 1 -18,0 Z", x - 9), belly, false, false, 0, L); }
            Add(Front, "M0,-62 C24,-62 31,-40 30,-26 C29,-9 16,-4 0,-4 C-16,-4 -29,-9 -30,-26 C-31,-40 -24,-62 0,-62 Z", skin, true, false, 0);
            Add(Front, Oval(0, -25, 18, 17), belly, false, false, 0);
            if (kind == "tortuga") Add(Front, "M-15,-31 H15 M-17,-22 H17 M0,-38 V-10", "#E3C67D", false, false, 3);

            // Cabeza
            Fill("M0,-122 C36,-122 58,-106 58,-82 C58,-58 34,-46 0,-46 C-34,-46 -58,-58 -58,-82 C-58,-106 -36,-122 0,-122 Z", skin, true);
            if (kind != "gato") Line("M-26,-113 C-14,-118 4,-119 14,-117", shine, 5);
            if (kind == "gato") { Line("M0,-117 V-105 M-13,-115 L-11,-106 M13,-115 L11,-106", "#737D90", 5.5); Line("M-54,-90 h7 M-55,-80 h6 M54,-90 h-7 M55,-80 h-6", "#737D90", 4.5); Fill(Oval(0, -61, 19, 12), belly); }
            if (kind == "perro") { Fill("M14,-100 C26,-108 46,-102 47,-84 C46,-68 32,-62 20,-68 C10,-76 8,-92 14,-100 Z", "#C98A52"); Fill(Oval(0, -61, 22, 13), belly); }
            if (kind == "conejo") Fill("M-14,-62 a7,6 0 1 0 14,0 a7,6 0 1 0 14,0 a14,10 0 0 0 -28,0 Z", belly);
            if (kind == "ajolote") Line("M-8,-108 h.1 M3,-111 h.1 M13,-107 h.1", "#FF86AE", 4);
            if (kind == "tortuga") Line("M-20,-108 h.1 M-10,-112 h.1 M22,-106 h.1", "#7CBF6D", 6);
            Fill(Oval(-42, -65, 9, 5.5), cheek); Fill(Oval(42, -65, 9, 5.5), cheek);
            if (kind == "gato" || kind == "conejo") Line("M-46,-73 L-62,-77 M-46,-66 L-62,-64 M46,-73 L62,-77 M46,-66 L62,-64", kind == "gato" ? "#E8ECF3" : "#CDB0A6", 2);
            // Las orejas del perrito cuelgan por delante
            if (kind == "perro") Ears(Front, 43, -110, 0, 4, 1.4, 6, 0, "#A9683A|M-10,-6 C4,-14 22,-4 26,18 C29,36 22,48 12,46 C0,44 -6,26 -10,-6 Z|o", "#BE7C4B|M4,2 C12,8 17,18 17,30|-|4");

            // Ojos grandes, con brillo
            foreach (var x in new[] { -29.0, 29.0 })
            {
                openEyes.Add(Fill(Oval(x, -80, 9.5, 11.5), Ink, false, lid, eyes));
                openEyes.Add(Fill(F("M{0},-76 a7,7 0 0 0 14,0 a9,6 0 0 0 -14,0 Z", x - 7), iris, false, lid, eyes));
                openEyes.Add(Fill(Oval(x - 3, -85, 3.7, 4.2), "#FFFFFF", false, lid, eyes)); openEyes.Add(Fill(Oval(x + 4, -75.5, 1.9, 2.1), "#FFFFFF", false, lid, eyes));
                happyEyes.Add(Line(F("M{0},-76 q9.5,-14 19,0", x - 9.5), Ink, 5)); sleepEyes.Add(Line(F("M{0},-80 q8,8 16,0", x - 8), Ink, 4.5));
            }
            // Nariz y boca
            if (kind == "perro") { Fill("M-8,-72 C-8,-77 8,-77 8,-72 C8,-67 3,-64 0,-64 C-3,-64 -8,-67 -8,-72 Z", Ink); Line("M-3,-73.5 h3", "#8A7E96", 2.4); }
            else if (kind == "gato" || kind == "conejo") Fill("M-5,-71 C-5,-74 5,-74 5,-71 C5,-68 2,-66 0,-66 C-2,-66 -5,-68 -5,-71 Z", "#F2718C");
            double my = kind == "perro" ? 5.5 : kind == "gato" || kind == "conejo" ? 3 : 0; var down = new TranslateTransform(0, my);
            smile = Line("M-10,-68 q5,6 10,0 q5,6 10,0", Ink, 3.4, down);
            open = Fill("M-9,-68 h18 c0,10 -4,14 -9,14 c-5,0 -9,-4 -9,-14 Z", "#7A1B3D", false, down); open.Stroke = B(Ink); open.StrokeThickness = 2.6;
            tongue = Fill(kind == "perro" ? "M-6,-60 h12 v8 a6,6 0 0 1 -12,0 Z" : Oval(0, -58, 5, 3), "#FF7C9C", false, down);

            // Auriculares para el foco, lentes para el descanso
            phones.Add(Line("M-57,-86 C-56,-138 56,-138 57,-86", "#14284B", 7));
            phones.Add(Fill("M-66,-98 h13 a5,5 0 0 1 5,5 v22 a5,5 0 0 1 -5,5 h-13 a7,7 0 0 1 -7,-7 v-18 a7,7 0 0 1 7,-7 Z M53,-98 h13 a7,7 0 0 1 7,7 v18 a7,7 0 0 1 -7,7 h-13 a5,5 0 0 1 -5,-5 v-22 a5,5 0 0 1 5,-5 Z", "#FFCB2E"));
            shades.Add(Fill("M-49,-92 h40 v7 a18,16 0 0 1 -38,3 Z M9,-92 h40 l-2,10 a18,16 0 0 1 -38,-3 Z", "#14284B"));
            shades.Add(Line("M-52,-92 H52", "#14284B", 5)); shades.Add(Line("M-40,-86 l8,0 M18,-86 l8,0", "#2CCBB4", 4));
            Dress(wear, kind);
            // Brazos al final: sostienen el cartel por delante
            foreach (var r in new[] { armL, armR })
            {
                double x = r == armL ? -23 : 23; Add(Front, F("M{0},-48 a7.5,7.5 0 0 1 15,0 v23 a7.5,7.5 0 0 1 -15,0 Z", x - 7.5), limb, true, false, 0, r);
                if (kind == "gato") Add(Front, F("M{0},-31 h15 v6 a7.5,7.5 0 0 1 -15,0 Z", x - 7.5), belly, false, false, 0, r);
            }
        }

        /// Premios de nivel.
        void Dress(string wear, string kind)
        {
            Action<string, string, bool> h = (d, c, o) => { int n = Outline.Children.Count; hat.Add(Fill(d, c, o)); if (o) hat.Add(Outline.Children[n]); };
            Action<string, string, double> l = (d, c, w) => hat.Add(Line(d, c, w));
            switch (wear)
            {
                case "Moño": h("M30,-116 C20,-130 8,-128 10,-116 C8,-104 20,-102 30,-116 Z M30,-116 C40,-130 52,-128 50,-116 C52,-104 40,-102 30,-116 Z", "#E32B66", true); h(Oval(30, -116, 6, 6.5), "#B3134A", false); break;
                case "Flor":
                    for (int i = 0; i < 5; i++) { double a = i * Math.PI * .4 - Math.PI / 2; h(Oval(-34 + Math.Cos(a) * 9, -110 + Math.Sin(a) * 9, 7.5, 7.5), "#FFFFFF", true); }
                    for (int i = 0; i < 5; i++) { double a = i * Math.PI * .4 - Math.PI / 2; h(Oval(-34 + Math.Cos(a) * 9, -110 + Math.Sin(a) * 9, 6.4, 6.4), "#FF8FB6", false); }
                    h(Oval(-34, -110, 5.5, 5.5), "#FFCB2E", false); break;
                case "Bufanda":
                    Add(Front, "M12,-46 L20,-20 C24,-17 30,-19 32,-23 L25,-46 Z", "#C22053", true, false, 0); Add(Front, "M-32,-47 C-14,-38 14,-38 32,-47", "#E8396F", true, false, 13);
                    Add(Front, "M-18,-46 l2,8 M0,-44 v8 M18,-46 l-2,8 M19,-29 l9,-2", "#FFE1EA", false, false, 3); break;
                case "Gorrito": h("M-31,-113 C-26,-146 26,-146 31,-113 C12,-121 -12,-121 -31,-113 Z", "#2CCBB4", true); l("M-30,-114 C-12,-122 12,-122 30,-114", "#FFFFFF", 9); h(Oval(0, -141, 9, 9), "#FFCB2E", true); break;
                case "Estrella": l("M-40,-108 C-26,-124 26,-124 40,-108", "#7B5BD6", 5); l("M0,-120 V-132", "#7B5BD6", 4); h("M0,-158 L5,-147 L17,-146 L8,-138 L11,-126 L0,-132 L-11,-126 L-8,-138 L-17,-146 L-5,-147 Z", "#FFCB2E", true); break;
                case "Corona": h("M-25,-116 L-30,-142 L-14,-130 L0,-149 L14,-130 L30,-142 L25,-116 C10,-121 -10,-121 -25,-116 Z", "#FFC52B", true); h(Oval(0, -127, 4.5, 5), "#E32B66", false); h(Oval(-16, -124, 3, 3.4), "#2CCBB4", false); h(Oval(16, -124, 3, 3.4), "#2CCBB4", false); break;
            }
        }

        static void Vis(List<UIElement> l, bool on) { var v = on ? Visibility.Visible : Visibility.Hidden; foreach (var e in l) if (e.Visibility != v) e.Visibility = v; }

        /// Vuelca los numeros a las piezas.
        public void Pose()
        {
            rootS.ScaleX = (1 + Squash) * Face; rootS.ScaleY = 1 - Squash; rootR.Angle = Tilt; rootT.Y = -Lift;
            headR.Angle = HeadTilt; headT.Y = HeadY;
            foreach (var e in ears) e.R.Angle = Math.Sin(Gill + e.Phase) * e.Amp + e.Spread * GillSpread + e.Fold * EarFold;
            tail.Angle = Tail * (Kind == "tortuga" ? .5 : 1); legL.Angle = LegL; legR.Angle = LegR; armL.Angle = ArmL; armR.Angle = ArmR;
            wingL.Angle = Math.Sin(Flap) * 24 - 16; wingR.Angle = -wingL.Angle;
            eyes.X = LookX * 4.5 * Face; eyes.Y = LookY * 3.5; lid.ScaleY = Math.Max(.08, 1 - Blink);
            bool h = Mood == Mood.Happy, z = Mood == Mood.Sleep;
            Vis(openEyes, !h && !z && !Shades); Vis(happyEyes, h && !Shades); Vis(sleepEyes, z && !Shades); Vis(phones, Headphones); Vis(shades, Shades); Vis(wings, Wings); Vis(hat, !Headphones);
            bool o = MouthOpen || h; smile.Visibility = o ? Visibility.Hidden : Visibility.Visible; open.Visibility = tongue.Visibility = o ? Visibility.Visible : Visibility.Hidden;
        }
    }
}
