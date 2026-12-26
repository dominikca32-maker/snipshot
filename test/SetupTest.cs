using System.Runtime.InteropServices;
// Prueft Einrichtung und Nachladen auf einer eigenen Window Station (unsichtbar, eigene Zwischenablage). Start: test\setup.ps1
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Net; using System.Reflection; using System.Threading; using System.Windows.Forms;
static class SetupTest {
  static StreamWriter log; static int bad; static string dir, rel;
  static void Ok(bool b, string what) { log.WriteLine((b ? "ok     " : "FEHLER ") + what); log.Flush(); if (!b) bad++; }
  static void Pump(int ms) { Stopwatch s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
  static bool Until(Func<bool> b, int ms) { Stopwatch s = Stopwatch.StartNew(); while (!b() && s.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } return b(); }
  const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  static T Get<T>(object o, string n) { return (T)o.GetType().GetField(n, Any).GetValue(o); }
  static bool Auto(SetupForm f) { return (bool)f.GetType().GetProperty("Auto", Any).GetValue(f, null); }
  static void Set0(SetupForm f) { f.GetType().GetField("focus", Any).SetValue(f, null); }
  static void Key(Form f, Keys k) { f.GetType().GetMethod("ProcessCmdKey", Any).Invoke(f, new object[] { new Message(), k }); Pump(30); }
  static void Shot(Form f, string name) { Pump(60); using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, name + ".png")); } }
  static bool Fails<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
  static bool Never() { return false; }
  static int Count(string d) { return Directory.Exists(d) ? Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length : 0; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
  static bool Above(IntPtr a, IntPtr b) { for (IntPtr h = GetWindow(a, 2); h != IntPtr.Zero; h = GetWindow(h, 2)) if (h == b) return true; return false; }
  [STAThread] static int Main(string[] a) {
    if (a[0] == "fremd") { Form x = new Form(); x.Text = "Fremdes Fenster"; x.Size = new Size(1200, 900); Application.Run(x); return 0; }
    dir = a[0]; rel = a[1]; log = new StreamWriter(Path.Combine(dir, "log.txt"));
    try { Run(a[2]); } catch (Exception ex) { log.WriteLine("ABSTURZ " + ex); bad++; }
    log.WriteLine("Fehler: " + bad); log.Close(); return bad;
  }
  static void Click(SetupForm f, string id) { Pump(50); foreach (object o in Get<System.Collections.IList>(f, "spots")) if (Get<string>(o, "Id") == id) { RectangleF q = Get<RectangleF>(o, "R"); object hit = f.GetType().GetMethod("SpotAt", Any).Invoke(f, new object[] { Point.Round(new PointF(q.X + q.Width / 2, q.Y + q.Height / 2)) }); Ok(Get<string>(hit, "Id") == id, "Klick trifft " + id); Get<Action>(hit, "Do")(); break; } f.Invalidate(); Pump(50); }
  // Hinweis auf einem Bildschirm in echter Groesse: nah an der Leiste, nie auf Ball, Auswahl oder Knopfleiste
  static void Platz(SetupForm f, App app, MethodInfo show) {
    List<string> big = new List<string>(); Rectangle scr = new Rectangle(0, 0, 2560, 1440); Point was = f.Location; f.Location = new Point(960, 480); bool[] did = Get<bool[]>(f, "did"), save = (bool[])did.Clone();
    for (int i = 0; i < 2; i++) using (Bitmap b = new Bitmap(2560, 1440)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(60 + i * 5, 70, 90)); using (Bitmap w = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(w, new Rectangle(0, 0, w.Width, w.Height)); g.DrawImage(w, f.Location); } } string n = Path.Combine(dir, "gross" + i + ".png"); b.Save(n); big.Add(n); }
    Recording rec = Recording.FromFiles(big); rec.Bounds = scr; show.Invoke(app, new object[] { rec, new WinInfo[0], Rectangle.Empty }); Pump(200); Overlay o = Get<Overlay>(app, "overlay");
    Rectangle lane = f.RectangleToScreen(Rectangle.Ceiling((RectangleF)f.GetType().GetProperty("Lane", Any).GetValue(f, null)));
    Rectangle[] sels = { Rectangle.Empty, new Rectangle(1000, 900, 600, 200), new Rectangle(300, 1000, 1900, 330), new Rectangle(0, 0, 2560, 1440) };
    for (int i = 0; i < sels.Length; i++) {
      if (i > 0) { o.GetType().GetField("sel", Any).SetValue(o, sels[i]); o.GetType().GetField("hasSel", Any).SetValue(o, true); o.Invalidate(); Tour.Tell(Tour.Area); Pump(80); }
      Toast t = Get<Toast>(f, "hint"); Rectangle h = t.Bounds, bar = (Rectangle)o.GetType().GetMethod("ToolbarRect", Any).Invoke(o, null), panel = Get<Rectangle>(o, "panel"); bool all = i == 3;
      Ok(o.Bounds.Size == scr.Size && scr.Contains(h) && (all || !h.IntersectsWith(bar) && !h.IntersectsWith(panel) && !h.IntersectsWith(lane) && !h.IntersectsWith(sels[i])), "Hinweis Lage " + i + ": " + h + ", Leiste " + bar + ", Zeitleiste " + panel);
      using (Bitmap b = new Bitmap(2560, 1440)) { o.DrawToBitmap(b, scr); using (Graphics g = Graphics.FromImage(b)) g.DrawImage(Get<Bitmap>(t, "bmp"), h.Location); using (Bitmap k = new Bitmap(b, 1280, 720)) k.Save(Path.Combine(dir, "lage" + i + ".png")); }
    }
    o.HandleKey(Keys.Escape, false, false); Pump(50); if (Get<Overlay>(app, "overlay") != null) { o.HandleKey(Keys.Escape, false, false); Pump(50); } save.CopyTo(did, 0); f.Location = was; Pump(50);
  }
  static void Draw(Form f) { using (Bitmap b = new Bitmap(f.Width, f.Height)) f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); }      // hier kommt kein WM_PAINT
  static void Tap(Form f, string id) { Pump(30); Draw(f); object hit = null; foreach (object o in Get<System.Collections.IList>(f, "spots")) if (Get<string>(o, "Id") == id) { RectangleF q = Get<RectangleF>(o, "R"); hit = f.GetType().GetMethod("SpotAt", Any).Invoke(f, new object[] { Point.Round(new PointF(q.X + q.Width / 2, q.Y + q.Height / 2)) }); break; } Ok(hit != null && Get<string>(hit, "Id") == id, "Klick trifft " + id); if (hit != null) Get<Action>(hit, "Do")(); Pump(60); if (!f.IsDisposed) Draw(f); }
  static string Ini() { return File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "snipshot.ini")); }
  static bool Has(Form f, string id) { Pump(30); Draw(f); foreach (object o in Get<System.Collections.IList>(f, "spots")) if (Get<string>(o, "Id") == id) return true; return false; }
  // Einstellungsfenster: jede Einstellung aus dem alten Tray-Menue, dazu die der Extras
  static void Einstellungen(App app, List<AddonHost> all, ContextMenuStrip tm) {
    foreach (ToolStripItem i in tm.Items) if (i.Text.StartsWith(L.Settings)) i.PerformClick(); Pump(100); SettingsForm s = Get<SettingsForm>(app, "settings"); Ok(s != null, "Einstellungen gehen auf: " + s.ClientSize); int lang0 = L.Lang;
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); foreach (Theme t in Theme.All) { s.Pick(t); for (int p = 0; p < 5; p++) { s.GetType().GetMethod("Go", Any).Invoke(s, new object[] { p }); Shot(s, "einst-" + t.Id + "-" + lang + "-" + p); RectangleF full = new RectangleF(0, 0, s.ClientSize.Width, s.ClientSize.Height); foreach (object o in Get<System.Collections.IList>(s, "spots")) if (!full.Contains(Get<RectangleF>(o, "R"))) Ok(false, "Ragt hinaus: " + Get<string>(o, "Id") + " " + lang + " " + t.Id); } } }
    s.Pick(Theme.All[0]);
    Tap(s, "nav0"); Tap(s, "dur0"); Ok(Cfg.Seconds == 0 && Ini().Contains("Seconds=0"), "Aufnahmedauer: ein Bild"); Tap(s, "dur5"); Ok(Cfg.Seconds == 10, "Aufnahmedauer: 10"); Tap(s, "dur3"); Tap(s, "fps3"); Ok(Cfg.Fps == 20 && Ini().Contains("Fps=20"), "Bilder pro Sekunde"); Tap(s, "fps1");
    Tap(s, "cursor"); Ok(Cfg.Cursor && Ini().Contains("Cursor=1"), "Mauszeiger an"); Tap(s, "cursor"); Ok(!Cfg.Cursor, "Mauszeiger aus");
    Tap(s, "change"); HotkeyForm hk = Get<HotkeyForm>(app, "hotDlg"); Ok(hk != null, "Taste aendern"); hk.Got(0x78, Hot.Ctrl); Pump(100); Ok(Hot.Vk == 0x78 && Hot.HistoryName == null, "Neue Taste " + Hot.Name); Shot(s, "einst-taste"); Hot.Vk = Hot.Prt; Hot.Mods = 0; Cfg.Save();
    Tap(s, "nav1"); Tap(s, "look1"); Ok(Theme.Now == Theme.All[1] && Ini().Contains("Theme=daylight"), "Design gilt sofort"); Tap(s, "look0"); Tap(s, "lang2"); Ok(L.Lang == L.En && Cfg.Language == "en" && s.Text.EndsWith("Settings"), "Sprache gilt sofort: " + s.Text); Tap(s, "lang1"); Tap(s, "lang0"); Ok(Cfg.Language == "auto", "Sprache automatisch"); L.Lang = lang0; L.Use("de"); s.Dress();
    Tap(s, "nav3"); bool was = App.AutostartOn(); Tap(s, "auto"); Ok(App.AutostartOn() != was, "Autostart umgeschaltet"); Tap(s, "auto"); App.Writes = 0; int told = 0; Action more = delegate { told++; }; for (int i = 0; i < 3; i++) Tap(s, "keep" + i); Ok(!Cfg.KeepImages && !Cfg.KeepGifs && !Cfg.KeepTexts && Ini().Contains("KeepTexts=0"), "Verlauf: alle drei aus"); for (int i = 0; i < 3; i++) Tap(s, "keep" + i); Ok(Cfg.KeepImages && Cfg.KeepGifs && Cfg.KeepTexts, "Verlauf: alle drei an"); Ok(Has(s, "folder"), "Bilderordner da");
    Tap(s, "setup"); Ok(Form(app) != null, "Einrichtung geht auf"); Form(app).Close(); Pump(50);
    // Extras: Schalter und Knoepfe kommen aus dem Extra selbst
    Tap(s, "nav2"); foreach (string id in new string[] { "onClipboard", "Clipboard:Öffnen (Win+V)", "Clipboard:Nichts mitschreiben", "Clipboard:Taste ändern …", "Clipboard:Verlauf leeren …", "Clipboard:" + L.Help, "onShrink", "Shrink:Dateien wählen...", "Shrink:Eintrag im Rechtsklick-Menü", "Shrink:" + L.Help }) Ok(Has(s, id), "Extras: " + id);
    Tap(s, "Clipboard:Nichts mitschreiben"); Ok(all[0].Get("Paused", "") == "1", "Mitschreiben angehalten"); Shot(s, "einst-pause"); Tap(s, "Clipboard:Nichts mitschreiben"); Ok(all[0].Get("Paused", "") == "0", "Mitschreiben laeuft wieder");
    Tap(s, "Clipboard:Taste ändern …"); hk = Get<HotkeyForm>(app, "hotDlg"); hk.Got(0x56, Hot.Alt | Hot.Win); Pump(100); Ok(Has(s, "Clipboard:Öffnen (Alt+Win+V)"), "Neue Taste steht sofort da"); all[0].TakeKey(0x56, Hot.Win); Pump(50); Ok(Has(s, "Clipboard:Öffnen (Win+V)"), "Und wieder zurueck");
    string args = Path.Combine(Packs.Folder, "Shrink\\args.txt"); File.Delete(args); Tap(s, "Shrink:Eintrag im Rechtsklick-Menü"); Ok(Until(delegate { return File.Exists(args); }, 3000), "Rechtsklick-Schalter startet den Verkleinerer"); Pump(300);
    Tap(s, "Clipboard:" + L.Help); Pump(100); bool open = false; foreach (object x in Get<System.Collections.IList>(s, "extras")) foreach (object r in Get<System.Collections.IList>(x, "Rows")) { ContextMenuStrip d = Get<ContextMenuStrip>(r, "Drop"); if (d != null && d.Visible) { open = d.Items.Count == 3; d.Close(); } } Ok(open, "Hilfe des Extras klappt auf");
    Tap(s, "onClipboard"); Ok(all[0].Addon == null && !Has(s, "Clipboard:Nichts mitschreiben"), "Extra aus"); Shot(s, "einst-extra-aus"); Tap(s, "onClipboard"); Ok(all[0].Addon != null && all[0].Vk == 0x56, "Extra wieder an");
    // Tastatur: durch alles hindurch, dann umschalten
    s.GetType().GetField("focus", Any).SetValue(s, null); List<string> seen = new List<string>(); int n = Get<System.Collections.IList>(s, "spots").Count; for (int i = 0; i < n; i++) { Key(s, Keys.Tab); Draw(s); seen.Add(Get<string>(s, "focus")); } Ok(new HashSet<string>(seen).Count == n, "Tab erreicht alles: " + n); s.GetType().GetField("focus", Any).SetValue(s, "nav0"); Key(s, Keys.Enter); Ok(Get<int>(s, "page") == 0, "Enter wechselt den Bereich"); s.GetType().GetField("focus", Any).SetValue(s, "dur1"); Draw(s); Key(s, Keys.Space); Ok(Cfg.Seconds == 1, "Leertaste waehlt"); Tap(s, "dur3"); Shot(s, "einst-fokus");
    // Mehr Extras als Platz: es laesst sich schieben, Tab holt Verdecktes ins Bild
    for (int i = 0; i < 4; i++) { string dll = Path.Combine(Packs.Folder, "Fremd" + i + ".dll"); File.WriteAllText(dll, "x"); all.Add(new AddonHost(dll)); all[all.Count - 1].Start(); } Tap(s, "nav2"); Shot(s, "einst-viele"); s.GetType().GetField("focus", Any).SetValue(s, null); for (int i = 0; i < n + 4; i++) { Key(s, Keys.Tab); Draw(s); } Ok(Get<string>(s, "focus") == "onFremd3.dll" && Get<float>(s, "scroll") > 0, "Tab schiebt mit: " + Get<float>(s, "scroll")); Shot(s, "einst-viele-unten"); Tap(s, "onFremd3.dll"); Ok(all[5].Error != null, "Kaputtes Addon: Meldung statt Absturz"); for (int i = 0; i < 4; i++) { File.Delete(all[2].File); File.Delete(Path.ChangeExtension(all[2].File, ".ini")); all.RemoveAt(2); }
    // Fehlendes Extra: Laden fuehrt in die Einrichtung, dort schon angehakt
    AddonHost gone = all[1]; gone.Stop(); all.RemoveAt(1); string dll1 = Packs.All[1].Dll; File.Move(dll1, dll1 + ".weg"); Tap(s, "nav2"); Shot(s, "einst-laden"); Tap(s, "getShrink"); Ok(Form(app) != null && Get<int>(Form(app), "page") == 4 && Get<bool[]>(Form(app), "want")[1], "Laden: Einrichtung mit Haken"); Form(app).Close(); Pump(50); File.Move(dll1 + ".weg", dll1); all.Insert(1, gone); gone.Start(); Ok(gone.Addon != null, "Extra wieder da");
    // Hilfe und Update
    List<string> went = new List<string>(); Action<string> openWas = Help.Open; Help.Open = delegate(string u) { went.Add(u); }; Tap(s, "nav4"); for (int i = 0; i < 3; i++) Tap(s, "help" + i); Ok(went.Count == 3 && went.TrueForAll(delegate(string u) { return u.Contains("/snipshot/"); }) && went[0].EndsWith("README.de.md") && went[1].Contains("labels=bug") && went[2].Contains("labels=enhancement"), "Hilfe und Ideen: drei Seiten von Snipshot");
    foreach (string u in new string[] { null, "", "https://github.com/x/releases", "https://x/tag/v1.2", "https://x/tag/v1.2.3&calc", "https://x/tag/v1.2.3\n", "https://x/tag/latest" }) Ok(News.TagOf(u) == null, "Keine Version: " + (u ?? "null").Trim()); Ok(News.TagOf("https://github.com/a/b/releases/tag/v1.10.2") == "v1.10.2", "Version gelesen");
    Func<bool> asked = delegate { return News.State != News.Busy; }; Ok(!Cfg.Updates && News.State == News.Idle, "Ohne Klick wird nichts gefragt"); Tap(s, "update"); Ok(Until(asked, 20000) && News.State == News.Current, "Echte Anfrage bei GitHub: neueste Version ist " + News.Tag); Shot(s, "einst-aktuell");
    IWebProxy px = WebRequest.DefaultWebProxy; WebRequest.DefaultWebProxy = new WebProxy("127.0.0.1", 9); Tap(s, "update"); Ok(Until(asked, 20000) && News.State == News.Failed, "Ohne Internet: Meldung"); Shot(s, "einst-ohne-netz"); WebRequest.DefaultWebProxy = px;
    News.Source = delegate { Thread.Sleep(400); return "https://github.com/x/y/releases/tag/v1.10.0"; }; Tap(s, "update"); Ok(!Has(s, "update"), "Waehrend der Suche kein zweiter Klick"); Shot(s, "einst-sucht"); Ok(Until(asked, 5000) && News.State == News.Newer, "Neuere Version erkannt, auch v1.10 nach v1.3");
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); foreach (Theme t in Theme.All) { s.Pick(t); Shot(s, "einst-neu-" + t.Id + "-" + lang); } } s.Pick(Theme.All[0]); went.Clear(); Tap(s, "update"); Ok(went.Count == 1 && went[0] == "https://github.com/dominikca32-maker/snipshot/releases/tag/v1.10.0", "Knopf oeffnet die Release-Seite"); foreach (string lang in new string[] { "en", "es", "de" }) foreach (int bad in new int[] { News.Failed, News.Idle }) { L.Use(lang); s.Pick(Theme.All[2]); News.State = bad; Shot(s, "einst-stand" + bad + "-" + lang); } s.Pick(Theme.All[0]);
    MethodInfo find = typeof(App).GetMethod("FindUpdate", Any); int calls = 0; News.Source = delegate { calls++; return "x/v1.10.0"; }; News.State = News.Idle; find.Invoke(app, new object[] { 20 }); Pump(300); Ok(calls == 0, "Suche beim Start ist aus"); Tap(s, "updates"); Ok(Cfg.Updates && Ini().Contains("Updates=1"), "Suche beim Start eingeschaltet");
    find.Invoke(app, new object[] { 20 }); Pump(400); Action tip = Get<Action>(app, "onTip"); Ok(calls == 1 && tip != null && Cfg.Told == "v1.10.0", "Beim Start: Hinweis auf die neue Version"); went.Clear(); if (tip != null) tip(); Ok(went.Count == 1, "Klick auf den Hinweis oeffnet die Seite"); typeof(App).GetField("onTip", Any).SetValue(app, null); find.Invoke(app, new object[] { 20 }); Pump(400); Ok(calls == 2 && Get<Action>(app, "onTip") == null, "Je Version nur ein Hinweis"); Tap(s, "updates"); Ok(!Cfg.Updates, "Wieder aus"); News.Source = null; News.State = News.Idle; Help.Open = openWas;
    Key(s, Keys.Escape); Pump(100); Ok(Get<SettingsForm>(app, "settings") == null && s.IsDisposed && Addons.Changed == null, "Esc schliesst, nichts bleibt zurueck");
  }
  static SetupForm Form(App app) { return Get<SetupForm>(app, "setup"); }
  static void Run(string known) {
    Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); Application.EnableVisualStyles();
    Cfg.SaveDir = Path.Combine(dir, "Bilder"); Cfg.Load(); L.Use("de"); Theme.Use(Theme.Find(Cfg.Theme));
    string sum = File.ReadAllText(known).Trim(); int size = int.Parse(sum.Split(' ')[0]); sum = sum.Split(' ')[1];
    // Echter Download: oeffentliche Datei aus dem vorhandenen Release 1.2.1, mit Weiterleitung von GitHub
    string url = "https://github.com/dominikca32-maker/snipshot/releases/download/v1.2.1/Snipshot.exe";
    byte[] b = Packs.Download(url, size, Never); Ok(Packs.Good(b, size, sum), "Echter Download ueber HTTPS, Pruefsumme stimmt (" + b.Length + " Bytes)");
    b[100] ^= 1; Ok(!Packs.Good(b, size, sum), "Ein geaendertes Bit faellt auf");
    Ok(Packs.Download(url, 1000, Never).Length == 1001, "Zu grosse Datei wird abgebrochen");
    Ok(Fails<WebException>(delegate { Packs.Download(url.Replace("https", "http"), size, Never); }), "http abgelehnt");
    Ok(Fails<WebException>(delegate { Packs.Download("https://example.com/x", size, Never); }), "Fremder Server abgelehnt");
    Ok(Fails<WebException>(delegate { Packs.Download("https://evilgithubusercontent.com/x", size, Never); }), "Aehnlicher Name abgelehnt");
    Ok(Fails<WebException>(delegate { Packs.Download(url.Replace("v1.2.1", "v9.9.9"), size, Never); }), "Fehlende Datei gibt einen Fehler");

    App app = new App(); Ok(Until(delegate { return Form(app) != null; }, 3000), "Erster Start zeigt die Einrichtung");
    SetupForm f = Form(app); Pump(200);
    foreach (ProcessModule pm in Process.GetCurrentProcess().Modules) if (pm.ModuleName.ToLowerInvariant() == "dwmapi.dll") Ok(!pm.FileName.StartsWith(AppDomain.CurrentDomain.BaseDirectory, StringComparison.OrdinalIgnoreCase), "Untergeschobene dwmapi.dll wird nicht geladen: " + pm.FileName);
    foreach (string lang in new string[] { "de", "en", "es" }) { L.Use(lang); Ok(L.SetupLookSub.Contains(L.Settings), "Menuename stimmt: " + L.SetupLookSub); } L.Use("de");
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); f.Dress(); for (int p = 0; p < 6; p++) { f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { p }); Shot(f, "seite" + (p + 1) + "-" + lang); } }
    Ok(SendMessage(f.Handle, 0x7F, (IntPtr)0, IntPtr.Zero) == Native.AppIcon(SystemInformation.SmallIconSize.Width) && SendMessage(f.Handle, 0x7F, (IntPtr)1, IntPtr.Zero) == Native.AppIcon(SystemInformation.IconSize.Width), "Fenster hat das Icon");
    // Startseite: Profi geht ueber Design und Tasten gleich zu den Extras
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 0 }); Shot(f, "start");
    Key(f, Keys.Tab); Key(f, Keys.Tab); Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 1, "Profi: erst das Design"); Shot(f, "design-profi"); Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 2, "Profi: dann die Tasten"); Shot(f, "tasten-profi"); Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 4, "Profi: dann die Extras"); Shot(f, "profi"); f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "page") == 2, "Profi: von den Extras zurueck zu den Tasten"); Shot(f, "x");
    // Taste aendern: das vorhandene Fenster, die neue Taste gilt ueberall
    Click(f, "change"); HotkeyForm hk = Get<HotkeyForm>(app, "hotDlg"); Ok(hk != null, "Aendern oeffnet das Tastenfenster"); hk.Got(0x78, Hot.Ctrl | Hot.Shift); Pump(100); Ok(Hot.Vk == 0x78 && Get<HotkeyForm>(app, "hotDlg") == null, "Neue Aufnahmetaste: " + Hot.Name);
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); f.Pick(Theme.All[2]); Shot(f, "tasten-" + lang); } f.Pick(Theme.All[0]); Hot.Mods = 0; f.Invalidate(); Shot(f, "tasten-f9"); f.GetType().GetMethod("Way", Any).Invoke(f, new object[] { true }); Shot(f, "test-f9"); Hot.Vk = Hot.Prt; Cfg.Save();
    f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "page") == 2, "Zurueck: Tasten"); f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "page") == 1, "Zurueck: Design"); f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "page") == 0, "Zurueck: Auswahl"); f.GetType().GetMethod("Choose", Any).Invoke(f, new object[] { true }); Shot(f, "design-tour"); Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 2, "Gefuehrt: Design, dann Tasten"); Shot(f, "tasten-tour"); Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 3, "Gefuehrt: dann die Uebung");
    // Gefuehrter Test mit echter Aufnahme, Maske, Kopieren und Verlauf
    f.GetType().GetMethod("Way", Any).Invoke(f, new object[] { true }); Shot(f, "test-0"); Ok(Get<int>(f, "page") == 3, "Gefuehrter Test offen");
    Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 3, "Enter ueberspringt den Test nicht aus Versehen");
    Cfg.Seconds = 1; Func<int> at = delegate { return (int)f.GetType().GetProperty("At", Any).GetValue(f, null); };
    MethodInfo show = typeof(App).GetMethod("ShowMask", Any);
    // Auf der unsichtbaren Flaeche laesst sich der Bildschirm nicht abfotografieren: Aufnahme aus Bildern des Fensters bauen
    List<string> pics = new List<string>(); for (int i = 0; i < 6; i++) { Shot(f, "bild" + i); Pump(150); pics.Add(Path.Combine(dir, "bild" + i + ".png")); }
    Action snapNow = delegate { Recording rec = Recording.FromFiles(Cfg.Seconds == 0 ? pics.GetRange(0, 1) : pics); rec.Bounds = new Rectangle(Screen.PrimaryScreen.Bounds.Location, rec.Bounds.Size); show.Invoke(app, new object[] { rec, new WinInfo[0], Rectangle.Empty }); }; Func<Overlay> mask = delegate { return Get<Overlay>(app, "overlay"); };
    snapNow(); Ok(Until(delegate { return mask() != null && at() == 1; }, 8000), "Aufnahme erkannt"); Pump(200);
    Ok(Get<Toast>(f, "hint") != null && Get<string>(f, "hintText").Contains("Ring"), "Hinweis ueber der Maske: " + Get<string>(f, "hintText")); Get<Bitmap>(Get<Toast>(f, "hint"), "bmp").Save(Path.Combine(dir, "hinweis.png")); Ok(Tour.Now == Tour.Wheel, "Leiste hervorgehoben"); Shot(mask(), "maske-rad");
    mask().HandleKey(Keys.Escape, false, false); Pump(100); Ok(mask() == null && at() == 1 && Get<Toast>(f, "hint") == null, "Esc mitten drin: Schritt bleibt, Hinweis weg"); int turn = (int)f.GetType().GetProperty("Turn", Any).GetValue(f, null); Ok(turn == 0 && Get<bool[]>(f, "did")[0], "Nach Esc: Aufnahme-Zeile dran, Haken bleibt"); Tour.Busy = true; Ok((int)f.GetType().GetProperty("Turn", Any).GetValue(f, null) == -1, "Waehrend der Aufnahme keine Zeile hervorgehoben"); Tour.Began(); Shot(f, "test-aufnahme"); Tour.Busy = false; f.Invalidate(); Shot(f, "test-weiter");
    Platz(f, app, show); foreach (string lang in new string[] { "es", "de" }) { L.Use(lang); f.Pick(Theme.All[2]); Shot(f, "test-terminal-" + lang); } f.Pick(Theme.All[0]);
    snapNow(); Until(delegate { return mask() != null; }, 8000); Pump(200); Overlay o = mask();
    o.GetType().GetMethod("OnMouseWheel", Any).Invoke(o, new object[] { new MouseEventArgs(MouseButtons.None, 0, 200, 200, 120) }); Pump(60); if (at() == 1) o.GetType().GetMethod("OnMouseWheel", Any).Invoke(o, new object[] { new MouseEventArgs(MouseButtons.None, 0, 200, 200, -120) }); Ok(at() == 2, "Mausrad erkannt");
    // Ziehen: die echte Maustaste ist hier nie gedrueckt, darum die Auswahl direkt setzen und das Ende melden
    o.GetType().GetField("drag", Any).SetValue(o, 1); o.GetType().GetField("dragMoved", Any).SetValue(o, true); o.GetType().GetField("sel", Any).SetValue(o, new Rectangle(100, 100, 300, 200)); o.GetType().GetField("hasSel", Any).SetValue(o, true);
    o.GetType().GetMethod("FinishDrag", Any).Invoke(o, new object[] { new Point(400, 300), false }); Pump(60); Ok(at() == 3 && Get<string>(f, "hintText").StartsWith("Strg+C"), "Bereich erkannt"); Get<Bitmap>(Get<Toast>(f, "hint"), "bmp").Save(Path.Combine(dir, "hinweis-3.png")); Ok(Tour.Now == Tour.Copy, "Leiste nicht mehr hervorgehoben");
    if (Get<Bitmap>(o, "tbBmp") == null) o.GetType().GetMethod("RenderToolbar", Any).Invoke(o, null); Bitmap bar = Get<Bitmap>(o, "tbBmp"); Ok(bar != null, "Knopfleiste gezeichnet"); if (bar != null) bar.Save(Path.Combine(dir, "leiste.png"));
    o.HandleKey(Keys.C, true, false); Pump(200); Ok(at() == 4 && mask() == null && Get<Toast>(f, "hint") == null && Clipboard.ContainsImage(), "Kopieren erkannt, Bild liegt in der Zwischenablage"); Shot(f, "test-4");
    Key(f, Keys.Enter); Ok(Get<int>(f, "part") == 1 && at() == 0, "Zweite Uebungsseite"); Shot(f, "test2-0");
    snapNow(); Pump(150); Ok(at() == 1 && Get<string>(f, "hintText").StartsWith("Mittlere Maustaste"), "Zweite Aufnahme: " + Get<string>(f, "hintText")); Get<Bitmap>(Get<Toast>(f, "hint"), "bmp").Save(Path.Combine(dir, "hinweis2.png"));
    mask().HandleKey(Keys.C, true, false); Pump(150); Ok(at() == 1 && mask() == null, "Kopieren ohne Merken zaehlt nicht");
    snapNow(); Pump(150); o = mask(); MethodInfo down = o.GetType().GetMethod("OnMouseDown", Any), wheel = o.GetType().GetMethod("OnMouseWheel", Any);
    down.Invoke(o, new object[] { new MouseEventArgs(MouseButtons.Middle, 1, 200, 200, 0) }); Pump(60); Ok(at() == 2 && Get<string>(f, "hintText").StartsWith("Leertaste"), "Mittlere Maustaste erkannt: " + Get<string>(f, "hintText")); Shot(f, "test2-2");
    // Leertaste: die Aufnahme laeuft versteckt weiter. Statt des Bildschirms kommen gezaehlte Farben.
    Recording rec2 = Get<Recording>(o, "rec"); int n0 = rec2.Count, shade = 0; Recording.Fake = delegate(byte[] p) { for (int i = 0; i < p.Length; i++) p[i] = (byte)shade; };
    shade = 10; o.BeginPeek(); Ok(!o.Visible, "Leertaste gehalten: Maske weg"); Pump(700); shade = 20; Pump(500); shade = 30; Pump(500); Ok(rec2.Count == n0 + 3, "Drei Aenderungen, drei neue Bilder: " + (rec2.Count - n0));
    o.EndPeek(true); Pump(80); Ok(o.Visible && rec2.Count == n0 + 3 && Get<int>(o, "idx") == n0 + 2, "Losgelassen ohne Aenderung: kein doppeltes Bild, das letzte wird gezeigt"); Ok(at() == 3 && Get<string>(f, "hintText").StartsWith("Strg+C"), "Leertaste erkannt: " + Get<string>(f, "hintText"));
    byte[] px = new byte[rec2.FrameBytes]; bool right = true; for (int i = 0; i < 3; i++) { rec2.Read(n0 + i, px); right &= px[0] == 10 * (i + 1) && px[px.Length - 1] == px[0]; } Ok(right, "Bilder in der richtigen Reihenfolge"); Ok(Get<System.Collections.IList>(o, "winLists").Count == 4, "Zu jedem neuen Bild eine Fensterliste");
    int c0 = rec2.Count; Pump(700); shade = 40; Pump(400); Ok(rec2.Count == c0, "Losgelassen: es wird nichts mehr aufgenommen");
    for (int i = 0; i < 40; i++) { shade = 50 + i; o.BeginPeek(); o.EndPeek(true); } Ok(rec2.Count == c0 + 40, "40-mal kurz getippt: 40 weitere Bilder, keine Obergrenze"); Shot(o, "leiste-voll");
    shade = 100; o.BeginPeek(); Pump(500); o.EndPeek(false); Pump(50); Ok(rec2.Count == c0 + 41 && o.Visible, "Sperrbildschirm mittendrin: Maske kommt zurueck");
    Recording.Fake = delegate { throw new IOException("Platte voll"); }; int c1 = rec2.Count; o.BeginPeek(); Pump(500); o.EndPeek(true); Pump(50); Ok(rec2.Count == c1 && o.Visible && Get<string>(o, "toastText").Contains("Platte voll"), "Aufnahme scheitert: Meldung statt Absturz"); Recording.Fake = null;
    wheel.Invoke(o, new object[] { new MouseEventArgs(MouseButtons.None, 0, 200, 200, -120) }); wheel.Invoke(o, new object[] { new MouseEventArgs(MouseButtons.None, 0, 200, 200, -120) }); down.Invoke(o, new object[] { new MouseEventArgs(MouseButtons.Middle, 1, 200, 200, 0) }); Pump(60);
    // Ein fremdes Fenster liegt vor dem Tutorial, wie nach einem Wechsel mit der Leertaste
    Process other = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "fremd") { UseShellExecute = false }); IntPtr oh = IntPtr.Zero; Until(delegate { other.Refresh(); return (oh = FindWindow(null, "Fremdes Fenster")) != IntPtr.Zero; }, 8000); Pump(200);
    SetWindowPos(oh, IntPtr.Zero, 0, 0, 0, 0, 0x13); Ok(Above(oh, f.Handle), "Fremdes Fenster liegt vor dem Tutorial");
    o.HandleKey(Keys.C, true, false); Pump(200); Ok(Above(f.Handle, oh) && !f.TopMost, "Nach dem Kopieren: Tutorial wieder vorn, aber nicht dauerhaft"); Ok(Get<int>(f, "part") == 2, "Gleich weiter zum Einfuegen"); Shot(f, "paste-0");
    Key(f, Keys.Enter); Ok(Get<int>(f, "part") == 2, "Enter ueberspringt das Einfuegen nicht aus Versehen");
    Key(f, Keys.Control | Keys.V); int many = Clipboard.GetFileDropList().Count; Ok(Get<int>(f, "pastedAll") == many && Get<List<Image>>(f, "pasted").Count == many && !Get<System.Windows.Forms.Timer>(f, "ball").Enabled, "Eingefuegt: " + many + " Bilder, Bewegung ruht"); Shot(f, "paste-viele");
    System.Collections.Specialized.StringCollection was = Clipboard.GetFileDropList(), eight = new System.Collections.Specialized.StringCollection(); foreach (string p in pics) eight.Add(p); eight.Add(pics[0]); eight.Add(Path.Combine(dir, "log.txt")); Clipboard.SetFileDropList(eight);
    Key(f, Keys.Control | Keys.V); Ok(Get<int>(f, "pastedAll") == 7 && Get<List<Image>>(f, "pasted").Count == 6, "Sieben Bilder und eine Textdatei: 7 gezaehlt, 6 gezeigt"); Shot(f, "paste-sieben");
    using (Image one = Image.FromFile(pics[0])) Clipboard.SetImage(one); Key(f, Keys.Control | Keys.V); Ok(Get<int>(f, "pastedAll") == 1, "Ein Bild eingefuegt"); Shot(f, "paste-eins");
    Clipboard.SetText("kein Bild"); Key(f, Keys.Control | Keys.V); Ok(Get<int>(f, "pastedAll") == 0 && Get<List<Image>>(f, "pasted") != null, "Text in der Zwischenablage: Hinweis"); foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); f.Pick(Theme.All[2]); Shot(f, "paste-leer-" + lang); } f.Pick(Theme.All[0]); Clipboard.SetFileDropList(was);
    // Im normalen Betrieb bleibt das Fenster, wo es ist
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 1 }); snapNow(); Pump(100); f.WindowState = FormWindowState.Minimized; mask().HandleKey(Keys.Escape, false, false); Pump(150); Ok(f.WindowState == FormWindowState.Minimized, "Ausserhalb der Uebung draengt sich nichts vor"); f.WindowState = FormWindowState.Normal; Pump(100); other.Kill(); other.WaitForExit();
    f.GetType().GetField("part", Any).SetValue(f, 1); f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 3 }); Ok(at() == 4 && Clipboard.GetFileDropList().Count >= 2, "Alle gemerkten Bilder in der Zwischenablage: " + Clipboard.GetFileDropList().Count);
    // Maske waehrend des Haltens geschlossen: der Aufnahme-Thread endet, die Datei ist weg
    Recording.Fake = delegate(byte[] p) { p[0]++; }; snapNow(); Pump(100); o = mask(); Recording rec3 = Get<Recording>(o, "rec"); o.BeginPeek(); Pump(500); o.Close(); Pump(100); Ok(Get<Thread>(rec3, "roller") == null && Get<FileStream>(rec3, "fs") == null && mask() == null, "Geschlossen beim Halten: alles aufgeraeumt"); Recording.Fake = null;
    typeof(App).GetMethod("ShowHistory", Any).Invoke(app, null); Pump(200); Ok(Get<HistoryForm>(app, "history") != null, "Verlauf geht auf"); Get<HistoryForm>(app, "history").Close(); Shot(f, "test-fertig");
    foreach (string lang in new string[] { "en", "es", "de" }) foreach (int t in lang == "de" ? new int[] { 0, 1, 2, 3, 4 } : new int[] { 0, 2 }) { L.Use(lang); f.Pick(Theme.All[t]); for (int p = 0; p < 6; p++) { f.GetType().GetField("part", Any).SetValue(f, p); Shot(f, "rundgang" + p + "-" + lang + "-" + t); } }
    // Bewegung: jeden Schritt als den aktuellen zeigen, mehrere Zeitpunkte und Designs
    bool[] saved = (bool[])Get<bool[]>(f, "did").Clone(); bool[] didNow = Get<bool[]>(f, "did");
    foreach (int t in new int[] { 0, 1, 2, 3, 4 }) { f.Pick(Theme.All[t]); for (int st = 0; st < 8; st++) { for (int i = 0; i < 8; i++) didNow[i] = i < st; f.GetType().GetField("part", Any).SetValue(f, st / 4); SetupForm.Still = 880; f.Invalidate(); using (Bitmap b2 = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b2, new Rectangle(0, 0, f.Width, f.Height)); b2.Save(Path.Combine(dir, "dreid-" + t + "-" + st + ".png")); } } }
    SetupForm.Still = -1;
    // Last: eine Sekunde lang so oft zeichnen wie der Timer
    Process me = Process.GetCurrentProcess(); Stopwatch sw = Stopwatch.StartNew(); using (Bitmap b2 = new Bitmap(f.Width, f.Height)) for (int i = 0; i < 25; i++) f.DrawToBitmap(b2, new Rectangle(0, 0, f.Width, f.Height)); log.WriteLine("       25 volle Bilder in " + sw.ElapsedMilliseconds + " ms");
    saved.CopyTo(didNow, 0);
    f.Pick(Theme.All[0]); f.GetType().GetField("part", Any).SetValue(f, 1);
    Key(f, Keys.Enter); Ok(Get<int>(f, "part") == 2, "Weiter zum Einfuegen"); Key(f, Keys.Control | Keys.V); for (int p = 3; p < 6; p++) { Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 3 && Get<int>(f, "part") == p, "Rundgang Teil " + p); }
    f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "part") == 4, "Rundgang: zurueck"); Key(f, Keys.Enter);
    Key(f, Keys.Enter); Ok(Get<int>(f, "page") == 4, "Rundgang fertig: weiter zu den Extras");
    f.GetType().GetMethod("Back", Any).Invoke(f, null); Ok(Get<int>(f, "page") == 3 && Get<int>(f, "part") == 5, "Von den Extras zurueck in den Rundgang"); Shot(f, "x");
    foreach (object o2 in Get<System.Collections.IList>(f, "spots")) if (Get<string>(o2, "Id") == "skip") { Get<Action>(o2, "Do")(); break; } Ok(Get<int>(f, "page") == 4, "Rundgang laesst sich ueberspringen");
    f.GetType().GetMethod("Way", Any).Invoke(f, new object[] { true }); Shot(f, "x"); snapNow(); Until(delegate { return mask() != null; }, 8000); mask().HandleKey(Keys.C, true, false); Pump(200); Ok(at() == 4, "Sofort kopiert: Schritte davor gelten als erledigt"); Cfg.Seconds = 0; f.GetType().GetMethod("Way", Any).Invoke(f, new object[] { true });
    snapNow(); Until(delegate { return mask() != null; }, 8000); Pump(100); Ok(at() == 2, "Einzelbild: Mausrad-Schritt entfaellt"); mask().HandleKey(Keys.Escape, false, false); Pump(100); Cfg.Seconds = 3;
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 1 }); Shot(f, "x");
    foreach (Theme t in Theme.All) { f.Pick(t); double con = (double)typeof(Theme).GetMethod("Ratio", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { Ui.OnAccent, Ui.Accent }); Ok(Theme.Now == t && Cfg.Theme == t.Id && con >= 4.5, "Design " + t.Id + ", Schrift auf Knopf " + con.ToString("0.0") + ":1"); Shot(f, "design-" + t.Id); }
    f.Pick(Theme.All[0]); Pump(50);
    Key(f, Keys.Tab); Key(f, Keys.Tab); Key(f, Keys.Space); Ok(Theme.Now == Theme.All[1], "Tastatur: Tab und Leertaste waehlen ein Design"); f.Pick(Theme.All[0]);
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 4 }); Shot(f, "extras-leer"); Ok(Get<bool[]>(f, "want")[0] && !Get<bool[]>(f, "want")[1] && Get<int>(f, "keyMods") == Hot.Win && Count(Packs.Folder) == 0, "Erstes Mal: Verlauf vorab angehakt mit Win+V, Verkleinerer nicht, noch nichts geladen");
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); foreach (Theme t in Theme.All) { f.Pick(t); Shot(f, "empfohlen-" + t.Id + "-" + lang); } } f.Pick(Theme.All[0]); Shot(f, "x");
    Key(f, Keys.Tab); Key(f, Keys.Space); Key(f, Keys.Tab); Key(f, Keys.Space);
    bool[] want = Get<bool[]>(f, "want"); Ok(want[0] && !want[1], "Tastatur: Haken gesetzt, dann die Taste gewaehlt"); for (int i = 0; i < 2; i++) want[i] = true; f.Invalidate(); Shot(f, "extras-gewaehlt"); Ok(Get<int>(f, "keyMods") == Hot.Win, "Vorgabe: Win+V");
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); foreach (int t in new int[] { 1, 2, 0 }) { f.Pick(Theme.All[t]); Shot(f, "extras-" + lang + "-" + t); } }
    Click(f, "key2"); hk = Get<HotkeyForm>(app, "hotDlg"); hk.Got(Hot.Vk, Hot.Mods); Ok(Get<HotkeyForm>(app, "hotDlg") != null, "Aufnahmetaste ist fuer den Verlauf schon belegt"); hk.Got(0x43, Hot.Alt | Hot.Win); Pump(80); Ok(Get<int>(f, "keyVk") == 0x43, "Eigene Taste fuer den Verlauf"); Shot(f, "extras-eigene");
    Click(f, "key0"); Ok(Get<int>(f, "keyMods") == Hot.Win && want[0], "Win+V angeklickt, Haken bleibt"); Shot(f, "extras-winv");
    Func<bool> idle = delegate { return Get<string>(f, "busy") == null; };

    // Ohne Internet: Verbindung laeuft gegen eine geschlossene Tuer
    IWebProxy proxy = WebRequest.DefaultWebProxy; WebRequest.DefaultWebProxy = new WebProxy("127.0.0.1", 9);
    f.GetType().GetField("focus", Any).SetValue(f, null); Key(f, Keys.Enter); Ok(Until(idle, 20000) && Get<string>(f, "error") == L.SetupNoNet, "Ohne Internet: Meldung, kein Absturz"); Shot(f, "ohne-internet"); Click(f, "later"); Ok(Get<int>(f, "page") == 5, "Ohne Internet: mit Spaeter geht es zur Schlussseite"); f.GetType().GetMethod("Back", Any).Invoke(f, null); Shot(f, "x");
    Ok(Count(Packs.Folder) == 0, "Ohne Internet: nichts geschrieben"); WebRequest.DefaultWebProxy = proxy;

    // Falsche Datei: nichts landet auf der Platte, auch nicht die gute erste
    Packs.Source = delegate(string n) { byte[] x = File.ReadAllBytes(Path.Combine(rel, n)); if (n == "Shrink.dll") x[500] ^= 1; return x; };
    Ok(Fails<InvalidDataException>(delegate { Packs.Get(Packs.All[1], Never); }) && Count(Packs.Folder) == 0, "Falsche Pruefsumme: nichts geschrieben");
    Packs.Source = delegate(string n) { byte[] x = File.ReadAllBytes(Path.Combine(rel, n)); x[500] ^= 1; return x; };
    Key(f, Keys.Enter); Ok(Until(idle, 5000) && (Get<string>(f, "error") ?? "").StartsWith(L.BadSum("Clipboard.dll")), "Falsche Pruefsumme: Meldung"); Shot(f, "falsche-datei");

    // Veraltetes Extra, noch nicht geladen: wird erkannt und sofort getauscht
    Directory.CreateDirectory(Packs.Folder); File.WriteAllText(Packs.All[0].Dll, "alt"); Ok(Packs.All[0].Old, "Altes Extra erkannt"); Packs.Source = delegate(string n) { return File.ReadAllBytes(Path.Combine(rel, n)); };
    Ok(Packs.Get(Packs.All[0], Never) && !Packs.All[0].Old && !Packs.All[0].Waits, "Altes Extra sofort getauscht"); File.WriteAllText(Packs.All[0].Dll + ".new", "fremd"); Packs.SwapAll(); Ok(!Packs.All[0].Waits && !Packs.All[0].Old, "Falsche .new-Datei wird verworfen"); File.Delete(Packs.All[0].Dll);
    Packs.Source = delegate(string n) { Thread.Sleep(300); return File.ReadAllBytes(Path.Combine(rel, n)); };
    Key(f, Keys.Enter); Pump(100); Shot(f, "laedt"); Ok(Until(delegate { return Get<int>(f, "page") == 5; }, 8000), "Laden klappt, Schlussseite"); Shot(f, "schluss-tour");
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); foreach (Theme t in Theme.All) { f.Pick(t); Shot(f, "schluss-" + t.Id + "-" + lang); } } f.Pick(Theme.All[0]); Shot(f, "x");
    Click(f, "settings"); SettingsForm sf = Get<SettingsForm>(app, "settings"); Ok(sf != null && Form(app) == f && !App.AutostartOn(), "Knopf oeffnet die Einstellungen, die Einrichtung bleibt"); sf.Close(); Pump(50); Shot(f, "x");
    Ok(Auto(f) && !App.AutostartOn(), "Autostart vorausgewaehlt, aber noch nicht eingetragen"); Click(f, "auto"); Ok(!Auto(f), "Klick nimmt den Haken weg"); Shot(f, "schluss-ohne"); Key(f, Keys.Tab); Key(f, Keys.Tab); Key(f, Keys.Space); Ok(Auto(f) && !App.AutostartOn() && Get<int>(f, "page") == 5, "Tastatur: Tab und Leertaste setzen den Haken"); Click(f, "news"); Shot(f, "schluss-beide"); Ok(!Cfg.Updates, "Update-Haken gilt noch nicht"); Set0(f); Key(f, Keys.Enter); Ok(App.AutostartOn(), "Fertig traegt den Autostart ein"); Ok(Cfg.Updates && Ini().Contains("Updates=1"), "Fertig schaltet die Suche nach Updates ein"); Cfg.Updates = false; Cfg.Save(); App.Writes = 0; Ok(Form(app) == null, "Fertig schliesst das Fenster");
    Ok(File.Exists(Packs.All[0].Dll) && File.Exists(Packs.All[1].Dll) && Count(Packs.Folder) >= 3 && Directory.GetFiles(Packs.Folder, "*.new", SearchOption.AllDirectories).Length == 0, "Dateien liegen da");
    AddonHost clip = Addons.Find(0x56) ?? null; List<AddonHost> all = (List<AddonHost>)typeof(Addons).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
    Ok(all.Count == 2 && all[0].Addon != null && all[1].Addon != null, "Beide Extras laufen ohne Neustart: " + all[0].Error + all[1].Error); Ok(all[0].Vk == 0x56 && all[0].Mods == Hot.Win && File.ReadAllText(Path.Combine(Packs.Folder, "Clipboard.ini")).Contains("Hotkey="), "Verlauf liegt auf " + all[0].KeyName);
    // Der Tastatur-Hook selbst; auf der unsichtbaren Flaeche ist die Win-Taste nie gedrueckt, darum hier V ohne Win
    AddonHost ch = all[0]; Func<int, bool> eats = delegate(int msg) { IntPtr mem = Marshal.AllocHGlobal(32); Marshal.WriteInt32(mem, 0x56); IntPtr res = (IntPtr)typeof(App).GetMethod("HookCb", Any).Invoke(app, new object[] { 0, (IntPtr)msg, mem }); Marshal.FreeHGlobal(mem); return res == (IntPtr)1; };
    ch.Mods = 0; bool ate = eats(0x100); Pump(300); bool opened = Application.OpenForms.Count > 0; ate &= eats(0x101); Ok(ate && opened, "Taste gehoert Snipshot, sein Verlauf geht auf"); ch.Turn(false); Pump(100); Ok(!eats(0x100) && !eats(0x101), "Abgeschaltet: die Taste geht wieder an Windows"); ch.Turn(true); Ok(ch.Vk == 0x56 && ch.Mods == Hot.Win, "Wieder an: Win+V gemerkt");
    string args = Path.Combine(Packs.Folder, "Shrink\\args.txt"); Ok(Until(delegate { return File.Exists(args); }, 3000) && File.ReadAllText(args).Trim() == "/menu-on", "Rechtsklick wird eingeschaltet (Attrappe)");
    Ok(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "snipshot.ini")).Contains("Setup=1"), "Gemerkt: Einrichtung war da");
    // Fuer Discord: Passendes gleich in die Zwischenablage, Grosses an den Verkleinerer (Attrappe schreibt args.txt)
    Ok(Discord.On, "Discord beim Teilen da"); List<string> two2 = new List<string>(); two2.Add(pics[0]); two2.Add(pics[1]); Ok(Discord.Copy(two2) && Clipboard.GetFileDropList().Count == 2, "Passt schon: 2 Bilder in der Zwischenablage");
    snapNow(); Pump(150); o = mask(); Clipboard.Clear(); o.HandleKey(Keys.S, false, true); Pump(300); Ok(mask() == null && Clipboard.ContainsImage(), "Umschalt+S in der Maske");
    snapNow(); Pump(150); o = mask(); o.GetType().GetMethod("ShareMenu", Any).Invoke(o, null); Pump(100); ContextMenuStrip sm = Get<ContextMenuStrip>(o, "shareMenu"); Ok(sm != null && sm.Items.Count == 2, "Knopf zeigt zwei Wege"); if (sm != null) using (Bitmap mb = new Bitmap(sm.Width, sm.Height)) { sm.DrawToBitmap(mb, new Rectangle(Point.Empty, sm.Size)); mb.Save(Path.Combine(dir, "teilen-menue.png")); }
    o.HandleKey(Keys.Escape, false, false); Pump(100); Ok(mask() != null && Get<ContextMenuStrip>(o, "shareMenu") == null, "Esc schliesst nur das Menue"); o.HandleKey(Keys.Escape, false, false); Pump(100);
    string ini2 = Path.Combine(Packs.Folder, "Shrink\\shrink.ini"), large = Path.Combine(dir, "gross.png"); File.WriteAllText(ini2, "Target=1"); File.WriteAllBytes(large, new byte[1500000]); two2[1] = large; File.Delete(args); Ok(!Discord.Copy(two2) && Until(delegate { return File.Exists(args); }, 3000), "Zu gross: Verkleinerer startet"); Pump(200); string given = File.ReadAllText(args); Ok(given.Contains(pics[0]) && given.Contains("Snipshot-Discord-Test\\gross.png") && !given.Contains(large), "Grosses als Kopie, Kleines im Original"); File.Delete(ini2);
    // Aufraeumen: was in der Zwischenablage liegt, bleibt, der Rest geht
    string tmp = Path.Combine(Path.GetTempPath(), "Snipshot-Discord-Test"), kept = Path.Combine(tmp, "bleibt.jpg"); File.WriteAllText(kept, "x"); System.Collections.Specialized.StringCollection drop = new System.Collections.Specialized.StringCollection(); drop.Add(kept); Clipboard.SetFileDropList(drop);
    bool real; using (Mutex mx = new Mutex(true, "SnipshotShrink", out real)) { Discord.Clean(); Ok(Directory.GetFiles(tmp).Length == 2, "Verkleinerer offen: nichts wird geloescht"); }
    Discord.Clean(); Ok(Directory.GetFiles(tmp).Length == 1 && File.Exists(kept), "Aufgeraeumt, nur das in der Zwischenablage bleibt"); Clipboard.Clear(); Discord.Clean(); Ok(Directory.GetFiles(tmp).Length == 0, "Danach ist der Ordner leer");
    typeof(App).GetMethod("ShowHistory", Any).Invoke(app, null); Pump(200); HistoryForm hf = Get<HistoryForm>(app, "history"); Clipboard.Clear(); hf.GetType().GetField("cur", Any).SetValue(hf, 0); Key(hf, Keys.Shift | Keys.S); Pump(200); Ok(Clipboard.ContainsImage(), "Umschalt+S im Verlauf"); if (Get<HistoryForm>(app, "history") != null) Get<HistoryForm>(app, "history").Close();
    all[1].Turn(false); Ok(!Discord.On, "Extra aus: Eintrag fehlt"); all[1].Turn(true);
    // Hilfe: Snipshot und jedes Extra zeigen auf ihr eigenes Repo
    List<string> urls = new List<string>(); Action<string> openOld = Help.Open; Help.Open = delegate(string u) { urls.Add(u); };
    typeof(App).GetMethod("BuildMenu", Any).Invoke(app, null); ContextMenuStrip tm = Get<NotifyIcon>(app, "tray").ContextMenuStrip;
    int entries = 0; foreach (ToolStripItem i in tm.Items) if (i is ToolStripMenuItem) entries++; Ok(entries == 6, "Tray-Menue hat sechs Eintraege: " + entries); tm.PerformLayout(); using (Bitmap mb = new Bitmap(tm.PreferredSize.Width, tm.PreferredSize.Height)) { tm.Size = mb.Size; tm.DrawToBitmap(mb, new Rectangle(Point.Empty, mb.Size)); mb.Save(Path.Combine(dir, "tray-menue.png")); }
    Action<ToolStripItemCollection> press = null; press = delegate(ToolStripItemCollection c) { foreach (ToolStripItem i in c) { ToolStripMenuItem x = i as ToolStripMenuItem; if (x == null) continue; if (x.Text == L.Help) foreach (ToolStripItem y in x.DropDownItems) y.PerformClick(); } };
    press(tm.Items); foreach (AddonHost ah in all) using (ContextMenuStrip own = ah.Items()) press(own.Items); Help.Open = openOld; foreach (string u in urls) log.WriteLine("       " + u);
    Einstellungen(app, all, tm);
    Ok(urls.Count == 9 && urls.FindAll(delegate(string u) { return u.Contains("/snipshot/"); }).Count == 3 && urls.FindAll(delegate(string u) { return u.Contains("/snipshot-clipboard/"); }).Count == 3 && urls.FindAll(delegate(string u) { return u.Contains("/snipshot-shrink/"); }).Count == 3, "Hilfe-Links: " + urls.Count); int langNow = L.Lang; string[] ends = { "README.de.md", "README.md", "README.es.md" }; int[] codes = { L.De, L.En, L.Es }; bool langOk = true; for (int i = 0; i < 3; i++) { L.Lang = codes[i]; langOk &= Help.Read("snipshot").EndsWith("/" + ends[i]); } L.Lang = langNow; Ok(langOk && !urls.Exists(delegate(string u) { return u.Contains("auto"); }), "Anleitung in der Sprache der App");
    foreach (ToolStripItem i in tm.Items) if (i.Text == L.Help) { ToolStripDropDown dd = ((ToolStripMenuItem)i).DropDown; dd.Renderer = tm.Renderer; dd.PerformLayout(); using (Bitmap mb = new Bitmap(dd.PreferredSize.Width, dd.PreferredSize.Height)) { dd.Size = mb.Size; dd.DrawToBitmap(mb, new Rectangle(Point.Empty, mb.Size)); mb.Save(Path.Combine(dir, "hilfe-menue.png")); } }
    // Erneut oeffnen: Haken stimmen, Abwaehlen schaltet ab
    app.GetType().GetMethod("ShowSetup", Any).Invoke(app, null); f = Form(app); f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 4 }); Shot(f, "extras-da");
    want = Get<bool[]>(f, "want"); Ok(want[0] && want[1], "Erneut offen: beide angehakt"); Ok(Get<int>(f, "keyMods") == Hot.Win, "Erneut offen: Win+V gewaehlt"); Click(f, "key1"); f.GetType().GetMethod("Next", Any).Invoke(f, null); Key(f, Keys.Enter); Ok(all[0].Mods == (Hot.Alt | Hot.Win), "Zurueckgestellt: Win+V gehoert wieder Windows"); app.GetType().GetMethod("ShowSetup", Any).Invoke(app, null); f = Form(app); f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 4 }); Shot(f, "x"); want = Get<bool[]>(f, "want"); want[0] = false; Key(f, Keys.Enter); Shot(f, "schluss"); Ok(Auto(f), "Erneut offen: Haken zeigt den Autostart"); Key(f, Keys.Enter); Ok(!Cfg.Updates, "Ohne Haken bleibt die Suche nach Updates aus"); Ok(App.AutostartOn() && App.Writes == 0, "Vorhandener Eintrag wird nicht neu geschrieben"); Ok(Form(app) == null && all[0].Addon == null && all[1].Addon != null, "Abgewaehltes wird ausgeschaltet");
    all[0].Turn(true); app.GetType().GetMethod("ExitThreadCore", Any).Invoke(app, null);
    // Zweiter Start: kein Fenster, Extras wieder da (all wird dafuer geleert)
    all.Clear(); Cfg.Setup = false; Cfg.Load(); App two = new App(); Pump(400); Ok(Form(two) == null, "Zweiter Start ohne Einrichtung"); Ok(all.Count == 2 && all[0].Addon != null && all[1].Addon != null, "Zweiter Start laedt die Extras");
    // Geladenes Extra veraltet: Meldung einmal je Version, Tausch erst beim naechsten Start
    string sh = Path.Combine(Packs.Folder, "Shrink\\Snipshot-Shrink.exe"); byte[] good = File.ReadAllBytes(sh); using (FileStream fs = new FileStream(sh, FileMode.Append)) fs.WriteByte(0); int told = 0;
    Addons.Check(delegate { told++; }); Until(delegate { return told > 0; }, 3000); Addons.Check(delegate { told++; }); Pump(500); Ok(told == 1 && all[1].Old && !all[0].Old, "Veraltet: genau eine Meldung");
    two.GetType().GetMethod("ShowSetup", Any).Invoke(two, null); f = Form(two); f.Extras(); Shot(f, "extras-alt"); f.GetType().GetMethod("Next", Any).Invoke(f, null); Pump(200); Ok(Packs.All[1].Old, "Ohne Klick wird nichts ersetzt"); f.Extras(); Click(f, "new1"); Shot(f, "extras-neu"); Key(f, Keys.Enter); Ok(Until(delegate { return Get<int>(f, "page") == 5; }, 5000) && Packs.All[1].Waits && !all[1].Old, "Geladen, wartet auf den naechsten Start"); f.Extras(); Shot(f, "extras-wartet"); f.Close();
    // Abgeschalteter Autostart bleibt aus; wer die erste Einrichtung vorher schliesst, bekommt keinen
    App.SetAutostart(false); App.Writes = 0; MethodInfo open = two.GetType().GetMethod("ShowSetup", Any), go = typeof(SetupForm).GetMethod("Go", Any); open.Invoke(two, null); f = Form(two); go.Invoke(f, new object[] { 5 }); Shot(f, "x"); Ok(!Auto(f), "Erneut offen: abgeschaltet heisst kein Haken"); Key(f, Keys.Enter); Ok(!App.AutostartOn() && App.Writes == 0, "Fertig laesst ihn aus");
    Cfg.Setup = false; open.Invoke(two, null); f = Form(two); go.Invoke(f, new object[] { 5 }); Shot(f, "x"); Ok(Auto(f), "Erstes Mal: Haken da"); Click(f, "news"); f.Close(); Pump(50); Ok(!App.AutostartOn() && !Cfg.Updates, "Vorher geschlossen: kein Autostart, keine Suche");
    all[0].Turn(false); foreach (bool erst in new bool[] { true, false }) { Cfg.Setup = !erst; open.Invoke(two, null); f = Form(two); Ok(!Get<bool[]>(f, "want")[0], "Abgeschalteter Verlauf bleibt ohne Haken, erste Einrichtung: " + erst); f.Close(); Pump(50); } all[0].Turn(true);
    Packs.SwapAll(); Ok(Packs.All[1].Waits, "In Benutzung: nichts wird halb getauscht");
    two.GetType().GetMethod("ExitThreadCore", Any).Invoke(two, null);
  }
}
