using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace QueHacemosHoy
{
    /// Seis colores por modo; el resto (cantos, textos suaves, letras sobre color) se calcula para que siempre se lea.
    static class Theme
    {
        public static readonly string[] Roles = { "Water", "Card", "Ink", "Pink", "Yellow", "Teal" };
        public static string[] RoleNames { get { return new[] { Lang.T("Fondo", "Background"), Lang.T("Campos", "Fields"), Lang.T("Texto", "Text"), Lang.T("Principal", "Primary"), Lang.T("Destacado", "Highlight"), Lang.T("Agenda", "Calendar") }; } }
        public static readonly string[] Palettes = { "Trajinera", "Sakura", "Bosque", "Lavanda", "Papel", "Propio" };
        static readonly Dictionary<string, string> P = new Dictionary<string, string> {
            { "Trajinera", "C9EEF2 FFFFFF 14284B E32662 FFCB2E 2CCBB4|13233F 223A61 F2F8FF E32B66 FFC933 27BFA9" },
            { "Sakura",    "FFE1EA FFFFFF 4A2138 D6457F FFC2D4 B9A5F0|2B1626 45263C FFEFF5 C93E78 FFB3CB A18BE6" },
            { "Bosque",    "DDEBD6 FCFFF8 1F3A2C 2F7D55 F2C14E A8D08D|14241C 23392D EDF7EC 2F8258 E9B949 86B56C" },
            { "Lavanda",   "E6E2FA FFFFFF 2B2450 6B54D3 FFD66B 9BD3F5|1C1836 2E2852 F3F0FF 7A62E6 FFCF5C 7DBCE8" },
            { "Papel",     "F1F0EC FFFFFF 22252A 30343B E9E4D6 D9DDE1|17181A 26282B F1F1EE 4A4F57 D8D2C2 AEB6BE" } };

        public static Dictionary<string, string> Base(Settings s, bool dark)
        {
            var name = P.ContainsKey(s.Palette) ? s.Palette : "Trajinera"; var d = new Dictionary<string, string>();
            var v = P[name].Split('|')[dark ? 1 : 0].Split(' '); for (int i = 0; i < Roles.Length; i++) d[Roles[i]] = "#" + v[i];
            if (s.Palette == "Propio") foreach (var kv in dark ? s.Custom.Dark : s.Custom.Light) { Color c; if (d.ContainsKey(kv.Key) && TryHex(kv.Value, out c)) d[kv.Key] = Hex(c); }
            return d;
        }
        public static bool TryHex(string s, out Color c)
        {
            c = Colors.Black; s = (s ?? "").Trim().TrimStart('#'); int n;
            if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.AllowHexSpecifier, null, out n)) return false;
            c = Color.FromRgb((byte)(n >> 16), (byte)(n >> 8), (byte)n); return true;
        }
        public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        public static Color Blend(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
        static double Lum(Color c) { Func<byte, double> f = x => { double v = x / 255.0; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }; return .2126 * f(c.R) + .7152 * f(c.G) + .0722 * f(c.B); }
        public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
        /// Letra clara u oscura, la que mejor se lea encima. La oscura es la tinta de la misma paleta.
        static Color On(Color bg, Color night) { return Contrast(Colors.White, bg) >= 4 || Contrast(Colors.White, bg) > Contrast(night, bg) ? Colors.White : night; }

        public static Dictionary<string, Color> All(Settings s, bool dark)
        {
            var r = new Dictionary<string, Color>(); foreach (var kv in Base(s, dark)) { Color c; TryHex(kv.Value, out c); r[kv.Key] = c; }
            Color ink = r["Ink"], card = r["Card"], water = r["Water"], night; TryHex(Base(s, false)["Ink"], out night); if (Contrast(night, Colors.White) < 9) night = Blend(night, Colors.Black, .6);
            r["WaterEdge"] = Blend(water, dark ? Colors.Black : ink, dark ? .55 : .27); r["CardEdge"] = Blend(Blend(card, water, .6), dark ? Colors.Black : ink, dark ? .45 : .17);
            // Line separa, Sel marca lo elegido y Well es el fondo de una barra: los tres salen de la tinta
            r["Line"] = Blend(water, ink, .16); r["Well"] = Blend(water, ink, .13); r["Sel"] = Blend(water, ink, .15); r["Soft"] = Blend(ink, water, .19); r["Hint"] = Blend(ink, water, .27);
            foreach (var k in new[] { "Pink", "Yellow", "Teal" }) { r[k + "Edge"] = Blend(r[k], Colors.Black, .32); r["On" + k] = On(r[k], night); }
            // Act es la accion principal, Plan lo agendado y Now el momento actual. Siempre se distinguen del fondo
            var act = Contrast(r["Yellow"], water) >= 2.6 ? r["Yellow"] : Contrast(r["Pink"], water) >= 2.6 ? r["Pink"] : ink; while (Contrast(act, On(act, night)) < 4.5) act = Blend(act, Colors.Black, .04); r["Act"] = r["Accent"] = act; r["ActEdge"] = Blend(act, Colors.Black, .32); r["OnAct"] = On(act, night);
            r["Plan"] = Contrast(r["Teal"], water) >= 2.6 ? r["Teal"] : Contrast(r["TealEdge"], water) >= 2.6 ? r["TealEdge"] : Blend(r["TealEdge"], ink, .45);
            Color red; TryHex(dark ? "E8694A" : "C0412A", out red); r["Now"] = s.Palette == "Papel" ? red : Contrast(r["Pink"], water) >= 2.6 ? r["Pink"] : act;
            r["OnEdge"] = On(r["Plan"], night); r["White"] = Colors.White;
            return r;
        }
        public static void Apply(Settings s)
        {
            foreach (var kv in All(s, s.Dark)) { var b = new SolidColorBrush(kv.Value); b.Freeze(); Application.Current.Resources[kv.Key] = b; }
            // Forma: cuanto canto y cuanta curva
            Depth = s.Shape == "Juguete" ? 1 : 0; Round = s.Shape == "Recta" ? .3 : 1;
            U.WatchKeys(); Application.Current.Resources["BtnFace"] = new Thickness(0, 0, 0, 4 * Depth);
            var f = Fonts.ContainsKey(s.Font) ? Fonts[s.Font] : new[] { s.Font + ", Segoe UI", s.Font + ", Segoe UI", "700", "0" };
            U.Fat = new FontFamily(f[0]); U.Body = new FontFamily(f[1]); U.FatW = FontWeight.FromOpenTypeWeight(int.Parse(f[2])); U.Puff = f[3] == "1";
        }
        public static double Depth = 1, Round = 1;
        public static readonly string[] Shapes = { "Juguete", "Suave", "Recta" };
        // titulos, texto, grosor de titulos, letras infladas
        public static readonly Dictionary<string, string[]> Fonts = new Dictionary<string, string[]> {
            { "Inflada", new[] { "Segoe UI Black, Segoe UI", "Segoe UI Semibold, Segoe UI", "900", "1" } },
            { "Minimalista", new[] { "Segoe UI Semibold, Segoe UI", "Segoe UI", "600", "0" } },
            { "Fina", new[] { "Segoe UI Light, Segoe UI", "Segoe UI", "300", "0" } },
            { "Técnica", new[] { "Bahnschrift, Segoe UI", "Bahnschrift, Segoe UI", "600", "0" } },
            { "A mano", new[] { "Segoe Print, Segoe UI", "Segoe Print, Segoe UI", "700", "0" } } };
    }

    static class U
    {
        public static FontFamily Fat = new FontFamily("Segoe UI Black, Segoe UI"), Body = new FontFamily("Segoe UI Semibold, Segoe UI");
        public static FontWeight FatW = FontWeights.Black; public static bool Puff = true;

        public static T Res<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }
        public static T M<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        public static T At<T>(this T e, int col, int row = 0) where T : UIElement { Grid.SetColumn(e, col); Grid.SetRow(e, row); return e; }
        public static T Named<T>(this T e, string name) where T : FrameworkElement { System.Windows.Automation.AutomationProperties.SetName(e, name); return e; }
        public static T With<T>(this T p, params UIElement[] kids) where T : Panel { foreach (var k in kids) p.Children.Add(k); return p; }

        public static UIElement Pad(this UIElement e, double top) { var f = (FrameworkElement)e; f.Margin = new Thickness(f.Margin.Left, f.Margin.Top + top, f.Margin.Right, f.Margin.Bottom); return e; }
        public static T Wide<T>(this T e) where T : FrameworkElement { e.SetValue(Masonry.WideProperty, true); return e; }
        public static void Named_(this UIElement e, string name) { System.Windows.Automation.AutomationProperties.SetName(e, name); }

        public static TextBlock Text(string s, double size, string color = "Ink", bool fat = false)
        {
            return new TextBlock { Text = s, FontSize = size, FontFamily = fat ? Fat : Body, FontWeight = fat ? FatW : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center }.Res(TextBlock.ForegroundProperty, color);
        }
        public static TextBlock Wrap(string s, double size, string color = "Soft") { var t = Text(s, size, color); t.TextWrapping = TextWrapping.Wrap; return t; }
        public static StackPanel Row(params UIElement[] kids) { return new StackPanel { Orientation = Orientation.Horizontal }.With(kids); }
        public static StackPanel Col(params UIElement[] kids) { return new StackPanel().With(kids); }
        public static Grid Cols(string spec)
        {
            var g = new Grid(); var c = new GridLengthConverter();
            foreach (var s in spec.Split(' ')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = (GridLength)c.ConvertFromInvariantString(s) });
            return g;
        }

        /// Un bloque de contenido. Solo el fondo del panel ("Water") y el foco en marcha ("Pink") llevan relleno;
        /// el resto va sobre la misma superficie, con una linea arriba o, si edge es "", solo con aire.
        public static Grid Block(UIElement content, string color, string edge, double radius, Thickness pad, double depth = 5)
        {
            if (color != "Water" && color != "Pink")
            {
                var flat = new Border { Child = content, Padding = edge == "" ? new Thickness(0, pad.Top, 0, pad.Bottom) : new Thickness(0, 12, 0, 10) };
                if (edge != "") { flat.BorderThickness = new Thickness(0, 1, 0, 0); flat.Tag = "linea"; flat.Res(Border.BorderBrushProperty, "Line"); } return new Grid().With(flat);
            }
            radius *= Theme.Round; depth *= Theme.Depth;
            var back = new Border { CornerRadius = new CornerRadius(radius) }.Res(Border.BackgroundProperty, edge);
            var face = new Border { CornerRadius = new CornerRadius(radius), Padding = pad, Child = content, Margin = new Thickness(0, 0, 0, depth) }.Res(Border.BackgroundProperty, color);
            return depth > 0 ? new Grid().With(back, face) : new Grid().With(face);
        }
        /// La primera pieza de una pagina no necesita linea arriba.
        public static void Top(UIElement e, bool first)
        {
            var g = e as Grid; var b = g == null || g.Children.Count == 0 ? null : g.Children[0] as Border; if (b == null || b.Tag as string != "linea") return;
            if (first) b.BorderBrush = Brushes.Transparent; else b.Res(Border.BorderBrushProperty, "Line");
        }

        // ---------- Botones ----------
        const string X = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        static readonly ControlTemplate ButtonT = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate " + X + @" TargetType='ButtonBase'>
 <Grid Background='Transparent' RenderTransformOrigin='.5,.5'>
  <Grid.RenderTransform><ScaleTransform x:Name='S'/></Grid.RenderTransform>
  <Border Background='{TemplateBinding BorderBrush}' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}'/>
  <Border x:Name='F' Background='{TemplateBinding Background}' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Margin='{DynamicResource BtnFace}' Padding='{TemplateBinding Padding}'>
   <Border.RenderTransform><TranslateTransform x:Name='T'/></Border.RenderTransform>
   <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Border>
  <Border BorderBrush='{TemplateBinding Foreground}' BorderThickness='1' Opacity='.3' IsHitTestVisible='False' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Margin='{DynamicResource BtnFace}'/>
  <Border x:Name='H' Background='{DynamicResource Ink}' Opacity='0' IsHitTestVisible='False' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Margin='{DynamicResource BtnFace}'/>
  <Border x:Name='R' BorderThickness='2' BorderBrush='{DynamicResource Ink}' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Margin='-2' Opacity='0' IsHitTestVisible='False'/>
 </Grid>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'>
   <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='H' Storyboard.TargetProperty='Opacity' To='.1' Duration='0:0:.1'/></Storyboard></BeginStoryboard></Trigger.EnterActions>
   <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='H' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:.16'/></Storyboard></BeginStoryboard></Trigger.ExitActions>
  </Trigger>
  <Trigger Property='IsPressed' Value='True'>
   <Trigger.EnterActions><BeginStoryboard><Storyboard>
     <DoubleAnimation Storyboard.TargetName='T' Storyboard.TargetProperty='Y' To='1' Duration='0:0:.05'></DoubleAnimation>
     <DoubleAnimation Storyboard.TargetName='S' Storyboard.TargetProperty='ScaleX' To='.98' Duration='0:0:.05'></DoubleAnimation>
     <DoubleAnimation Storyboard.TargetName='S' Storyboard.TargetProperty='ScaleY' To='.98' Duration='0:0:.05'></DoubleAnimation>
   </Storyboard></BeginStoryboard></Trigger.EnterActions>
   <Trigger.ExitActions><BeginStoryboard><Storyboard>
     <DoubleAnimation Storyboard.TargetName='T' Storyboard.TargetProperty='Y' To='0' Duration='0:0:.16'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>
     <DoubleAnimation Storyboard.TargetName='S' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:.14'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>
     <DoubleAnimation Storyboard.TargetName='S' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:.14'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>
   </Storyboard></BeginStoryboard></Trigger.ExitActions>
  </Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='R' Property='Opacity' Value='{DynamicResource Ring}'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
        static readonly ControlTemplate BareT = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate " + X + @" TargetType='ButtonBase'><Grid Background='Transparent'><Border x:Name='H' Background='{DynamicResource Ink}' CornerRadius='5' Opacity='0'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
<Border x:Name='R' BorderThickness='2' BorderBrush='{DynamicResource Ink}' CornerRadius='5' Opacity='0' IsHitTestVisible='False'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='H' Storyboard.TargetProperty='Opacity' To='.09' Duration='0:0:.1'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='H' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:.16'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='R' Property='Opacity' Value='{DynamicResource Ring}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

        /// Pestanas: solo texto. El cursor las oscurece; el recuadro sale con el teclado y deja aire a los dos lados.
        public static readonly ControlTemplate TabT = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate " + X + @" TargetType='ButtonBase'><Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/><Border x:Name='R' BorderThickness='1.5' BorderBrush='{DynamicResource Ink}' CornerRadius='5' Margin='-2,1' Opacity='0' IsHitTestVisible='False'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='R' Property='Opacity' Value='{DynamicResource Ring}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        static bool hooked;
        /// El recuadro de foco es para quien se mueve con Tab o las flechas: un clic lo esconde.
        public static void WatchKeys()
        {
            if (hooked) return; hooked = true; Rings(false);
            InputManager.Current.PreProcessInput += (s, e) =>
            {
                var k = e.StagingItem.Input as KeyEventArgs; if (k != null && k.RoutedEvent == Keyboard.PreviewKeyDownEvent) { if (k.Key == Key.Tab || k.Key >= Key.Left && k.Key <= Key.Down) Rings(true); return; }
                var m = e.StagingItem.Input as MouseButtonEventArgs; if (m != null && m.RoutedEvent == Mouse.PreviewMouseDownEvent) Rings(false);
            };
        }
        public static void Rings(bool on) { double v = on ? 1 : 0; if (!Equals(Application.Current.Resources["Ring"], v)) Application.Current.Resources["Ring"] = v; }

        /// Sin adornos: el contenido ocupa todo (tarjetas que se tocan).
        public static readonly ControlTemplate PlainT = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate " + X + @" TargetType='ButtonBase'><Grid x:Name='G' Background='Transparent'><ContentPresenter/><Border x:Name='R' BorderThickness='2' BorderBrush='{DynamicResource Ink}' CornerRadius='6' Margin='-6,-4' Opacity='0' IsHitTestVisible='False'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='G' Property='Opacity' Value='.8'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='R' Property='Opacity' Value='{DynamicResource Ring}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        public static Button Btn(object content, string color, string edge, Action click, double radius = 14, double h = 40, double w = double.NaN, string line = "Ink")
        {
            var b = new Button { Content = content, Template = ButtonT, Tag = new CornerRadius(radius * Theme.Round), Height = h, Width = w, Cursor = Cursors.Hand,
                FocusVisualStyle = null, Padding = new Thickness(double.IsNaN(w) ? 14 : 0, 0, double.IsNaN(w) ? 14 : 0, 0), RenderTransformOrigin = new Point(.5, .5) };
            Paint(b, color, edge, line);
            if (click != null) b.Click += (s, e) => click();
            return b;
        }
        /// Con color, es la accion principal. Sin color ("Card"), solo un contorno fino de la misma tinta que su texto.
        public static void Paint(Button b, string color, string edge, string line = "Ink")
        {
            if (color == "Card") { b.Background = b.BorderBrush = Brushes.Transparent; if (line == "") b.Foreground = Brushes.Transparent; else b.Res(Button.ForegroundProperty, line); return; }
            b.Foreground = Brushes.Transparent; b.Res(Button.BackgroundProperty, color); if (Theme.Depth > 0) b.Res(Button.BorderBrushProperty, edge); else b.BorderBrush = Brushes.Transparent;
        }
        public static Button TextBtn(string t, string color, string edge, string ink, Action click, double h = 40, double size = 14)
        { return Btn(Text(t, size, ink), color, edge, click, 14, h, double.NaN, ink); }
        public static Button Bare(UIElement content, string name, Action click, double size = 28)
        {
            var b = new Button { Content = content, Template = BareT, Width = size, Height = size, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = name }.Named(name);
            if (click != null) b.Click += (s, e) => click();
            return b;
        }

        // ---------- Iconos (trazo redondo, caja de 24) ----------
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string> {
            { "play", "F1 M8,5 L19,12 L8,19 Z" }, { "pause", "M8.5,6 V18 M15.5,6 V18" }, { "skip", "F1 M5,6 L14,12 L5,18 Z M18.5,6 V18" },
            { "plus", "M12,5 V19 M5,12 H19" }, { "minus", "M5,12 H19" }, { "check", "M5,12.5 L10,17.5 L19,7" }, { "x", "M7,7 L17,17 M17,7 L7,17" },
            { "back", "M14.5,5 L7.5,12 L14.5,19" }, { "stop", "F1 M7,7 H17 V17 H7 Z" },
            { "moon", "F1 M19,14.5 A8,8 0 1 1 9.5,5 A6.5,6.5 0 0 0 19,14.5 Z" },
            { "sun", "F1 M12,8.2 A3.8,3.8 0 1 1 11.99,8.2 Z M12,2.5 V4 M12,20 V21.5 M2.5,12 H4 M20,12 H21.5 M5.3,5.3 L6.3,6.3 M17.7,17.7 L18.7,18.7 M5.3,18.7 L6.3,17.7 M17.7,6.3 L18.7,5.3" },
            { "flame", "F1 M12.5,2.5 C13,7 18.5,9 18.5,15 A6.5,6.5 0 0 1 5.5,15 C5.5,12 7,10.5 8,8.5 C9,10 9.5,10.5 10.5,11 C10,8 11,5 12.5,2.5 Z" },
            { "dice", "M5,5 H19 V19 H5 Z M9,9 h.1 M15,9 h.1 M12,12 h.1 M9,15 h.1 M15,15 h.1" }, { "pencil", "M5,19 L6,15 L16,5 L19,8 L9,18 Z" },
            { "shield", "F1 M12,3 L19,6 V11 C19,16 16,19 12,21 C8,19 5,16 5,11 V6 Z" },
            { "up", "M5,15 L12,8 L19,15" }, { "down", "M5,9 L12,16 L19,9" },
            { "tune", "M4,8 H20 M4,16 H20 M9,5.5 V10.5 M15,13.5 V18.5" },
            { "flag", "F1 M7,3.5 V21 M7,4.5 C11,2 13,7.5 18.5,4.5 V13 C13,16 11,10.5 7,13 Z" }, { "one", "M12,4 A8,8 0 1 1 11.99,4 Z M12,12 h.1" }, { "steps", "M5,7 h.1 M10,7 H19 M5,12 h.1 M10,12 H19 M5,17 h.1 M10,17 H19" },
            { "mini", "M10,4.5 V10 H4.5 M14,19.5 V14 H19.5 M10,10 L4,4 M14,14 L20,20" }, { "grow", "M14,4.5 H19.5 V10 M10,19.5 H4.5 V14 M19.5,4.5 L13.5,10.5 M4.5,19.5 L10.5,13.5" },
            { "sync", "M19,8 A8,8 0 1 0 20,13 M19.5,3.5 V8.5 H14.5" } };
        static readonly Dictionary<string, Geometry> shapes = new Dictionary<string, Geometry>();
        static Geometry Shape_(string name) { Geometry g; if (!shapes.TryGetValue(name, out g)) { g = Geometry.Parse(Icons[name]); g.Freeze(); shapes[name] = g; } return g; }
        public static Path Icon(string name, double size, string color, double weight = 3)
        {
            var g = Icons[name]; bool solid = g.StartsWith("F1");
            var p = new Path { Data = Shape_(name), Width = 24, Height = 24, StrokeThickness = solid ? Math.Min(weight, 2.6) : weight, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, LayoutTransform = new ScaleTransform(size / 24, size / 24) };
            p.Res(Shape.StrokeProperty, color); if (solid) p.Res(Shape.FillProperty, color);
            return p;
        }

        // ---------- Animaciones ----------
        public static bool Motion { get { return SystemParameters.ClientAreaAnimation; } }
        public static DoubleAnimation Anim(double from, double to, double ms, IEasingFunction ease, double delay = 0)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(delay) };
        }
        public static readonly IEasingFunction Soft = Ice(new CubicEase { EasingMode = EasingMode.EaseOut }), Back = Ice(new BackEase { Amplitude = .45, EasingMode = EasingMode.EaseOut });
        static EasingFunctionBase Ice(EasingFunctionBase e) { e.Freeze(); return e; }      // congelada se comparte y no cuesta

        /// Aparece creciendo apenas.
        public static void PopIn(UIElement e, double delay = 0, double from = .9)
        {
            if (!Motion) return; from = Math.Max(.86, from);
            var s = new ScaleTransform(from, from); e.RenderTransform = s; e.RenderTransformOrigin = new Point(.5, .5);
            var a = Anim(from, 1, 230, Back, delay); s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            e.BeginAnimation(UIElement.OpacityProperty, Anim(0, 1, 120, null, delay));
        }
        /// Latido en el lugar.
        public static void Bump(UIElement e, double k = 1.25)
        {
            if (!Motion) return; k = 1 + (k - 1) * .6;
            var s = new ScaleTransform(1, 1); e.RenderTransform = s; e.RenderTransformOrigin = new Point(.5, .5);
            var a = Anim(k, 1, 280, Back); s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        /// Entra desde un costado. Mientras viaja es una imagen: no se vuelve a dibujar en cada cuadro.
        public static void SlideIn(UIElement e, double dx, double dy)
        {
            if (!Motion) return; dx = Math.Max(-26, Math.Min(26, dx)); dy = Math.Max(-14, Math.Min(14, dy));
            var t = new TranslateTransform(); e.RenderTransform = t; var src = PresentationSource.FromVisual(e); var cache = new BitmapCache(src == null || src.CompositionTarget == null ? 1.5 : src.CompositionTarget.TransformToDevice.M11 * 1.25); e.CacheMode = cache;
            if (dx != 0) t.BeginAnimation(TranslateTransform.XProperty, Anim(dx, 0, 210, Soft)); if (dy != 0) t.BeginAnimation(TranslateTransform.YProperty, Anim(dy, 0, 210, Soft));
            var o = Anim(0, 1, 150, null); e.BeginAnimation(UIElement.OpacityProperty, o);
            var end = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) }; end.Tick += (s, a) => { end.Stop(); if (e.CacheMode == cache) e.CacheMode = null; }; end.Start();
        }
        /// Viene deslizandose desde donde estaba.
        public static void Glide(UIElement e, double dy)
        {
            var t = new TranslateTransform(); e.RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, Anim(dy, 0, 260, Soft));
        }

        // ---------- Controles chicos ----------
        public static UIElement Toggle(string label, string help, bool on, Action<bool> set)
        {
            var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7 * Theme.Round), HorizontalAlignment = HorizontalAlignment.Left }.Res(Border.BackgroundProperty, on ? "OnAct" : "Soft");
            var tt = new TranslateTransform(on ? 22 : 4, 0); knob.RenderTransform = tt;
            var track = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11 * Theme.Round), Child = knob }.Res(Border.BackgroundProperty, on ? "Accent" : "Well");
            var b = new ToggleButton { IsChecked = on, Template = BareT, Content = track, Cursor = Cursors.Hand, FocusVisualStyle = null, Height = 32, Width = 50 }.Named(label);
            b.Click += (s, e) =>
            {
                bool v = b.IsChecked == true;
                track.Res(Border.BackgroundProperty, v ? "Accent" : "Well"); knob.Res(Border.BackgroundProperty, v ? "OnAct" : "Soft");
                tt.BeginAnimation(TranslateTransform.XProperty, Anim(tt.X, v ? 22 : 4, Motion ? 170 : 0, Soft));
                set(v);
            };
            var text = Col(Text(label, 14)); if (help != "") text.Children.Add(Wrap(help, 12)); text.VerticalAlignment = VerticalAlignment.Center;
            return Cols("* auto").With(text, b.At(1)).M(0, 3, 0, 3);
        }
        public static UIElement Stepper(string label, string unit, Func<int> get, Action<int> set, int step, int min, int max)
        {
            var v = Text(get() + unit, 14); v.Width = 62; v.TextAlignment = TextAlignment.Center;
            Action<int> go = d => { set(Math.Max(min, Math.Min(max, get() + d))); v.Text = get() + unit; Bump(v); };
            return Cols("* auto").With(Text(label, 14), Row(
                Bare(Icon("minus", 15, "Ink", 2.4), Lang.T("Bajar ", "Decrease: ") + label, () => go(-step), 32).Named(Lang.T("Bajar ", "Decrease: ") + label), v,
                Bare(Icon("plus", 15, "Ink", 2.4), Lang.T("Subir ", "Increase: ") + label, () => go(step), 32).Named(Lang.T("Subir ", "Increase: ") + label)).At(1)).M(0, 3, 0, 3);
        }
        public static WrapPanel Chips(IEnumerable<string> names, Func<int, bool> on, Action<int> click)
        {
            var w = new WrapPanel(); var all = names.ToList(); var btns = new List<Button>();
            Action paint = () => { for (int i = 0; i < btns.Count; i++) { Paint(btns[i], on(i) ? "Sel" : "Card", "Line", ""); if (on(i)) btns[i].Res(Button.ForegroundProperty, "Ink");
                ((TextBlock)btns[i].Content).Res(TextBlock.ForegroundProperty, on(i) ? "Ink" : "Soft"); btns[i].Named(all[i] + (on(i) ? Lang.T(", elegido", ", selected") : "")); } };
            for (int i = 0; i < all.Count; i++) { int k = i; var b = TextBtn(all[i], "Card", "CardEdge", "Ink", () => { click(k); paint(); }, 30, 13); b.Padding = new Thickness(10, 0, 10, 0); b.M(0, 0, 2, 4); btns.Add(b); w.Children.Add(b); }
            paint(); return w;
        }
        /// Selector de color: cuadro de tono y luz, barra de matiz y codigo.
        public static UIElement ColorPicker(string hex, Action<string> set)
        {
            Color c0; Theme.TryHex(hex, out c0); double h, sat, v; ToHsv(c0, out h, out sat, out v); const double W = 292, H = 116;
            var hue = new SolidColorBrush(FromHsv(h, 1, 1));
            var dot = new Ellipse { Width = 18, Height = 18, Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false }; var ring = new Ellipse { Width = 20, Height = 20, Stroke = Brushes.White, StrokeThickness = 4, IsHitTestVisible = false };
            var sq = new Canvas { Width = W, Height = H, Cursor = Cursors.Cross, HorizontalAlignment = HorizontalAlignment.Left }.Named(Lang.T("Tono y luz", "Shade")).With(
                new Rectangle { Width = W, Height = H, RadiusX = 12, RadiusY = 12, Fill = hue }, new Rectangle { Width = W, Height = H, RadiusX = 12, RadiusY = 12, Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) },
                new Rectangle { Width = W, Height = H, RadiusX = 12, RadiusY = 12, Fill = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) }, dot);
            var rain = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) rain.GradientStops.Add(new GradientStop(FromHsv(i * 60 % 360, 1, 1), i / 6.0));
            var bar = new Canvas { Width = W, Height = 20, Margin = new Thickness(0, 9, 0, 9), Cursor = Cursors.SizeWE, HorizontalAlignment = HorizontalAlignment.Left }.Named(Lang.T("Matiz", "Hue")).With(new Rectangle { Width = W, Height = 20, RadiusX = 10, RadiusY = 10, Fill = rain }, ring);
            var tb = new TextBox { Text = hex, MaxLength = 7 }; bool mine = false; var box = Input(tb, Lang.T("Código del color", "Color code"), 38); ((UIElement)box.Children[1]).Visibility = Visibility.Collapsed;
            Action place = () => { var c = FromHsv(h, sat, v); hue.Color = FromHsv(h, 1, 1); dot.Fill = new SolidColorBrush(c); ring.Fill = new SolidColorBrush(FromHsv(h, 1, 1)); Canvas.SetLeft(dot, sat * W - 9); Canvas.SetTop(dot, (1 - v) * H - 9); Canvas.SetLeft(ring, h / 360 * (W - 20)); };
            Action push = () => { place(); mine = true; tb.Text = Theme.Hex(FromHsv(h, sat, v)); mine = false; set(tb.Text); };
            Drag(sq, p => { sat = Clamp(p.X / W); v = 1 - Clamp(p.Y / H); push(); }); Drag(bar, p => { h = Math.Min(359.9, Clamp((p.X - 10) / (W - 20)) * 360); push(); });
            tb.TextChanged += (s, e) => { Color c; if (mine || !Theme.TryHex(tb.Text, out c)) return; ToHsv(c, out h, out sat, out v); place(); set(Theme.Hex(c)); };
            place(); return Col(new Viewbox { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Child = Col(sq, bar) }, box).M(0, 4, 0, 6);
        }
        static double Clamp(double x) { return Math.Max(0, Math.Min(1, x)); }
        static void Drag(FrameworkElement e, Action<Point> at)
        {
            e.MouseLeftButtonDown += (s, a) => { e.CaptureMouse(); at(a.GetPosition(e)); a.Handled = true; };
            e.MouseMove += (s, a) => { if (e.IsMouseCaptured) at(a.GetPosition(e)); }; e.MouseLeftButtonUp += (s, a) => e.ReleaseMouseCapture();
        }
        public static Color FromHsv(double h, double s, double v)
        {
            Func<double, byte> f = n => { double k = (n + h / 60) % 6; return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); };
            return Color.FromRgb(f(5), f(3), f(1));
        }
        public static void ToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, M = Math.Max(r, Math.Max(g, b)), d = M - Math.Min(r, Math.Min(g, b));
            v = M; s = M == 0 ? 0 : d / M; h = d == 0 ? 0 : M == r ? 60 * (((g - b) / d + 6) % 6) : M == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        }
        public static Grid Input(TextBox tb, string hint, double h = 42)
        {
            tb.BorderThickness = new Thickness(0); tb.Background = Brushes.Transparent; tb.FontSize = 14; tb.FontFamily = Body; tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.Padding = new Thickness(10, 0, 10, 0); tb.FocusVisualStyle = null; tb.Named(hint);
            tb.Res(TextBox.ForegroundProperty, "Ink").Res(TextBox.CaretBrushProperty, "Ink").Res(TextBox.SelectionBrushProperty, "Teal");
            var ph = Text(hint, 14, "Hint").M(13, 0, 8, 0); ph.IsHitTestVisible = false;
            var box = new Border { CornerRadius = new CornerRadius(14 * Theme.Round), BorderThickness = new Thickness(1), Height = h }.Res(Border.BackgroundProperty, "Card").Res(Border.BorderBrushProperty, "Hint");
            tb.TextChanged += (s, e) => ph.Visibility = tb.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            tb.GotKeyboardFocus += (s, e) => box.Res(Border.BorderBrushProperty, "Act"); tb.LostKeyboardFocus += (s, e) => box.Res(Border.BorderBrushProperty, "Hint");
            return new Grid().With(box, ph, tb);
        }
        public static ScrollViewer Scroll(UIElement c)
        {
            // Lo que se ve sobra 6 a cada lado y 4 arriba: asi el borde no corta las casillas ni los recuadros pegados al margen.
            var s = new ScrollViewer { Content = new Border { Child = c, Padding = new Thickness(6, 4, 6, 0) }, Margin = new Thickness(-6, -4, -6, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FocusVisualStyle = null, Focusable = false };
            s.Resources.Add(typeof(ScrollBar), BarStyle); return s;
        }
        static readonly Style BarStyle = (Style)XamlReader.Parse(@"
<Style " + X + @" TargetType='ScrollBar'><Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Template'><Setter.Value>
<ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
<Border CornerRadius='3' Background='{DynamicResource Hint}' Margin='6,2,0,2' Opacity='.45'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>");
    }

    /// Letras infladas: contorno redondo del mismo color, y cada letra rebota por su cuenta.
    class BubbleText : Canvas
    {
        // Cada letra se calcula una sola vez por tamano y fuente.
        class Glyph { public Geometry G; public double W; }
        static readonly Dictionary<string, Glyph> glyphs = new Dictionary<string, Glyph>();
        static Glyph Draw(char c, double size)
        {
            var k = c + "|" + size + "|" + U.Fat.Source + "|" + U.FatW.ToOpenTypeWeight(); Glyph g; if (glyphs.TryGetValue(k, out g)) return g; if (glyphs.Count > 600) glyphs.Clear();
            var ft = new FormattedText(c.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(U.Fat, FontStyles.Normal, U.FatW, FontStretches.Normal), size, Brushes.Black, 1.0);
            g = new Glyph { G = ft.BuildGeometry(new Point(0, -size * .1)), W = ft.WidthIncludingTrailingWhitespace }; g.G.Freeze(); return glyphs[k] = g;
        }
        readonly double size; readonly string color; string text = "";
        public BubbleText(string t, double sz, string clr) { size = sz; color = clr; Height = sz * 1.18; HorizontalAlignment = HorizontalAlignment.Left; Set(t, false); }
        public string Text { get { return text; } }
        public void Set(string t, bool bounce = true)
        {
            if (t == text) return;
            var old = text; text = t; this.Named(t);
            bool same = old.Length == t.Length;
            if (!same) Children.Clear();
            double x = U.Puff || t.Length == 0 ? size * .05 : .8 - Draw(t[0], size).G.Bounds.Left;
            for (int i = 0; i < t.Length; i++)
            {
                var ft = Draw(t[i], size);
                if (!same || old[i] != t[i])
                {
                    var p = new Path { Data = ft.G, StrokeThickness = U.Puff ? size * .075 : 0, StrokeLineJoin = PenLineJoin.Round, Height = size * 1.2, Width = Math.Max(1, ft.W) };
                    p.Res(Shape.FillProperty, color).Res(Shape.StrokeProperty, color); Canvas.SetLeft(p, x);
                    if (same) { Children.RemoveAt(i); Children.Insert(i, p); if (bounce) U.Bump(p, U.Puff ? 1.3 : 1.12); } else Children.Add(p);
                }
                else Canvas.SetLeft(Children[i], x);
                x += ft.W + (U.Puff ? size * .035 : 0);
            }
            Width = x;
        }
        public void Wave()
        {
            if (!U.Motion) return;
            for (int i = 0; i < Children.Count; i++)
            {
                var tt = new TranslateTransform(); Children[i].RenderTransform = tt;
                var k = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(i * 38) };
                k.KeyFrames.Add(new EasingDoubleKeyFrame(-size * .32, TimeSpan.FromMilliseconds(150), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                k.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(650), new BounceEase { Bounces = 2, Bounciness = 3 }));
                tt.BeginAnimation(TranslateTransform.YProperty, k);
            }
        }
    }

    /// Papelitos. Solo gasta cuadros mientras hay algo volando.
    class Confetti : Canvas
    {
        class P { public Shape S; public double X, Y, VX, VY, R, VR, Life; }
        readonly List<P> ps = new List<P>(); readonly Random rnd = new Random(); TimeSpan last; bool on;
        static readonly string[] Cs = { "Now", "Act", "Plan" };
        public Confetti() { IsHitTestVisible = false; }
        public void Burst(Point at, int n, double power = 1)
        {
            if (!U.Motion) return;
            for (int i = 0; i < n; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2, v = (90 + rnd.NextDouble() * 230) * power, s = 5 + rnd.NextDouble() * 6;
                Shape sh = i % 3 == 0 ? (Shape)new Ellipse { Width = s, Height = s } : new Rectangle { Width = s, Height = s * 1.6, RadiusX = 2, RadiusY = 2 };
                sh.Res(Shape.FillProperty, Cs[i % Cs.Length]); sh.RenderTransformOrigin = new Point(.5, .5); sh.RenderTransform = new RotateTransform();
                Children.Add(sh); ps.Add(new P { S = sh, X = at.X, Y = at.Y, VX = Math.Cos(a) * v, VY = Math.Sin(a) * v - 130 * power, VR = rnd.Next(-500, 500), Life = .7 + rnd.NextDouble() * .5 });
            }
            if (!on) { on = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Step; }
        }
        void Step(object o, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime; double dt = last == TimeSpan.Zero ? .016 : Math.Min(.05, (t - last).TotalSeconds); last = t;
            foreach (var p in ps.ToList())
            {
                p.Life -= dt; p.VY += 620 * dt; p.X += p.VX * dt; p.Y += p.VY * dt; p.R += p.VR * dt;
                if (p.Life <= 0) { ps.Remove(p); Children.Remove(p.S); continue; }
                Canvas.SetLeft(p.S, p.X); Canvas.SetTop(p.S, p.Y); ((RotateTransform)p.S.RenderTransform).Angle = p.R; p.S.Opacity = Math.Min(1, p.Life * 4);
            }
            if (ps.Count == 0) { on = false; CompositionTarget.Rendering -= Step; }
        }
    }

    /// Reloj de porcion: una vuelta es una hora y la porcion es lo que queda. La raya marca el proximo evento.
    class PieClock : FrameworkElement
    {
        public double Minutes, EventIn = double.NaN; public bool Rest;
        public void Show(double min, double ev, bool rest) { Minutes = min; EventIn = ev; Rest = rest; InvalidateVisual(); }
        static Point On(Point c, double r, double min) { double a = min / 60 * 2 * Math.PI; return new Point(c.X + Math.Sin(a) * r, c.Y - Math.Cos(a) * r); }
        protected override void OnRender(DrawingContext d)
        {
            double R = Math.Min(ActualWidth, ActualHeight) / 2; var c = new Point(ActualWidth / 2, ActualHeight / 2);
            Func<string, Brush> b = k => (Brush)FindResource(k); double r = R - 11, m = Math.Min(Minutes, 60);
            for (int i = 0; i < 60; i += 5) d.DrawLine(new Pen(b("OnPink"), i % 15 == 0 ? 2 : 1), On(c, R, i), On(c, R - (i % 15 == 0 ? 7 : 4), i));
            d.DrawEllipse(b("PinkEdge"), null, c, r, r); var fill = b(Rest ? "Teal" : "Yellow");
            if (m >= 59.99) d.DrawEllipse(fill, null, c, r, r);
            else if (m > 0.02)
            {
                var g = new StreamGeometry();
                using (var x = g.Open()) { x.BeginFigure(c, true, true); x.LineTo(On(c, r, 0), true, false); x.ArcTo(On(c, r, m), new Size(r, r), 0, m > 30, SweepDirection.Clockwise, true, false); }
                d.DrawGeometry(fill, null, g);
            }
            if (EventIn > 0 && EventIn < 60) d.DrawLine(new Pen(b("OnPink"), 3), On(c, R, EventIn), On(c, r * .72, EventIn));
        }
    }

    /// El dia como una regla: cada raya es una hora, lo agendado va apoyado encima y la aguja es ahora.
    class DayRibbon : FrameworkElement
    {
        public List<Ev> Events = new List<Ev>(); public DateTime Now;
        protected override void OnRender(DrawingContext d)
        {
            Func<string, Brush> b = k => (Brush)FindResource(k);
            var day = Now.Date; Func<DateTime, double> hr = t => (t - day).TotalHours;
            var evs = Events.Where(e => !e.AllDay).ToList();
            double h0 = Math.Max(0, Math.Floor(Math.Min(8, Math.Min(hr(Now), evs.Count > 0 ? evs.Min(e => hr(e.Start)) : 8))));
            double h1 = Math.Min(24, Math.Ceiling(Math.Max(20, Math.Max(hr(Now), evs.Count > 0 ? evs.Max(e => hr(e.End)) : 20))));
            double w = ActualWidth - 2, y = 18, n = 0; Func<double, double> X = h => Math.Round(1 + Math.Max(0, Math.Min(1, (h - h0) / (h1 - h0))) * w) - .5; n = X(hr(Now));
            foreach (var e in evs)
            {
                double a = X(hr(e.Start)), z = Math.Max(a + 3, X(hr(e.End)) - 1); bool past = e.End <= Now; if (past) d.PushOpacity(.38);
                d.DrawRectangle(b("Plan"), null, new Rect(a, y - 11, z - a, 10)); if (past) d.Pop();
            }
            var pen = new Pen(b("Hint"), 1); d.DrawLine(pen, new Point(.5, y + .5), new Point(w + 1.5, y + .5)); int step = h1 - h0 > 16 ? 4 : 3;
            for (int h = (int)h0; h <= h1; h++)
            {
                bool big = (h - (int)h0) % step == 0; d.DrawLine(pen, new Point(X(h), y), new Point(X(h), y + (big ? 7 : 4))); if (!big) continue;
                var ft = new FormattedText(h.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(U.Body, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 11, b("Soft"), 1.0);
                d.DrawText(ft, new Point(Math.Max(0, Math.Min(ActualWidth - ft.Width, X(h) - ft.Width / 2)), y + 8));
            }
            d.DrawRectangle(b("Now"), null, new Rect(Math.Min(ActualWidth - 2, n - .5), 2, 2, y + 5));
            var tip = new StreamGeometry(); using (var x = tip.Open()) { x.BeginFigure(new Point(n - 4, 0), true, true); x.LineTo(new Point(n + 5, 0), false, false); x.LineTo(new Point(n + .5, 6), false, false); } d.DrawGeometry(b("Now"), null, tip);
        }
    }
}
