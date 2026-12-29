using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
namespace QueHacemosHoy { static class Shots {
  static IEnumerable<Button> Find(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is Button) yield return (Button)c; foreach (var x in Find(c)) yield return x; } }
  static void Pump(double s) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(s) }; t.Tick += (a, b) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
  static void Png(Visual v, double w, double h, string file, double k = 1.5) { var r = new RenderTargetBitmap((int)(w*k),(int)(h*k),96*k,96*k,PixelFormats.Pbgra32); r.Render(v); using (var s = File.Create(file)) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); e.Save(s); } }
  [STAThread] static void Main(string[] a) {
    var dir = a[0]; new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Store.Dir = Path.Combine(dir, "datos"); Theme.Apply(new Settings());
    if (a.Length > 1) { Icon(a[1]); return; }
    var now = new DateTime(2026,12,29,14,40,20); Clock.Source = () => now;
    var pets = new WrapPanel { Width = 1240, Background = new SolidColorBrush(Color.FromRgb(0x6A,0x8C,0x9A)) };
    foreach (var dark in new[]{false,true}) {
      var d = new Data { Welcomed = true, GreetedDay = Clock.Today, PomosToday = 2, Cycle = 2, PomoDay = Clock.Today }; d.S.Dark = dark; d.S.Glass = false; d.S.Volume = 0; var ag = new Agenda(d); var b = new Brain(d, ag); Theme.Apply(d.S);
      d.S.City = "París, Isla de Francia, Francia"; b.Sky.Read(Fake.Sky(now, dark ? 61 : 2, i => i < 18 ? 12 : 6, i => i >= now.Hour + 2 ? 60 : 0, i => i % 24 < 14 ? 2 : 61));
      var w0 = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w0.Show(); Pump(1.3); if (dark) Png(w0.Root, 384, 856, dir + "/vacio.png");
      Func<int,double,double,string,Ev> E = (day,h,len,t) => new Ev { Uid=t, Title=t, Start=now.Date.AddDays(day).AddHours(h), End=now.Date.AddDays(day).AddHours(h+len), Cal = t.Length % 2 };
      ag.Events = new List<Ev>{ E(0,9.5,1,"Visita de obra"), E(0,11,.5,"Dentista"), E(0,15,1,"Reunión con el cliente"), E(0,18,1.5,"Yoga"), E(1,10,2,"Entrega de planos municipales, versión final"), E(1,16,1,"Llamada con proveedor"), E(3,9,6,"Taller"), E(5,13,1,"Almuerzo") };
      ag.Events.Add(new Ev { Uid="v", Title="Año nuevo", AllDay=true, Start=now.Date.AddDays(3), End=now.Date.AddDays(4) }); ag.Events[2].Link = "https://meet.google.com/x";
      foreach (var s in new[]{"Mandar presupuesto","Corregir la planta baja del proyecto de la calle Mitre","Comprar café"}) b.AddTask(s); d.Tasks[1].Pomos = 2; d.Tasks[0].Day = "2026-12-28";
      b.Toggle(b.AddTask("Responder mails")); b.FocusOn(d.Tasks[1]); now = now.AddMinutes(4); b.Tick(); Pump(1);
      Png(w0.Root,384,856,dir+"/hoy-"+(dark?"oscuro":"claro")+".png"); w0.SetGlass(true); Pump(.8); var gl = new Grid { Width = 440, Height = 900 }; gl.Children.Add(new Border { Background = new LinearGradientBrush(dark ? Color.FromRgb(20,60,90) : Color.FromRgb(250,190,140), dark ? Color.FromRgb(120,50,110) : Color.FromRgb(90,170,210), 60) }); gl.Children.Add(new Border { Width = 384, Height = 856, Background = new VisualBrush(w0.Root) }); gl.Measure(new Size(440,900)); gl.Arrange(new Rect(0,0,440,900)); Png(gl,440,900,dir+"/cristal-"+(dark?"oscuro":"claro")+".png"); w0.SetGlass(false); Pump(.3);
      var hb = new Habit { Title="Dibujar", Minutes=30, At="19:00" }; b.SaveHabit(hb); hb.Created="2026-11-01"; for (int q=1;q<12;q++) hb.Log[Clock.DayKey(now.AddDays(-q))] = q==3?6:30; hb.Log.Remove(Clock.DayKey(now.AddDays(-5))); hb.Shielded.Add(Clock.DayKey(now.AddDays(-5))); hb.Shields=1; var h2 = new Habit { Title="Hacer ejercicio", Minutes=20, Days = new List<int>{1,3,5} }; b.SaveHabit(h2); var h3 = new Habit { Title="Tomar agua" }; b.SaveHabit(h3); b.ToggleHabit(h3); d.Xp = 260; b.Save(); b.Queue.Clear(); Pump(1.3); Png(w0.Root,384,856,dir+"/hoy2-"+(dark?"oscuro":"claro")+".png"); w0.ShowPage("rachas"); Pump(.6); Png(w0.Root,384,856,dir+"/rachas-"+(dark?"oscuro":"claro")+".png"); w0.ShowPage("clima"); Pump(.6); Png(w0.Root,384,856,dir+"/clima-"+(dark?"oscuro":"claro")+".png"); d.S.ModOrder = new List<string>{"tareas","reloj","agenda","clima"}; d.S.Modules.Remove("pomodoro"); b.Save(); w0.ShowPage("hoy"); Pump(.6); Png(w0.Root,384,856,dir+"/partes-"+(dark?"oscuro":"claro")+".png"); d.S.ModOrder.Clear(); d.S.Modules.Add("pomodoro"); b.Save(); w0.ShowPage("semana"); Pump(.6); Png(w0.Root,384,856,dir+"/semana-"+(dark?"oscuro":"claro")+".png"); d.S.Palette = dark ? "Lavanda" : "Propio"; if (!dark) { d.S.Custom.Light = Theme.Base(new Settings { Palette = "Sakura" }, false); } d.S.Font = "Minimalista"; d.S.Shape = "Suave"; Theme.Apply(d.S); w0.Close();
      w0 = new WidgetWindow(b) { Desktop = false, Left = -3000, Top = 0, ShowActivated = false }; w0.Show(); Pump(1.2); Png(w0.Root,384,856,dir+"/mini-"+(dark?"oscuro":"claro")+".png"); w0.ShowPage("ajustes"); w0.SettingsAt = 640; Pump(.6); foreach (var bt in Find(w0)) if (System.Windows.Automation.AutomationProperties.GetName(bt) == "Color de Principal") { bt.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); break; } Pump(.3); Png(w0.Root,384,856,dir+"/ajustes-"+(dark?"oscuro":"claro")+".png"); w0.Close();
    }
    Theme.Apply(new Settings());
    for (int i = 0; i < 20; i++) {
      var d = new Data { Welcomed = true }; d.S.Volume = 0; int kd = i / 4; d.S.Animal = Critter.Kinds[kd]; d.S.Wear = i % 4 == 1 ? "" : Brain.Wear[1 + (kd + i % 4) % 6]; var b = new Brain(d, new Agenda(d)); if (i%4==1) b.StartPhase(i%8==1 ? Phase.Focus : Phase.Short);
      var p = new PetWindow(b) { Live = false, ShowActivated = false }; p.Show();
      if (i%4==2 && kd%2==0) b.Show(new Notice { Key="a", Kind=Kind.Meeting, Title="En 15 min", Body="Reunión con el cliente por la casa · 15:00" }.Add("Ya lo vi", null).Add("En 5 min", null));
      if (i%4==2 && kd%2==1) b.Show(new Notice { Key="a", Kind=Kind.Timer, Title="¡A descansar!", Body="5 min. Estira las piernas y toma agua." }.Add("Descansar", null).Add("5 min más", null));
      if (i%4==3) { b.AddTask("x"); b.Toggle(d.Tasks[0]); }
      for (int k = 0; k < (i%4==3 ? 14 : 100); k++) p.Animate(.016); if (i%4==0 && kd<3 && kd>0) { p.TestWings(); } Pump(i%4==2 ? 1 : .1);
      var f = Path.Combine(dir, "p" + i + ".png"); Png(p.Root, 300, 400, f, 1); p.Close();
      var im = new BitmapImage(); im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.UriSource = new Uri(Path.GetFullPath(f)); im.EndInit(); pets.Children.Add(new Image { Source = im, Width = 300, Height = 400 }); File.Delete(f);
    }
    pets.Measure(new Size(1240, 9000)); pets.Arrange(new Rect(pets.DesiredSize)); Png(pets, 1240, 2000, dir + "/mascota.png", 1);
  }
  static void Icon(string file) {
    var ax = new Critter("gato"); ax.Mood = Mood.Happy; ax.Pose(); var c = new Canvas { Width=256, Height=256 };
    var bg = new Border { Width=256, Height=256, CornerRadius=new CornerRadius(62), Background = new SolidColorBrush(Color.FromRgb(0x2C,0xCB,0xB4)) }; c.Children.Add(bg);
    var g = new Canvas { RenderTransform = new TransformGroup { Children = { new ScaleTransform(1.42,1.42), new TranslateTransform(128, 262) } } }; g.Children.Add(ax.Outline); g.Children.Add(ax.Back); g.Children.Add(ax.Front); c.Children.Add(g); c.Clip = new RectangleGeometry(new Rect(0,0,256,256),62,62);
    c.Measure(new Size(256,256)); c.Arrange(new Rect(0,0,256,256)); var sizes = new[]{256,64,48,32,16}; var data = new List<byte[]>();
    foreach (var s in sizes) { var r = new RenderTargetBitmap(s,s,96.0*s/256,96.0*s/256,PixelFormats.Pbgra32); r.Render(c); var m = new MemoryStream(); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); e.Save(m); data.Add(m.ToArray()); }
    using (var w = new BinaryWriter(File.Create(file))) { w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off = 6+16*sizes.Length; for (int i=0;i<sizes.Length;i++) { w.Write((byte)(sizes[i]%256)); w.Write((byte)(sizes[i]%256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(off); off += data[i].Length; } foreach (var x in data) w.Write(x); }
  }
}}
