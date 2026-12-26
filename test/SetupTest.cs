// Prueft Einrichtung und Nachladen auf einer eigenen Window Station (unsichtbar, eigene Zwischenablage). Start: test\setup.ps1
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Net; using System.Reflection; using System.Threading; using System.Windows.Forms;
static class SetupTest {
  static StreamWriter log; static int bad; static string dir, rel;
  static void Ok(bool b, string what) { log.WriteLine((b ? "ok     " : "FEHLER ") + what); log.Flush(); if (!b) bad++; }
  static void Pump(int ms) { Stopwatch s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
  static bool Until(Func<bool> b, int ms) { Stopwatch s = Stopwatch.StartNew(); while (!b() && s.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } return b(); }
  const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
  static T Get<T>(object o, string n) { return (T)o.GetType().GetField(n, Any).GetValue(o); }
  static void Key(Form f, Keys k) { f.GetType().GetMethod("ProcessCmdKey", Any).Invoke(f, new object[] { new Message(), k }); Pump(30); }
  static void Shot(Form f, string name) { Pump(60); using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, name + ".png")); } }
  static bool Fails<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
  static bool Never() { return false; }
  static int Count(string d) { return Directory.Exists(d) ? Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length : 0; }
  [STAThread] static int Main(string[] a) {
    dir = a[0]; rel = a[1]; log = new StreamWriter(Path.Combine(dir, "log.txt"));
    try { Run(a[2]); } catch (Exception ex) { log.WriteLine("ABSTURZ " + ex); bad++; }
    log.WriteLine("Fehler: " + bad); log.Close(); return bad;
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
    foreach (string lang in new string[] { "en", "es", "de" }) { L.Use(lang); f.Dress(); for (int p = 0; p < 3; p++) { f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { p }); Shot(f, "seite" + (p + 1) + "-" + lang); } }
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 1 }); Pump(50);
    foreach (Theme t in Theme.All) { f.Pick(t); Ok(Theme.Now == t && Cfg.Theme == t.Id, "Design " + t.Id); Shot(f, "design-" + t.Id); }
    f.Pick(Theme.All[0]); Pump(50);
    Key(f, Keys.Tab); Key(f, Keys.Tab); Key(f, Keys.Space); Ok(Theme.Now == Theme.All[1], "Tastatur: Tab und Leertaste waehlen ein Design"); f.Pick(Theme.All[0]);
    f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 2 }); Shot(f, "extras-leer");
    Key(f, Keys.Tab); Key(f, Keys.Space); Key(f, Keys.Tab); Key(f, Keys.Space);
    bool[] want = Get<bool[]>(f, "want"); Ok(want[0] && want[1], "Beide Extras angehakt"); Shot(f, "extras-gewaehlt");
    Func<bool> idle = delegate { return Get<string>(f, "busy") == null; };

    // Ohne Internet: Verbindung laeuft gegen eine geschlossene Tuer
    IWebProxy proxy = WebRequest.DefaultWebProxy; WebRequest.DefaultWebProxy = new WebProxy("127.0.0.1", 9);
    f.GetType().GetField("focus", Any).SetValue(f, null); Key(f, Keys.Enter); Ok(Until(idle, 20000) && Get<string>(f, "error") == L.SetupNoNet, "Ohne Internet: Meldung, kein Absturz"); Shot(f, "ohne-internet");
    Ok(Count(Packs.Folder) == 0, "Ohne Internet: nichts geschrieben"); WebRequest.DefaultWebProxy = proxy;

    // Falsche Datei: nichts landet auf der Platte, auch nicht die gute erste
    Packs.Source = delegate(string n) { byte[] x = File.ReadAllBytes(Path.Combine(rel, n)); if (n == "Shrink.dll") x[500] ^= 1; return x; };
    Ok(Fails<InvalidDataException>(delegate { Packs.Get(Packs.All[1], Never); }) && Count(Packs.Folder) == 0, "Falsche Pruefsumme: nichts geschrieben");
    Packs.Source = delegate(string n) { byte[] x = File.ReadAllBytes(Path.Combine(rel, n)); x[500] ^= 1; return x; };
    Key(f, Keys.Enter); Ok(Until(idle, 5000) && (Get<string>(f, "error") ?? "").StartsWith(L.BadSum("Clipboard.dll")), "Falsche Pruefsumme: Meldung"); Shot(f, "falsche-datei");

    Packs.Source = delegate(string n) { Thread.Sleep(300); return File.ReadAllBytes(Path.Combine(rel, n)); };
    Key(f, Keys.Enter); Pump(100); Shot(f, "laedt"); Ok(Until(delegate { return Form(app) == null; }, 8000), "Laden klappt, Fenster schliesst sich");
    Ok(File.Exists(Packs.All[0].Dll) && File.Exists(Packs.All[1].Dll) && Count(Packs.Folder) >= 3 && Directory.GetFiles(Packs.Folder, "*.part", SearchOption.AllDirectories).Length == 0, "Dateien liegen da");
    AddonHost clip = Addons.Find(0x56) ?? null; List<AddonHost> all = (List<AddonHost>)typeof(Addons).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
    Ok(all.Count == 2 && all[0].Addon != null && all[1].Addon != null, "Beide Extras laufen ohne Neustart: " + all[0].Error + all[1].Error); Ok(all[0].KeyName == L.PackText("Clipboard").Substring(0, all[0].KeyName.Length), "Taste im Text stimmt: " + all[0].KeyName);
    string args = Path.Combine(Packs.Folder, "Shrink\\args.txt"); Ok(Until(delegate { return File.Exists(args); }, 3000) && File.ReadAllText(args).Trim() == "/menu-on", "Rechtsklick wird eingeschaltet (Attrappe)");
    Ok(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "snipshot.ini")).Contains("Setup=1"), "Gemerkt: Einrichtung war da");
    // Erneut oeffnen: Haken stimmen, Abwaehlen schaltet ab
    app.GetType().GetMethod("ShowSetup", Any).Invoke(app, null); f = Form(app); f.GetType().GetMethod("Go", Any).Invoke(f, new object[] { 2 }); Shot(f, "extras-da");
    want = Get<bool[]>(f, "want"); Ok(want[0] && want[1], "Erneut offen: beide angehakt"); want[0] = false; Key(f, Keys.Enter); Ok(Form(app) == null && all[0].Addon == null && all[1].Addon != null, "Abgewaehltes wird ausgeschaltet");
    all[0].Turn(true); app.GetType().GetMethod("ExitThreadCore", Any).Invoke(app, null);
    // Zweiter Start: kein Fenster, Extras wieder da (all wird dafuer geleert)
    all.Clear(); Cfg.Setup = false; Cfg.Load(); App two = new App(); Pump(400); Ok(Form(two) == null, "Zweiter Start ohne Einrichtung"); Ok(all.Count == 2 && all[0].Addon != null && all[1].Addon != null, "Zweiter Start laedt die Extras");
    two.GetType().GetMethod("ExitThreadCore", Any).Invoke(two, null);
  }
}
