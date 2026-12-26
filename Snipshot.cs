// Snipshot - kleines Screenshot-Tool fuer die Druck-Taste.
// Druck -> nimmt die eingestellte Zeit lang Bilder auf (ohne Countdown),
// danach mit dem Mausrad durch die Bilder blaettern, Bereich ziehen, Strg+C.
// Bauen: build.ps1 (nutzt den in Windows enthaltenen C#-Compiler, nur C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Native
{
    public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int CX, CY; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")]
    public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")]
    public static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr h);
    [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int memcmp(byte[] a, byte[] b, UIntPtr count);
    [DllImport("kernel32.dll")]
    public static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    // Fensterliste fuer den Modus "Fenster"
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hwnd, out RECT rc);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    public static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hwnd, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hwnd, StringBuilder sb, int max);
    [DllImport("user32.dll")]
    public static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(uint evMin, uint evMax, IntPtr hMod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr h);

    // Neuzeichnen nur der wirklich geaenderten Flaeche
    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("user32.dll")]
    public static extern int GetUpdateRgn(IntPtr hwnd, IntPtr hrgn, bool erase);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr h);

    // Hinweis-Pille mit weichen Kanten (Toast)
    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("user32.dll")]
    public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

    public static bool Down(int vk) { return GetAsyncKeyState(vk) < 0; }
}

static class Cfg
{
    public static double Seconds = 3;
    public static int Fps = 10;
    public static int Mode = 0;    // 0 Bereich, 1 Fenster
    public static int Color = 0;   // Index in der Farbpalette
    public static string Language = "auto";   // auto, de, en, es
    public static string SaveDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Snipshot");

    static string IniPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "snipshot.ini"); } }

    public static void Load()
    {
        try
        {
            if (!File.Exists(IniPath)) return;
            foreach (string line in File.ReadAllLines(IniPath))
            {
                int eq = line.IndexOf('=');
                if (eq < 1) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                double d; int n;
                if (k == "seconds" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) Seconds = Math.Max(0, Math.Min(30, d));
                else if (k == "fps" && int.TryParse(v, out n)) Fps = Math.Max(1, Math.Min(30, n));
                else if (k == "mode" && int.TryParse(v, out n)) Mode = n == 1 ? 1 : 0;
                else if (k == "color" && int.TryParse(v, out n)) Color = Math.Max(0, Math.Min(5, n));
                else if (k == "language") Language = L.Code(v);
                else if (k == "savedir" && v.Length > 0) SaveDir = v;
            }
        }
        catch { }
    }

    public static void Save()
    {
        try
        {
            File.WriteAllLines(IniPath, new string[] {
                "Seconds=" + Seconds.ToString(CultureInfo.InvariantCulture),
                "Fps=" + Fps,
                "Mode=" + Mode,
                "Color=" + Color,
                "Language=" + Language,
                "SaveDir=" + SaveDir });
        }
        catch { }
    }
}

// Alle sichtbaren Texte in drei Sprachen. Die Tabelle unten hat eine Zeile je Text:
// Zugriff (Schluessel), dann Deutsch, English, Español nebeneinander - fehlt eine Sprache, baut es nicht.
// Texte mit Zahlen haben eine eigene Zeile fuer Einzahl und Mehrzahl.
static class L
{
    public const int De = 0, En = 1, Es = 2;
    public static int Lang = FromSystem();

    // Einstellung "Language" in der ini-Datei; die Namen stehen immer in der eigenen Sprache.
    public static readonly string[] Codes = new string[] { "auto", "de", "en", "es" };
    static readonly string[] OwnNames = new string[] { null, "Deutsch", "English", "Español" };

    public static string Code(string v)
    {
        v = v == null ? "" : v.Trim().ToLowerInvariant();
        if (v == "espanol") return Codes[Es + 1];
        for (int i = 1; i < Codes.Length; i++) if (v == OwnNames[i].ToLowerInvariant()) return Codes[i];
        int cut = v.IndexOfAny(new char[] { '-', '_' });      // de-DE, es_MX, en-US
        if (cut > 0) v = v.Substring(0, cut);
        for (int i = 1; i < Codes.Length; i++) if (v == Codes[i]) return Codes[i];
        return Codes[0];
    }

    // auto: Sprache von Windows - Deutsch und Spanisch, sonst Englisch
    static int FromSystem()
    {
        try
        {
            string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return two == "de" ? De : (two == "es" ? Es : En);
        }
        catch { return En; }
    }

    public static void Use(string code)
    {
        code = Code(code);
        Lang = code == "de" ? De : (code == "en" ? En : (code == "es" ? Es : FromSystem()));
    }

    // Eintrag i im Sprachmenue (Reihenfolge wie Codes)
    public static string CodeName(int i) { return i == 0 ? Automatic : OwnNames[i]; }

    static string S(string de, string en, string es) { return Lang == De ? de : (Lang == Es ? es : en); }
    static string F(string format, object a) { return string.Format(format, a); }

    // Zahlen: Dezimalkomma auf Deutsch und Spanisch, Punkt auf Englisch
    public static CultureInfo Num { get { return Lang == En ? CultureInfo.InvariantCulture : Ui.De; } }

    // ---- Tabelle ----                                        Deutsch                       English                       Español
    // Tasten, wie sie auf der Tastatur stehen
    public static string KeyCtrl       { get { return S("Strg",                        "Ctrl",                       "Ctrl"); } }
    public static string KeyDel        { get { return S("Entf",                        "Del",                        "Supr"); } }
    public static string KeySpace      { get { return S("Leertaste",                   "Space",                      "Espacio"); } }
    public static string KeyPrt        { get { return S("Druck",                       "PrtSc",                      "Impr Pant"); } }
    public static string KeyEsc        { get { return S("Esc",                         "Esc",                        "Esc"); } }
    // Maus
    public static string CapWheel      { get { return S("Mausrad",                     "Wheel",                      "Rueda"); } }
    public static string CapWheelClick { get { return S("Rad-Klick",                   "Middle click",               "Clic central"); } }
    public static string CapDrag       { get { return S("Ziehen",                      "Drag",                       "Arrastrar"); } }
    public static string CapClick      { get { return S("Klick",                       "Click",                      "Clic"); } }
    public static string CapRightClick { get { return S("Rechtsklick",                 "Right click",                "Clic derecho"); } }
    // Werkzeugleiste der Maske
    public static string Region        { get { return S("Bereich",                     "Region",                     "Región"); } }
    public static string Window        { get { return S("Fenster",                     "Window",                     "Ventana"); } }
    public static string FullScreen    { get { return S("Vollbild",                    "Full screen",                "Pantalla completa"); } }
    public static string Pen           { get { return S("Stift",                       "Pen",                        "Lápiz"); } }
    public static string Ellipse       { get { return S("Ellipse",                     "Ellipse",                    "Elipse"); } }
    public static string Rectangle     { get { return S("Rechteck",                    "Rectangle",                  "Rectángulo"); } }
    public static string Arrow         { get { return S("Pfeil",                       "Arrow",                      "Flecha"); } }
    public static string Highlighter   { get { return S("Textmarker",                  "Highlighter",                "Resaltador"); } }
    public static string Pixelate      { get { return S("Verpixeln",                   "Pixelate",                   "Pixelar"); } }
    public static string Number        { get { return S("Nummer",                      "Number",                     "Número"); } }
    public static string Red           { get { return S("Rot",                         "Red",                        "Rojo"); } }
    public static string Yellow        { get { return S("Gelb",                        "Yellow",                     "Amarillo"); } }
    public static string Green         { get { return S("Grün",                        "Green",                      "Verde"); } }
    public static string Blue          { get { return S("Blau",                        "Blue",                       "Azul"); } }
    public static string White         { get { return S("Weiß",                        "White",                      "Blanco"); } }
    public static string Black         { get { return S("Schwarz",                     "Black",                      "Negro"); } }
    public static string Undo          { get { return S("Zurück",                      "Undo",                       "Deshacer"); } }
    public static string Redo          { get { return S("Wiederholen",                 "Redo",                       "Rehacer"); } }
    public static string Copy          { get { return S("Kopieren",                    "Copy",                       "Copiar"); } }
    public static string Save          { get { return S("Speichern",                   "Save",                       "Guardar"); } }
    public static string Close         { get { return S("Schließen",                   "Close",                      "Cerrar"); } }
    // Hinweiszeile der Maske
    public static string Browse        { get { return S("Blättern",                    "Step",                       "Pasar"); } }
    public static string Mark          { get { return S("Merken",                      "Mark",                       "Marcar"); } }
    public static string HoldSwitch    { get { return S("halten: Fenster wechseln",    "hold: switch windows",       "mantener: cambiar de ventana"); } }
    public static string Tool          { get { return S("Werkzeug",                    "Tool",                       "Herramienta"); } }
    // Maske: Zeitleiste, Meldung, Fensternamen
    static string ImageOfFmt           { get { return S("Bild {0}/{1}",                "Image {0}/{1}",              "Imagen {0}/{1}"); } }
    static string MarkedFmt            { get { return S("Gemerkt ({0})",               "Marked ({0})",               "Marcado ({0})"); } }
    public static string Desktop       { get { return S("Desktop",                     "Desktop",                    "Escritorio"); } }
    public static string Taskbar       { get { return S("Taskleiste",                  "Taskbar",                    "Barra de tareas"); } }
    public static string Screen        { get { return S("Bildschirm",                  "Screen",                     "Pantalla"); } }
    // Bestaetigung nach dem Schliessen der Maske
    public static string Copied        { get { return S("Kopiert",                     "Copied",                     "Copiado"); } }
    static string ImageCopied1         { get { return S("1 Bild kopiert",              "1 image copied",             "1 imagen copiada"); } }
    static string ImagesCopiedFmt      { get { return S("{0} Bilder kopiert",          "{0} images copied",          "{0} imágenes copiadas"); } }
    public static string SavedCopied   { get { return S("Gespeichert und kopiert",     "Saved and copied",           "Guardado y copiado"); } }
    // Fehler
    static string MarkFailedFmt        { get { return S("Merken fehlgeschlagen: {0}", "Marking failed: {0}",        "No se pudo marcar: {0}"); } }
    static string CopyFailedFmt        { get { return S("Kopieren fehlgeschlagen: {0}", "Copy failed: {0}",          "No se pudo copiar: {0}"); } }
    static string SaveFailedFmt        { get { return S("Speichern fehlgeschlagen: {0}", "Save failed: {0}",         "No se pudo guardar: {0}"); } }
    static string CaptureFailed0       { get { return S("Aufnahme fehlgeschlagen.",    "Capture failed.",            "Error al capturar."); } }
    static string CaptureFailedFmt     { get { return S("Aufnahme fehlgeschlagen: {0}", "Capture failed: {0}",       "Error al capturar: {0}"); } }
    static string ErrorFmt             { get { return S("Fehler: {0}",                 "Error: {0}",                 "Error: {0}"); } }
    public static string HookFailed    { get { return S("Die Druck-Taste konnte nicht belegt werden.", "The Print Screen key could not be registered.", "No se pudo registrar la tecla Impr Pant."); } }
    // Verlauf
    public static string History       { get { return S("Verlauf",                     "History",                    "Historial"); } }
    public static string HistoryTitle  { get { return S("Snipshot – Verlauf",          "Snipshot – History",         "Snipshot – Historial"); } }
    public static string NoCaptures    { get { return S("Noch keine Aufnahmen",        "No captures yet",            "Aún no hay capturas"); } }
    public static string StartCapture  { get { return S("Aufnahme starten",            "Start a capture",            "Iniciar una captura"); } }
    static string Capture1             { get { return S("1 Aufnahme",                  "1 capture",                  "1 captura"); } }
    static string CapturesFmt          { get { return S("{0} Aufnahmen",               "{0} captures",               "{0} capturas"); } }
    public static string Delete        { get { return S("Löschen",                     "Delete",                     "Eliminar"); } }
    public static string Menu          { get { return S("Menü",                        "Menu",                       "Menú"); } }
    public static string Open          { get { return S("Öffnen",                      "Open",                       "Abrir"); } }
    public static string ShowInFolder  { get { return S("Im Ordner zeigen",            "Show in folder",             "Mostrar en la carpeta"); } }
    static string DateFmt              { get { return S("dd.MM. HH:mm",                "MMM d, HH:mm",               "dd/MM HH:mm"); } }
    // Symbol im Infobereich und sein Menue
    public static string TrayTip       { get { return S("Snipshot – Druck-Taste",      "Snipshot – Print Screen key", "Snipshot – tecla Impr Pant"); } }
    public static string CaptureNow    { get { return S("Jetzt aufnehmen (Druck)",     "Capture now (PrtSc)",        "Capturar ahora (Impr Pant)"); } }
    public static string HistoryMenu   { get { return S("Verlauf (Strg+Druck)",        "History (Ctrl+PrtSc)",       "Historial (Ctrl+Impr Pant)"); } }
    public static string Duration      { get { return S("Aufnahmedauer",               "Capture duration",           "Duración de la captura"); } }
    public static string Instant       { get { return S("Sofort (ein Bild)",           "Instant (one image)",        "Inmediata (una imagen)"); } }
    static string Second1              { get { return S("1 Sekunde",                   "1 second",                   "1 segundo"); } }
    static string SecondsFmt           { get { return S("{0} Sekunden",                "{0} seconds",                "{0} segundos"); } }
    public static string PerSecond     { get { return S("Bilder pro Sekunde",          "Images per second",          "Imágenes por segundo"); } }
    public static string Autostart     { get { return S("Mit Windows starten",         "Start with Windows",         "Iniciar con Windows"); } }
    public static string Language      { get { return S("Sprache",                     "Language",                   "Idioma"); } }
    public static string Automatic     { get { return S("Automatisch",                 "Automatic",                  "Automático"); } }
    public static string OpenFolder    { get { return S("Bilderordner öffnen",         "Open pictures folder",       "Abrir carpeta de imágenes"); } }
    public static string Exit          { get { return S("Beenden",                     "Exit",                       "Salir"); } }
    // ---- Ende der Tabelle ----

    // Texte mit Zahl oder Einschub
    public static string ImageOf(int i, int n) { return string.Format(ImageOfFmt, i, n); }
    public static string Marked(int n) { return F(MarkedFmt, n); }
    public static string ImagesCopied(int n) { return n == 1 ? ImageCopied1 : F(ImagesCopiedFmt, n); }
    public static string Captures(int n) { return n == 1 ? Capture1 : F(CapturesFmt, n); }
    public static string Seconds(double n) { return n == 1 ? Second1 : F(SecondsFmt, n); }
    public static string MarkFailed(string why) { return F(MarkFailedFmt, why); }
    public static string CopyFailed(string why) { return F(CopyFailedFmt, why); }
    public static string SaveFailed(string why) { return F(SaveFailedFmt, why); }
    public static string CaptureFailed(string why) { return why == null ? CaptureFailed0 : F(CaptureFailedFmt, why); }
    public static string Error(string why) { return F(ErrorFmt, why); }
    // Datum einer Aufnahme im Verlauf; feste Kultur, damit Monatsname und Trennzeichen nicht von Windows abhaengen
    public static string Stamp(DateTime t) { return t.ToString(DateFmt, CultureInfo.InvariantCulture); }

    // Fenster ohne eigenen Titel: 1 Desktop, 2 Taskleiste, 3 ganzer Bildschirm
    public static string WinName(int kind) { return kind == 1 ? Desktop : (kind == 2 ? Taskbar : Screen); }

    // Knoepfe der Werkzeugleiste in der Reihenfolge der Maske
    public static string[] ButtonNames()
    {
        return new string[] {
            Region, Window, FullScreen,
            Pen, Ellipse, Rectangle, Arrow, Highlighter, Pixelate, Number,
            Red, Yellow, Green, Blue, White, Black,
            Undo, Redo, Copy, Save, Close };
    }
}

// Gemeinsames Aussehen: Farben, runde Paneele, Tastenrahmen.
static class Ui
{
    public static readonly Color Panel = Color.FromArgb(24, 24, 27);
    public static readonly Color Card = Color.FromArgb(36, 36, 40);
    public static readonly Color CardHot = Color.FromArgb(44, 44, 50);
    public static readonly Color Key = Color.FromArgb(52, 52, 58);
    public static readonly Color Text = Color.FromArgb(236, 236, 240);
    public static readonly Color Sub = Color.FromArgb(160, 160, 170);
    public static readonly Color Accent = Color.FromArgb(76, 156, 255);
    public static readonly Color Green = Color.FromArgb(70, 210, 120);
    public static readonly StringFormat Tight = MakeFormat(StringAlignment.Near);
    public static readonly StringFormat Center = MakeFormat(StringAlignment.Center);
    public static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    static StringFormat MakeFormat(StringAlignment a)
    {
        StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
        sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
        sf.FormatFlags &= ~StringFormatFlags.LineLimit;
        sf.Alignment = a;
        sf.LineAlignment = StringAlignment.Center;
        sf.Trimming = StringTrimming.None;
        return sf;
    }

    public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void FillRound(Graphics g, Brush b, RectangleF r, float rad)
    {
        using (GraphicsPath p = Round(r, rad)) g.FillPath(b, p);
    }

    // Dunkles Paneel mit weichem Schatten (ragt hoechstens 4 Pixel ueber r hinaus)
    public static void PanelBg(Graphics g, RectangleF r, float rad)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 0, 0, 0)))
            FillRound(g, b, new RectangleF(r.X - 3, r.Y - 1, r.Width + 6, r.Height + 5), rad + 3);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(36, 0, 0, 0)))
            FillRound(g, b, new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height + 3), rad + 1);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(238, Panel)))
            FillRound(g, b, r, rad);
        using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
        using (Pen pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1))
            g.DrawPath(pen, p);
    }

    // Kleines Etikett (Groesse der Auswahl, Fenstertitel)
    public static void Pill(Graphics g, RectangleF r, float rad)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(235, Panel)))
            FillRound(g, b, r, rad);
        using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
        using (Pen pen = new Pen(Color.FromArgb(44, 255, 255, 255), 1))
            g.DrawPath(pen, p);
    }

    public static float TextW(Graphics g, string s, Font f)
    {
        return g.MeasureString(s, f, new PointF(0, 0), Tight).Width;
    }

    // linksbuendig, senkrecht mittig in [y, y + h]
    public static void Str(Graphics g, string s, Font f, Color c, float x, float y, float h)
    {
        using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, 20000, h), Tight);
    }

    public static void StrC(Graphics g, string s, Font f, Color c, RectangleF r)
    {
        using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, r, Center);
    }

    // Tastenrahmen: Breite und Zeichnen
    public static int CapW(Graphics g, Font f, string s, float h)
    {
        return (int)Math.Max(h, Math.Ceiling(TextW(g, s, f) + h * 0.7f));
    }

    public static void Cap(Graphics g, Font f, string s, RectangleF r)
    {
        float rad = r.Height * 0.24f;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            FillRound(g, b, new RectangleF(r.X, r.Y + 2, r.Width, r.Height), rad);
        using (SolidBrush b = new SolidBrush(Key))
            FillRound(g, b, r, rad);
        using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
        using (Pen pen = new Pen(Color.FromArgb(45, 255, 255, 255), 1))
            g.DrawPath(pen, p);
        StrC(g, s, f, Text, r);
    }

    public static void DarkTitle(IntPtr h)
    {
        try
        {
            int on = 1;
            if (Native.DwmSetWindowAttribute(h, 20, ref on, 4) != 0) Native.DwmSetWindowAttribute(h, 19, ref on, 4);
        }
        catch { }
    }
}

// Dunkle Menues (Tray und Verlauf)
sealed class DarkColors : ProfessionalColorTable
{
    static readonly Color Bg = Color.FromArgb(32, 32, 36), Hot = Color.FromArgb(56, 56, 64), Line = Color.FromArgb(64, 64, 72);
    public override Color ToolStripDropDownBackground { get { return Bg; } }
    public override Color ImageMarginGradientBegin { get { return Bg; } }
    public override Color ImageMarginGradientMiddle { get { return Bg; } }
    public override Color ImageMarginGradientEnd { get { return Bg; } }
    public override Color MenuBorder { get { return Line; } }
    public override Color MenuItemBorder { get { return Hot; } }
    public override Color MenuItemSelected { get { return Hot; } }
    public override Color MenuItemSelectedGradientBegin { get { return Hot; } }
    public override Color MenuItemSelectedGradientEnd { get { return Hot; } }
    public override Color MenuItemPressedGradientBegin { get { return Hot; } }
    public override Color MenuItemPressedGradientEnd { get { return Hot; } }
    public override Color SeparatorDark { get { return Line; } }
    public override Color SeparatorLight { get { return Line; } }
}

sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Ui.Text : Ui.Sub;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Ui.Sub;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle r = e.ImageRectangle;
        SmoothingMode old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(r.Width, r.Height), cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
        using (Pen p = new Pen(Ui.Accent, Math.Max(1.6f, s / 8f)))
        {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(cx - s * 0.3f, cy), new PointF(cx - s * 0.08f, cy + s * 0.22f), new PointF(cx + s * 0.32f, cy - s * 0.24f) });
        }
        g.SmoothingMode = old;
    }
}

// Die aufgenommenen Bilder liegen roh in einer Temp-Datei, nicht im RAM.
sealed class Recording : IDisposable
{
    public Rectangle Bounds;
    public int FrameBytes;
    public List<double> Times = new List<double>();
    FileStream fs;

    public int Count { get { return Times.Count; } }

    public static Recording Capture(Rectangle b, double seconds, int fps, Func<bool> stop)
    {
        Recording rec = new Recording();
        rec.Bounds = b;
        rec.FrameBytes = b.Width * b.Height * 4;
        string path = Path.Combine(Path.GetTempPath(), "snipshot_" + Process.GetCurrentProcess().Id + ".raw");
        rec.fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);

        int maxFrames = Math.Max(1, (int)Math.Round(seconds * fps) + 1);
        long cap = 1500L * 1024 * 1024 / rec.FrameBytes;   // hoechstens ~1,5 GB Temp-Datei
        if (maxFrames > cap) maxFrames = (int)Math.Max(1, cap);
        double interval = maxFrames > 1 ? seconds / (maxFrames - 1) : 0;

        byte[] cur = new byte[rec.FrameBytes];
        byte[] prev = new byte[rec.FrameBytes];
        bool havePrev = false;
        using (Bitmap bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            Stopwatch sw = Stopwatch.StartNew();
            bool last = false;
            for (int i = 0; i < maxFrames && !last; i++)
            {
                double due = i * interval;
                while (sw.Elapsed.TotalSeconds < due)
                {
                    if (stop()) { last = true; break; }
                    Thread.Sleep(2);
                }
                g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size, CopyPixelOperation.SourceCopy);
                double t = sw.Elapsed.TotalSeconds;
                BitmapData d = bmp.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, cur, 0, rec.FrameBytes);
                bmp.UnlockBits(d);
                // Unveraenderte Bilder ueberspringen
                if (!havePrev || Native.memcmp(cur, prev, (UIntPtr)(uint)rec.FrameBytes) != 0)
                {
                    rec.fs.Write(cur, 0, rec.FrameBytes);
                    rec.Times.Add(t);
                    byte[] tmp = prev; prev = cur; cur = tmp;
                    havePrev = true;
                }
            }
        }
        rec.fs.Flush();
        return rec;
    }

    // Haengt ein frisches Bild des Bildschirms hinten an.
    public void Append()
    {
        byte[] cur = new byte[FrameBytes];
        using (Bitmap bmp = new Bitmap(Bounds.Width, Bounds.Height, PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
                g.CopyFromScreen(Bounds.X, Bounds.Y, 0, 0, Bounds.Size, CopyPixelOperation.SourceCopy);
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, Bounds.Width, Bounds.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            Marshal.Copy(d.Scan0, cur, 0, FrameBytes);
            bmp.UnlockBits(d);
        }
        fs.Position = (long)Count * FrameBytes;
        fs.Write(cur, 0, FrameBytes);
        fs.Flush();
        Times.Add(Times[Count - 1] + 0.2);
    }

    public void Read(int i, byte[] buf)
    {
        fs.Position = (long)i * FrameBytes;
        int off = 0;
        while (off < FrameBytes)
        {
            int n = fs.Read(buf, off, FrameBytes - off);
            if (n <= 0) break;
            off += n;
        }
    }

    public void Dispose()
    {
        if (fs != null) { fs.Dispose(); fs = null; }
    }
}

// Ein sichtbares Fenster: Rechteck in Maskenkoordinaten (Pixel des aufgenommenen Monitors) und Titel.
// Kind > 0: kein eigener Titel, der Name kommt beim Anzeigen aus der Sprachtabelle (L.WinName).
sealed class WinInfo
{
    public Rectangle R;
    public string Title;
    public int Kind;
}

// Momentaufnahme aller sichtbaren Fenster von oben nach unten (fuer den Modus "Fenster").
static class WinList
{
    public static WinInfo[] Capture(Rectangle mon)
    {
        List<WinInfo> list = new List<WinInfo>();
        try
        {
            uint own;
            using (Process me = Process.GetCurrentProcess()) own = (uint)me.Id;
            StringBuilder sb = new StringBuilder(160);
            Native.EnumWindowsProc cb = delegate(IntPtr h, IntPtr lp)
            {
                try
                {
                    if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                    uint pid;
                    Native.GetWindowThreadProcessId(h, out pid);
                    if (pid == own) return true;
                    int cloaked;
                    if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                    int ex = Native.GetWindowLong(h, -20);
                    if ((ex & 0x20) != 0) return true;              // durchklickbare Overlays
                    if ((ex & 0x80000) != 0)
                    {
                        uint key, flags; byte alpha;
                        if (Native.GetLayeredWindowAttributes(h, out key, out alpha, out flags) && (flags & 2) != 0 && alpha == 0) return true;
                    }
                    Native.RECT rc;
                    if (Native.DwmGetWindowAttribute(h, 9, out rc, 16) != 0 || rc.Right <= rc.Left || rc.Bottom <= rc.Top)
                    {
                        if (!Native.GetWindowRect(h, out rc)) return true;
                    }
                    Rectangle r = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
                    r.Intersect(mon);
                    if (r.Width < 16 || r.Height < 16) return true;
                    sb.Length = 0;
                    Native.GetClassName(h, sb, sb.Capacity);
                    string cls = sb.ToString();
                    sb.Length = 0;
                    Native.GetWindowText(h, sb, sb.Capacity);
                    string title = sb.ToString().Trim();
                    WinInfo w = new WinInfo();
                    if (cls == "Progman" || cls == "WorkerW") w.Kind = 1;
                    else if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") w.Kind = 2;
                    w.R = new Rectangle(r.X - mon.X, r.Y - mon.Y, r.Width, r.Height);
                    w.Title = title;
                    list.Add(w);
                }
                catch { }
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
        }
        catch { }
        Rectangle full = new Rectangle(0, 0, mon.Width, mon.Height);
        bool haveFull = false;
        foreach (WinInfo w in list) if (w.R == full) { haveFull = true; break; }
        if (!haveFull)
        {
            WinInfo d = new WinInfo();
            d.R = full;
            d.Title = "";
            d.Kind = 3;
            list.Add(d);
        }
        return list.ToArray();
    }
}

// Duenner Balken am oberen Rand waehrend der Aufnahme; taucht in den Bildern nicht auf.
sealed class Indicator : Form
{
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Stopwatch sw = Stopwatch.StartNew();
    readonly double seconds;
    readonly Rectangle screen;

    public Indicator(Rectangle screen, double seconds)
    {
        this.screen = screen;
        this.seconds = seconds;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(255, 60, 60);
        Opacity = 0.9;
        Bounds = new Rectangle(screen.X, screen.Y, screen.Width, 4);
        timer.Interval = 40;
        timer.Tick += delegate
        {
            double f = Math.Max(0, 1 - sw.Elapsed.TotalSeconds / seconds);
            int w = (int)(screen.Width * f);
            Bounds = new Rectangle(screen.X + (screen.Width - w) / 2, screen.Y, Math.Max(1, w), 4);
        };
        timer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x8; // NOACTIVATE, TOOLWINDOW, TRANSPARENT, TOPMOST
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowDisplayAffinity(Handle, 0x11); // WDA_EXCLUDEFROMCAPTURE
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

// Kurze Bestaetigung nach dem Schliessen der Maske ("Kopiert"); nimmt keinen Fokus, verschwindet von selbst.
sealed class Toast : Form
{
    const int Life = 1100;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Stopwatch sw = new Stopwatch();
    Bitmap bmp;
    IntPtr memDc, hBmp, oldBmp;
    int lastAlpha = -1;

    public static void Popup(Rectangle screen, string text)
    {
        try { new Toast(screen, text).Show(); } catch { }
    }

    Toast(Rectangle screen, string text)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        int f = Math.Max(13, Math.Min(screen.Width, screen.Height) / 85), pad = 6, h = f * 5 / 2, w;
        using (Font font = new Font("Segoe UI Semibold", f, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            using (Bitmap m = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
            using (Graphics mg = Graphics.FromImage(m))
            {
                mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                w = (int)Math.Ceiling(Ui.TextW(mg, text, font)) + f * 4;
            }
            bmp = new Bitmap(w + 2 * pad, h + 2 * pad, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Ui.PanelBg(g, new RectangleF(pad, pad, w, h), h / 2f);
                float cx = pad + f * 1.45f, cy = pad + h / 2f, r = f * 0.65f;
                using (SolidBrush b = new SolidBrush(Ui.Green)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
                using (Pen p = new Pen(Color.FromArgb(16, 40, 26), Math.Max(2f, f / 7f)))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(cx - r * 0.45f, cy), new PointF(cx - r * 0.1f, cy + r * 0.35f), new PointF(cx + r * 0.48f, cy - r * 0.32f) });
                }
                Ui.Str(g, text, font, Ui.Text, pad + f * 2.6f, pad, h);
            }
        }
        Bounds = new Rectangle(screen.X + (screen.Width - bmp.Width) / 2, screen.Bottom - bmp.Height - f * 7, bmp.Width, bmp.Height);
        timer.Interval = 30;
        timer.Tick += delegate { Step(); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x08000000 | 0x80 | 0x20 | 0x8; // LAYERED, NOACTIVATE, TOOLWINDOW, TRANSPARENT, TOPMOST
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { Native.SetWindowDisplayAffinity(Handle, 0x11); } catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        sw.Start();
        Step();
        timer.Start();
    }

    void Step()
    {
        if (IsDisposed) return;
        long t = sw.ElapsedMilliseconds;
        if (t >= Life)
        {
            timer.Stop();
            Close();
            Dispose();
            return;
        }
        double a = t < 120 ? t / 120.0 : (t > Life - 250 ? (Life - t) / 250.0 : 1);
        int alpha = (int)(255 * Math.Max(0.0, Math.Min(1.0, a)));
        if (alpha == lastAlpha) return;
        lastAlpha = alpha;
        Push((byte)alpha);
    }

    void Push(byte alpha)
    {
        if (!IsHandleCreated || bmp == null) return;
        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        try
        {
            if (memDc == IntPtr.Zero)
            {
                memDc = Native.CreateCompatibleDC(screenDc);
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                oldBmp = Native.SelectObject(memDc, hBmp);
            }
            Native.SIZE size = new Native.SIZE();
            size.CX = bmp.Width; size.CY = bmp.Height;
            Native.POINT src = new Native.POINT();
            Native.POINT dst = new Native.POINT();
            dst.X = Left; dst.Y = Top;
            Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION();
            bf.SourceConstantAlpha = alpha;
            bf.AlphaFormat = 1;
            Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref bf, 2);
        }
        catch { }
        finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
    }

    protected override void Dispose(bool disposing)
    {
        if (memDc != IntPtr.Zero)
        {
            Native.SelectObject(memDc, oldBmp);
            Native.DeleteObject(hBmp);
            Native.DeleteDC(memDc);
            memDc = IntPtr.Zero;
        }
        if (disposing)
        {
            timer.Dispose();
            if (bmp != null) { bmp.Dispose(); bmp = null; }
        }
        base.Dispose(disposing);
    }
}

sealed class Overlay : Form
{
    const int Sh = 4;            // Rand um die Paneele fuer den Schatten
    const int BtnCount = 21;
    const int MinSel = 8;
    const byte FadeFrom = 40;

    // Werkzeuge: 0 Auswahl, 1 Stift, 2 Ellipse, 3 Rechteck, 4 Pfeil, 5 Textmarker, 6 Verpixeln, 7 Nummer
    // Knoepfe: 0-2 Modus, 3-9 Werkzeuge, 10-15 Farben, 16 Zurueck, 17 Wiederholen, 18 Kopieren, 19 Speichern, 20 Schliessen
    // Namen und Tasten der Knoepfe in der aktuellen Sprache (InitTexts; die Buchstaben und Ziffern sind ueberall gleich)
    string[] BtnName;
    string[][] BtnKeys;
    static readonly Color[] Palette = new Color[] {
        Color.FromArgb(255, 50, 50), Color.FromArgb(255, 214, 0), Color.FromArgb(60, 220, 90),
        Color.FromArgb(60, 150, 255), Color.White, Color.Black };

    sealed class Shape
    {
        public int Kind, Num;
        public Color Color;
        public List<Point> Pts = new List<Point>();
        public Point[] Arr;          // fertige Punkte (spart ToArray bei jedem Zeichnen)
        public Rectangle B;          // Grenzen samt Strichbreite
        public Bitmap Cache;         // Mosaik
        public Rectangle CacheRect;
        public bool CacheFast;       // nur die schnelle Vorschau waehrend des Ziehens
    }

    // Eine gemerkte Stelle: Bild, Ausschnitt und Stand der Zeichnungen
    struct MarkKey
    {
        public int Idx, Ver;
        public Rectangle R;
    }

    sealed class Hint
    {
        public string[] Caps;
        public string Sep, Label;
        public int Prio;
        public bool Multi, Count, On;
        public float X, Wd;
    }

    readonly Recording rec;
    readonly Bitmap frame;
    readonly byte[] buf;
    readonly int W, H, f, u, capH;
    readonly Font font, fontCap, fontNum;
    readonly Bitmap mbmp;
    readonly Graphics mg;                       // nur zum Messen von Text
    readonly List<WinInfo[]> winLists = new List<WinInfo[]>();
    readonly int baseCount;
    readonly System.Windows.Forms.Timer fadeTimer = new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer tipTimer = new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer toastTimer = new System.Windows.Forms.Timer();
    readonly Stopwatch fadeSw = new Stopwatch();
    Region updRgn;
    int idx = -1;

    // Auswahl
    Rectangle sel, selStart;
    bool hasSel, dragMoved, fadeDone;
    int drag;                                   // 0 nichts, 1 neuer Bereich, 2 verschieben, 3 Griff, 4 Zeitleiste, 5 Form, 6 Knopf
    int dragHandle;
    Point dragStart;
    int mode, tool, colorIdx;
    Rectangle chClear;
    bool chStrong, chTint;
    Rectangle pickRect;                         // zuletzt per Klick gewaehltes Fenster (leer: keins)
    bool clickArmed;                            // letzter Klick lag ruhig in der Auswahl: ein Doppelklick darf kopieren
    bool panelOff;                              // Paneel unten ist waehrend des Ziehens ausgeblendet
    bool busy, peekHidden;                      // Meldung offen / per Leertaste versteckt
    int wheelAcc, peekTick, editVer;

    // Fenster unter dem Mauszeiger
    int hover = -1;
    Rectangle hoverRect, hoverLblRect;
    string hoverLbl;

    // Zeichnen
    readonly List<Shape> shapes = new List<Shape>();
    readonly List<Shape> redo = new List<Shape>();
    Shape curShape;

    // Werkzeugleiste
    readonly Rectangle[] btn = new Rectangle[BtnCount];
    Size tbSize;
    Bitmap tbBmp;
    bool tbDirty = true, tipOn;
    int hotBtn = -1, downBtn = -1;
    Rectangle tipRect;

    // Paneel unten
    readonly List<Hint> hints = new List<Hint>();
    Rectangle panel, track;
    int hintY, hotTick = -1;
    bool hintLabels = true, panelDirty = true;
    Bitmap panelBmp;

    string toastText;
    Rectangle toastRect;

    // Mausrad-Klick: gemerkte Stellen (landen im Verlauf), Maske bleibt offen
    readonly List<string> marked = new List<string>();
    readonly List<int> markedIdx = new List<int>();
    readonly List<MarkKey> markKeys = new List<MarkKey>();

    public Rectangle Area { get { return rec.Bounds; } }      // der aufgenommene Monitor
    public bool Busy { get { return busy; } }                 // eine Meldung ist offen: Tasten gehoeren ihr

    public Overlay(Recording rec, WinInfo[] wins)
    {
        this.rec = rec;
        W = rec.Bounds.Width;
        H = rec.Bounds.Height;
        f = Math.Max(13, Math.Min(W, H) / 85);      // kurze Seite: auch hochkant bleibt alles gleich gross
        u = f / 2;
        capH = (int)(f * 1.5f);
        baseCount = rec.Count;
        winLists.Add(wins != null ? wins : new WinInfo[0]);
        mode = Cfg.Mode == 1 ? 1 : 0;
        colorIdx = Ui.Clamp(Cfg.Color, 0, Palette.Length - 1);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        Bounds = rec.Bounds;

        font = new Font("Segoe UI", f, FontStyle.Regular, GraphicsUnit.Pixel);
        fontCap = new Font("Segoe UI Semibold", f * 0.85f, FontStyle.Regular, GraphicsUnit.Pixel);
        fontNum = new Font("Segoe UI", f * 1.05f, FontStyle.Bold, GraphicsUnit.Pixel);
        mbmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        mg = Graphics.FromImage(mbmp);
        mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        frame = new Bitmap(W, H, PixelFormat.Format32bppRgb);
        buf = new byte[rec.FrameBytes];

        InitToolbar();
        InitTexts();
        InitHints();
        LayoutPanel();

        fadeTimer.Interval = 15;
        fadeTimer.Tick += delegate { FadeTick(); };
        tipTimer.Interval = 400;
        tipTimer.Tick += delegate { TipTick(); };
        toastTimer.Interval = 900;
        toastTimer.Tick += delegate { ToastOff(); };

        LoadFrame(rec.Count - 1);
    }

    // Das Fenster ist dauerhaft "layered": so laesst es sich weich einblenden, ohne den Stil zu wechseln (kein Flackern).
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80000; // WS_EX_LAYERED
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetAlpha(fadeDone ? (byte)255 : FadeFrom);
    }

    void SetAlpha(byte a)
    {
        if (IsHandleCreated) Native.SetLayeredWindowAttributes(Handle, 0, a, 2);
    }

    void StartFade()
    {
        fadeDone = false;
        SetAlpha(FadeFrom);
        fadeSw.Reset();
        fadeSw.Start();
        fadeTimer.Start();
    }

    void FadeTick()
    {
        if (IsDisposed) return;
        double t = fadeSw.ElapsedMilliseconds / 130.0;
        if (t >= 1)
        {
            fadeTimer.Stop();
            fadeDone = true;
            SetAlpha(255);
            return;
        }
        t = 1 - (1 - t) * (1 - t);
        SetAlpha((byte)(FadeFrom + (255 - FadeFrom) * t));
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = rec.Bounds;
        Activate();
        Native.SetForegroundWindow(Handle);
        Track(MousePt());
        Update();
        StartFade();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        fadeTimer.Dispose();
        tipTimer.Dispose();
        toastTimer.Dispose();
        if (mode != Cfg.Mode || colorIdx != Cfg.Color)
        {
            Cfg.Mode = mode;
            Cfg.Color = colorIdx;
            Cfg.Save();
        }
        foreach (Shape s in shapes) DropCache(s);
        foreach (Shape s in redo) DropCache(s);
        if (curShape != null) DropCache(curShape);
        if (tbBmp != null) { tbBmp.Dispose(); tbBmp = null; }
        if (panelBmp != null) { panelBmp.Dispose(); panelBmp = null; }
        if (updRgn != null) { updRgn.Dispose(); updRgn = null; }
        frame.Dispose();
        mg.Dispose();
        mbmp.Dispose();
        font.Dispose();
        fontCap.Dispose();
        fontNum.Dispose();
    }

    // Vor dem Zeichnen die genaue geaenderte Flaeche merken (sonst kennt OnPaint nur das umschliessende Rechteck).
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x000F)
        {
            if (updRgn != null) { updRgn.Dispose(); updRgn = null; }
            try
            {
                IntPtr h = Native.CreateRectRgn(0, 0, 0, 0);
                try
                {
                    if (Native.GetUpdateRgn(m.HWnd, h, false) == 3) updRgn = Region.FromHrgn(h); // nur bei zusammengesetzter Flaeche
                }
                finally { Native.DeleteObject(h); }
            }
            catch { updRgn = null; }
        }
        base.WndProc(ref m);
    }

    Point MousePt() { return PointToClient(Cursor.Position); }

    // ---- Bilder ----
    void LoadFrame(int i)
    {
        if (i < 0 || i >= rec.Count || i == idx) return;
        rec.Read(i, buf);
        BitmapData d = frame.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(buf, 0, d.Scan0, rec.FrameBytes);
        frame.UnlockBits(d);
        idx = i;
        foreach (Shape s in shapes) DropCache(s);      // Mosaik haengt vom Bild ab
        foreach (Shape s in redo) DropCache(s);
        if (curShape != null) DropCache(curShape);
        SetHoverRaw(-1);
        if (Pick && IsHandleCreated && Visible) SetHoverRaw(FindWin(MousePt()));
        panelDirty = true;
        Invalidate();
    }

    void Step(int d)
    {
        LoadFrame(Math.Max(0, Math.Min(rec.Count - 1, idx + d)));
    }

    // ---- Fenster-Modus ----
    WinInfo[] Wins()
    {
        int k = idx < baseCount ? 0 : Math.Min(winLists.Count - 1, idx - baseCount + 1);
        return winLists[k];
    }

    int FindWin(Point pt)
    {
        WinInfo[] ws = Wins();
        for (int i = 0; i < ws.Length; i++) if (ws[i].R.Contains(pt)) return i;
        return -1;
    }

    void SetHoverRaw(int n)
    {
        hover = n;
        if (n < 0)
        {
            hoverRect = Rectangle.Empty;
            hoverLblRect = Rectangle.Empty;
            hoverLbl = null;
            return;
        }
        WinInfo w = Wins()[n];
        hoverRect = w.R;
        string t = w.Kind > 0 ? L.WinName(w.Kind) : w.Title;
        if (t.Length > 48) t = t.Substring(0, 47) + "…";
        hoverLbl = (t.Length > 0 ? t + "   " : "") + w.R.Width + " × " + w.R.Height;
        int lw = (int)Math.Ceiling(Ui.TextW(mg, hoverLbl, fontCap)) + f, lh = capH;
        int x = Math.Max(2, Math.Min(w.R.X + u, W - lw - 2));
        int y = Math.Max(2, Math.Min(w.R.Y + u, H - lh - 2));
        hoverLblRect = new Rectangle(x, y, lw, lh);
    }

    void UpdateHover(Point pt)
    {
        if (!Pick) return;
        int n = FindWin(pt);
        if (n == hover) return;
        Region rg = BeginChange();
        SetHoverRaw(n);
        EndChange(rg);
    }

    // ---- Zustand und sparsames Neuzeichnen ----
    bool Pick { get { return mode == 1 && tool == 0 && !hasSel; } }
    bool Strong { get { return hasSel || Pick; } }               // kraeftig abgedunkelt ausserhalb der hellen Flaeche
    bool Tinted { get { return Pick && hover >= 0; } }            // Fenster unter dem Mauszeiger ist hervorgehoben
    bool TbVisible { get { return !(drag >= 1 && drag <= 3 && dragMoved); } }
    int HandleSize { get { return u + 2; } }
    int HandlePad { get { return HandleSize + 3; } }

    Rectangle ClearArea()
    {
        if (hasSel) return sel;
        if (Pick && hover >= 0) return hoverRect;
        return Rectangle.Empty;
    }

    Rectangle CropRect()
    {
        Rectangle c = ClearArea();
        return c.Width > 0 && c.Height > 0 ? c : new Rectangle(0, 0, W, H);
    }

    static void AddRing(Region rg, Rectangle r, int pad)
    {
        Rectangle o = Rectangle.Inflate(r, pad, pad);
        rg.Union(new Rectangle(o.X, o.Y, o.Width, 2 * pad));
        rg.Union(new Rectangle(o.X, o.Bottom - 2 * pad, o.Width, 2 * pad));
        rg.Union(new Rectangle(o.X, o.Y, 2 * pad, o.Height));
        rg.Union(new Rectangle(o.Right - 2 * pad, o.Y, 2 * pad, o.Height));
    }

    // alles, was an Auswahl / Fenster-Hervorhebung / Werkzeugleiste haengt
    void AddScene(Region rg)
    {
        if (hasSel)
        {
            AddRing(rg, sel, HandlePad);
            rg.Union(Rectangle.Inflate(SizeLabelRect(), 2, 2));
        }
        else if (Pick && hover >= 0)
        {
            AddRing(rg, hoverRect, 4);
            rg.Union(Rectangle.Inflate(hoverLblRect, 2, 2));
        }
        if (TbVisible) rg.Union(Rectangle.Inflate(ToolbarRect(), Sh, Sh));
    }

    // Vor einer Aenderung aufrufen, danach EndChange: es wird nur neu gemalt, was sich wirklich aendert.
    Region BeginChange()
    {
        HideTip();
        clickArmed = false;
        Region rg = new Region();
        rg.MakeEmpty();
        AddScene(rg);
        chClear = ClearArea();
        chStrong = Strong;
        chTint = Tinted;
        return rg;
    }

    void EndChange(Region rg)
    {
        if (Strong != chStrong) Invalidate();
        else
        {
            AddScene(rg);
            Rectangle c = ClearArea();
            if (c != chClear)
            {
                using (Region x = new Region(chClear))
                {
                    x.Xor(c);
                    rg.Union(x);
                }
            }
            bool tint = Tinted;
            if (tint != chTint) rg.Union(tint ? c : chClear);   // Fenster-Toenung kommt oder geht: Flaeche neu malen
            Invalidate(rg);
        }
        rg.Dispose();
    }

    void ClearSel()
    {
        Region rg = BeginChange();
        hasSel = false;
        EndChange(rg);
        Track(MousePt());
    }

    void FullSel()
    {
        if (drag != 0) return;
        Region rg = BeginChange();
        tool = 0;
        sel = new Rectangle(0, 0, W, H);
        pickRect = Rectangle.Empty;
        hasSel = true;
        tbDirty = true;
        EndChange(rg);
        Track(MousePt());
    }

    void SetMode(int m)
    {
        if (drag != 0) return;
        Region rg = BeginChange();
        mode = m;
        tool = 0;
        if (m == 1) hasSel = false;      // Fenster: zurueck zum Auswaehlen per Mauszeiger
        if (!Pick) SetHoverRaw(-1);
        tbDirty = true;
        EndChange(rg);
        Track(MousePt());
    }

    void SetTool(int t)
    {
        if (drag != 0) return;
        Region rg = BeginChange();
        tool = t;
        if (!Pick) SetHoverRaw(-1);
        tbDirty = true;
        EndChange(rg);
        Track(MousePt());
    }

    // ---- Formen ----
    float PenWidth { get { return Math.Max(3f, f / 4f); } }
    float HlWidth { get { return f * 1.25f; } }

    static Rectangle Norm(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    static void DropCache(Shape s)
    {
        if (s.Cache != null) { s.Cache.Dispose(); s.Cache = null; }
    }

    static Point[] Points(Shape s)
    {
        if (s.Arr == null || s.Arr.Length != s.Pts.Count) s.Arr = s.Pts.ToArray();
        return s.Arr;
    }

    Rectangle ShapeBounds(Shape s)
    {
        int x1 = int.MaxValue, y1 = int.MaxValue, x2 = int.MinValue, y2 = int.MinValue;
        foreach (Point p in s.Pts)
        {
            if (p.X < x1) x1 = p.X;
            if (p.Y < y1) y1 = p.Y;
            if (p.X > x2) x2 = p.X;
            if (p.Y > y2) y2 = p.Y;
        }
        int pad;
        if (s.Kind == 7) pad = (int)(f * 0.95f) + 4;
        else if (s.Kind == 6) pad = 2;
        else if (s.Kind == 5) pad = (int)HlWidth + 3;
        else if (s.Kind == 4) pad = (int)(PenWidth * 5) + 4;
        else pad = (int)PenWidth + 3;
        return Rectangle.FromLTRB(x1 - pad, y1 - pad, x2 + pad + 1, y2 + pad + 1);
    }

    int MosaicBlock { get { return Math.Max(10, f * 4 / 5); } }

    // Tatsaechlich verpixelte Flaeche (leer, solange das Rechteck zu klein ist)
    Rectangle MosaicArea(Shape s)
    {
        Rectangle r = Norm(s.Pts[0], s.Pts[s.Pts.Count - 1]);
        r.Intersect(new Rectangle(0, 0, W, H));
        return r.Width < 2 || r.Height < 2 ? Rectangle.Empty : r;
    }

    // q liegt auf dem Kachelraster (Vielfache von block); eine Kachel = ein Pixel im Ergebnis.
    // fast: billige Vorschau waehrend des Ziehens, sonst sauber gemittelt.
    Bitmap MakeMosaic(Rectangle q, int block, bool fast)
    {
        int cw = Math.Max(1, q.Width / block), ch = Math.Max(1, q.Height / block);
        Bitmap m = new Bitmap(cw, ch, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(m))
        using (ImageAttributes ia = new ImageAttributes())
        {
            ia.SetWrapMode(WrapMode.TileFlipXY);
            g.InterpolationMode = fast ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(frame, new Rectangle(0, 0, cw, ch), q.X, q.Y, q.Width, q.Height, GraphicsUnit.Pixel, ia);
        }
        return m;
    }

    void DrawMosaic(Graphics g, Shape s)
    {
        Rectangle r = MosaicArea(s);
        if (r.IsEmpty) return;
        // Die Kacheln haengen an einem festen Raster des Bildes, nicht an der Ecke des Rechtecks:
        // beim Ziehen bleiben sie stehen, und der Zwischenspeicher gilt, bis eine neue Kachelreihe dazukommt.
        int block = MosaicBlock;
        Rectangle q = Rectangle.FromLTRB(r.X / block * block, r.Y / block * block,
            (r.Right + block - 1) / block * block, (r.Bottom + block - 1) / block * block);
        bool fast = s == curShape;
        if (s.Cache == null || s.CacheRect != q || s.CacheFast != fast)
        {
            DropCache(s);
            s.Cache = MakeMosaic(q, block, fast);
            s.CacheRect = q;
            s.CacheFast = fast;
        }
        GraphicsState st = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        g.SmoothingMode = SmoothingMode.None;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(s.Cache, q, 0, 0, s.Cache.Width, s.Cache.Height, GraphicsUnit.Pixel);
        g.Restore(st);
    }

    // Flaeche, die der Umriss einer Form bedeckt (statt des ganzen umschliessenden Rechtecks)
    void AddShapeEdge(Region rg, Shape s)
    {
        Point a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
        Rectangle r = Norm(a, b);
        int pad = (int)PenWidth + 3;
        if (s.Kind == 3)
        {
            AddRing(rg, Rectangle.FromLTRB(r.X, r.Y, r.Right + 1, r.Bottom + 1), pad);
            return;
        }
        if (s.Kind == 4)
        {
            // Pfeil: ein paar Kaestchen entlang der Linie
            pad = (int)(PenWidth * 5) + 4;
            int n = Ui.Clamp(Math.Max(r.Width, r.Height) / (3 * pad) + 1, 1, 12);
            for (int i = 0; i < n; i++)
            {
                Point p = new Point(a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n);
                Point q = new Point(a.X + (b.X - a.X) * (i + 1) / n, a.Y + (b.Y - a.Y) * (i + 1) / n);
                Rectangle c = Norm(p, q);
                rg.Union(Rectangle.FromLTRB(c.X - pad, c.Y - pad, c.Right + pad + 1, c.Bottom + pad + 1));
            }
            return;
        }
        if (s.Kind == 2 && Math.Min(r.Width, r.Height) > 8 * pad)
        {
            // Ellipse: 16 Bogenstuecke, jedes liegt ganz in einem Viertel und damit im Rechteck seiner Endpunkte
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, rx = r.Width / 2f, ry = r.Height / 2f;
            float px = cx + rx, py = cy;
            for (int i = 1; i <= 16; i++)
            {
                double t = i * Math.PI / 8;
                float nx = cx + rx * (float)Math.Cos(t), ny = cy + ry * (float)Math.Sin(t);
                rg.Union(Rectangle.FromLTRB((int)Math.Floor(Math.Min(px, nx)) - pad, (int)Math.Floor(Math.Min(py, ny)) - pad,
                    (int)Math.Ceiling(Math.Max(px, nx)) + pad + 1, (int)Math.Ceiling(Math.Max(py, ny)) + pad + 1));
                px = nx;
                py = ny;
            }
            return;
        }
        rg.Union(ShapeBounds(s));
    }

    void DrawNumber(Graphics g, Shape s)
    {
        if (s.Pts.Count < 1) return;
        Point c = s.Pts[0];
        float rad = f * 0.95f;
        RectangleF r = new RectangleF(c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
        bool light = s.Color.R * 3 + s.Color.G * 6 + s.Color.B > 1500;
        Color tc = light ? Color.Black : Color.White;
        using (SolidBrush b = new SolidBrush(s.Color)) g.FillEllipse(b, r);
        using (Pen p = new Pen(Color.FromArgb(200, tc), Math.Max(1.5f, f / 9f))) g.DrawEllipse(p, r);
        Ui.StrC(g, s.Num.ToString(), fontNum, tc, r);
    }

    void DrawShape(Graphics g, Shape s)
    {
        if (s.Kind == 7) { DrawNumber(g, s); return; }
        if (s.Pts.Count < 2) return;
        Point a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
        Rectangle r = Norm(a, b);
        if (s.Kind == 6) { DrawMosaic(g, s); return; }
        if (s.Kind == 5)
        {
            using (Pen hp = new Pen(Color.FromArgb(105, s.Color), HlWidth))
            {
                hp.LineJoin = LineJoin.Round;
                g.DrawLines(hp, Points(s));
            }
            return;
        }
        using (Pen pen = new Pen(s.Color, PenWidth))
        {
            pen.LineJoin = LineJoin.Round;
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            if (s.Kind == 1) g.DrawLines(pen, Points(s));
            else if (s.Kind == 2) g.DrawEllipse(pen, r);
            else if (s.Kind == 3) g.DrawRectangle(pen, r);
            else if (s.Kind == 4)
            {
                using (AdjustableArrowCap cap = new AdjustableArrowCap(4, 4))
                {
                    pen.CustomEndCap = cap;
                    g.DrawLine(pen, a, b);
                }
            }
        }
    }

    // clip: nur Formen zeichnen, die diese Flaeche beruehren
    void DrawShapes(Graphics g, Rectangle clip)
    {
        if (shapes.Count == 0 && curShape == null) return;
        SmoothingMode sm = g.SmoothingMode;
        TextRenderingHint th = g.TextRenderingHint;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        foreach (Shape s in shapes) if (s.B.IntersectsWith(clip)) DrawShape(g, s);
        if (curShape != null) DrawShape(g, curShape);
        g.SmoothingMode = sm;
        g.TextRenderingHint = th;
    }

    void ClearRedo()
    {
        foreach (Shape s in redo) DropCache(s);
        redo.Clear();
    }

    void Undo()
    {
        if (drag != 0 || shapes.Count == 0) return;
        Shape s = shapes[shapes.Count - 1];
        shapes.RemoveAt(shapes.Count - 1);
        DropCache(s);
        redo.Add(s);
        editVer++;
        Invalidate(s.B);
        ToolbarChanged();
    }

    void Redo()
    {
        if (drag != 0 || redo.Count == 0) return;
        Shape s = redo[redo.Count - 1];
        redo.RemoveAt(redo.Count - 1);
        shapes.Add(s);
        editVer++;
        Invalidate(s.B);
        ToolbarChanged();
    }

    void BeginShape(Point pt)
    {
        Shape s = new Shape();
        s.Kind = tool;
        s.Color = Palette[colorIdx];
        s.Pts.Add(pt);
        if (tool == 7)
        {
            int n = 1;
            foreach (Shape o in shapes) if (o.Kind == 7) n++;
            s.Num = n;
        }
        else s.Pts.Add(pt);
        curShape = s;
        drag = 5;
        if (tool == 7) Invalidate(ShapeBounds(s));
    }

    void ShapeMove(Point pt)
    {
        Shape s = curShape;
        if (s == null) return;
        if (!panelOff)
        {
            // Die Form kommt dem Paneel unten in die Quere: bis zum Loslassen ausblenden
            Rectangle pb = Rectangle.Inflate(PanelBox(), 2 * f, 2 * f);
            bool free = s.Kind == 1 || s.Kind == 5 || s.Kind == 7;
            if (free ? pb.Contains(pt) : pb.IntersectsWith(Norm(s.Pts[0], pt))) SetPanelOff(true);
        }
        if (s.Kind == 1 || s.Kind == 5)
        {
            Point last = s.Pts[s.Pts.Count - 1];
            if (last == pt) return;
            s.Pts.Add(pt);
            int pad = (int)Math.Ceiling(s.Kind == 5 ? HlWidth : PenWidth) + 3;
            Invalidate(Rectangle.Inflate(Norm(last, pt), pad, pad));
        }
        else
        {
            int k = s.Kind == 7 ? 0 : 1;
            if (s.Pts[k] == pt) return;
            // Nur neu malen, was sich aendert: den Umriss vorher und nachher, beim Verpixeln den Unterschied der Flaechen
            using (Region rg = new Region())
            {
                rg.MakeEmpty();
                if (s.Kind == 6)
                {
                    rg.Union(MosaicArea(s));
                    s.Pts[k] = pt;
                    rg.Xor(MosaicArea(s));
                }
                else
                {
                    AddShapeEdge(rg, s);
                    s.Pts[k] = pt;
                    AddShapeEdge(rg, s);
                }
                Invalidate(rg);
            }
        }
    }

    void CommitShape()
    {
        Shape s = curShape;
        curShape = null;
        if (s == null) return;
        Rectangle b = ShapeBounds(s);
        Point a = s.Pts[0], z = s.Pts[s.Pts.Count - 1];
        bool keep;
        if (s.Kind == 7) keep = true;
        else if (s.Kind == 1 || s.Kind == 5) keep = s.Pts.Count > 2;
        else if (s.Kind == 6) keep = Math.Abs(a.X - z.X) > 3 && Math.Abs(a.Y - z.Y) > 3;
        else keep = Math.Abs(a.X - z.X) + Math.Abs(a.Y - z.Y) > 4;
        if (!keep)
        {
            DropCache(s);
            Invalidate(b);
            return;
        }
        s.B = b;
        s.Arr = s.Pts.ToArray();
        shapes.Add(s);
        editVer++;
        if (s.Kind == 6)
        {
            // die schnelle Vorschau durch das sauber gemittelte Mosaik ersetzen
            DropCache(s);
            Invalidate(b);
        }
        ClearRedo();
        ToolbarChanged();
    }

    // ---- Werkzeugleiste ----
    static bool GroupStart(int i) { return i == 3 || i == 10 || i == 16 || i == 18; }

    void InitToolbar()
    {
        int bs = 2 * f, pad = Math.Max(4, u / 2 + 1), sep = 2 * u + 1, x = pad;
        for (int i = 0; i < BtnCount; i++)
        {
            if (GroupStart(i)) x += sep;
            int w = (i >= 10 && i <= 15) ? (int)(f * 1.6f) : bs;
            btn[i] = new Rectangle(x, pad, w, bs);
            x += w;
        }
        tbSize = new Size(x + pad, bs + 2 * pad);
    }

    Rectangle ToolbarRect()
    {
        int w = tbSize.Width, h = tbSize.Height, x, y;
        if (hasSel)
        {
            x = Ui.Clamp(sel.Right - w, u, Math.Max(u, W - w - u));
            y = sel.Bottom + u + 2;
            if (y + h > H - u || new Rectangle(x, y, w, h).IntersectsWith(panel))
            {
                y = sel.Top - h - u - 2;                                      // ueber der Auswahl
                if (y < u) y = Math.Min(sel.Bottom, panel.Y) - h - u;         // sonst innen, ueber dem Paneel
                else if (new Rectangle(x, y, w, h).IntersectsWith(panel)) y = panel.Y - h - u;   // nie auf dem Paneel
            }
        }
        else
        {
            x = (W - w) / 2;
            y = panel.Y - h - f;
        }
        if (W - w - u < u) x = (W - w) / 2;
        y = Ui.Clamp(y, u, Math.Max(u, H - h - u));
        return new Rectangle(x, y, w, h);
    }

    int BtnAt(Point pt)
    {
        Rectangle tb = ToolbarRect();
        for (int i = 0; i < BtnCount; i++)
        {
            Rectangle r = btn[i];
            r.Offset(tb.Location);
            if (r.Contains(pt)) return i;
        }
        return -1;
    }

    void ToolbarChanged()
    {
        tbDirty = true;
        if (TbVisible) Invalidate(Rectangle.Inflate(ToolbarRect(), Sh, Sh));
    }

    bool BtnActive(int i)
    {
        if (i <= 1) return tool == 0 && mode == i;
        if (i >= 3 && i <= 9) return tool == i - 2;
        if (i >= 10 && i <= 15) return colorIdx == i - 10;
        return false;
    }

    bool BtnDisabled(int i)
    {
        return (i == 16 && shapes.Count == 0) || (i == 17 && redo.Count == 0);
    }

    void Press(int b)
    {
        if (b == 0) SetMode(0);
        else if (b == 1) SetMode(1);
        else if (b == 2) FullSel();
        else if (b <= 9) SetTool(b - 2);
        else if (b <= 15)
        {
            colorIdx = b - 10;
            if (tool == 0) SetTool(2); else ToolbarChanged();   // Farbe gewaehlt: gleich einkreisen koennen
        }
        else if (b == 16) Undo();
        else if (b == 17) Redo();
        else if (b == 18) CopyAndClose();
        else if (b == 19) SaveAndClose();
        else Close();
    }

    void SetHotBtn(int b)
    {
        if (b == hotBtn) return;
        HideTip();
        hotBtn = b;
        ToolbarChanged();
        if (b >= 0) tipTimer.Start();
    }

    void HideTip()
    {
        tipTimer.Stop();
        if (!tipOn) return;
        tipOn = false;
        Invalidate(Rectangle.Inflate(tipRect, Sh + 1, Sh + 1));
    }

    void TipTick()
    {
        tipTimer.Stop();
        if (IsDisposed || hotBtn < 0 || drag != 0 || !Visible || !TbVisible) return;
        tipRect = TipRect(hotBtn);
        tipOn = true;
        Invalidate(Rectangle.Inflate(tipRect, Sh + 1, Sh + 1));
    }

    int SepW(string sep) { return (int)Math.Ceiling(Ui.TextW(mg, sep, font)) + u; }

    int TipCapH { get { return (int)(f * 1.35f); } }

    Rectangle TipRect(int i)
    {
        Rectangle tb = ToolbarRect();
        Rectangle b = btn[i];
        b.Offset(tb.Location);
        int th = (int)(f * 2.1f);
        float w = f * 0.7f + (float)Math.Ceiling(Ui.TextW(mg, BtnName[i], font));
        string[] ks = BtnKeys[i];
        if (ks != null)
        {
            w += f * 0.6f;
            for (int k = 0; k < ks.Length; k++)
            {
                if (k > 0) w += SepW("+");
                w += Ui.CapW(mg, fontCap, ks[k], TipCapH);
            }
            w += f * 0.45f;
        }
        else w += f * 0.7f;
        int tw = (int)Math.Ceiling(w);
        int x = Ui.Clamp(b.X + b.Width / 2 - tw / 2, 2, Math.Max(2, W - tw - 2));
        int y = tb.Y - th - u;
        if (y < 2) y = tb.Bottom + u;
        return new Rectangle(x, y, tw, th);
    }

    void DrawTip(Graphics g)
    {
        Rectangle r = tipRect;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Ui.PanelBg(g, r, f * 0.45f);
        float x = r.X + f * 0.7f;
        Ui.Str(g, BtnName[hotBtn], font, Ui.Text, x, r.Y, r.Height);
        string[] ks = BtnKeys[hotBtn];
        if (ks == null) return;
        x = (float)Math.Round(x + Math.Ceiling(Ui.TextW(mg, BtnName[hotBtn], font)) + f * 0.6f);
        int ch = TipCapH;
        float cy = r.Y + (r.Height - ch) / 2 - 1;
        for (int k = 0; k < ks.Length; k++)
        {
            if (k > 0)
            {
                int sw = SepW("+");
                Ui.StrC(g, "+", font, Ui.Sub, new RectangleF(x, cy, sw, ch));
                x += sw;
            }
            int cw = Ui.CapW(mg, fontCap, ks[k], ch);
            Ui.Cap(g, fontCap, ks[k], new RectangleF(x, cy, cw, ch));
            x += cw;
        }
    }

    void DrawIcon(Graphics g, int i, Rectangle r, Color c, float pw)
    {
        if (i >= 10 && i <= 15)
        {
            float d = f * 0.9f, ox = r.X + (r.Width - d) / 2f, oy = r.Y + (r.Height - d) / 2f;
            using (SolidBrush cb = new SolidBrush(Palette[i - 10])) g.FillEllipse(cb, ox, oy, d, d);
            using (Pen bp = new Pen(Color.FromArgb(80, 255, 255, 255), 1)) g.DrawEllipse(bp, ox, oy, d, d);
            if (colorIdx == i - 10)
                using (Pen rp = new Pen(Color.White, 2)) g.DrawEllipse(rp, ox - 3.5f, oy - 3.5f, d + 7, d + 7);
            return;
        }
        float s = Math.Min(r.Width, r.Height) * 0.5f;
        float x = r.X + (r.Width - s) / 2f, y = r.Y + (r.Height - s) / 2f, cx = x + s / 2, cy = y + s / 2, R = x + s, B = y + s;
        using (Pen p = new Pen(c, pw))
        using (SolidBrush br = new SolidBrush(c))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            switch (i)
            {
                case 0: // Bereich: vier Ecken
                    {
                        float k = s * 0.34f;
                        g.DrawLines(p, new PointF[] { new PointF(x, y + k), new PointF(x, y), new PointF(x + k, y) });
                        g.DrawLines(p, new PointF[] { new PointF(R - k, y), new PointF(R, y), new PointF(R, y + k) });
                        g.DrawLines(p, new PointF[] { new PointF(R, B - k), new PointF(R, B), new PointF(R - k, B) });
                        g.DrawLines(p, new PointF[] { new PointF(x + k, B), new PointF(x, B), new PointF(x, B - k) });
                        break;
                    }
                case 1: // Fenster: Rahmen mit Titelleiste
                    g.DrawRectangle(p, x, y + s * 0.08f, s, s * 0.84f);
                    g.FillRectangle(br, x, y + s * 0.08f, s, s * 0.27f);
                    break;
                case 2: // Vollbild: Monitor mit Fuss
                    g.DrawRectangle(p, x, y, s, s * 0.7f);
                    g.DrawLine(p, cx, y + s * 0.7f, cx, B);
                    g.DrawLine(p, cx - s * 0.28f, B, cx + s * 0.28f, B);
                    break;
                case 3: // Stift
                    g.DrawCurve(p, new PointF[] { new PointF(x, B), new PointF(x + s / 3, y + s / 4), new PointF(x + 2 * s / 3, B - s / 4), new PointF(R, y) });
                    break;
                case 4:
                    g.DrawEllipse(p, x, y, s, s);
                    break;
                case 5:
                    g.DrawRectangle(p, x, y + s * 0.1f, s, s * 0.8f);
                    break;
                case 6: // Pfeil
                    g.DrawLine(p, x, B, R, y);
                    g.DrawLines(p, new PointF[] { new PointF(R - s * 0.5f, y), new PointF(R, y), new PointF(R, y + s * 0.5f) });
                    break;
                case 7: // Textmarker: breiter, durchscheinender Strich ueber einer Zeile
                    using (Pen hp = new Pen(Color.FromArgb(c.A * 110 / 255, c), s * 0.55f)) g.DrawLine(hp, x, cy, R, cy);
                    g.DrawLine(p, x + s * 0.15f, cy, R - s * 0.15f, cy);
                    break;
                case 8: // Verpixeln: Kacheln
                    {
                        float q = s / 3f;
                        using (SolidBrush dim = new SolidBrush(Color.FromArgb(c.A * 90 / 255, c)))
                        {
                            for (int a = 0; a < 3; a++)
                                for (int b = 0; b < 3; b++)
                                    g.FillRectangle((a + b) % 2 == 0 ? br : dim, x + a * q + 0.5f, y + b * q + 0.5f, q - 1, q - 1);
                        }
                        break;
                    }
                case 9: // Nummer
                    {
                        RectangleF cr = new RectangleF(x - s * 0.12f, y - s * 0.12f, s * 1.24f, s * 1.24f);
                        g.DrawEllipse(p, cr);
                        Ui.StrC(g, "1", fontCap, c, cr);
                        break;
                    }
                case 16:
                case 17: // Zurueck / Wiederholen (gespiegelt)
                    {
                        GraphicsState st = g.Save();
                        if (i == 17)
                        {
                            g.TranslateTransform(2 * cx, 0);
                            g.ScaleTransform(-1, 1);
                        }
                        using (Pen ap = new Pen(c, pw))
                        using (AdjustableArrowCap cap = new AdjustableArrowCap(3, 3))
                        {
                            ap.StartCap = LineCap.Round;
                            ap.CustomEndCap = cap;
                            g.DrawArc(ap, x, y, s, s, 20, -260);
                        }
                        g.Restore(st);
                        break;
                    }
                case 18: // Kopieren: zwei versetzte Blaetter
                    {
                        float a = s * 0.28f, q = s * 0.72f;
                        g.DrawLines(p, new PointF[] { new PointF(x + a, y + a * 0.55f), new PointF(x + a, y), new PointF(R, y), new PointF(R, y + q), new PointF(x + q + a * 0.45f, y + q) });
                        using (GraphicsPath gp = Ui.Round(new RectangleF(x, y + a, q, q), s * 0.12f)) g.DrawPath(p, gp);
                        break;
                    }
                case 19: // Speichern: Pfeil in die Ablage
                    g.DrawLine(p, cx, y, cx, y + s * 0.62f);
                    g.DrawLines(p, new PointF[] { new PointF(cx - s * 0.24f, y + s * 0.38f), new PointF(cx, y + s * 0.62f), new PointF(cx + s * 0.24f, y + s * 0.38f) });
                    g.DrawLines(p, new PointF[] { new PointF(x, y + s * 0.72f), new PointF(x, B), new PointF(R, B), new PointF(R, y + s * 0.72f) });
                    break;
                default: // Schliessen
                    g.DrawLine(p, x + s * 0.1f, y + s * 0.1f, R - s * 0.1f, B - s * 0.1f);
                    g.DrawLine(p, R - s * 0.1f, y + s * 0.1f, x + s * 0.1f, B - s * 0.1f);
                    break;
            }
        }
    }

    void RenderToolbar()
    {
        if (tbBmp == null) tbBmp = new Bitmap(tbSize.Width + 2 * Sh, tbSize.Height + 2 * Sh, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(tbBmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(Sh, Sh);
            Ui.PanelBg(g, new RectangleF(0, 0, tbSize.Width, tbSize.Height), f * 0.6f);
            float pw = Math.Max(1.5f, f / 8f), rad = f * 0.35f;
            using (SolidBrush hot = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
            using (SolidBrush down = new SolidBrush(Color.FromArgb(52, 255, 255, 255)))
            using (SolidBrush soft = new SolidBrush(Color.FromArgb(64, Ui.Accent)))
            using (SolidBrush acc = new SolidBrush(Ui.Accent))
            using (Pen line = new Pen(Color.FromArgb(30, 255, 255, 255), 1))
            {
                for (int i = 0; i < BtnCount; i++)
                {
                    Rectangle r = btn[i];
                    if (GroupStart(i))
                    {
                        float lx = r.X - u - 0.5f;
                        g.DrawLine(line, lx, r.Y + u, lx, r.Bottom - u);
                    }
                    bool on = BtnActive(i), dis = BtnDisabled(i);
                    RectangleF br = new RectangleF(r.X + 1.5f, r.Y + 1.5f, r.Width - 3, r.Height - 3);
                    if (on && i < 10)
                    {
                        Ui.FillRound(g, soft, br, rad);
                        Ui.FillRound(g, acc, new RectangleF(r.X + r.Width * 0.3f, r.Bottom - 4.5f, r.Width * 0.4f, 2.5f), 1.25f);
                    }
                    if (!dis)
                    {
                        if (i == downBtn) Ui.FillRound(g, down, br, rad);
                        else if (i == hotBtn) Ui.FillRound(g, hot, br, rad);
                    }
                    Color c = dis ? Color.FromArgb(80, Ui.Text) : (on ? Color.White : Ui.Text);
                    DrawIcon(g, i, r, c, pw);
                }
            }
        }
        tbDirty = false;
    }

    // ---- Paneel unten: Zeitleiste und Tastenhinweise ----
    Hint AddHint(int prio, string label, string sep, params string[] caps)
    {
        Hint h = new Hint();
        h.Prio = prio;
        h.Label = label;
        h.Sep = sep;
        h.Caps = caps;
        hints.Add(h);
        return h;
    }

    // Texte der Werkzeugleiste in der aktuellen Sprache
    void InitTexts()
    {
        string ctrl = L.KeyCtrl;
        BtnName = L.ButtonNames();
        BtnKeys = new string[][] {
            new string[] { "R" }, new string[] { "F" }, new string[] { "V" },
            new string[] { "2" }, new string[] { "3" }, new string[] { "4" }, new string[] { "5" }, new string[] { "6" }, new string[] { "7" }, new string[] { "8" },
            null, null, null, null, null, null,
            new string[] { ctrl, "Z" }, new string[] { ctrl, "Y" }, new string[] { ctrl, "C" }, new string[] { ctrl, "S" }, new string[] { L.KeyEsc } };
    }

    // Reihenfolge = Anzeige von links nach rechts; Prio: je groesser, desto eher faellt der Hinweis bei Platzmangel weg
    void InitHints()
    {
        string ctrl = L.KeyCtrl;
        hints.Clear();
        AddHint(3, L.Region, null, L.CapDrag);
        AddHint(8, L.Window, null, "F");
        AddHint(9, L.FullScreen, null, "V");
        AddHint(6, L.Browse, null, L.CapWheel).Multi = true;
        AddHint(5, L.Mark, null, L.CapWheelClick).Count = true;
        AddHint(4, L.HoldSwitch, null, L.KeySpace);
        AddHint(11, L.Tool, "–", "1", "8");
        AddHint(10, L.Undo, "+", ctrl, "Z");
        AddHint(1, L.Copy, "+", ctrl, "C");
        AddHint(7, L.Save, "+", ctrl, "S");
        AddHint(2, L.Close, null, L.KeyEsc);
    }

    // Die Sprache wurde gewechselt, waehrend die Maske offen (oder per Leertaste versteckt) ist:
    // alles neu aufbauen, was Text enthaelt oder mit Text vermessen wurde.
    public void LangChanged()
    {
        if (IsDisposed) return;
        HideTip();
        ToastOff();
        InitTexts();
        InitHints();
        LayoutPanel();                          // misst Zeitleiste und Hinweise neu, Paneel wird neu gemalt
        tbDirty = true;
        if (hover >= 0) SetHoverRaw(hover);     // Etikett des Fensters unter dem Mauszeiger
        Invalidate();
    }

    int CountPillW()
    {
        int ph = (int)(f * 1.2f);
        return Math.Max(ph, (int)Math.Ceiling(Ui.TextW(mg, marked.Count.ToString(), fontCap)) + u + 2);
    }

    float HintWidth(Hint h)
    {
        float w = 0;
        for (int i = 0; i < h.Caps.Length; i++)
        {
            if (i > 0) w += SepW(h.Sep);
            w += Ui.CapW(mg, fontCap, h.Caps[i], capH);
        }
        if (hintLabels) w += u + (float)Math.Ceiling(Ui.TextW(mg, h.Label, font));
        if (h.Count && marked.Count > 0) w += u + CountPillW();
        return w;
    }

    // Unwichtige Hinweise weglassen, bis die Zeile passt; reicht auch das nicht, nur noch Tasten ohne Text.
    void LayoutHints()
    {
        float avail = panel.Width - 2 * f, gap = f * 1.5f, total = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            hintLabels = pass == 0;
            foreach (Hint h in hints) h.On = !h.Multi || rec.Count > 1;
            bool fits = false;
            while (true)
            {
                int n = 0;
                Hint worst = null;
                total = 0;
                foreach (Hint h in hints)
                {
                    if (!h.On) continue;
                    h.Wd = HintWidth(h);
                    total += h.Wd;
                    n++;
                    if (worst == null || h.Prio > worst.Prio) worst = h;
                }
                total += Math.Max(0, n - 1) * gap;
                if (total <= avail) { fits = true; break; }
                if (n <= (pass == 0 ? 3 : 1)) break;
                worst.On = false;
            }
            if (fits) break;
        }
        float x = panel.X + (panel.Width - total) / 2f;
        foreach (Hint h in hints)
        {
            if (!h.On) continue;
            h.X = (float)Math.Round(x);
            x += h.Wd + gap;
        }
    }

    void LayoutPanel()
    {
        bool multi = rec.Count > 1;
        int pw = Math.Min(W - 2 * f, f * 96);
        int padY = (int)(f * 0.7f), rowH = (int)(f * 2.6f);
        int ph = padY * 2 + capH + 2 + (multi ? rowH + u / 2 : 0);
        panel = new Rectangle((W - pw) / 2, H - ph - 3 * u, pw, ph);
        hintY = panel.Bottom - padY - capH - 2;
        if (multi)
        {
            int lw = (int)Math.Ceiling(Ui.TextW(mg, L.ImageOf(888, 888), font)) + f;
            int rw = (int)Math.Ceiling(Ui.TextW(mg, (88.8).ToString("0.0", L.Num) + " s", font)) + f;
            track = new Rectangle(panel.X + f + lw, panel.Y + padY, Math.Max(f, pw - 2 * f - lw - rw), rowH);
        }
        else track = Rectangle.Empty;
        LayoutHints();
        panelDirty = true;
    }

    Rectangle PanelBox() { return Rectangle.Inflate(panel, Sh, Sh); }

    // Nur die Zeile mit der Zeitleiste nimmt Klicks; die Hinweiszeile laesst sie durch.
    Rectangle ScrubRect() { return rec.Count > 1 ? Rectangle.Inflate(track, f, 0) : Rectangle.Empty; }

    void SetPanelOff(bool off)
    {
        if (panelOff == off) return;
        panelOff = off;
        Invalidate(PanelBox());
    }

    float TickX(int i)
    {
        float x0 = track.X, w = track.Width;
        double span = rec.Times[rec.Count - 1] - rec.Times[0];
        if (span <= 0) return x0 + w * i / Math.Max(1, rec.Count - 1);
        return x0 + (float)(w * (rec.Times[i] - rec.Times[0]) / span);
    }

    int NearestTick(int x)
    {
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < rec.Count; i++)
        {
            float d = Math.Abs(TickX(i) - x);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    void ScrubTo(int x)
    {
        if (rec.Count > 1) LoadFrame(NearestTick(x));
    }

    void DrawTimeline(Graphics g)
    {
        float cy = track.Y + track.Height / 2f;
        Ui.Str(g, L.ImageOf(idx + 1, rec.Count), font, Ui.Sub, panel.X + f, track.Y, track.Height);
        string ts = rec.Times[idx].ToString("0.0", L.Num) + " s";
        Ui.Str(g, ts, font, Ui.Sub, panel.Right - f - (float)Math.Ceiling(Ui.TextW(mg, ts, font)), track.Y, track.Height);

        float bh = Math.Max(2, u / 2);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
            Ui.FillRound(g, b, new RectangleF(track.X - bh, cy - bh / 2, track.Width + 2 * bh, bh), bh / 2);

        float tw = Math.Max(2f, f / 6f), th = f, dot = Math.Max(3f, f / 4f);
        using (SolidBrush tick = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
        using (SolidBrush hot = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
        using (SolidBrush green = new SolidBrush(Ui.Green))
        using (SolidBrush acc = new SolidBrush(Ui.Accent))
        {
            for (int i = 0; i < rec.Count; i++)
            {
                if (i == idx) continue;
                float x = TickX(i);
                bool mk = markedIdx.Contains(i);
                g.FillRectangle(mk ? green : (i == hotTick ? hot : tick), x - tw / 2, cy - th / 2, tw, th);
                if (mk) g.FillEllipse(green, x - dot / 2, cy + th / 2 + 2, dot, dot);
            }
            // Abspielkopf
            float px = TickX(idx), ph = f * 1.5f, kd = f * 0.7f;
            Ui.FillRound(g, acc, new RectangleF(px - tw, cy - ph / 2, tw * 2, ph), tw);
            g.FillEllipse(acc, px - kd / 2, cy - ph / 2 - kd * 0.6f, kd, kd);
            if (markedIdx.Contains(idx)) g.FillEllipse(green, px - dot / 2, cy + ph / 2 + 2, dot, dot);
        }
    }

    void DrawHints(Graphics g)
    {
        foreach (Hint h in hints)
        {
            if (!h.On) continue;
            float x = h.X;
            for (int i = 0; i < h.Caps.Length; i++)
            {
                if (i > 0)
                {
                    int sw = SepW(h.Sep);
                    Ui.StrC(g, h.Sep, font, Ui.Sub, new RectangleF(x, hintY, sw, capH));
                    x += sw;
                }
                int cw = Ui.CapW(mg, fontCap, h.Caps[i], capH);
                Ui.Cap(g, fontCap, h.Caps[i], new RectangleF(x, hintY, cw, capH));
                x += cw;
            }
            if (hintLabels)
            {
                x += u;
                Ui.Str(g, h.Label, font, Ui.Sub, x, hintY, capH);
                x += (float)Math.Ceiling(Ui.TextW(mg, h.Label, font));
            }
            if (h.Count && marked.Count > 0)
            {
                x += u;
                int pw = CountPillW(), ph = (int)(f * 1.2f);
                RectangleF pr = new RectangleF(x, hintY + (capH - ph) / 2, pw, ph);
                using (SolidBrush b = new SolidBrush(Ui.Green)) Ui.FillRound(g, b, pr, ph / 2f);
                Ui.StrC(g, marked.Count.ToString(), fontCap, Color.FromArgb(12, 36, 22), pr);
            }
        }
    }

    void RenderPanel()
    {
        int bw = panel.Width + 2 * Sh, bh = panel.Height + 2 * Sh;
        if (panelBmp == null || panelBmp.Width != bw || panelBmp.Height != bh)
        {
            if (panelBmp != null) panelBmp.Dispose();
            panelBmp = new Bitmap(bw, bh, PixelFormat.Format32bppPArgb);
        }
        using (Graphics g = Graphics.FromImage(panelBmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(Sh - panel.X, Sh - panel.Y);   // ab hier in Maskenkoordinaten
            Ui.PanelBg(g, panel, f * 0.6f);
            if (rec.Count > 1) DrawTimeline(g);
            DrawHints(g);
        }
        panelDirty = false;
    }

    void PanelChanged()
    {
        panelDirty = true;
        Invalidate(PanelBox());
    }

    // ---- kurze Meldung oben in der Maske ----
    void ShowToast(string text)
    {
        if (toastText != null) Invalidate(Rectangle.Inflate(toastRect, Sh + 1, Sh + 1));
        toastText = text;
        int w = (int)Math.Ceiling(Ui.TextW(mg, text, fontCap)) + (int)(f * 2.8f), h = 2 * f;
        toastRect = new Rectangle((W - w) / 2, 2 * f, w, h);
        Invalidate(Rectangle.Inflate(toastRect, Sh + 1, Sh + 1));
        toastTimer.Stop();
        toastTimer.Start();
    }

    void ToastOff()
    {
        toastTimer.Stop();
        if (toastText == null || IsDisposed) return;
        toastText = null;
        Invalidate(Rectangle.Inflate(toastRect, Sh + 1, Sh + 1));
    }

    void DrawToast(Graphics g)
    {
        Rectangle r = toastRect;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Ui.PanelBg(g, r, r.Height / 2f);
        float d = f * 0.6f;
        using (SolidBrush b = new SolidBrush(Ui.Green)) g.FillEllipse(b, r.X + f * 0.8f, r.Y + (r.Height - d) / 2f, d, d);
        Ui.Str(g, toastText, fontCap, Ui.Text, r.X + f * 1.8f, r.Y, r.Height);
    }

    // ---- Auswahl: Griffe, Groesse ----
    Point HandlePt(int i)
    {
        int l = sel.Left, t = sel.Top, r = sel.Right, b = sel.Bottom, cx = (l + r) / 2, cy = (t + b) / 2;
        switch (i)
        {
            case 0: return new Point(l, t);
            case 1: return new Point(cx, t);
            case 2: return new Point(r, t);
            case 3: return new Point(r, cy);
            case 4: return new Point(r, b);
            case 5: return new Point(cx, b);
            case 6: return new Point(l, b);
            default: return new Point(l, cy);
        }
    }

    // 0 links oben, weiter im Uhrzeigersinn; -1: kein Griff
    int HandleAt(Point p)
    {
        int small = Math.Min(sel.Width, sel.Height);
        int z = Math.Max(3, Math.Min(Math.Max(u, 7), small / 3));
        for (int i = 0; i < 8; i += 2)
        {
            Point c = HandlePt(i);
            if (Math.Abs(p.X - c.X) <= z && Math.Abs(p.Y - c.Y) <= z) return i;
        }
        int e = Math.Max(2, Math.Min(Math.Max(4, u / 2), small / 4));
        bool inX = p.X >= sel.Left - e && p.X <= sel.Right + e, inY = p.Y >= sel.Top - e && p.Y <= sel.Bottom + e;
        if (inX && Math.Abs(p.Y - sel.Top) <= e) return 1;
        if (inX && Math.Abs(p.Y - sel.Bottom) <= e) return 5;
        if (inY && Math.Abs(p.X - sel.Left) <= e) return 7;
        if (inY && Math.Abs(p.X - sel.Right) <= e) return 3;
        return -1;
    }

    static Cursor HandleCursor(int h)
    {
        if (h == 0 || h == 4) return Cursors.SizeNWSE;
        if (h == 2 || h == 6) return Cursors.SizeNESW;
        if (h == 1 || h == 5) return Cursors.SizeNS;
        return Cursors.SizeWE;
    }

    string SizeText() { return sel.Width + " × " + sel.Height; }

    Rectangle SizeLabelRect()
    {
        int lw = (int)Math.Ceiling(Ui.TextW(mg, SizeText(), fontCap)) + f, lh = capH;
        Rectangle r = new Rectangle(sel.X - 1, sel.Y - lh - u, lw, lh);
        if (r.Y < 2 || r.IntersectsWith(Rectangle.Inflate(ToolbarRect(), 2, 2)))
            r = new Rectangle(sel.X + u, sel.Y + u, lw, lh);                  // kein Platz darueber: nach innen
        if (r.Right > W - 2) r.X = W - 2 - lw;
        if (r.X < 2) r.X = 2;
        if (r.Bottom > H - 2) r.Y = H - 2 - lh;
        if (r.Y < 2) r.Y = 2;
        return r;
    }

    void DrawSelection(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.None;
        // Rahmen direkt ausserhalb der Auswahl; am Bildschirmrand auf dem letzten Pixel
        int x1 = Math.Max(0, sel.X - 1), y1 = Math.Max(0, sel.Y - 1), x2 = Math.Min(W - 1, sel.Right), y2 = Math.Min(H - 1, sel.Bottom);
        using (Pen sh = new Pen(Color.FromArgb(90, 0, 0, 0), 1)) g.DrawRectangle(sh, x1 - 1, y1 - 1, x2 - x1 + 2, y2 - y1 + 2);
        using (Pen pen = new Pen(Ui.Accent, 1))
        {
            g.DrawRectangle(pen, x1, y1, x2 - x1, y2 - y1);
            if (tool == 0 && !(drag == 1 && dragMoved))
            {
                int hs = HandleSize;
                for (int i = 0; i < 8; i++)
                {
                    if ((i == 1 || i == 5) && sel.Width < 4 * hs) continue;
                    if ((i == 3 || i == 7) && sel.Height < 4 * hs) continue;
                    if (sel.Width < 2 * hs || sel.Height < 2 * hs) continue;
                    Point c = HandlePt(i);
                    Rectangle hr = new Rectangle(Ui.Clamp(c.X - hs / 2, 0, W - hs), Ui.Clamp(c.Y - hs / 2, 0, H - hs), hs, hs);
                    g.FillRectangle(Brushes.White, hr);
                    g.DrawRectangle(pen, hr.X, hr.Y, hr.Width - 1, hr.Height - 1);
                }
            }
        }
        Rectangle lr = SizeLabelRect();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Ui.Pill(g, lr, f * 0.35f);
        Ui.StrC(g, SizeText(), fontCap, Ui.Text, lr);
    }

    void DrawHover(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.None;
        Rectangle r = hoverRect;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(26, Ui.Accent))) g.FillRectangle(b, r);
        using (Pen p = new Pen(Ui.Accent, 2)) g.DrawRectangle(p, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
        if (hoverLbl == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Ui.Pill(g, hoverLblRect, f * 0.35f);
        Ui.StrC(g, hoverLbl, fontCap, Ui.Text, hoverLblRect);
    }

    // ---- Maus ----
    // Mauszeiger ohne gedrueckte Taste: Knopf unter der Maus, Zeiger, Fenster-Hervorhebung
    void Track(Point pt)
    {
        if (drag != 0 || IsDisposed) return;
        bool overTb = TbVisible && ToolbarRect().Contains(pt);
        SetHotBtn(overTb ? BtnAt(pt) : -1);
        bool overPanel = !overTb && ScrubRect().Contains(pt);
        int tick = overPanel ? NearestTick(pt.X) : -1;
        if (tick != hotTick)
        {
            hotTick = tick;
            PanelChanged();
        }
        Cursor c = Cursors.Cross;
        if (overTb) c = Cursors.Default;
        else if (overPanel) c = Cursors.Hand;
        else if (tool == 0 && hasSel)
        {
            int h = HandleAt(pt);
            if (h >= 0) c = HandleCursor(h);
            else if (sel.Contains(pt)) c = Cursors.SizeAll;
        }
        if (Cursor != c) Cursor = c;
        if (!overTb && !overPanel) UpdateHover(pt);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Point pt = e.Location;
        bool armed = clickArmed;
        clickArmed = false;
        // Ein Ziehen laeuft noch, obwohl die linke Taste laengst los ist (Loslassen ging an ein anderes Fenster): erst beenden
        if (drag != 0 && (e.Button == MouseButtons.Left || (Control.MouseButtons & ~e.Button) == MouseButtons.None)) FinishDrag(pt, true);
        if (drag != 0) return;
        if (e.Button == MouseButtons.Right)
        {
            if (hasSel) ClearSel(); else Close();
            return;
        }
        if (e.Button == MouseButtons.Middle) { Mark(); return; }
        if (e.Button != MouseButtons.Left) return;
        HideTip();
        if (TbVisible && ToolbarRect().Contains(pt))
        {
            drag = 6;
            downBtn = BtnAt(pt);
            ToolbarChanged();
            return;
        }
        if (ScrubRect().Contains(pt))
        {
            drag = 4;
            ScrubTo(pt.X);
            return;
        }
        if (tool != 0) { BeginShape(pt); return; }
        drag = 1;
        if (hasSel)
        {
            int h = HandleAt(pt);
            if (h >= 0) { drag = 3; dragHandle = h; }
            else if (sel.Contains(pt))
            {
                // Doppelklick in die Auswahl: kopieren - aber nur, wenn schon der erste Klick ruhig in der Auswahl lag
                if (e.Clicks == 2 && armed) { drag = 0; CopyAndClose(); return; }
                drag = 2;
            }
        }
        dragStart = pt;
        selStart = sel;
        dragMoved = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point pt = e.Location;
        // Loslassen verpasst (z. B. ueber dem Fensterwechsler oder dem Startmenue): das Ziehen hier beenden
        if (drag != 0 && Control.MouseButtons == MouseButtons.None) FinishDrag(pt, true);
        if (drag == 0) { Track(pt); return; }
        if (drag == 4) { ScrubTo(pt.X); return; }
        if (drag == 5) { ShapeMove(pt); return; }
        if (drag == 6) return;
        int dx = pt.X - dragStart.X, dy = pt.Y - dragStart.Y;
        if (!dragMoved && Math.Abs(dx) + Math.Abs(dy) < 4) return;
        Rectangle n;
        if (drag == 1)
        {
            int ax = Ui.Clamp(dragStart.X, 0, W), ay = Ui.Clamp(dragStart.Y, 0, H), bx = Ui.Clamp(pt.X, 0, W), by = Ui.Clamp(pt.Y, 0, H);
            int x1 = Math.Min(ax, bx), x2 = Math.Max(ax, bx), y1 = Math.Min(ay, by), y2 = Math.Max(ay, by);
            if (x2 == x1) { if (x2 < W) x2++; else x1--; }
            if (y2 == y1) { if (y2 < H) y2++; else y1--; }
            n = Rectangle.FromLTRB(x1, y1, x2, y2);
        }
        else if (drag == 2)
        {
            n = new Rectangle(Ui.Clamp(selStart.X + dx, 0, W - selStart.Width), Ui.Clamp(selStart.Y + dy, 0, H - selStart.Height), selStart.Width, selStart.Height);
        }
        else
        {
            int l = selStart.Left, t = selStart.Top, r = selStart.Right, b = selStart.Bottom, hd = dragHandle;
            if (hd == 0 || hd == 6 || hd == 7) l = Ui.Clamp(l + dx, 0, r - MinSel);
            if (hd == 2 || hd == 3 || hd == 4) r = Ui.Clamp(r + dx, l + MinSel, W);
            if (hd == 0 || hd == 1 || hd == 2) t = Ui.Clamp(t + dy, 0, b - MinSel);
            if (hd == 4 || hd == 5 || hd == 6) b = Ui.Clamp(b + dy, t + MinSel, H);
            n = Rectangle.FromLTRB(l, t, r, b);
        }
        if (dragMoved && hasSel && n == sel) return;
        // Die Auswahl kommt dem Paneel unten in die Quere: bis zum Loslassen ausblenden
        if (!panelOff && Rectangle.Inflate(n, HandlePad, HandlePad).IntersectsWith(PanelBox())) SetPanelOff(true);
        Region rg = BeginChange();
        dragMoved = true;
        sel = n;
        hasSel = true;
        EndChange(rg);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || drag == 0) return;
        FinishDrag(e.Location, false);
    }

    // Ende eines Ziehens. lost: die Taste wurde woanders losgelassen - aufraeumen, aber nichts ausloesen.
    void FinishDrag(Point pt, bool lost)
    {
        int d = drag;
        if (d == 0) return;
        if (d == 6)
        {
            int b = downBtn;
            drag = 0;
            downBtn = -1;
            ToolbarChanged();
            if (!lost && b >= 0 && !BtnDisabled(b) && BtnAt(pt) == b) Press(b);
            if (!IsDisposed) Track(pt);
            return;
        }
        if (d == 5)
        {
            drag = 0;
            CommitShape();
            SetPanelOff(false);
            Track(pt);
            return;
        }
        if (d == 4)
        {
            drag = 0;
            Track(pt);
            return;
        }
        bool armed = false;
        Region rg = BeginChange();
        drag = 0;
        if (d == 1)
        {
            if (!dragMoved)
            {
                // Klick ohne Ziehen: im Fenster-Modus das Fenster darunter waehlen, sonst Auswahl aufheben
                if (!lost && mode == 1)
                {
                    int n = FindWin(pt);
                    if (n >= 0) { sel = Wins()[n].R; pickRect = sel; hasSel = true; }
                }
                else if (!lost) hasSel = false;
            }
            else if (sel.Width < MinSel || sel.Height < MinSel) hasSel = false;
        }
        else if (d == 2 && !dragMoved && !lost)
        {
            armed = true;
            // Fenster-Modus: ein Klick in ein schon gewaehltes Fenster waehlt das Fenster unter dem Zeiger
            // (sonst waere nach einem maximierten Fenster kein anderes mehr erreichbar)
            if (mode == 1 && sel == pickRect)
            {
                int n = FindWin(pt);
                if (n >= 0 && Wins()[n].R != sel) { sel = Wins()[n].R; pickRect = sel; armed = false; }
            }
        }
        dragMoved = false;
        EndChange(rg);
        SetPanelOff(false);
        clickArmed = armed;
        Track(pt);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Feine Mausraeder und Touchpads schicken viele kleine Schritte: erst ein voller Rastschritt blaettert
        clickArmed = false;
        wheelAcc += e.Delta;
        int n = wheelAcc / 120;
        wheelAcc -= n * 120;
        if (n != 0) Step(-n);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (drag != 0 || IsDisposed) return;
        SetHotBtn(-1);
        if (hotTick != -1) { hotTick = -1; PanelChanged(); }
    }

    // ---- Leertaste halten: Maske weg, Fenster wechseln; loslassen: neues Bild ----
    public void BeginPeek()
    {
        if (IsDisposed || busy || peekHidden) return;
        drag = 0;
        dragMoved = false;
        downBtn = -1;
        hotBtn = -1;
        tbDirty = true;
        panelOff = false;
        clickArmed = false;
        wheelAcc = 0;
        if (curShape != null) { DropCache(curShape); curShape = null; }
        if (hasSel && (sel.Width < MinSel || sel.Height < MinSel)) hasSel = false;
        HideTip();
        fadeTimer.Stop();
        Hide();
        peekHidden = true;
        peekTick = Environment.TickCount;
    }

    // fresh: ein neues Bild des Bildschirms anhaengen (sonst nur die Maske zurueckholen)
    public void EndPeek(bool fresh)
    {
        if (IsDisposed || !peekHidden) return;
        peekHidden = false;
        if (fresh)
        {
            WinInfo[] w = null;
            try { w = WinList.Capture(rec.Bounds); } catch { }
            // Kurz nach dem Verstecken abwarten, bis der Bildschirm einmal ohne die Maske zusammengesetzt wurde,
            // sonst kann sie noch im neuen Bild stehen (Leertaste nur angetippt, waehrend die Maske beschaeftigt war)
            if (unchecked(Environment.TickCount - peekTick) < 250)
            {
                try { Native.DwmFlush(); Native.DwmFlush(); } catch { }
            }
            int before = rec.Count;
            try { rec.Append(); } catch { }
            if (rec.Count > before) winLists.Add(w != null ? w : new WinInfo[0]);   // Fensterliste gehoert zum neuen Bild
            LayoutPanel();
            LoadFrame(rec.Count - 1);
        }
        SetAlpha(FadeFrom);
        Show();
        Bounds = rec.Bounds;
        Activate();
        Native.SetForegroundWindow(Handle);
        Invalidate();
        Track(MousePt());
        Update();
        StartFade();
    }

    // ---- Tasten (kommen ueber den globalen Tastatur-Hook) ----
    public static bool WantsKey(Keys k, bool ctrl)
    {
        if (k == Keys.Escape || k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || k == Keys.Return) return true;
        if (!ctrl && ((k >= Keys.D1 && k <= Keys.D8) || k == Keys.R || k == Keys.F || k == Keys.V)) return true;
        return ctrl && (k == Keys.C || k == Keys.S || k == Keys.Z || k == Keys.Y || k == Keys.A);
    }

    public void HandleKey(Keys k, bool ctrl)
    {
        if (IsDisposed || busy || peekHidden) return;
        clickArmed = false;
        if (k == Keys.Escape) Close();
        else if (k == Keys.Left) Step(-1);
        else if (k == Keys.Right) Step(1);
        else if (k == Keys.Home) LoadFrame(0);
        else if (k == Keys.End) LoadFrame(rec.Count - 1);
        else if (k == Keys.Return || (ctrl && k == Keys.C)) CopyAndClose();
        else if (ctrl && k == Keys.S) SaveAndClose();
        else if (ctrl && k == Keys.Z) Undo();
        else if (ctrl && k == Keys.Y) Redo();
        else if (ctrl && k == Keys.A) FullSel();
        else if (ctrl) return;
        else if (k == Keys.V) FullSel();
        else if (k == Keys.R) SetMode(0);
        else if (k == Keys.F) SetMode(1);
        else if (k >= Keys.D1 && k <= Keys.D8) SetTool(k - Keys.D1);
    }

    // ---- Ergebnis ----
    Bitmap Crop(Rectangle r)
    {
        r.Intersect(new Rectangle(0, 0, W, H));
        if (r.Width < 1 || r.Height < 1) r = new Rectangle(0, 0, W, H);
        Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(frame, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.InterpolationMode = InterpolationMode.Default;
            g.TranslateTransform(-r.X, -r.Y);
            DrawShapes(g, r);      // Zeichnungen gehoeren ins Bild
        }
        return b;
    }

    // Fehlermeldung; solange sie offen ist, gehen Enter und Esc an sie und nicht an die Maske
    void Fail(string text)
    {
        busy = true;
        try { MessageBox.Show(this, text, "Snipshot"); }
        finally { busy = false; }
    }

    // Ist genau dieser Ausschnitt (Bild, Flaeche, Zeichnungen) schon gemerkt?
    bool IsMarked(Rectangle r)
    {
        foreach (MarkKey k in markKeys) if (k.Idx == idx && k.Ver == editVer && k.R == r) return true;
        return false;
    }

    void Mark()
    {
        try
        {
            Rectangle cr = CropRect();
            string path = History.NewPath();
            Bitmap b = Crop(cr);
            marked.Add(path);
            MarkKey k = new MarkKey();
            k.Idx = idx;
            k.Ver = editVer;
            k.R = cr;
            markKeys.Add(k);
            if (!markedIdx.Contains(idx)) markedIdx.Add(idx);
            History.SaveAsync(b, path);      // PNG entsteht im Hintergrund, die Maske bleibt sofort bedienbar
            LayoutHints();
            PanelChanged();
            ShowToast(L.Marked(marked.Count));
        }
        catch (Exception ex) { Fail(L.MarkFailed(ex.Message)); }
    }

    void CopyAndClose()
    {
        string done = null, path = null;
        Bitmap b = null;
        try
        {
            Rectangle cr = CropRect();
            b = Crop(cr);
            // Der aktuelle Ausschnitt gehoert dazu, ausser genau er ist schon gemerkt
            if (!IsMarked(cr))
            {
                try { path = History.NewPath(); } catch { }
            }
            DataObject data = new DataObject();
            System.Collections.Specialized.StringCollection files = null;
            if (marked.Count + (path != null ? 1 : 0) > 1)
            {
                // mehrere Stellen: als Dateien in die Zwischenablage (Discord fuegt alle ein);
                // dafuer muessen alle Dateien fertig geschrieben sein
                if (path != null)
                {
                    try { History.Save(b, path); marked.Add(path); } catch { }
                    path = null;
                }
                History.WaitPending(10000);
                files = new System.Collections.Specialized.StringCollection();
                foreach (string p in marked) if (File.Exists(p)) files.Add(p);
            }
            if (files != null && files.Count > 1)
            {
                data.SetFileDropList(files);
                done = L.ImagesCopied(files.Count);
            }
            else
            {
                data.SetImage(b);
                done = L.Copied;
            }
            Clipboard.SetDataObject(data, true, 4, 30);
        }
        catch (Exception ex)
        {
            done = null;
            Fail(L.CopyFailed(ex.Message));
        }
        finally
        {
            if (b != null)
            {
                // einzelnes Bild: fuer den Verlauf im Hintergrund speichern (gibt das Bild danach frei)
                if (path != null) { try { History.SaveAsync(b, path); } catch { } }
                else b.Dispose();
            }
        }
        Rectangle screen = rec.Bounds;
        Close();
        if (done != null) Toast.Popup(screen, done);
    }

    void SaveAndClose()
    {
        bool ok = false;
        try
        {
            Directory.CreateDirectory(Cfg.SaveDir);
            string path = Path.Combine(Cfg.SaveDir, "Snipshot_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");
            using (Bitmap b = Crop(CropRect()))
            {
                b.Save(path, ImageFormat.Png);
                DataObject data = new DataObject();
                data.SetImage(b);
                Clipboard.SetDataObject(data, true, 4, 30);
            }
            ok = true;
        }
        catch (Exception ex) { Fail(L.SaveFailed(ex.Message)); }
        Rectangle screen = rec.Bounds;
        Close();
        if (ok) Toast.Popup(screen, L.SavedCopied);
    }

    // ---- Zeichnen ----
    protected override void OnPaintBackground(PaintEventArgs e) { }

    void Blit(Graphics g, Rectangle r)
    {
        r.Intersect(new Rectangle(0, 0, W, H));
        if (r.Width > 0 && r.Height > 0) g.DrawImage(frame, r, r, GraphicsUnit.Pixel);
    }

    static void DrawCache(Graphics g, Bitmap b, Point at)
    {
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(b, new Rectangle(at.X, at.Y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle clip = e.ClipRectangle;
        clip.Intersect(new Rectangle(0, 0, W, H));

        // Besteht die geaenderte Flaeche aus mehreren Rechtecken, nur diese malen (nicht das ganze Rechteck drumherum)
        RectangleF[] scans = null;
        if (updRgn != null)
        {
            try
            {
                using (Matrix mx = new Matrix()) scans = updRgn.GetRegionScans(mx);
                if (scans.Length > 0 && scans.Length <= 256) g.SetClip(updRgn, CombineMode.Intersect);
                else scans = null;
            }
            catch { scans = null; }
            updRgn.Dispose();
            updRgn = null;
        }

        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        if (scans == null) Blit(g, clip);
        else foreach (RectangleF s in scans) Blit(g, Rectangle.Intersect(Rectangle.Round(s), clip));
        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Default;

        DrawShapes(g, clip);

        // Abdunklung: kraeftig um Auswahl oder hervorgehobenes Fenster, sonst nur leicht
        g.SmoothingMode = SmoothingMode.None;
        if (Strong)
        {
            Rectangle c = ClearArea();
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            {
                g.FillRectangle(dim, 0, 0, W, c.Top);
                g.FillRectangle(dim, 0, c.Bottom, W, H - c.Bottom);
                g.FillRectangle(dim, 0, c.Top, c.Left, c.Height);
                g.FillRectangle(dim, c.Right, c.Top, W - c.Right, c.Height);
            }
        }
        else
        {
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillRectangle(dim, clip);
        }

        if (hasSel) DrawSelection(g);
        else if (Pick && hover >= 0) DrawHover(g);

        Rectangle pb = PanelBox();
        if (!panelOff && clip.IntersectsWith(pb))
        {
            if (panelDirty || panelBmp == null) RenderPanel();
            DrawCache(g, panelBmp, pb.Location);
        }
        if (TbVisible)
        {
            Rectangle tb = Rectangle.Inflate(ToolbarRect(), Sh, Sh);
            if (clip.IntersectsWith(tb))
            {
                if (tbDirty || tbBmp == null) RenderToolbar();
                DrawCache(g, tbBmp, tb.Location);
            }
        }
        if (tipOn && hotBtn >= 0) DrawTip(g);
        if (toastText != null) DrawToast(g);
    }
}

// Verlauf: jede kopierte oder markierte Aufnahme als PNG, die neuesten 100 bleiben.
static class History
{
    const int Keep = 100;
    public static string Dir { get { return Path.Combine(Cfg.SaveDir, "Verlauf"); } }

    static readonly object gate = new object();
    static int pending;
    static string lastPath;

    // Legt den Dateinamen fuer eine neue Aufnahme fest (die Datei selbst entsteht erst beim Speichern).
    public static string NewPath()
    {
        Directory.CreateDirectory(Dir);
        lock (gate)
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff");
            string path = Path.Combine(Dir, stamp + ".png");
            for (int n = 2; path == lastPath || File.Exists(path); n++) path = Path.Combine(Dir, stamp + "_" + n + ".png");
            lastPath = path;
            return path;
        }
    }

    public static void Save(Bitmap b, string path)
    {
        b.Save(path, ImageFormat.Png);
        string[] files;
        try { files = Files(); } catch { return; }
        for (int i = Keep; i < files.Length; i++)
        {
            try { File.Delete(files[i]); } catch { }     // eine gerade geoeffnete Datei haelt den Rest nicht auf
        }
    }

    // Speichert im Hintergrund (der Tastatur-Hook haengt am UI-Thread und darf nicht warten) und gibt b danach frei.
    public static void SaveAsync(Bitmap b, string path)
    {
        lock (gate) pending++;
        try
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Save(b, path); }
                catch { try { File.Delete(path); } catch { } }
                finally
                {
                    b.Dispose();
                    lock (gate) { pending--; Monitor.PulseAll(gate); }
                }
            });
        }
        catch
        {
            b.Dispose();
            lock (gate) { pending--; Monitor.PulseAll(gate); }
            throw;
        }
    }

    // Wartet (hoechstens ms), bis alle Hintergrund-Speicherungen fertig sind.
    public static bool WaitPending(int ms)
    {
        Stopwatch sw = Stopwatch.StartNew();
        lock (gate)
        {
            while (pending > 0)
            {
                int left = ms - (int)sw.ElapsedMilliseconds;
                if (left <= 0) return false;
                Monitor.Wait(gate, left);
            }
        }
        return true;
    }

    // neueste zuerst
    public static string[] Files()
    {
        if (!Directory.Exists(Dir)) return new string[0];
        string[] files = Directory.GetFiles(Dir, "*.png");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        Array.Reverse(files);
        return files;
    }
}

// Verlauf als dunkles Kachelfenster: Klick kopiert, Rechtsklick oeffnet das Menue.
sealed class HistoryForm : Form
{
    sealed class Item
    {
        public string Path, Dim;
        public DateTime When;        // Text dazu entsteht beim Zeichnen (L.Stamp), folgt also der Sprache
        public bool HasWhen;
        public Bitmap Thumb;
    }

    readonly List<Item> items = new List<Item>();
    readonly System.Windows.Forms.Timer flashTimer = new System.Windows.Forms.Timer();
    readonly Font font, fontCap, fontTitle;
    readonly int f, u, tw, th, cardW, cardH, headH, capH;
    int cols = 1, x0, scroll, hot = -1, cur = -1, flash = -1, downIdx = -1, thumbGrab;
    bool thumbDrag, loading;
    volatile bool closed;

    public HistoryForm()
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f = Math.Max(13, Math.Min(wa.Width, wa.Height) / 88);
        u = f / 2;
        tw = Math.Max(160, Math.Min(256, wa.Width / 10));
        th = tw * 9 / 16;
        cardW = tw + 2 * u;
        cardH = u + th + (int)(f * 2.2f);
        headH = f * 3;
        capH = (int)(f * 1.5f);
        font = new Font("Segoe UI", f, FontStyle.Regular, GraphicsUnit.Pixel);
        fontCap = new Font("Segoe UI Semibold", f * 0.85f, FontStyle.Regular, GraphicsUnit.Pixel);
        fontTitle = new Font("Segoe UI Semibold", f * 1.2f, FontStyle.Regular, GraphicsUnit.Pixel);

        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowIcon = false;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Panel;
        ForeColor = Ui.Text;
        Text = L.HistoryTitle;
        MinimumSize = new Size(f * 34, f * 22);
        Size = new Size(Math.Min(wa.Width * 2 / 3, 1700), Math.Min(wa.Height * 2 / 3, 1000));
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);

        string[] files = History.Files();
        int n = Math.Min(files.Length, 60);
        for (int i = 0; i < n; i++)
        {
            Item it = new Item();
            it.Path = files[i];
            try { it.When = File.GetLastWriteTime(files[i]); it.HasWhen = true; } catch { }
            items.Add(it);
        }
        flashTimer.Interval = 150;
        flashTimer.Tick += delegate { flashTimer.Stop(); if (!IsDisposed) Close(); };
        Relayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitle(Handle);
    }

    // Die Sprache wurde gewechselt, waehrend das Fenster offen ist (alle Texte entstehen erst beim Zeichnen)
    public void LangChanged()
    {
        if (IsDisposed) return;
        Text = L.HistoryTitle;
        Invalidate();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (loading) return;
        loading = true;
        Item[] todo = items.ToArray();
        int tw0 = tw, th0 = th;
        // Vorschaubilder im Hintergrund laden (erst jetzt, damit das Fenster-Handle sicher existiert)
        ThreadPool.QueueUserWorkItem(delegate
        {
            foreach (Item item in todo)
            {
                if (closed) return;
                Bitmap thumb = null;
                string dim = null;
                try
                {
                    // Datei erst ganz einlesen und dann aus dem Speicher dekodieren: so bleibt sie nicht gesperrt
                    // (Loeschen und Aufraeumen des Verlaufs gehen auch waehrend des Ladens)
                    using (MemoryStream ms = new MemoryStream(ReadShared(item.Path)))
                    using (Image img = Image.FromStream(ms))
                    {
                        float sc = Math.Min(1f, Math.Min((float)tw0 / img.Width, (float)th0 / img.Height));
                        int w = Math.Max(1, (int)(img.Width * sc)), h = Math.Max(1, (int)(img.Height * sc));
                        dim = img.Width + " × " + img.Height;
                        thumb = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(thumb))
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ia.SetWrapMode(WrapMode.TileFlipXY);
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(img, new Rectangle(0, 0, w, h), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                }
                catch { if (thumb != null) { thumb.Dispose(); thumb = null; } }
                if (thumb == null) continue;
                if (closed) { thumb.Dispose(); return; }
                Bitmap t = thumb;
                Item target = item;
                string d = dim;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        int k = closed ? -1 : items.IndexOf(target);
                        if (k < 0) { t.Dispose(); return; }
                        target.Thumb = t;
                        target.Dim = d;
                        Invalidate(Rectangle.Inflate(CardRect(k), 3, 3));
                    });
                }
                catch { t.Dispose(); return; }
            }
        });
    }

    static byte[] ReadShared(string path)
    {
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            byte[] data = new byte[(int)fs.Length];
            int off = 0;
            while (off < data.Length)
            {
                int n = fs.Read(data, off, data.Length - off);
                if (n <= 0) break;
                off += n;
            }
            return data;
        }
    }

    // ---- Anordnung ----
    void Relayout()
    {
        if (cardW == 0) return;
        int cw = ClientSize.Width;
        cols = Math.Max(1, (cw - 2 * f + f) / (cardW + f));
        x0 = Math.Max(f, (cw - (cols * cardW + (cols - 1) * f)) / 2);
        scroll = Ui.Clamp(scroll, 0, MaxScroll());
    }

    int ContentH { get { return f + ((items.Count + cols - 1) / cols) * (cardH + f); } }
    int MaxScroll() { return Math.Max(0, headH + ContentH - ClientSize.Height); }

    Rectangle CardRect(int i)
    {
        return new Rectangle(x0 + (i % cols) * (cardW + f), headH + f + (i / cols) * (cardH + f) - scroll, cardW, cardH);
    }

    int CardAt(Point p)
    {
        if (p.Y < headH) return -1;
        for (int i = 0; i < items.Count; i++) if (CardRect(i).Contains(p)) return i;
        return -1;
    }

    void InvCard(int i)
    {
        if (i >= 0 && i < items.Count) Invalidate(Rectangle.Inflate(CardRect(i), 3, 3));
    }

    Rectangle ThumbRect()
    {
        int ch = ClientSize.Height, trackH = ch - headH - 2 * u, view = ch - headH, max = MaxScroll();
        int bw = Math.Max(4, u * 2 / 3);
        if (max <= 0 || trackH <= 0) return Rectangle.Empty;
        int hgt = Math.Max(2 * f, (int)((long)trackH * view / ContentH));
        if (hgt > trackH) hgt = trackH;
        int y = headH + u + (int)((long)(trackH - hgt) * scroll / max);
        return new Rectangle(ClientSize.Width - bw - 3, y, bw, hgt);
    }

    void ScrollTo(int v)
    {
        v = Ui.Clamp(v, 0, MaxScroll());
        if (v == scroll) return;
        scroll = v;
        hot = thumbDrag ? -1 : CardAt(PointToClient(Cursor.Position));
        Invalidate();
    }

    void ScrollToThumb(int y)
    {
        Rectangle t = ThumbRect();
        int trackH = ClientSize.Height - headH - 2 * u;
        if (t.IsEmpty || trackH - t.Height <= 0) return;
        ScrollTo((int)((long)(y - thumbGrab - headH - u) * MaxScroll() / (trackH - t.Height)));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
        Invalidate();
    }

    // ---- Aktionen ----
    static bool CopyFile(string path)
    {
        try
        {
            using (Image img = Image.FromFile(path))
            {
                DataObject data = new DataObject();
                data.SetImage(img);
                Clipboard.SetDataObject(data, true, 4, 30);
            }
            return true;
        }
        catch (Exception ex) { MessageBox.Show(L.CopyFailed(ex.Message), "Snipshot"); return false; }
    }

    // kopieren, Kachel kurz gruen aufleuchten lassen, dann schliessen
    void CopyIdx(int i)
    {
        if (flash >= 0 || i < 0 || i >= items.Count) return;
        if (!CopyFile(items[i].Path)) return;
        flash = i;
        InvCard(i);
        flashTimer.Start();
    }

    void DeleteIdx(int i)
    {
        if (flash >= 0 || i < 0 || i >= items.Count) return;
        Item it = items[i];
        try { File.Delete(it.Path); } catch { return; }
        if (it.Thumb != null) { it.Thumb.Dispose(); it.Thumb = null; }
        items.RemoveAt(i);
        if (cur >= items.Count) cur = items.Count - 1;
        hot = -1;
        Relayout();
        Invalidate();
    }

    void ShowMenu(int i, Point at)
    {
        Item it = items[i];
        string path = it.Path;
        ContextMenuStrip m = new ContextMenuStrip();
        m.Renderer = new DarkRenderer();
        m.Items.Add(L.Copy, null, delegate { CopyIdx(items.IndexOf(it)); });
        m.Items.Add(L.Open, null, delegate { try { Process.Start(path); } catch { } });
        m.Items.Add(L.ShowInFolder, null, delegate { try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { } });
        m.Items.Add(L.Delete, null, delegate { DeleteIdx(items.IndexOf(it)); });
        m.Closed += delegate { try { BeginInvoke((MethodInvoker)m.Dispose); } catch { } };
        m.Show(this, at);
    }

    void MoveCur(int d)
    {
        if (items.Count == 0) return;
        if (cur < 0) cur = hot >= 0 ? hot : 0;
        else cur = Ui.Clamp(cur + d, 0, items.Count - 1);
        Rectangle r = CardRect(cur);
        int ch = ClientSize.Height;
        if (r.Y < headH + u) scroll = Ui.Clamp(scroll - (headH + f - r.Y), 0, MaxScroll());
        else if (r.Bottom > ch - u) scroll = Ui.Clamp(scroll + r.Bottom - ch + f, 0, MaxScroll());
        Invalidate();
    }

    // ---- Maus und Tasten ----
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (thumbDrag) { ScrollToThumb(e.Y); return; }
        int h = CardAt(e.Location);
        if (h != hot)
        {
            InvCard(hot);
            hot = h;
            InvCard(hot);
        }
        Cursor c = h >= 0 ? Cursors.Hand : Cursors.Default;
        if (Cursor != c) Cursor = c;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hot >= 0) { InvCard(hot); hot = -1; }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (flash >= 0) return;
        if (e.Button == MouseButtons.Left)
        {
            Rectangle t = ThumbRect();
            if (!t.IsEmpty && e.X >= ClientSize.Width - 2 * u - 4 && e.Y >= headH)
            {
                thumbDrag = true;
                thumbGrab = t.Contains(e.Location) ? e.Y - t.Y : t.Height / 2;
                ScrollToThumb(e.Y);
                return;
            }
            downIdx = CardAt(e.Location);
        }
        else if (e.Button == MouseButtons.Right)
        {
            int i = CardAt(e.Location);
            if (i < 0) return;
            cur = i;
            Invalidate();
            ShowMenu(i, e.Location);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (thumbDrag) { thumbDrag = false; Invalidate(); return; }
        int i = CardAt(e.Location);
        if (i >= 0 && i == downIdx) CopyIdx(i);
        downIdx = -1;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ScrollTo(scroll - e.Delta * (cardH + f) / 240);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode;
        if (k == Keys.Escape) { Close(); return true; }
        if (flash >= 0) return true;
        if (k == Keys.Left) { MoveCur(-1); return true; }
        if (k == Keys.Right) { MoveCur(1); return true; }
        if (k == Keys.Up) { MoveCur(-cols); return true; }
        if (k == Keys.Down) { MoveCur(cols); return true; }
        if (k == Keys.Return) { if (cur >= 0) CopyIdx(cur); return true; }
        if (k == Keys.Delete) { DeleteIdx(cur >= 0 ? cur : hot); return true; }
        if (k == Keys.PageUp) { ScrollTo(scroll - (ClientSize.Height - headH)); return true; }
        if (k == Keys.PageDown) { ScrollTo(scroll + (ClientSize.Height - headH)); return true; }
        if (k == Keys.Home) { ScrollTo(0); return true; }
        if (k == Keys.End) { ScrollTo(MaxScroll()); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- Zeichnen ----
    void DrawCard(Graphics g, int i, Rectangle r)
    {
        Item it = items[i];
        bool isHot = i == hot;
        using (GraphicsPath p = Ui.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), f * 0.5f))
        {
            using (SolidBrush b = new SolidBrush(isHot ? Ui.CardHot : Ui.Card)) g.FillPath(b, p);
            if (i == flash) { using (Pen pen = new Pen(Ui.Green, 2)) g.DrawPath(pen, p); }
            else if (i == cur) { using (Pen pen = new Pen(Ui.Accent, 2)) g.DrawPath(pen, p); }
            else if (isHot) { using (Pen pen = new Pen(Color.FromArgb(130, Ui.Accent), 1)) g.DrawPath(pen, p); }
        }
        Rectangle ta = new Rectangle(r.X + u, r.Y + u, tw, th);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 18, 20))) g.FillRectangle(b, ta);
        if (it.Thumb != null)
        {
            Bitmap t = it.Thumb;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(t, new Rectangle(ta.X + (tw - t.Width) / 2, ta.Y + (th - t.Height) / 2, t.Width, t.Height), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }
        int ty = ta.Bottom, hgt = r.Bottom - ta.Bottom;
        if (it.HasWhen) Ui.Str(g, L.Stamp(it.When), font, Ui.Text, ta.X, ty, hgt);
        if (it.Dim != null)
            Ui.Str(g, it.Dim, fontCap, Ui.Sub, ta.Right - (float)Math.Ceiling(Ui.TextW(g, it.Dim, fontCap)), ty, hgt);
    }

    // Tastenhinweis rechtsbuendig; liefert die neue rechte Kante
    float DrawHintRight(Graphics g, float right, string cap, string label)
    {
        float lw = (float)Math.Ceiling(Ui.TextW(g, label, font));
        int cw = Ui.CapW(g, fontCap, cap, capH);
        float x = (float)Math.Round(right - lw - u - cw), y = (headH - capH) / 2;
        Ui.Cap(g, fontCap, cap, new RectangleF(x, y, cw, capH));
        Ui.Str(g, label, font, Ui.Sub, x + cw + u, y, capH);
        return x - f * 1.4f;
    }

    float HintW(Graphics g, string cap, string label)
    {
        return (float)Math.Ceiling(Ui.TextW(g, label, font)) + u + Ui.CapW(g, fontCap, cap, capH) + f * 1.4f;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        int cw = ClientSize.Width, ch = ClientSize.Height;
        g.Clear(Ui.Panel);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (items.Count == 0)
        {
            string s = L.NoCaptures, l = L.StartCapture, key = L.KeyPrt;
            float cy = headH + (ch - headH) / 2f;
            Ui.StrC(g, s, fontTitle, Ui.Sub, new RectangleF(0, cy - f * 2.4f, cw, f * 2));
            int kw = Ui.CapW(g, fontCap, key, capH);
            float lw = (float)Math.Ceiling(Ui.TextW(g, l, font));
            float x = (float)Math.Round((cw - kw - u - lw) / 2f), y = (float)Math.Round(cy + f * 0.2f);
            Ui.Cap(g, fontCap, key, new RectangleF(x, y, kw, capH));
            Ui.Str(g, l, font, Ui.Sub, x + kw + u, y, capH);
        }
        for (int i = 0; i < items.Count; i++)
        {
            Rectangle r = CardRect(i);
            if (r.Bottom < headH || r.Y > ch) continue;
            if (!Rectangle.Inflate(r, 3, 3).IntersectsWith(e.ClipRectangle)) continue;
            DrawCard(g, i, r);
        }

        // Kopfzeile (liegt ueber den gerollten Kacheln)
        using (SolidBrush b = new SolidBrush(Ui.Panel)) g.FillRectangle(b, 0, 0, cw, headH);
        using (Pen line = new Pen(Color.FromArgb(48, 48, 54), 1)) g.DrawLine(line, 0, headH - 0.5f, cw, headH - 0.5f);
        string head = L.History;
        Ui.Str(g, head, fontTitle, Ui.Text, f, 0, headH);
        float left = f + (float)Math.Ceiling(Ui.TextW(g, head, fontTitle)) + f * 0.8f;
        if (items.Count > 0)
        {
            string cnt = L.Captures(items.Count);
            Ui.Str(g, cnt, font, Ui.Sub, left, 2, headH);
            left += (float)Math.Ceiling(Ui.TextW(g, cnt, font)) + f;
        }
        float right = cw - f;
        string[] caps = new string[] { L.KeyEsc, L.KeyDel, L.CapRightClick, L.CapClick };
        string[] labels = new string[] { L.Close, L.Delete, L.Menu, L.Copy };
        for (int i = 0; i < caps.Length; i++)
        {
            if (right - HintW(g, caps[i], labels[i]) + f * 1.4f < left) break;     // kein Platz mehr: Rest weglassen
            right = DrawHintRight(g, right, caps[i], labels[i]);
        }

        Rectangle tr = ThumbRect();
        if (!tr.IsEmpty)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(thumbDrag ? 110 : 60, 255, 255, 255)))
                Ui.FillRound(g, b, tr, tr.Width / 2f);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        closed = true;
        base.OnFormClosed(e);
        flashTimer.Dispose();
        foreach (Item it in items) if (it.Thumb != null) { it.Thumb.Dispose(); it.Thumb = null; }
        font.Dispose();
        fontCap.Dispose();
        fontTitle.Dispose();
    }
}

sealed class App : ApplicationContext
{
    HistoryForm history;

    void ShowHistory()
    {
        if (overlay != null) { EndPeekNow(true); return; }   // versteckte Maske zurueckholen statt nichts zu tun
        if (recording) return;
        if (history != null) { history.Activate(); return; }
        History.WaitPending(1500);                           // gerade kopierte Bilder sollen schon in der Liste stehen
        history = new HistoryForm();
        history.FormClosed += delegate
        {
            HistoryForm hf = history;
            history = null;
            if (hf != null) hf.Dispose();
            sync.BeginInvoke((MethodInvoker)Trim);
        };
        history.Show();
        history.Activate();
        Native.SetForegroundWindow(history.Handle);
    }

    readonly NotifyIcon tray = new NotifyIcon();
    readonly Control sync = new Control();
    readonly Native.HookProc hookProc;
    readonly Native.WinEventProc deskProc;
    readonly uint ownPid;
    IntPtr hook, deskHook;
    bool snapDown, peeking;
    volatile bool recording, stopReq;
    Overlay overlay;
    Indicator indicator;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public App()
    {
        IntPtr h = sync.Handle; // Handle auf dem UI-Thread anlegen
        using (Process me = Process.GetCurrentProcess()) ownPid = (uint)me.Id;
        deskProc = OnDeskSwitch;
        hookProc = HookCb;
        hook = Native.SetWindowsHookEx(13, hookProc, Native.GetModuleHandle(null), 0);

        tray.Icon = MakeIcon();
        tray.Text = L.TrayTip;
        tray.Visible = true;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowHistory(); };
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Renderer = new DarkRenderer();
        tray.ContextMenuStrip.Opening += delegate { BuildMenu(); };
        BuildMenu();
        if (hook == IntPtr.Zero)
            tray.ShowBalloonTip(4000, "Snipshot", L.HookFailed, ToolTipIcon.Warning);
    }

    static Icon MakeIcon()
    {
        using (Bitmap b = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(46, 120, 230)))
                    Ui.FillRound(g, bg, new RectangleF(1, 1, 30, 30), 7);
                using (Pen p = new Pen(Color.White, 3))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new Point[] { new Point(8, 15), new Point(8, 8), new Point(15, 8) });
                    g.DrawLines(p, new Point[] { new Point(24, 17), new Point(24, 24), new Point(17, 24) });
                }
            }
            IntPtr hi = b.GetHicon();
            Icon ico = (Icon)Icon.FromHandle(hi).Clone();
            Native.DestroyIcon(hi);
            return ico;
        }
    }

    void BuildMenu()
    {
        ContextMenuStrip m = tray.ContextMenuStrip;
        m.Items.Clear();
        m.Items.Add(L.CaptureNow, null, delegate { OnSnap(); });
        m.Items.Add(L.HistoryMenu, null, delegate { ShowHistory(); });
        m.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem dur = new ToolStripMenuItem(L.Duration);
        foreach (double s in new double[] { 0, 1, 2, 3, 5, 10 })
        {
            double val = s;
            ToolStripMenuItem it = new ToolStripMenuItem(val == 0 ? L.Instant : L.Seconds(val));
            it.Checked = Math.Abs(Cfg.Seconds - val) < 0.01;
            it.Click += delegate { Cfg.Seconds = val; Cfg.Save(); };
            dur.DropDownItems.Add(it);
        }
        m.Items.Add(dur);

        ToolStripMenuItem fps = new ToolStripMenuItem(L.PerSecond);
        foreach (int n in new int[] { 5, 10, 15, 20 })
        {
            int val = n;
            ToolStripMenuItem it = new ToolStripMenuItem(val.ToString());
            it.Checked = Cfg.Fps == val;
            it.Click += delegate { Cfg.Fps = val; Cfg.Save(); };
            fps.DropDownItems.Add(it);
        }
        m.Items.Add(fps);

        ToolStripMenuItem auto = new ToolStripMenuItem(L.Autostart);
        auto.Checked = AutostartOn();
        auto.Click += delegate { SetAutostart(!AutostartOn()); };
        m.Items.Add(auto);

        ToolStripMenuItem lang = new ToolStripMenuItem(L.Language);
        for (int i = 0; i < L.Codes.Length; i++)
        {
            string code = L.Codes[i];
            ToolStripMenuItem it = new ToolStripMenuItem(L.CodeName(i));
            it.Checked = Cfg.Language == code;
            it.Click += delegate { SetLanguage(code); };
            lang.DropDownItems.Add(it);
        }
        m.Items.Add(lang);

        m.Items.Add(L.OpenFolder, null, delegate
        {
            try { Directory.CreateDirectory(Cfg.SaveDir); Process.Start(Cfg.SaveDir); } catch { }
        });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(L.Exit, null, delegate { ExitThread(); });
    }

    // Sprache wechseln: gilt sofort. Das Menue entsteht bei jedem Oeffnen neu (BuildMenu), der Tooltip hier;
    // eine offene Maske und ein offenes Verlaufsfenster bauen ihre Texte und Zwischenbilder neu auf.
    void SetLanguage(string code)
    {
        code = L.Code(code);
        if (Cfg.Language != code)
        {
            Cfg.Language = code;
            Cfg.Save();
        }
        L.Use(code);
        tray.Text = L.TrayTip;
        Overlay o = overlay;
        if (o != null) o.LangChanged();
        HistoryForm hf = history;
        if (hf != null) hf.LangChanged();
    }

    static bool AutostartOn()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("Snipshot") != null;
        }
        catch { return false; }
    }

    static void SetAutostart(bool on)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("Snipshot", "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue("Snipshot", false);
            }
        }
        catch { }
    }

    IntPtr HookCb(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int msg = (int)w;
            int vk = Marshal.ReadInt32(l);
            bool down = msg == 0x100 || msg == 0x104;
            bool up = msg == 0x101 || msg == 0x105;
            bool ctrl = Native.Down(0x11);
            if (vk == 0x2C && ctrl && !Native.Down(0x12) && !Native.Down(0x10) && !Native.Down(0x5B) && !Native.Down(0x5C))
            {
                // Strg+Druck: Verlauf
                if (down)
                {
                    if (!snapDown) { snapDown = true; sync.BeginInvoke((MethodInvoker)ShowHistory); }
                }
                else if (up) snapDown = false;
                return (IntPtr)1;
            }
            if (vk == 0x2C && !ctrl && !Native.Down(0x12) && !Native.Down(0x10) && !Native.Down(0x5B) && !Native.Down(0x5C))
            {
                if (down)
                {
                    if (!snapDown) { snapDown = true; sync.BeginInvoke((MethodInvoker)OnSnap); }
                }
                else if (up) snapDown = false;
                return (IntPtr)1;
            }
            if (vk == 0x2C && up) snapDown = false;
            Overlay ov = overlay;
            if (ov != null && vk == 0x20 && peeking)
            {
                // Leertaste wird gehalten: Wiederholungen schlucken; das Loslassen beendet das Verstecken immer
                if (up)
                {
                    SetPeeking(false);
                    sync.BeginInvoke((MethodInvoker)delegate { ov.EndPeek(true); });
                }
                return (IntPtr)1;
            }
            // Tasten der Maske: nicht waehrend sie versteckt ist oder eine Meldung zeigt, nicht mit Alt/Win
            // (Alt+Tab, Win+Leertaste usw. bleiben frei) und nur, wenn die Eingabe ueberhaupt der Maske gilt
            if (ov != null && down && !peeking && !Native.Down(0x12) && !Native.Down(0x5B) && !Native.Down(0x5C) && !ov.Busy)
            {
                if (vk == 0x20)
                {
                    if (!ctrl && MaskInput(ov))
                    {
                        SetPeeking(true);
                        sync.BeginInvoke((MethodInvoker)ov.BeginPeek);
                        return (IntPtr)1;
                    }
                }
                else if (Overlay.WantsKey((Keys)vk, ctrl) && MaskInput(ov))
                {
                    Keys k = (Keys)vk;
                    sync.BeginInvoke((MethodInvoker)delegate { ov.HandleKey(k, ctrl); });
                    return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }

    // Die Maske deckt nur einen Monitor ab: Tasten gelten ihr, wenn der Mauszeiger dort steht
    // oder ein eigenes Fenster vorn ist. Sonst tippt der Nutzer gerade woanders (zweiter Monitor).
    bool MaskInput(Overlay o)
    {
        try
        {
            if (o.Area.Contains(Cursor.Position)) return true;
            uint pid;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            return pid == ownPid;
        }
        catch { return true; }
    }

    // Solange die Maske per Leertaste versteckt ist, auf einen Wechsel des Desktops achten (Sperrbildschirm,
    // UAC-Abfrage, Strg+Alt+Entf): dort kommt das Loslassen der Leertaste nicht an, die Maske bliebe versteckt.
    // (Der Tastenzustand laesst sich nicht abfragen: eine vom Hook geschluckte Taste gilt fuer Windows als nicht gedrueckt.)
    void SetPeeking(bool on)
    {
        peeking = on;
        if (on)
        {
            if (deskHook == IntPtr.Zero)
            {
                try { deskHook = Native.SetWinEventHook(0x20, 0x20, IntPtr.Zero, deskProc, 0, 0, 0); } catch { }
            }
        }
        else if (deskHook != IntPtr.Zero)
        {
            try { Native.UnhookWinEvent(deskHook); } catch { }
            deskHook = IntPtr.Zero;
        }
    }

    void OnDeskSwitch(IntPtr h, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (!peeking) return;
        try { sync.BeginInvoke((MethodInvoker)delegate { EndPeekNow(false); }); } catch { }
    }

    // Holt die per Leertaste versteckte Maske zurueck (fresh: mit einem neuen Bild).
    void EndPeekNow(bool fresh)
    {
        Overlay o = overlay;
        if (o == null || !peeking) return;
        SetPeeking(false);
        o.EndPeek(fresh);
    }

    void OnSnap()
    {
        if (overlay != null) { EndPeekNow(true); return; }   // Maske offen; ist sie versteckt, kommt sie zurueck
        if (recording) { stopReq = true; return; } // zweites Druck: sofort fertig
        recording = true;
        stopReq = false;
        Rectangle b = Screen.FromPoint(Cursor.Position).Bounds;
        double secs = Cfg.Seconds;
        int fps = Cfg.Fps;
        if (secs >= 0.5)
        {
            indicator = new Indicator(b, secs);
            indicator.Show();
        }
        ThreadPool.QueueUserWorkItem(delegate
        {
            Recording rec = null;
            Exception err = null;
            try { rec = Recording.Capture(b, secs, fps, delegate { return stopReq; }); }
            catch (Exception ex) { err = ex; }
            sync.BeginInvoke((MethodInvoker)delegate { Done(rec, err); });
        });
    }

    void Done(Recording rec, Exception err)
    {
        if (indicator != null) { indicator.Close(); indicator.Dispose(); indicator = null; }
        recording = false;
        if (err != null || rec == null || rec.Count == 0)
        {
            if (rec != null) rec.Dispose();
            tray.ShowBalloonTip(4000, "Snipshot", L.CaptureFailed(err != null ? err.Message : null), ToolTipIcon.Error);
            Trim();
            return;
        }
        try
        {
            // Fensterliste fuer den Modus "Fenster": direkt vor dem Zeigen der Maske (passt zum letzten Bild)
            WinInfo[] wins = null;
            try { wins = WinList.Capture(rec.Bounds); } catch { }
            overlay = new Overlay(rec, wins);
        }
        catch (Exception ex)
        {
            rec.Dispose();
            overlay = null;
            tray.ShowBalloonTip(4000, "Snipshot", L.Error(ex.Message), ToolTipIcon.Error);
            Trim();
            return;
        }
        overlay.FormClosed += delegate
        {
            Overlay o = overlay;
            overlay = null;
            SetPeeking(false);
            rec.Dispose();
            if (o != null) o.Dispose();
            sync.BeginInvoke((MethodInvoker)Trim); // erst wenn das Fenster wirklich weg ist
        };
        overlay.Show();
    }

    // Speicher nach jeder Aufnahme wieder freigeben
    static void Trim()
    {
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        try { Native.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1)); } catch { }
    }

    protected override void ExitThreadCore()
    {
        if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        SetPeeking(false);
        History.WaitPending(5000);     // angefangene PNGs noch fertig schreiben
        tray.Visible = false;
        tray.Dispose();
        base.ExitThreadCore();
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        bool first;
#if TEST
        string mutexName = "Snipshot_Test";
#else
        string mutexName = "Snipshot_SingleInstance";
#endif
        using (Mutex mx = new Mutex(true, mutexName, out first))
        {
            if (!first) return;
            try { if (!Native.SetProcessDpiAwarenessContext((IntPtr)(-4))) Native.SetProcessDPIAware(); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Cfg.Load();
            L.Use(Cfg.Language);
            Application.Run(new App());
            Trim0(mx);
        }
    }

    static void Trim0(Mutex mx) { GC.KeepAlive(mx); }
}
