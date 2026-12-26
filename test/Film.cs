// Nimmt den Film der Einrichtung fuer die README auf: echte Fenster, gezeichneter Mauszeiger, keine Daten vom PC.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.Reflection; using System.Windows.Forms;

static class Film {
  static App app; static readonly Rectangle Scr = new Rectangle(0, 0, 2560, 1440), View = new Rectangle(507, 328, 1545, 1112);
  const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  const int Step = 80;                             // ms je Bild
  static SetupForm f; static string dir; static int no, clock; static PointF at; static float press; static string to;
  static T Get<T>(string n) { return (T)f.GetType().GetField(n, Any).GetValue(f); }
  static void Set(string n, object v) { f.GetType().GetField(n, Any).SetValue(f, v); }
  static void Call(string n, params object[] a) { f.GetType().GetMethod(n, Any).Invoke(f, a); }

  [STAThread] static int Main(string[] a) {
    dir = a[0];
    try {
      Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); Application.EnableVisualStyles(); Cfg.SaveDir = Path.Combine(dir, "Bilder");
      Cfg.Seconds = 1; app = new App(); while ((f = (SetupForm)app.GetType().GetField("setup", Any).GetValue(app)) == null) Application.DoEvents();
      foreach (string lang in new string[] { "en", "de", "es" }) Shoot(lang);
      File.WriteAllText(Path.Combine(dir, "film.txt"), "ok"); return 0;
    } catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "film.txt"), ex.ToString()); return 1; }
  }

  static void Shoot(string lang) {
    L.Use(lang); Theme.Use(Theme.All[0]); no = 0; clock = 0; to = Path.Combine(dir, lang); Directory.CreateDirectory(to);
    f.Dress(); Array.Clear(Get<bool[]>("did"), 0, 8); Set("guided", false); Set("part", 0); Call("Go", 0); Application.DoEvents();
    at = new PointF(f.ClientSize.Width * 0.62f, f.ClientSize.Height * 0.86f);
    Hold(900); Click("way0"); Hold(500);
    foreach (int i in new int[] { 1, 2, 3, 0 }) { Click("look" + i); Hold(550); }
    Click("next"); Hold(1100); Click("next"); Hold(300);
    // Erste Uebung: aufnehmen, Moment suchen, Bereich ziehen, kopieren
    clock = 0; Hold(1520); Overlay o = Snap(); See(o, 900);
    int[] turn = { 120, 120 }; at = new PointF(1500, 1130); foreach (int d in turn) { Wheel(o, d); See(o, 480); } See(o, 400);
    PointF from = new PointF(1295, 905), to2 = new PointF(1482, 1035); Slide(o, from); press = 1;
    for (int i = 1; i <= 8; i++) { at = new PointF(from.X + (to2.X - from.X) * i / 8, from.Y + (to2.Y - from.Y) * i / 8); Put(o, "sel", Rectangle.FromLTRB((int)from.X, (int)from.Y, (int)at.X, (int)at.Y)); Put(o, "hasSel", true); o.Invalidate(); Frame(o); }
    press = 0; Put(o, "drag", 1); Put(o, "dragMoved", true); Do(o, "FinishDrag", Point.Round(at), false); See(o, 1700); o.HandleKey(Keys.C, true, false); Rest();
    Hold(1000); Click("next"); clock = 0; Hold(1520);
    // Zweite: zwei Bilder merken, Leertaste, alle kopieren
    o = Snap(); at = new PointF(1500, 1130); See(o, 900); Middle(o); See(o, 700); Wheel(o, 120); See(o, 300); Wheel(o, 120); See(o, 300); Middle(o); See(o, 700); Tour.Tell(Tour.Space); See(o, 900); o.HandleKey(Keys.C, true, false); Rest();
    clock = 0; Hold(1520); Call("Paste"); Hold(1500); Click("next"); Hold(1200); Click("next"); Hold(1200); Click("next"); Hold(1200); Click("next");
    Hold(1800); Move("next"); Press(); Call("Go", 5); Hold(1400); Move("news"); Hold(400); Move("next"); Hold(1800);
   
  }

  static void Put(object o, string n, object v) { o.GetType().GetField(n, Any).SetValue(o, v); }
  static void Do(object o, string n, params object[] a) { o.GetType().GetMethod(n, Any).Invoke(o, a); Application.DoEvents(); }
  static void Wheel(Overlay o, int d) { Do(o, "OnMouseWheel", new MouseEventArgs(MouseButtons.None, 0, (int)at.X, (int)at.Y, d)); }
  static void Middle(Overlay o) { press = 1; Frame(o); press = 0; Do(o, "OnMouseDown", new MouseEventArgs(MouseButtons.Middle, 1, (int)at.X, (int)at.Y, 0)); }
  static void See(Overlay o, int ms) { for (int i = 0; i < ms; i += Step) Frame(o); }
  static void Slide(Overlay o, PointF to) { PointF from = at; for (int i = 1; i <= 5; i++) { at = new PointF(from.X + (to.X - from.X) * i / 5, from.Y + (to.Y - from.Y) * i / 5); Frame(o); } }
  // Zurueck im Fenster: Zeiger dahin, wo der Knopf ist
  static void Rest() { Application.DoEvents(); at = new PointF(f.ClientSize.Width * 0.62f, f.ClientSize.Height * 0.9f); Get<Timer>("ball").Enabled = false; }
  // Aufnahme eines nachgestellten Bildschirms: Verlauf als Hintergrund, davor die Einrichtung
  static Overlay Snap() {
    List<string> pics = new List<string>(); f.Location = new Point(960, 480);
    for (int i = 0; i < 9; i++) using (Bitmap b = new Bitmap(Scr.Width, Scr.Height)) {
      using (Graphics g = Graphics.FromImage(b)) { using (LinearGradientBrush q = new LinearGradientBrush(Scr, Color.FromArgb(24, 70, 84), Color.FromArgb(78, 42, 104), 25f)) g.FillRectangle(q, Scr); clock = 520 + i * 80; using (Bitmap w = Draw()) g.DrawImage(w, new Rectangle(960, 480, w.Width, w.Height)); }
      string n = Path.Combine(dir, "schirm" + no + "-" + i + ".png"); b.Save(n); pics.Add(n);
    }
    Recording rec = Recording.FromFiles(pics); rec.Bounds = Scr; Do(app, "ShowMask", rec, new WinInfo[0], Rectangle.Empty); for (int i = 0; i < 20; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
    return (Overlay)app.GetType().GetField("overlay", Any).GetValue(app);
  }

  static RectangleF Spot(string id) {
    using (Bitmap b = Draw()) { }
    foreach (object o in Get<System.Collections.IList>("spots")) if ((string)o.GetType().GetField("Id", Any).GetValue(o) == id) return (RectangleF)o.GetType().GetField("R", Any).GetValue(o);
    throw new Exception("Kein Knopf " + id);
  }
  static void Move(string id) {
    RectangleF r = Spot(id); PointF from = at, end = new PointF(r.X + r.Width * 0.55f, r.Y + r.Height * 0.6f); int n = 6;
    for (int i = 1; i <= n; i++) { float t = i / (float)n; t = t * t * (3 - 2 * t); at = new PointF(from.X + (end.X - from.X) * t, from.Y + (end.Y - from.Y) * t); if (i == n) Set("hot", id); Frame(); }
  }
  static void Press() { press = 1; Frame(); Frame(); press = 0; }
  static void Click(string id) {
    Move(id); Press();
    foreach (object o in Get<System.Collections.IList>("spots")) if ((string)o.GetType().GetField("Id", Any).GetValue(o) == id) { ((Action)o.GetType().GetField("Do", Any).GetValue(o))(); break; }
    Get<Timer>("ball").Enabled = false;
  }
  static void Hold(int ms) { for (int i = 0; i < ms; i += Step) Frame(); }
  static Bitmap Draw() {
    SetupForm.Still = clock;
    using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); Point o = f.PointToScreen(Point.Empty); return b.Clone(new Rectangle(o.X - f.Left, o.Y - f.Top, f.ClientSize.Width, f.ClientSize.Height), b.PixelFormat); }
  }
  static void Frame() { using (Bitmap b = Draw()) Write(b, at); }
  // Bildschirm mit Maske, Ausschnitt auf die Groesse des Fensters verkleinert
  static void Frame(Overlay o) {
    Application.DoEvents();
    using (Bitmap b = new Bitmap(Scr.Width, Scr.Height)) using (Bitmap s = new Bitmap(f.ClientSize.Width, f.ClientSize.Height)) {
      o.DrawToBitmap(b, Scr); Toast t = Get<Toast>("hint");
      using (Graphics g = Graphics.FromImage(b)) if (t != null) g.DrawImage((Bitmap)t.GetType().GetField("bmp", Any).GetValue(t), t.Location);
      using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new Rectangle(0, 0, s.Width, s.Height), View, GraphicsUnit.Pixel); }
      float k = s.Width / (float)View.Width; Write(s, new PointF((at.X - View.X) * k, (at.Y - View.Y) * k));
    }
  }
  static void Write(Bitmap b, PointF at) {
    using (Graphics g = Graphics.FromImage(b)) {
      g.SmoothingMode = SmoothingMode.AntiAlias; float s = f.ClientSize.Width / 850f * 1.5f;
      if (press > 0) using (SolidBrush q = new SolidBrush(Color.FromArgb(90, 255, 200, 60))) g.FillEllipse(q, at.X - 16 * s, at.Y - 16 * s, 32 * s, 32 * s);
      PointF[] z = { new PointF(0, 0), new PointF(0, 17), new PointF(4, 13.2f), new PointF(6.8f, 19.4f), new PointF(9.4f, 18.2f), new PointF(6.7f, 12.2f), new PointF(12, 12) };
      for (int i = 0; i < z.Length; i++) z[i] = new PointF(at.X + z[i].X * s, at.Y + z[i].Y * s);
      g.FillPolygon(Brushes.White, z); using (Pen p = new Pen(Color.Black, 1.4f * s)) { p.LineJoin = LineJoin.Round; g.DrawPolygon(p, z); }
    }
    b.Save(Path.Combine(to, no.ToString("0000") + ".png")); clock += Step; no++;
  }
}
