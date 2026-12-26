// Snipshot-Shrink - macht Videos und Bilder so klein, dass sie in Discord passen.
// Aufruf: Rechtsklick auf die Datei, Dateien ins Fenster ziehen oder als Argumente mitgeben.
// /menu-on und /menu-off schalten den Eintrag im Rechtsklick-Menue. Bauen: build.ps1 (nur C# 5).
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Texte: Deutsch, Englisch, Spanisch
static class T
{
    static int lang = 1;

    // Sprache wie in Snipshot (snipshot.ini), sonst die von Windows
    public static void Init()
    {
        string code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        string ini = Beside("snipshot.ini");
        if (ini != null)
            try
            {
                foreach (string line in File.ReadAllLines(ini))
                    if (line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase) && line.Trim().Length == 11) code = line.Trim().Substring(9).ToLowerInvariant();
            }
            catch { }
        Use(code);
    }

    // Datei von Snipshot: im eigenen Ordner oder, als Addon in Addons\Shrink, bis zu zwei Ordner hoeher
    public static string Beside(string name)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        foreach (string up in new string[] { "", "..\\", "..\\..\\" })
            if (File.Exists(Path.Combine(dir, up + name))) return Path.Combine(dir, up + name);
        return null;
    }

    public static void Use(string code) { lang = code == "de" ? 0 : (code == "es" ? 2 : 1); }

    static string P(string de, string en, string es) { return lang == 0 ? de : (lang == 1 ? en : es); }
    static string F(string s, params object[] a) { return string.Format(CultureInfo.InvariantCulture, s, a); }

    public static string Title { get { return P("Verkleinern", "Shrink", "Reducir"); } }
    public static string Menu { get { return P("Für Discord verkleinern", "Shrink for Discord", "Reducir para Discord"); } }
    public static string Target { get { return P("Höchstens", "At most", "Máximo"); } }
    public static string Drop { get { return P("Videos oder Bilder hier hineinziehen", "Drop videos or images here", "Arrastra aquí vídeos o imágenes"); } }
    public static string AutoCopy { get { return P("Fertige Dateien gleich kopieren", "Copy finished files right away", "Copiar los archivos al terminar"); } }
    public static string MenuTick { get { return P("Eintrag im Rechtsklick-Menü", "Entry in the right-click menu", "Entrada en el menú contextual"); } }
    public static string Copy { get { return P("Kopieren", "Copy", "Copiar"); } }
    public static string Folder { get { return P("Im Ordner zeigen", "Show in folder", "Mostrar en carpeta"); } }
    public static string Waiting { get { return P("Wartet", "Waiting", "En espera"); } }
    public static string Fits { get { return P("passt schon, Original bleibt", "already fits, original kept", "ya cabe, se usa el original"); } }
    public static string Canceled { get { return P("Abgebrochen", "Canceled", "Cancelado"); } }
    public static string Copied { get { return P("Kopiert. In Discord mit Strg+V einfügen.", "Copied. Paste into Discord with Ctrl+V.", "Copiado. Pégalo en Discord con Ctrl+V."); } }
    public static string CopyFailed { get { return P("Die Zwischenablage ist gerade belegt.", "The clipboard is busy right now.", "El portapapeles está ocupado."); } }
    public static string Unknown { get { return P("Kein Video und kein Bild", "Not a video or an image", "No es un vídeo ni una imagen"); } }
    public static string CantRead { get { return P("Windows kann dieses Format nicht lesen", "Windows can't read this format", "Windows no puede leer este formato"); } }
    public static string NeedHevc { get { return P("HEVC-Video: braucht ffmpeg oder die HEVC-Erweiterung aus dem Microsoft Store", "HEVC video: needs ffmpeg or the HEVC extension from the Microsoft Store", "Vídeo HEVC: necesita ffmpeg o la extensión HEVC de Microsoft Store"); } }
    public static string NotSmall { get { return P("Ließ sich nicht klein genug machen", "Couldn't be made small enough", "No se pudo reducir lo suficiente"); } }
    public static string Moving { get { return P("Bewegte WebP-Bilder gehen noch nicht", "Animated WebP isn't supported yet", "WebP animado aún no es compatible"); } }
    public static string TooLong(int mb, int min) { return F(P("Zu lang: in {0} MB passen höchstens {1} Minuten", "Too long: {0} MB holds {1} minutes at most", "Demasiado largo: en {0} MB caben {1} minutos"), mb, min); }
    public static string Failed(string why) { return F(P("Ging nicht: {0}", "Failed: {0}", "Error: {0}"), why); }

    public static string Size(long bytes)
    {
        double mb = bytes / 1000000.0;
        string s = mb >= 100 ? mb.ToString("0", CultureInfo.InvariantCulture) : Math.Max(0.1, mb).ToString("0.0", CultureInfo.InvariantCulture);
        return (lang == 1 ? s : s.Replace('.', ',')) + " MB";
    }
}

static class Cfg
{
    public static int Target = 20;          // MB
    public static bool Copy = true;
    static string FileName { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shrink.ini"); } }

    public static void Load()
    {
        try
        {
            if (!File.Exists(FileName)) return;
            foreach (string line in File.ReadAllLines(FileName))
            {
                int n;
                if (line.StartsWith("Target=") && int.TryParse(line.Substring(7), out n) && n >= 1 && n <= 1000) Target = n;
                else if (line.StartsWith("Copy=")) Copy = line.Trim() != "Copy=0";
            }
        }
        catch { }
    }

    public static void Save()
    {
        try { File.WriteAllLines(FileName, new string[] { "Target=" + Target, "Copy=" + (Copy ? 1 : 0) }); }
        catch { }
    }
}

// Eintrag im Rechtsklick-Menue, nur fuer den eigenen Benutzer (HKCU), fuer alles, was Windows als Bild oder Video kennt
static class ShellMenu
{
    static readonly string[] Kinds = { "video", "image" };
    static string Key(string kind) { return @"Software\Classes\SystemFileAssociations\" + kind + @"\shell\SnipshotShrink"; }
    static string Command { get { return "\"" + Application.ExecutablePath + "\" \"%1\""; } }

    public static bool On
    {
        get
        {
            foreach (string k in Kinds)
                using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Key(k) + "\\command"))
                    if (r == null || (r.GetValue("") as string) != Command) return false;
            return true;
        }
        set
        {
            foreach (string k in Kinds)
                if (!value) Registry.CurrentUser.DeleteSubKeyTree(Key(k), false);
                else using (RegistryKey r = Registry.CurrentUser.CreateSubKey(Key(k)))
                {
                    r.SetValue("MUIVerb", T.Menu);
                    r.SetValue("Icon", Application.ExecutablePath);
                    r.SetValue("MultiSelectModel", "Player");       // auch bei mehr als 15 Dateien
                    using (RegistryKey c = r.CreateSubKey("command")) c.SetValue("", Command);
                }
            Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
    }
}

sealed class ShrinkForm : Form
{
    static readonly int[] Targets = { 10, 20, 50, 100 };
    const int MaxRows = 6;

    readonly List<Job> jobs = new List<Job>();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
    readonly int f;
    readonly Font font, bold, small;
    readonly List<KeyValuePair<Rectangle, Action>> hits = new List<KeyValuePair<Rectangle, Action>>();
    readonly ToolTip tip = new ToolTip();
    readonly Dictionary<string, Job> made = new Dictionary<string, Job>(StringComparer.OrdinalIgnoreCase);     // Grenze + Quelle -> fertig
    Thread worker;
    string note = "";
    int top;                                // erste sichtbare Zeile
    Point down;
    Job drag;
    bool menuOn, closed;

    public ShrinkForm()
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f = Math.Max(13, Math.Min(wa.Width, wa.Height) / 88);
        font = new Font(Ui.Face, f, FontStyle.Regular, GraphicsUnit.Pixel);
        bold = new Font(Ui.FaceStrong, f, FontStyle.Regular, GraphicsUnit.Pixel);
        small = new Font(Ui.Face, f * 0.88f, FontStyle.Regular, GraphicsUnit.Pixel);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Ui.Panel;
        Text = T.Title;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        DoubleBuffered = true;
        AllowDrop = true;
        KeyPreview = true;
        menuOn = ShellMenu.On;
        Fit();
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        tick.Interval = 100;
        tick.Tick += delegate { Invalidate(); };
    }

    int RowH { get { return f * 4; } }
    int HeadH { get { return f * 5; } }
    int FootH { get { return f * 8; } }
    int Rows { get { return Math.Max(2, Math.Min(MaxRows, jobs.Count)); } }
    void Fit() { ClientSize = new Size(f * 40, HeadH + Rows * RowH + FootH); }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitle(Handle);
    }

    public void Add(IEnumerable<string> paths)
    {
        foreach (string p in paths)
        {
            if (!File.Exists(p)) continue;
            bool have = false;
            foreach (Job o in jobs) if (string.Equals(o.Source, p, StringComparison.OrdinalIgnoreCase) && o.State <= Job.Running) have = true;
            if (have) continue;
            Job j;
            if (made.TryGetValue(Cfg.Target + "|" + p, out j) && File.Exists(j.Result) && !jobs.Contains(j)) { jobs.Add(j); continue; }
            j = new Job();
            j.Source = p;
            try { j.SourceSize = new FileInfo(p).Length; } catch { }
            jobs.Add(j);
        }
        top = Math.Max(0, jobs.Count - MaxRows);
        note = "";
        Fit();
        Next();
        Invalidate();
    }

    // Immer nur eine Datei auf einmal: Windows nutzt dafuer schon den ganzen Grafikchip
    void Next()
    {
        if (worker != null || closed) return;
        Job next = null;
        foreach (Job j in jobs) if (j.State == Job.Waiting) { next = j; break; }
        if (next == null)
        {
            tick.Stop();
            if (Cfg.Copy && Finished().Count > 0) CopyAll();
            Invalidate();
            return;
        }
        int mb = Cfg.Target;
        next.State = Job.Running;
        worker = new Thread((ThreadStart)delegate
        {
            Engine.Run(next, mb);
            try { BeginInvoke((MethodInvoker)delegate { worker = null; if (next.State == Job.Done) made[mb + "|" + next.Source] = next; Next(); }); } catch (InvalidOperationException) { }
        });
        worker.Priority = ThreadPriority.BelowNormal;
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();                     // kein Hintergrund-Faden: beim Schliessen raeumt er erst noch auf
        tick.Start();
    }

    void SetTarget(int mb)
    {
        if (mb == Cfg.Target) return;
        Cfg.Target = mb;
        Cfg.Save();
        // alles noch einmal, vom Original aus; was gerade laeuft, wird abgebrochen
        List<string> again = new List<string>();
        foreach (Job j in jobs)
        {
            if (j.State <= Job.Running) j.Cancel = true;
            if (!again.Contains(j.Source)) again.Add(j.Source);
        }
        jobs.Clear();
        Add(again);
    }

    List<string> Finished()
    {
        List<string> l = new List<string>();
        foreach (Job j in jobs) if ((j.State == Job.Done || j.State == Job.Fits) && File.Exists(j.Result) && !l.Contains(j.Result)) l.Add(j.Result);
        return l;
    }

    void CopyAll()
    {
        StringCollection c = new StringCollection();
        c.AddRange(Finished().ToArray());
        if (c.Count == 0) return;
        try
        {
            DataObject d = new DataObject();
            d.SetFileDropList(c);
            Clipboard.SetDataObject(d, true, 10, 50);
            note = T.Copied;
        }
        catch { note = T.CopyFailed; }
        Invalidate();
    }

    void ShowFolder()
    {
        List<string> l = Finished();
        if (l.Count == 0) return;
        IntPtr id;
        uint got;
        if (Native.SHParseDisplayName(l[l.Count - 1], IntPtr.Zero, out id, 0, out got) != 0) return;
        try { Native.SHOpenFolderAndSelectItems(id, 0, null, 0); }
        finally { System.Runtime.InteropServices.Marshal.FreeCoTaskMem(id); }
    }

    void Hit(Rectangle r, Action a) { hits.Add(new KeyValuePair<Rectangle, Action>(r, a)); }

    bool Hot(Rectangle r) { return r.Contains(PointToClient(Cursor.Position)); }

    static string Cut(Graphics g, string s, Font ft, float w)
    {
        if (Ui.TextW(g, s, ft) <= w) return s;
        int keep = s.Length;
        while (keep > 4 && Ui.TextW(g, s.Substring(0, keep / 2) + "…" + s.Substring(s.Length - keep / 2), ft) > w) keep--;
        return s.Substring(0, keep / 2) + "…" + s.Substring(s.Length - keep / 2);     // die Mitte weg, damit die Endung zu sehen bleibt
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Ui.Soft(g);
        hits.Clear();
        int m = f * 3 / 2, W = ClientSize.Width;

        // Ziel
        Ui.Str(g, T.Target, font, Ui.Sub, m, f * 1.4f, f * 2.2f);
        float x = m + Ui.TextW(g, T.Target, font) + f;
        foreach (int mb in Targets)
        {
            string s = mb + " MB";
            Rectangle r = new Rectangle((int)x, (int)(f * 1.4f), (int)Ui.TextW(g, s, bold) + f * 2, (int)(f * 2.2f));
            bool on = mb == Cfg.Target;
            Ui.FillRound(g, on ? Ui.Accent : (Hot(r) ? Ui.Key : Ui.Card), r, f * 0.5f);
            Ui.StrC(g, s, bold, on ? Ui.OnAccent : Ui.Text, r);
            int pick = mb;
            Hit(r, delegate { SetTarget(pick); });
            x = r.Right + f / 2;
        }

        // Dateien
        Rectangle list = new Rectangle(m, HeadH, W - 2 * m, Rows * RowH);
        Ui.FillRound(g, Ui.Card, list, f * 0.6f);
        if (jobs.Count == 0) Ui.StrC(g, T.Drop, font, Ui.Sub, list);
        for (int i = 0; i < Rows && top + i < jobs.Count; i++) Row(g, jobs[top + i], new Rectangle(list.X, list.Y + i * RowH, list.Width, RowH), i > 0);
        if (jobs.Count > MaxRows)
        {
            float h = (float)list.Height * MaxRows / jobs.Count;
            Ui.FillRound(g, Ui.White(60), new RectangleF(list.Right - f * 0.35f, list.Y + (float)list.Height * top / jobs.Count, f * 0.25f, h), f * 0.12f);
        }

        // Unten: Haken links, Knoepfe rechts
        int y = list.Bottom + f;
        Check(g, T.AutoCopy, Cfg.Copy, m, y, delegate { Cfg.Copy = !Cfg.Copy; Cfg.Save(); });
        Check(g, T.MenuTick, menuOn, m, y + f * 2, delegate
        {
            try { ShellMenu.On = !menuOn; } catch (Exception ex) { note = T.Failed(ex.Message); }
            menuOn = ShellMenu.On;
        });
        bool any = Finished().Count > 0;
        int bx = Knob(g, T.Copy, W - m, y + f / 4, any, CopyAll);
        Knob(g, T.Folder, bx - f / 2, y + f / 4, any, ShowFolder);
        Ui.Str(g, Cut(g, note, small, W - 2 * m), small, note == T.Copied ? Ui.Green : Ui.Sub, m, y + f * 4.4f, f * 1.8f);
    }

    int Knob(Graphics g, string s, int right, int y, bool on, Action a)
    {
        int w = (int)Ui.TextW(g, s, font) + f * 2;
        Rectangle r = new Rectangle(right - w, y, w, (int)(f * 2.4f));
        Ui.FillRound(g, on && Hot(r) ? Ui.Key : Ui.Card, r, f * 0.5f);
        Ui.EdgeRound(g, Ui.White(30), 1, r, f * 0.5f);
        Ui.StrC(g, s, font, on ? Ui.Text : Color.FromArgb(110, Ui.Sub), r);
        if (on) Hit(r, a);
        return r.X;
    }

    void Check(Graphics g, string s, bool on, int x, int y, Action a)
    {
        float b = f * 1.15f;
        Ui.CheckBox(g, on, on ? Ui.OnAccent : Ui.Sub, Math.Max(1.4f, f / 9f), new RectangleF(x, y + (f * 1.8f - b) / 2, b, b));
        Ui.Str(g, s, small, Ui.Text, x + f * 1.7f, y, f * 1.8f);
        Hit(new Rectangle(x, y, (int)(f * 1.7f + Ui.TextW(g, s, small)), f * 9 / 5), a);
    }

    void Row(Graphics g, Job j, Rectangle r, bool line)
    {
        if (line) Ui.Box(g, Ui.White(16), new RectangleF(r.X + f, r.Y, r.Width - 2 * f, 1));
        bool active = j.State <= Job.Running;
        int right = r.Right - f;
        if (active)
        {
            Rectangle c = new Rectangle(right - f * 2, r.Y + (r.Height - f * 2) / 2, f * 2, f * 2);
            if (Hot(c)) Ui.FillRound(g, Ui.Key, c, f * 0.4f);
            Ui.Icon(g, "L 30 30 70 70|L 70 30 30 70", Ui.Sub, Math.Max(1.4f, f / 9f), c.X, c.Y, c.Width);
            Hit(c, delegate { j.Cancel = true; if (j.State == Job.Waiting) j.State = Job.Canceled; });
            right = c.X - f / 2;
        }
        string side = T.Size(j.SourceSize) + (j.State == Job.Done ? " → " + T.Size(j.ResultSize) : "");
        float sw = Ui.TextW(g, side, bold);
        Ui.Str(g, side, bold, j.State == Job.Done || j.State == Job.Fits ? Ui.Green : Ui.Text, right - sw, r.Y + f * 0.5f, f * 1.6f);
        Ui.Str(g, Cut(g, Path.GetFileName(j.Source), font, right - sw - r.X - f * 2), font, Ui.Text, r.X + f, r.Y + f * 0.5f, f * 1.6f);

        float y2 = r.Y + f * 2.1f;
        if (j.State == Job.Running)
        {
            string s = (int)(Math.Min(1, j.Progress) * 100) + " %" + (j.Info != "" ? "  ·  " + j.Info : "");
            float bw = f * 14;
            RectangleF bar = new RectangleF(r.X + f, y2 + f * 0.55f, bw, f * 0.4f);
            Ui.FillRound(g, Ui.Key, bar, f * 0.2f);
            if (j.Progress > 0.02) Ui.FillRound(g, Ui.Accent, new RectangleF(bar.X, bar.Y, (float)(bar.Width * Math.Min(1, j.Progress)), bar.Height), f * 0.2f);
            Ui.Str(g, s, small, Ui.Sub, bar.Right + f, y2, f * 1.5f);
            return;
        }
        string t = j.State == Job.Waiting ? T.Waiting : (j.State == Job.Fits ? T.Fits : (j.State == Job.Canceled ? T.Canceled : (j.State == Job.Failed ? j.Error : Path.GetFileName(j.Result) + "  ·  " + j.Info)));
        Ui.Str(g, Cut(g, t, small, r.Width - 2 * f), small, j.State == Job.Failed ? Ui.Warn : Ui.Sub, r.X + f, y2, f * 1.5f);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        foreach (KeyValuePair<Rectangle, Action> h in hits.ToArray())
            if (h.Key.Contains(e.Location)) { h.Value(); Invalidate(); return; }
        int i = e.Y >= HeadH ? (e.Y - HeadH) / RowH : -1;
        drag = i >= 0 && i < Rows && top + i < jobs.Count ? jobs[top + i] : null;
        down = e.Location;
    }

    // Fertige Zeilen lassen sich direkt in Discord ziehen
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left && drag != null && drag.Result != null && Math.Abs(e.X - down.X) + Math.Abs(e.Y - down.Y) > f / 2)
        {
            DataObject d = new DataObject();
            StringCollection c = new StringCollection();
            c.Add(drag.Result);
            d.SetFileDropList(c);
            drag = null;
            AllowDrop = false;
            try { DoDragDrop(d, DragDropEffects.Copy); }
            finally { AllowDrop = true; }
        }
        bool hand = false;
        foreach (KeyValuePair<Rectangle, Action> h in hits) if (h.Key.Contains(e.Location)) hand = true;
        Cursor = hand ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = null; }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        top = Ui.Clamp(top - Math.Sign(e.Delta), 0, Math.Max(0, jobs.Count - MaxRows));
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.Control && e.KeyCode == Keys.C) CopyAll();
        else if (e.Control && e.KeyCode == Keys.V && Clipboard.ContainsFileDropList()) Add(Strings(Clipboard.GetFileDropList()));
    }

    static List<string> Strings(StringCollection c)
    {
        List<string> l = new List<string>();
        foreach (string s in c) l.Add(s);
        return l;
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        string[] p = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (p != null) Add(p);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        closed = true;
        foreach (Job j in jobs) j.Cancel = true;
        tick.Stop();
        base.OnFormClosed(e);
    }
}

static class Program
{
#if TEST
    const string Name = "SnipshotShrink_Test";
#else
    const string Name = "SnipshotShrink";
#endif
    static string Pipe { get { return Name + "_" + System.Diagnostics.Process.GetCurrentProcess().SessionId + "_" + Environment.UserName; } }

    [STAThread]
    static int Main(string[] args)
    {
        T.Init();
        if (args.Length == 1 && (args[0] == "/menu-on" || args[0] == "/menu-off"))
        {
            try { ShellMenu.On = args[0] == "/menu-on"; return 0; }
            catch { return 1; }
        }
#if TEST
        if (args.Length > 1 && args[0] == "/run") return TestRun(args);
#endif
        // Windows startet je markierter Datei ein eigenes Programm; alle geben ihre Datei an das erste weiter
        for (int i = 0; i < 20; i++)
        {
            bool first;
            using (Mutex mx = new Mutex(true, Name, out first))
            {
                if (first) { Start(args); GC.KeepAlive(mx); return 0; }
            }
            if (Send(args)) return 0;
        }
        return 1;
    }

    static bool Send(string[] args)
    {
        try
        {
            using (NamedPipeClientStream c = new NamedPipeClientStream(".", Pipe, PipeDirection.Out))
            {
                Native.AllowSetForegroundWindow(-1);
                c.Connect(1000);
                byte[] b = Encoding.UTF8.GetBytes(string.Join("\n", args));
                c.Write(b, 0, b.Length);
                c.WaitForPipeDrain();
            }
            return true;
        }
        catch { Thread.Sleep(100); return false; }
    }

    static void Start(string[] args)
    {
        try { Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Cfg.Load();
        Ui.LoadTheme();
        ShrinkForm form = new ShrinkForm();
        form.Shown += delegate
        {
            form.Add(args);
            Thread t = new Thread((ThreadStart)delegate { Listen(form); });
            t.IsBackground = true;
            t.Start();
            Native.SetForegroundWindow(form.Handle);
        };
        Application.Run(form);
    }

    static void Listen(ShrinkForm form)
    {
        while (!form.IsDisposed)
        {
            try
            {
                using (NamedPipeServerStream s = new NamedPipeServerStream(Pipe, PipeDirection.In, 1))
                {
                    s.WaitForConnection();
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    {
                        string[] p = r.ReadToEnd().Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        form.BeginInvoke((MethodInvoker)delegate
                        {
                            form.Add(p);
                            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                            Native.SetForegroundWindow(form.Handle);
                        });
                    }
                }
            }
            catch (InvalidOperationException) { return; }
            catch (IOException) { Thread.Sleep(50); }
        }
    }

#if TEST
    // /run <MB> <Dateien...>: ohne Fenster, Ergebnis nach shrink-test.log
    static int TestRun(string[] args)
    {
        int bad = 0;
        for (int i = 2; i < args.Length; i++)
        {
            Job j = new Job();
            j.Source = args[i];
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            Thread t = new Thread((ThreadStart)delegate { Engine.Run(j, int.Parse(args[1])); });
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            t.Join();
            if (j.State != Job.Done && j.State != Job.Fits) bad++;
            Console.WriteLine(Path.GetFileName(j.Source) + " | state " + j.State + " | " + j.SourceSize + " -> " + j.ResultSize + " | " + j.Info + " | " + w.Elapsed.TotalSeconds.ToString("0.0") + " s | " + (j.Error ?? Path.GetFileName(j.Result)));
        }
        return bad;
    }
#endif
}
