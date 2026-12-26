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
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Windows-DLLs nur aus System32, nie aus dem Ordner der exe: dort koennte jemand eine gleichnamige ablegen
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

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
    static extern IntPtr LoadImage(IntPtr module, IntPtr id, uint type, int w, int h, uint flags);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    // Icon aus der eigenen exe in genau dieser Groesse (Windows raeumt es auf)
    public static IntPtr AppIcon(int size) { return LoadImage(GetModuleHandle(null), (IntPtr)32512, 1, size, size, 0x8000); }

    // Fuer Titelleiste und Taskleiste je das passende Bild, nicht ein verkleinertes
    public static void SetIcons(Form f)
    {
        EventHandler set = delegate
        {
            SendMessage(f.Handle, 0x80, (IntPtr)0, AppIcon(SystemInformation.SmallIconSize.Width));
            SendMessage(f.Handle, 0x80, (IntPtr)1, AppIcon(SystemInformation.IconSize.Width));
        };
        f.HandleCreated += set;
        f.Shown += set;
    }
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
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEOPSTRUCT
    {
        public IntPtr Hwnd;
        public uint Func;
        public string From, To;
        public ushort Flags;
        public int Aborted;
        public IntPtr Names;
        public string Title;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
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

    // Mauszeiger im Bild
    [StructLayout(LayoutKind.Sequential)]
    public struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public POINT Pos; }
    [StructLayout(LayoutKind.Sequential)]
    public struct ICONINFO { public int IsIcon, HotX, HotY; public IntPtr Mask, Color; }
    [DllImport("user32.dll")]
    public static extern bool GetCursorInfo(ref CURSORINFO ci);
    [DllImport("user32.dll")]
    public static extern bool GetIconInfo(IntPtr icon, out ICONINFO info);
    [DllImport("user32.dll")]
    public static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int cx, int cy, int step, IntPtr brush, int flags);

    // Freie Taste
    [DllImport("user32.dll")]
    public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    public static extern uint MapVirtualKey(uint code, uint type);

    public static bool Down(int vk) { return GetAsyncKeyState(vk) < 0; }
}

static class Cfg
{
    public static double Seconds = 3;
    public static int Fps = 10;
    public static int Mode = 0;    // 0 Bereich, 1 Fenster
    public static int Color = 0;   // Index in der Farbpalette
    public static string Language = "auto";   // auto, de, en, es
    public static string Theme = "dark";      // siehe Theme.All
    public static bool Setup = false;         // Einrichtung schon gezeigt
    public static bool Cursor = false;        // Mauszeiger mit aufnehmen
    public static bool Updates = false;       // beim Start nach einer neuen Version fragen
    public static string Told = "";           // auf diese neue Version wurde beim Start schon hingewiesen
    public static bool CloseAfter = true;     // Maske nach Kopieren, Speichern usw. schliessen
    public static bool KeepImages = true, KeepGifs = true, KeepTexts = true;      // was in den Verlauf kommt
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
                else if (k == "theme") Theme = v;
                else if (k == "setup") Setup = v == "1";
                else if (k == "cursor") Cursor = v == "1";
                else if (k == "updates") Updates = v == "1";
                else if (k == "told") Told = v;
                else if (k == "closeafter") CloseAfter = v != "0";
                else if (k == "keepimages") KeepImages = v != "0";
                else if (k == "keepgifs") KeepGifs = v != "0";
                else if (k == "keeptexts") KeepTexts = v != "0";
                else if (k == "hotkey") Hot.Parse(v);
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
                "Theme=" + Theme,
                "Setup=" + (Setup ? 1 : 0),
                "Cursor=" + (Cursor ? 1 : 0),
                "Updates=" + (Updates ? 1 : 0),
                "Told=" + Told,
                "CloseAfter=" + (CloseAfter ? 1 : 0),
                "KeepImages=" + (KeepImages ? 1 : 0),
                "KeepGifs=" + (KeepGifs ? 1 : 0),
                "KeepTexts=" + (KeepTexts ? 1 : 0),
                "Hotkey=" + Hot.Store(),
                "SaveDir=" + SaveDir });
        }
        catch { }
    }
}

// Die Aufnahme-Taste: eine Taste und dazu gedrueckte Umschalttasten. Vorgabe: Druck.
static class Hot
{
    public const int Alt = 1, Ctrl = 2, Shift = 4, Win = 8;
    public const int Prt = 0x2C;
    public static int Vk = Prt, Mods = 0;

    // Verlauf liegt auf Strg + Aufnahme-Taste; steckt Strg schon in der Taste, geht er nur ueber das Tray-Symbol
    public static bool HistoryKey { get { return (Mods & Ctrl) == 0; } }

    public static int ModsDown()
    {
        return (Native.Down(0x12) ? Alt : 0) | (Native.Down(0x11) ? Ctrl : 0) | (Native.Down(0x10) ? Shift : 0)
            | (Native.Down(0x5B) || Native.Down(0x5C) ? Win : 0);
    }

    public static bool IsModifier(int vk)
    {
        return (vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C || vk == 0x14 || vk == 0x90;
    }

    // Tasten, mit denen man nicht schreibt oder blaettert, duerfen allein stehen
    static bool Alone(int vk)
    {
        return vk == Prt || vk == 0x13 || vk == 0x91 || vk == 0x2D || (vk >= 0x70 && vk <= 0x87) || (vk >= 0xA6 && vk <= 0xB7);
    }

    // 0: brauchbar, 1: braucht Strg, Alt oder Win dazu, 2: von Windows oder der Maske belegt
    public static int Check(int vk, int mods)
    {
        if (vk < 8 || vk > 254 || IsModifier(vk)) return 2;
        if (!Alone(vk) && (mods & ~Shift) == 0) return 1;
        if (mods == Ctrl && (vk == 0x1B || "ACSVXYZ".IndexOf((char)vk) >= 0)) return 2;
        if ((mods & Alt) != 0 && (vk == 0x09 || vk == 0x73 || vk == 0x1B)) return 2;      // Alt+Tab, Alt+F4, Alt+Esc
        if (mods == Win && vk == 0x4C) return 2;                                          // Win+L
        return 0;
    }

    // Schreibweise in der ini-Datei: Ctrl+Shift+S, F9, PrintScreen
    public static string Store() { return Store(Vk, Mods); }

    public static string Store(int vk, int mods)
    {
        string k = vk == Prt ? "PrintScreen" : (vk >= 0x30 && vk <= 0x39 ? ((char)vk).ToString() : ((Keys)vk).ToString());
        return ((mods & Ctrl) != 0 ? "Ctrl+" : "") + ((mods & Alt) != 0 ? "Alt+" : "") + ((mods & Shift) != 0 ? "Shift+" : "")
            + ((mods & Win) != 0 ? "Win+" : "") + k;
    }

    // Unlesbares oder Unbrauchbares laesst die bisherige Taste stehen
    public static void Parse(string v)
    {
        int vk, mods;
        if (!Read(v, out vk, out mods)) return;
        Vk = vk;
        Mods = mods;
    }

    public static bool Read(string v, out int vk, out int mods)
    {
        mods = 0;
        vk = 0;
        foreach (string part in v.Split('+'))
        {
            string p = part.Trim().ToLowerInvariant();
            if (p == "ctrl") mods |= Ctrl;
            else if (p == "alt") mods |= Alt;
            else if (p == "shift") mods |= Shift;
            else if (p == "win") mods |= Win;
            else if (p.Length == 1 && p[0] >= '0' && p[0] <= '9') vk = p[0];
            else if (p.Length > 0 && !char.IsDigit(p[0]) && p[0] != '-')
            {
                try { vk = (int)(Keys)Enum.Parse(typeof(Keys), p, true); } catch { return false; }
            }
        }
        return Check(vk, mods) == 0;
    }

    static string KeyName(int vk)
    {
        if (vk == Prt) return L.KeyPrt;
        if (vk == 0x2E) return L.KeyDel;
        if (vk == 0x20) return L.KeySpace;
        if (vk == 0x2D) return L.KeyIns;
        if (vk == 0x1B) return L.KeyEsc;
        if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
        if (vk >= 0xBA && vk <= 0xE2)
        {
            char c = (char)(Native.MapVirtualKey((uint)vk, 2) & 0xFFFF);      // Zeichen der aktuellen Tastatur
            if (c > ' ') return char.ToUpper(c).ToString();
        }
        return ((Keys)vk).ToString();
    }

    public static string Name { get { return NameOf(Vk, Mods); } }

    public static string NameOf(int vk, int mods)
    {
        return ((mods & Ctrl) != 0 ? L.KeyCtrl + "+" : "") + ((mods & Alt) != 0 ? "Alt+" : "") + ((mods & Shift) != 0 ? L.KeyShift + "+" : "")
            + ((mods & Win) != 0 ? "Win+" : "") + KeyName(vk);
    }

    public static bool Uses(int vk, int mods) { return vk == Vk && (mods == Mods || HistoryKey && mods == (Mods | Ctrl)); }
    public static string HistoryName { get { return HistoryKey ? NameOf(Vk, Mods | Ctrl) : null; } }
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
        Fill();
    }

    // Eintrag i im Sprachmenue (Reihenfolge wie Codes)
    public static string CodeName(int i) { return i == 0 ? Automatic : OwnNames[i]; }

    static string S(string de, string en, string es) { return Lang == De ? de : (Lang == Es ? es : en); }
    static string F(string format, object a) { return string.Format(format, a); }

    // Zahlen: Dezimalkomma auf Deutsch und Spanisch, Punkt auf Englisch
    public static CultureInfo Num { get { return Lang == En ? CultureInfo.InvariantCulture : Ui.De; } }

    public static string
        KeyCtrl, KeyDel, KeySpace, KeyPrt, KeyEsc, KeyShift, KeyIns, CapWheel, CapWheelClick, CapDrag, CapClick, CapRightClick,
        Region, Window, FullScreen, Pen, Ellipse, Rectangle, Arrow, Highlighter, Pixelate, Blur, Number, TextTool, ColorName, Red, Yellow,
        Green, Blue, White, Black, Undo, Redo, Copy, Save, AllItems, Category, NoCategory, NewCategory, Rename, DissolveItem, AddText, SaveTo, SavedTo, Select, EmptyTab, DropHere, KeepIn, TextFiles, Find, NotFound, ReadTip, AddClip, CloseAfter, ClipOther, Pinned, ReadText, OcrBusy, NoText, NoOcr, MakeGif, Pin, Share, ShareNone, Close, Browse, Mark, HoldSwitch, Tool, Desktop, Taskbar,
        Screen, Copied, SavedCopied, GifBusy, History, HistoryTitle, NoCaptures, StartCapture, Delete, Menu, Open, Edit,
        ShowInFolder, OpenImage, ImageFiles, Duration, PerSecond, WithCursor, ChangeKey, Autostart, Design, Language, Automatic,
        Exit, KeyTitle, KeyPress, KeyNeedsMod, KeyTaken, KeyReset, Cancel, Settings, TabCapture, TabLook, SetupExtrasTab, TabGeneral, SnapKey, HistoryByTray, FolderName, SetupAgain, PackGet, Image1, TabHelp, UpdateFind, UpdateHint, UpdateBusy, UpdateNone, UpdateFail, UpdateOpen, UpdateAuto, UpdateAutoText,
        SetupTour, SetupTourText, SetupPro, SetupProText, TourTitle, TourTitle2, PasteTitle, PasteSub, PasteOne, PasteMany, PasteNone, TourNext, CapMiddle, TourSub, TourDone, TourEsc, TourSkip, TourHover, SetupMenu, SetupTitle, SetupHello, SetupHelloSub, SetupLook, SetupLookSub, SetupExtras, SetupExtrasSub, SetupNext, SetupBack, SetupDone,
        SetupLoad, SetupRetry, SetupLater, SetupNoNet, SetupStillRuns, PackHere, PackBest, PackKey, PackKeyWin, PackKeyOther, PackNew, PackWaits, PackOffer, EndTitle, EndSub, EndSnap, EndTray, EndTrayText, EndAuto, ShareWin, ForDiscord, Help, HelpRead, HelpBug, HelpIdea, KeysTitle, KeysSub, KeysSnap, KeysHist, KeysFollow, KeysChange;
    public static string[] TourBar;        // Rundgang: je Teil Titel und drei Saetze
    public static string[] Tour;           // je Schritt: Titel, Erklaerung
    static string
        ImageOfFmt, MarkedFmt, ImageCopied1, ImagesCopiedFmt, SelectedFmt, CharsFmt, RecycledFmt, RecycleAskFmt, MovedFmt, DissolveFmt, ClipNowFmt, ImagesFmt, TextWord, TextCopied1, TextCopiedFmt, OcrFailedFmt, GifCopiedFmt, KeySetFmt, GifFailedFmt, OpenFailedFmt, MarkFailedFmt,
        CopyFailedFmt, SaveFailedFmt, CaptureFailed0, CaptureFailedFmt, ErrorFmt, HookFailedFmt, DateFmt,
        TrayTipFmt, CaptureNowFmt, HistoryMenuFmt, KeyNowFmt;

    static L() { Fill(); }

    // Fuellt alle Texte in der Sprache Lang
    static void Fill()
    {
        // ---- Tabelle ----                                        Deutsch                       English                       Español
        // Tasten, wie sie auf der Tastatur stehen
        KeyCtrl         = S("Strg",                        "Ctrl",                       "Ctrl");
        KeyDel          = S("Entf",                        "Del",                        "Supr");
        KeySpace        = S("Leertaste",                   "Space",                      "Espacio");
        KeyPrt          = S("Druck",                       "PrtSc",                      "Impr Pant");
        KeyEsc          = S("Esc",                         "Esc",                        "Esc");
        KeyShift        = S("Umschalt", "Shift", "Mayús");
        KeyIns          = S("Einfg", "Ins", "Insert");
        // Maus
        CapWheel        = S("Mausrad",                     "Wheel",                      "Rueda");
        CapMiddle       = S("Mittlere Maustaste", "Middle button", "Botón central");
        CapWheelClick   = S("Rad-Klick",                   "Middle click",               "Clic central");
        CapDrag         = S("Ziehen",                      "Drag",                       "Arrastrar");
        CapClick        = S("Klick",                       "Click",                      "Clic");
        CapRightClick   = S("Rechtsklick",                 "Right click",                "Clic derecho");
        // Werkzeugleiste der Maske
        Region          = S("Bereich",                     "Region",                     "Región");
        Window          = S("Fenster",                     "Window",                     "Ventana");
        FullScreen      = S("Vollbild",                    "Full screen",                "Pantalla completa");
        Pen             = S("Stift",                       "Pen",                        "Lápiz");
        Ellipse         = S("Ellipse",                     "Ellipse",                    "Elipse");
        Rectangle       = S("Rechteck",                    "Rectangle",                  "Rectángulo");
        Arrow           = S("Pfeil",                       "Arrow",                      "Flecha");
        Highlighter     = S("Textmarker",                  "Highlighter",                "Resaltador");
        Pixelate        = S("Verpixeln",                   "Pixelate",                   "Pixelar");
        Blur            = S("Weichzeichnen", "Blur", "Desenfocar");
        Number          = S("Nummer",                      "Number",                     "Número");
        TextTool        = S("Text", "Text", "Texto");
        ColorName       = S("Farbe",                       "Color",                      "Color");
        Red             = S("Rot",                         "Red",                        "Rojo");
        Yellow          = S("Gelb",                        "Yellow",                     "Amarillo");
        Green           = S("Grün",                        "Green",                      "Verde");
        Blue            = S("Blau",                        "Blue",                       "Azul");
        White           = S("Weiß",                        "White",                      "Blanco");
        Black           = S("Schwarz",                     "Black",                      "Negro");
        Undo            = S("Zurück",                      "Undo",                       "Deshacer");
        Redo            = S("Wiederholen",                 "Redo",                       "Rehacer");
        Copy            = S("Kopieren",                    "Copy",                       "Copiar");
        Save            = S("Speichern",                   "Save",                       "Guardar");
        ReadText        = S("Text erkennen",            "Copy text (OCR)",            "Copiar texto (OCR)");
        ReadTip         = S("Text erkennen (mit Umschalt: hinzufügen)", "Copy text (with Shift: add)", "Copiar texto (con Mayús: añadir)");
        AddClip         = S("Zur Zwischenablage hinzufügen", "Add to clipboard",      "Añadir al portapapeles");
        CloseAfter      = S("Nach Aktion schließen",    "Close after this",           "Cerrar tras la acción");
        ClipOther       = S("Zwischenablage nicht ergänzbar, nichts geändert", "Can't add to this clipboard, nothing changed", "No se puede añadir a este portapapeles, sin cambios");
        Pinned          = S("Angeheftet",               "Pinned",                     "Fijado");
        ClipNowFmt      = S("Zwischenablage: {0}",      "Clipboard: {0}",             "Portapapeles: {0}");
        Image1          = S("1 Bild",                   "1 image",                    "1 imagen");
        ImagesFmt       = S("{0} Bilder",               "{0} images",                 "{0} imágenes");
        TextWord        = S("Text",                     "text",                       "texto");
        OcrBusy         = S("Text wird erkannt …",      "Reading text …",             "Leyendo texto …");
        NoText          = S("Kein Text gefunden",       "No text found",              "No se encontró texto");
        NoOcr           = S("In Windows ist keine Texterkennung installiert. Einstellungen → Zeit und Sprache → Sprache: Sprache hinzufügen.",
                            "Windows has no text recognition installed. Settings → Time & language → Language: add a language.",
                            "Windows no tiene instalado el reconocimiento de texto. Configuración → Hora e idioma → Idioma: agregar un idioma.");
        MakeGif         = S("Als GIF kopieren", "Copy as GIF", "Copiar como GIF");
        Share           = S("Teilen", "Share", "Compartir");
        Help            = S("Hilfe und Ideen", "Help and ideas", "Ayuda e ideas");
        HelpRead        = S("Anleitung", "Guide", "Guía");
        HelpBug         = S("Fehler melden …", "Report a problem …", "Informar de un problema …");
        HelpIdea        = S("Funktion wünschen …", "Request a feature …", "Pedir una función …");
        ShareWin        = S("Mit Windows teilen", "Share with Windows", "Compartir con Windows");
        ForDiscord      = S("Für Discord kopiert, einfügen mit Strg+V", "Copied for Discord, paste with Ctrl+V", "Copiado para Discord, pega con Ctrl+V");
        ShareNone       = S("Das Teilen-Fenster von Windows geht nicht auf.", "The Windows share window does not open.", "La ventana Compartir de Windows no se abre.");
        Pin             = S("Anheften", "Pin to screen", "Fijar en pantalla");
        Close           = S("Schließen",                   "Close",                      "Cerrar");
        // Hinweiszeile der Maske
        Browse          = S("Blättern",                    "Step",                       "Pasar");
        Mark            = S("Merken",                      "Mark",                       "Marcar");
        HoldSwitch      = S("halten: Fenster wechseln",    "hold: switch windows",       "mantener: cambiar de ventana");
        Tool            = S("Werkzeug",                    "Tool",                       "Herramienta");
        // Maske: Zeitleiste, Meldung, Fensternamen
        ImageOfFmt      = S("Bild {0}/{1}",                "Image {0}/{1}",              "Imagen {0}/{1}");
        MarkedFmt       = S("Gemerkt ({0})",               "Marked ({0})",               "Marcado ({0})");
        Desktop         = S("Desktop",                     "Desktop",                    "Escritorio");
        Taskbar         = S("Taskleiste",                  "Taskbar",                    "Barra de tareas");
        Screen          = S("Bildschirm",                  "Screen",                     "Pantalla");
        // Bestaetigung nach dem Schliessen der Maske
        Copied          = S("Kopiert",                     "Copied",                     "Copiado");
        ImageCopied1    = S("1 Bild kopiert",              "1 image copied",             "1 imagen copiada");
        ImagesCopiedFmt = S("{0} Bilder kopiert",          "{0} images copied",          "{0} imágenes copiadas");
        SavedCopied     = S("Gespeichert und kopiert",     "Saved and copied",           "Guardado y copiado");
        GifBusy         = S("GIF wird erstellt …", "Creating GIF …", "Creando GIF …");
        TextCopied1     = S("Text kopiert (1 Zeile)",   "Text copied (1 line)",       "Texto copiado (1 línea)");
        TextCopiedFmt   = S("Text kopiert ({0} Zeilen)", "Text copied ({0} lines)",   "Texto copiado ({0} líneas)");
        OcrFailedFmt    = S("Texterkennung fehlgeschlagen: {0}", "Text recognition failed: {0}", "Error al leer el texto: {0}");
        GifCopiedFmt    = S("GIF kopiert ({0} MB)", "GIF copied ({0} MB)", "GIF copiado ({0} MB)");
        KeySetFmt       = S("Neue Taste: {0}", "New key: {0}", "Nueva tecla: {0}");
        // Fehler
        GifFailedFmt    = S("GIF fehlgeschlagen: {0}", "GIF failed: {0}", "No se pudo crear el GIF: {0}");
        OpenFailedFmt   = S("Bild lässt sich nicht öffnen: {0}", "Could not open the image: {0}", "No se pudo abrir la imagen: {0}");
        MarkFailedFmt   = S("Merken fehlgeschlagen: {0}", "Marking failed: {0}",        "No se pudo marcar: {0}");
        CopyFailedFmt   = S("Kopieren fehlgeschlagen: {0}", "Copy failed: {0}",          "No se pudo copiar: {0}");
        SaveFailedFmt   = S("Speichern fehlgeschlagen: {0}", "Save failed: {0}",         "No se pudo guardar: {0}");
        CaptureFailed0  = S("Aufnahme fehlgeschlagen.",    "Capture failed.",            "Error al capturar.");
        CaptureFailedFmt = S("Aufnahme fehlgeschlagen: {0}", "Capture failed: {0}",       "Error al capturar: {0}");
        ErrorFmt        = S("Fehler: {0}",                 "Error: {0}",                 "Error: {0}");
        HookFailedFmt   = S("Die Taste {0} konnte nicht belegt werden.", "The {0} key could not be registered.", "No se pudo registrar la tecla {0}.");
        // Verlauf
        History         = S("Verlauf",                     "History",                    "Historial");
        HistoryTitle    = S("Snipshot – Verlauf",          "Snipshot – History",         "Snipshot – Historial");
        NoCaptures      = S("Noch keine Aufnahmen",        "No captures yet",            "Aún no hay capturas");
        StartCapture    = S("Aufnahme starten",            "Start a capture",            "Iniciar una captura");
        AllItems        = S("Alle",                        "All",                        "Todo");
        Category        = S("Kategorie",                   "Category",                   "Categoría");
        NoCategory      = S("Ohne Kategorie",              "No category",                "Sin categoría");
        NewCategory     = S("Neue Kategorie",              "New category",               "Nueva categoría");
        Rename          = S("Umbenennen",                  "Rename",                     "Cambiar nombre");
        DissolveItem    = S("Kategorie auflösen",          "Remove category",            "Quitar categoría");
        DissolveFmt     = S("Kategorie „{0}“ auflösen? Die Bilder bleiben im Verlauf, zählen dort aber wieder zu den 100 neuesten, die erhalten bleiben.",
                            "Remove the category “{0}”? Its pictures stay in the history, but count again towards the latest 100 it keeps.",
                            "¿Quitar la categoría «{0}»? Sus imágenes siguen en el historial, pero vuelven a contar entre las 100 más recientes que se guardan.");
        AddText         = S("Text zur Zwischenablage hinzufügen", "Add text to clipboard", "Añadir texto al portapapeles");
        SaveTo          = S("In den Bilderordner speichern", "Save to pictures folder",  "Guardar en la carpeta de imágenes");
        SavedTo         = S("Im Bilderordner gespeichert", "Saved to pictures folder",   "Guardado en la carpeta de imágenes");
        Select          = S("Auswählen",                   "Select",                     "Seleccionar");
        SelectedFmt     = S("{0} ausgewählt",              "{0} selected",               "Seleccionadas: {0}");
        RecycledFmt     = S("In den Papierkorb gelegt: {0}", "Moved to recycle bin: {0}", "A la papelera: {0}");
        RecycleAskFmt   = S("{0} Aufnahmen in den Papierkorb legen?", "Move {0} captures to the recycle bin?", "¿Mover {0} capturas a la papelera?");
        MovedFmt        = S("Einsortiert in „{0}“",        "Moved to “{0}”",             "Movido a «{0}»");
        EmptyTab        = S("Hier ist noch nichts",        "Nothing here yet",           "Aquí aún no hay nada");
        DropHere        = S("Bilder auf den Reiter ziehen oder im Rechtsklick-Menü einsortieren", "Drag pictures onto the tab or use the right-click menu", "Arrastra imágenes a la pestaña o usa el menú del clic derecho");
        Delete          = S("Löschen",                     "Delete",                     "Eliminar");
        Menu            = S("Menü",                        "Menu",                       "Menú");
        Open            = S("Öffnen",                      "Open",                       "Abrir");
        Edit            = S("Bearbeiten", "Edit", "Editar");
        ShowInFolder    = S("Im Ordner zeigen",            "Show in folder",             "Mostrar en la carpeta");
        DateFmt         = S("dd.MM. HH:mm",                "MMM d, HH:mm",               "dd/MM HH:mm");
        // Symbol im Infobereich und sein Menue
        TrayTipFmt      = S("Snipshot – {0}", "Snipshot – {0}", "Snipshot – {0}");
        CaptureNowFmt   = S("Jetzt aufnehmen ({0})", "Capture now ({0})", "Capturar ahora ({0})");
        HistoryMenuFmt  = S("Verlauf ({0})", "History ({0})", "Historial ({0})");
        OpenImage       = S("Bild öffnen …", "Open image …", "Abrir imagen …");
        KeepIn          = S("Im Verlauf speichern", "Keep in history", "Guardar en el historial");
        TextFiles       = S("Texte", "Texts", "Textos");
        Find            = S("Text suchen", "Find text", "Buscar texto");
        NotFound        = S("Nichts gefunden", "Nothing found", "No se encontró nada");
        CharsFmt        = S("{0} Zeichen", "{0} chars", "{0} caract.");
        ImageFiles      = S("Bilder", "Images", "Imágenes");
        Duration        = S("Aufnahmedauer",               "Capture duration",           "Duración de la captura");
        PerSecond       = S("Bilder pro Sekunde",          "Images per second",          "Imágenes por segundo");
        WithCursor      = S("Mauszeiger mit aufnehmen", "Include mouse pointer", "Incluir el puntero del ratón");
        ChangeKey       = S("Taste ändern …", "Change key …", "Cambiar tecla …");
        Autostart       = S("Mit Windows starten",         "Start with Windows",         "Iniciar con Windows");
        Design          = S("Design",                      "Theme",                      "Tema");
        Language        = S("Sprache",                     "Language",                   "Idioma");
        Automatic       = S("Automatisch",                 "Automatic",                  "Automático");
        Exit            = S("Beenden",                     "Exit",                       "Salir");
        // Fenster zum Belegen der Taste
        KeyTitle        = S("Snipshot – Taste ändern", "Snipshot – Change key", "Snipshot – Cambiar tecla");
        KeyPress        = S("Neue Taste oder Kombination drücken", "Press the new key or combination", "Pulsa la nueva tecla o combinación");
        KeyNowFmt       = S("Jetzt: {0}", "Current: {0}", "Actual: {0}");
        KeyNeedsMod     = S("Diese Taste braucht Strg, Alt oder Win dazu", "This key needs Ctrl, Alt or Win with it", "Esta tecla necesita Ctrl, Alt o Win");
        KeyTaken        = S("Diese Kombination ist schon belegt", "This combination is already in use", "Esta combinación ya está en uso");
        // Einstellungen
        Settings        = S("Einstellungen", "Settings", "Ajustes");
        TabCapture      = S("Aufnahme", "Capture", "Captura");
        TabLook         = S("Aussehen", "Appearance", "Aspecto");
        SetupExtrasTab  = S("Extras", "Extras", "Extras");
        TabGeneral      = S("Allgemein", "General", "General");
        SnapKey         = S("Aufnahmetaste", "Capture key", "Tecla de captura");
        HistoryByTray   = S("Verlauf: Klick auf das Symbol neben der Uhr", "History: click the icon next to the clock", "Historial: clic en el icono junto al reloj");
        FolderName      = S("Bilderordner", "Pictures folder", "Carpeta de imágenes");
        SetupAgain      = S("Test, Design und Extras noch einmal durchgehen", "Go through the test, theme and extras again", "Repasa la prueba, el tema y los extras");
        TabHelp         = S("Hilfe und Update", "Help and updates", "Ayuda y versión");
        UpdateFind      = S("Nach Updates suchen", "Check for updates", "Buscar actualizaciones");
        UpdateHint      = S("Der Knopf fragt bei GitHub nach der neuesten Version.", "The button asks GitHub for the latest version.", "El botón pregunta a GitHub por la última versión.");
        UpdateBusy      = S("Wird gesucht …", "Checking …", "Buscando …");
        UpdateNone      = S("Du hast die neueste Version.", "You have the latest version.", "Tienes la última versión.");
        UpdateFail      = S("GitHub ist nicht erreichbar. Geht dein Internet?", "GitHub can't be reached. Is your internet working?", "No se puede acceder a GitHub. ¿Funciona tu internet?");
        UpdateOpen      = S("Zur Downloadseite", "Open download page", "Abrir la descarga");
        UpdateAuto      = S("Beim Start nach Updates suchen", "Check for updates on start", "Buscar actualizaciones al iniciar");
        UpdateAutoText  = S("Eine Anfrage an GitHub, geladen wird nichts.", "One request to GitHub, nothing is downloaded.", "Una consulta a GitHub, no se descarga nada.");
        PackGet         = S("Laden …", "Download …", "Descargar …");
        // Einrichtung
        SetupMenu       = S("Einrichtung", "Setup", "Configuración inicial");
        SetupTitle      = S("Snipshot einrichten", "Set up Snipshot", "Configurar Snipshot");
        SetupHello      = S("Willkommen bei Snipshot", "Welcome to Snipshot", "Te damos la bienvenida a Snipshot");
        SetupHelloSub   = S("Wie möchtest du anfangen?", "How would you like to start?", "¿Cómo quieres empezar?");
        SetupTour       = S("Geführter Test", "Guided test", "Prueba guiada");
        SetupTourText   = S("Du probierst die wichtigsten Tasten gleich selbst aus, Schritt für Schritt. Dauert etwa eine Minute.", "Try the most important keys yourself, step by step. Takes about a minute.", "Prueba tú mismo las teclas más importantes, paso a paso. Dura un minuto.");
        SetupPro        = "I'm a pro, I don't need reading";
        SetupProText    = S("Ohne Erklärung direkt zu Design und Extras.", "Skip the explanations, straight to design and extras.", "Sin explicaciones, directo al diseño y los extras.");
        TourTitle       = S("Dein erster Screenshot", "Your first screenshot", "Tu primera captura");
        TourTitle2      = S("Mehrere auf einmal", "Several at once", "Varias a la vez");
        TourNext        = S("Geschafft! Jetzt noch mehrere Bilder auf einmal.", "Done! Now several images at once.", "¡Listo! Ahora varias imágenes a la vez.");
        TourSub         = S("Mach einfach, was in der hervorgehobenen Zeile steht.", "Just do what the highlighted line says.", "Haz lo que dice la línea resaltada.");
        TourDone        = S("Geschafft! Verlauf und Einstellungen: Symbol neben der Uhr.", "Done! History and settings: the icon next to the clock.", "¡Listo! Historial y ajustes: el icono junto al reloj.");
        TourEsc         = S("Kopiert! Esc schließt die Aufnahme.", "Copied! Esc closes the capture.", "¡Copiado! Esc cierra la captura.");
        TourHover       = S("Nach der Aufnahme zeigt jeder Knopf Namen und Taste, wenn du die Maus darauf hältst.", "After a capture, rest the mouse on a button to see its name and key.", "Tras capturar, deja el ratón sobre un botón para ver su nombre y tecla.");
        TourBar         = new string[] {
            S("Erst auswählen", "First select", "Primero, selecciona"),
            S("Einen Bereich aufziehen", "Drag an area", "Arrastra un área"),
            S("Ein Fenster anklicken", "Click a window", "Haz clic en una ventana"),
            S("Den ganzen Bildschirm nehmen", "Take the whole screen", "Toma toda la pantalla"),
            S("Dann markieren", "Then mark up", "Después, marca"),
            S("Auf etwas zeigen", "Point at something", "Señala algo"),
            S("Etwas dazuschreiben", "Write something", "Escribe algo"),
            S("Namen unkenntlich machen", "Hide names", "Oculta nombres"),
            S("Und weitergeben", "And pass it on", "Y compártelo"),
            S("Text aus dem Bild kopieren", "Copy the text in the image", "Copia el texto de la imagen"),
            S("Als GIF kopieren", "Copy as a GIF", "Copia como GIF"),
            S("Über allen Fenstern anheften", "Pin on top of all windows", "Fija sobre todas las ventanas") };
        PasteTitle      = S("Jetzt einfügen", "Now paste", "Ahora pega");
        PasteSub        = S("So kommt das Kopierte in anderen Programmen an.", "This is what other programs get.", "Así llega a otros programas.");
        PasteOne        = S("Ein Bild. Es passt in Chats, Mails, Word oder Paint.", "One image. Paste it into chats, mails, Word or Paint.", "Una imagen. Pégala en chats, correos, Word o Paint.");
        PasteMany       = S("{0} Bilder, als Dateien. Gut für Chats, Mails und Ordner.", "{0} images, as files. Good for chats, mails and folders.", "{0} imágenes, como archivos. Para chats, correos y carpetas.");
        PasteNone       = S("Hier kam kein Bild an. Geh zurück und kopiere noch mal.", "No image arrived. Go back and copy again.", "No llegó ninguna imagen. Vuelve atrás y copia otra vez.");
        TourSkip        = S("Überspringen", "Skip", "Omitir");
        Tour            = new string[] {
            S("Aufnehmen", "Capture", "Capturar"),
            S("Drücken und kurz warten. Nochmal drücken beendet sofort.", "Press and wait. Press again to stop right away.", "Pulsa y espera. Otra pulsación termina la grabación."),
            S("Moment finden", "Find the moment", "Buscar el momento"),
            S("Drehen fährt durch die Leiste. Such den Ball im Ring.", "Turn to move along the timeline. Get the ball in the ring.", "Gírala para recorrer la línea de tiempo. Busca la bola."),
            S("Bereich wählen", "Select an area", "Elegir un área"),
            S("Linke Taste halten und einen Rahmen um den Ball ziehen.", "Hold the left button and drag a frame around the ball.", "Mantén el botón izquierdo y arrastra un marco."),
            S("Kopieren", "Copy", "Copiar"),
            S("Danach kannst du das Bild überall einfügen.", "Then you can paste the image anywhere.", "Después puedes pegar la imagen donde quieras."),
            S("Noch mal aufnehmen", "Capture again", "Capturar otra vez"),
            S("Wieder drücken und kurz warten.", "Press again and wait.", "Pulsa de nuevo y espera."),
            S("Bild merken", "Mark an image", "Marcar una imagen"),
            S("Mausrad drücken. So merkst du beliebig viele.", "Press the wheel. Mark as many as you like.", "Pulsa la rueda. Marca todas las que quieras."),
            S("Über Tabs hinweg", "Across tabs", "Entre pestañas"),
            S("Halten, Tab wechseln, loslassen. Alles kommt in die Leiste.", "Hold, switch tabs, release. It all goes on the timeline.", "Mantén, cambia de pestaña y suelta. Todo se añade."),
            S("Alle kopieren", "Copy them all", "Copiar todas"),
            S("Alle gemerkten Bilder landen zusammen in der Zwischenablage.", "All marked images go to the clipboard together.", "Todas las imágenes marcadas van juntas al portapapeles.") };
        SetupLook       = S("Wie soll es aussehen?", "Pick a look", "Elige un diseño");
        SetupLookSub    = S("Ein Klick wechselt sofort. Später geht das im Tray-Menü unter „" + Settings + "“.", "A click switches right away. Later you find this in the tray menu under “" + Settings + "”.", "Un clic lo cambia al momento. Después está en el menú de la bandeja, en «" + Settings + "».");
        SetupExtras     = S("Möchtest du Extras?", "Want any extras?", "¿Quieres extras?");
        SetupExtrasSub  = S("Nur was du anhakst, wird von GitHub geladen.", "Only what you tick is downloaded from GitHub.", "Solo se descarga de GitHub lo que marques.");
        SetupNext       = S("Weiter", "Next", "Siguiente");
        SetupBack       = S("Zurück", "Back", "Atrás");
        SetupDone       = S("Fertig", "Done", "Listo");
        SetupLoad       = S("Laden und weiter", "Download and continue", "Descargar y seguir");
        SetupRetry      = S("Nochmal versuchen", "Try again", "Reintentar");
        SetupLater      = S("Später", "Later", "Más tarde");
        SetupStillRuns  = S("Snipshot läuft trotzdem. Später geht es im Tray-Menü unter „Einstellungen“ bei den Extras.", "Snipshot works anyway. You can do this later in the tray menu under “Settings”, in Extras.", "Snipshot funciona igualmente. Puedes hacerlo después en el menú de la bandeja, en «Ajustes», Extras.");
        SetupNoNet      = S("Laden hat nicht geklappt, vielleicht fehlt die Internetverbindung.", "The download failed, maybe there is no internet connection.", "La descarga falló, quizá no hay conexión a internet.") + " " + SetupStillRuns;
        PackKey         = S("Öffnen mit", "Open with", "Abrir con");
        PackKeyWin      = S(" (ersetzt Windows-Verlauf)", " (replaces Windows history)", " (sustituye al de Windows)");
        PackNew         = S("Aktualisieren", "Update", "Actualizar");
        PackWaits       = S("Neu ab dem nächsten Start", "Updated on the next start", "Se actualiza al reiniciar");
        PackOffer       = S("Für diese Snipshot-Version gibt es neue Fassungen deiner Extras. Klick hier, um sie zu laden.", "There are new versions of your extras for this Snipshot. Click here to get them.", "Hay versiones nuevas de tus extras para este Snipshot. Haz clic aquí para descargarlas.");
        EndTitle        = S("Snipshot ist bereit", "Snipshot is ready", "Snipshot está listo");
        EndSub          = S("Alles lässt sich später in den Einstellungen ändern.", "You can change everything later in the settings.", "Todo se puede cambiar después en los ajustes.");
        EndSnap         = S("Startet eine Aufnahme", "Starts a capture", "Inicia una captura");
        EndTray         = S("Snipshot läuft neben der Uhr", "Snipshot runs next to the clock", "Snipshot está junto al reloj");
        EndTrayText     = S("Rechtsklick öffnet Einstellungen, Hilfe und Updates. Oft steckt es hinter dem kleinen Pfeil.", "Right-click it for settings, help and updates. It may be behind the small arrow.", "Clic derecho para ajustes, ayuda y actualizaciones. A veces está tras la flecha pequeña.");
        EndAuto         = S("Sonst startest du es nach jedem Neustart selbst.", "Otherwise you start it yourself after every restart.", "Si no, tendrás que abrirlo tras cada reinicio.");
        PackKeyOther    = S("Andere …", "Other …", "Otra …");
        KeysTitle       = S("Passen die Tasten?", "Are these keys OK?", "¿Te van bien estas teclas?");
        KeysSub         = S("Du kannst sie einfach so lassen. Ändern geht auch später in den Einstellungen.", "You can just leave them, or change them later in the settings.", "Puedes dejarlas así o cambiarlas después en los ajustes.");
        KeysSnap        = S("Aufnehmen", "Capture", "Capturar");
        KeysHist        = S("Letzte Bilder öffnen", "Open recent images", "Abrir últimas imágenes");
        KeysFollow      = S("Ändert sich mit.", "Changes along.", "Cambia con la otra.");
        KeysChange      = S("Ändern", "Change", "Cambiar");
        PackBest        = S("Empfohlen", "Recommended", "Recomendado");
        PackHere        = S("Schon da", "Installed", "Instalado");
        KeyReset        = S("Zurücksetzen", "Reset", "Restablecer");
        Cancel          = S("Abbrechen", "Cancel", "Cancelar");
    }
    // ---- Ende der Tabelle ----

    // Texte mit Zahl oder Einschub
    public static string ImageOf(int i, int n) { return string.Format(ImageOfFmt, i, n); }
    public static string Marked(int n) { return F(MarkedFmt, n); }
    public static string ImagesCopied(int n) { return n == 1 ? ImageCopied1 : F(ImagesCopiedFmt, n); }
    public static string MarkFailed(string why) { return F(MarkFailedFmt, why); }
    public static string CopyFailed(string why) { return F(CopyFailedFmt, why); }
    public static string SaveFailed(string why) { return F(SaveFailedFmt, why); }
    public static string CaptureFailed(string why) { return why == null ? CaptureFailed0 : F(CaptureFailedFmt, why); }
    // Was jetzt in der Zwischenablage liegt
    public static string ClipNow(int images, bool text)
    {
        string i = images == 1 ? Image1 : F(ImagesFmt, images);
        return F(ClipNowFmt, images == 0 ? TextWord : (text ? i + " + " + TextWord : i));
    }
    public static string Chars(int n) { return F(CharsFmt, n); }
    public static string Selected(int n) { return F(SelectedFmt, n); }
    public static string Recycled(int n) { return F(RecycledFmt, n); }
    public static string RecycleAsk(int n) { return F(RecycleAskFmt, n); }
    public static string MovedTo(string cat) { return F(MovedFmt, cat); }
    public static string Dissolve(string cat) { return F(DissolveFmt, cat); }
    public static string TextCopied(int n) { return n == 1 ? TextCopied1 : F(TextCopiedFmt, n); }
    public static string OcrFailed(string why) { return F(OcrFailedFmt, why); }
    public static string GifCopied(double mb) { return F(GifCopiedFmt, mb.ToString("0.0", Num)); }
    public static string BadSum(string file) { return S("Die geladene Datei ist nicht die erwartete: ", "The downloaded file is not the expected one: ", "El archivo descargado no es el esperado: ") + file + "."; }
    public static string TourAgain { get { return S("Hier geht es weiter mit ", "Press ", "Pulsa ") + Hot.Name + S(".", " to continue here.", " para seguir aquí."); } }
    public static string PackLoading(string id) { return S("Wird geladen: ", "Downloading: ", "Descargando: ") + PackName(id) + " …"; }
    public static string PackName(string id)
    {
        return id == "Clipboard" ? S("Zwischenablage-Verlauf", "Clipboard history", "Historial del portapapeles")
            : id == "Shrink" ? S("Für Discord verkleinern", "Shrink for Discord", "Reducir para Discord") : id;
    }
    public static string PackText(string id)
    {
        return id == "Clipboard" ? S("Zeigt, was du zuletzt kopiert hast, mit Suche und eigenen Textbausteinen. Liegt verschlüsselt auf deinem PC.",
                "Shows what you copied recently, with search and your own snippets. Stored encrypted on your PC.",
                "Muestra lo último que copiaste, con búsqueda y fragmentos propios. Se guarda cifrado en tu PC.")
            : id == "Shrink" ? S("Macht Bilder und Videos klein genug fürs Gratis-Limit von 20 MB: beim Teilen in Snipshot oder per Rechtsklick unter „Weitere Optionen anzeigen“.",
                "Makes images and videos fit the free 20 MB limit: when sharing in Snipshot, or by right-click under “Show more options”.",
                "Ajusta imágenes y vídeos al límite gratuito de 20 MB: al compartir en Snipshot o con clic derecho en «Mostrar más opciones».") : "";
    }
    public static string UpdateNew(string tag) { return S("Neue Version da: ", "New version available: ", "Nueva versión disponible: ") + tag; }
    public static string UpdateTip(string tag) { return UpdateNew(tag) + S(". Klick hier für die Downloadseite.", ". Click here for the download page.", ". Haz clic aquí para ir a la descarga."); }
    public static string GifFailed(string why) { return F(GifFailedFmt, why); }
    public static string OpenFailed(string why) { return F(OpenFailedFmt, why); }
    // Texte mit der eingestellten Taste
    public static string KeySet { get { return KeySetOf(Hot.Name); } }
    public static string KeySetOf(string key) { return F(KeySetFmt, key); }
    public static string KeyNow { get { return KeyNowOf(Hot.Name); } }
    public static string KeyNowOf(string key) { return F(KeyNowFmt, key); }
    public static string HookFailed { get { return F(HookFailedFmt, Hot.Name); } }
    public static string TrayTip { get { return F(TrayTipFmt, Hot.Name); } }
    public static string CaptureNow { get { return F(CaptureNowFmt, Hot.Name); } }
    public static string HistoryMenu { get { return Hot.HistoryKey ? F(HistoryMenuFmt, Hot.HistoryName) : History; } }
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
            Arrow, Rectangle, Ellipse, Pen, Highlighter, TextTool, Number, Pixelate, Blur,
            ColorName, Undo, Redo,
            ReadTip, MakeGif, Pin, Save, AddClip, Share, Copy,
            CloseAfter, Close,
            Red, Yellow, Green, Blue, White, Black };
    }
}

// Ein Design: Farben, Rundung und Schrift. Neues Design = ein Eintrag mehr in All.
public sealed class Theme
{
    public string Id, De, En, Es, Colors, Face = "Segoe UI", FaceStrong = "Segoe UI Semibold";
    public float Shape = 1, EdgeGain = 1;
    public bool Light;
    public static Theme Now;

    // Reihenfolge der Farben in Colors
    static readonly string[] Keys = { "Panel", "Card", "CardHot", "Key", "Text", "Sub", "Accent", "OnAccent", "Bright", "Mark",
        "Green", "Warn", "Well", "Rule", "Border", "Menu", "MenuHot", "MenuLine", "Tint" };

    public static readonly Theme[] All =
    {
        new Theme { Id = "dark", De = "Dunkel", En = "Dark", Es = "Oscuro",
            Colors = "18181B 242428 2C2C32 34343A ECECF0 A0A0AA 4C9CFF 0B1A2E FFFFFF 4C9CFF 46D278 FFAA50 121214 303036 4C4C54 202024 383840 404048 FFFFFF" },
        new Theme { Id = "daylight", De = "Tageslicht", En = "Daylight", Es = "Luz de día", Light = true, Shape = 1.5f, EdgeGain = 1.3f,
            Colors = "F4F6F7 FFFFFF FFFFFF FFFFFF 1B2529 5A686E 00748A FFFFFF 005566 00A9C7 2FB36B A84A00 E3E9EB D5DCDF B4C0C5 FFFFFF E3EEF0 D5DCDF 12303A" },
        new Theme { Id = "terminal", De = "Terminal", En = "Terminal", Es = "Terminal", Shape = 0, EdgeGain = 3.2f, Face = "Consolas", FaceStrong = "Consolas",
            Colors = "0A0906 15120B 211B0E 1C170C FFD27A B08A45 FFB000 140E00 FFC74A FFB000 7BE07B FF7A5C 000000 3D2F12 6B5220 0A0906 2B220E 4A3914 FFB000" },
        new Theme { Id = "neon", De = "Neon", En = "Neon", Es = "Neón", Shape = 2.3f, EdgeGain = 2.4f, Face = "Bahnschrift", FaceStrong = "Bahnschrift",
            Colors = "160F2E 231944 30225C 3A2A6B F3EDFF A99BD6 FF4FA3 24061A FFFFFF 2DE2E6 3DF0B0 FFC24D 0D081F 3A2B6E 5B45A0 1C1339 3A2A6B 4B3888 8F7BFF" },
        new Theme { Id = "windows", De = "Windows", En = "Windows", Es = "Windows" }       // Farben kommen aus FromWindows
    };

    public string Name { get { return L.Lang == L.De ? De : L.Lang == L.Es ? Es : En; } }

    public static Theme Find(string id)
    {
        foreach (Theme t in All) if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
        return All[0];
    }

    // ---- Design "Windows": hell/dunkel und Akzentfarbe aus den Einstellungen von Windows ----
    public static string Root = @"Software\Microsoft\Windows\";
    public bool FollowsPc { get { return Id == "windows"; } }

    static object Reg(string key, string name)
    {
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + key)) return k == null ? null : k.GetValue(name); }
        catch { return null; }
    }

    // Liest neu; true, wenn sich dadurch etwas geaendert hat
    public bool FromWindows()
    {
        string old = Colors;
        if (SystemInformation.HighContrast) Contrast();
        else
        {
            object l = Reg(@"CurrentVersion\Themes\Personalize", "AppsUseLightTheme");
            Light = !(l is int) || (int)l != 0;                                      // fehlt der Wert, ist Windows hell
            Color accent = Color.FromArgb(0, 120, 212);
            object a = Reg("DWM", "AccentColor");                                    // 0xAABBGGRR
            if (a is int) { int v = (int)a; accent = Color.FromArgb(v & 255, v >> 8 & 255, v >> 16 & 255); }
            byte[] p = Reg(@"CurrentVersion\Explorer\Accent", "AccentPalette") as byte[];      // 8 x RGBA, hell nach dunkel
            Color tone = accent;
            if (p != null && p.Length >= 32) { int at = Light ? 16 : 4; tone = Color.FromArgb(p[at], p[at + 1], p[at + 2]); }      // wie Windows 11: hell eine Stufe dunkler, dunkel zwei heller
            string[] c = (Light
                ? "F3F3F3 FBFBFB FFFFFF FFFFFF 1B1B1B 5D5D5D - - - - 2FB36B 9D5D00 E6E6E6 DADADA C4C4C4 F9F9F9 EAEAEA DCDCDC 000000"
                : "202020 2B2B2B 323232 3A3A3A FFFFFF B4B4B4 - - - - 46D278 FFAA50 171717 383838 505050 2C2C2C 3D3D3D 474747 FFFFFF").Split(' ');
            Color back = ColorTranslator.FromHtml("#" + c[0]);
            for (int i = 0; i < 20 && Ratio(tone, back) < 3; i++) tone = Mix(tone, Light ? Color.Black : Color.White);
            c[6] = c[9] = Hex(tone);
            c[7] = Ratio(tone, Color.White) >= 4.5 || Ratio(tone, Color.White) > Ratio(tone, Color.Black) ? "FFFFFF" : "000000";
            c[8] = Light ? "000000" : "FFFFFF";
            Colors = string.Join(" ", c);
        }
        return Colors != old;
    }

    // Kontrastdesign von Windows
    void Contrast()
    {
        string w = Hex(SystemColors.Window), t = Hex(SystemColors.WindowText), h = Hex(SystemColors.Highlight), ht = Hex(SystemColors.HighlightText);
        Light = Ratio(SystemColors.Window, Color.Black) > Ratio(SystemColors.Window, Color.White);
        Colors = string.Join(" ", new string[] { w, w, w, w, t, t, h, ht, t, h, "46D278", t, w, t, t, w, w, t, t });
    }

    static string Hex(Color c) { return c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
    internal static Color Mix(Color a, Color b) { return Color.FromArgb((a.R * 9 + b.R) / 10, (a.G * 9 + b.G) / 10, (a.B * 9 + b.B) / 10); }
    static double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
    static double Lum(Color c) { return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B); }
    internal static double Ratio(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

    public static void Use(Theme t)
    {
        Now = t;
        if (t.FollowsPc) t.FromWindows();
        int i = 0;
        Color[] c = Array.ConvertAll(t.Colors.Split(' '), delegate(string x) { return ColorTranslator.FromHtml("#" + x); });
        Ui.Panel = c[i++];
        Ui.Card = c[i++];
        Ui.CardHot = c[i++];
        Ui.Key = c[i++];
        Ui.Text = c[i++];
        Ui.Sub = c[i++];
        Ui.Accent = c[i++];
        Ui.OnAccent = c[i++];
        Ui.Bright = c[i++];
        Ui.Mark = c[i++];
        Ui.Green = c[i++];
        Ui.Warn = c[i++];
        Ui.Well = c[i++];
        Ui.Rule = c[i++];
        Ui.Border = c[i++];
        Ui.Menu = c[i++];
        Ui.MenuHot = c[i++];
        Ui.MenuLine = c[i++];
        Ui.Tint = c[i++];
        Ui.Shape = t.Shape;
        Ui.EdgeGain = t.EdgeGain;
        Ui.Face = t.Face;
        Ui.FaceStrong = t.FaceStrong;
    }

    // Fertige Farben fuer Addons: theme.ini neben Snipshot.exe, geschrieben beim Start und bei jedem Wechsel
    public static void Publish()
    {
        try
        {
            List<string> l = new List<string>();
            l.Add("Theme=" + Now.Id);
            l.Add("Light=" + (Now.Light ? 1 : 0));
            l.Add("Shape=" + Now.Shape.ToString(CultureInfo.InvariantCulture));
            l.Add("Font=" + Now.Face);
            l.Add("FontStrong=" + Now.FaceStrong);
            string[] c = Now.Colors.Split(' ');
            for (int i = 0; i < Keys.Length; i++) l.Add(Keys[i] + "=#" + c[i]);
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "theme.ini"), text = string.Join("\r\n", l.ToArray()) + "\r\n";
            if (!File.Exists(path) || File.ReadAllText(path) != text) File.WriteAllText(path, text);
        }
        catch { }
    }
}

// Gemeinsames Aussehen: Farben, runde Paneele, Tastenrahmen.
public static class Ui      // oeffentlich: auch Addons zeichnen damit
{
    // Gruen fuer Schrift: auf hellem Grund so weit abgedunkelt, dass es gut lesbar ist (5,5:1; das Paneel laesst etwas vom Bild durch)
    internal static Color GreenText
    {
        get
        {
            Color c = Green;
            for (int i = 0; i < 20 && Theme.Now.Light && Theme.Ratio(c, Panel) < 5.5; i++) c = Theme.Mix(c, Color.Black);
            return c;
        }
    }

    // Farben und Form des gewaehlten Designs, gesetzt von Theme.Use
    public static Color Panel, Card, CardHot, Key, Text, Sub, Accent, OnAccent, Bright, Mark, Green, Warn, Well, Rule, Border, Menu, MenuHot, MenuLine, Tint;
    public static float Shape, EdgeGain;       // Rundung (0 eckig, 1 normal) und Deckkraft der Raender
    public static string Face, FaceStrong;
    static Ui() { if (Theme.Now == null) Theme.Use(Theme.All[0]); }

    public static Font Regular(float px) { return new Font(Face, px, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static Font Strong(float px) { return new Font(FaceStrong, px, FaceStrong == Face ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
    public static Color Hover(int alpha) { return Color.FromArgb(alpha, Tint); }
    public static Color Edge(int alpha) { return Color.FromArgb(Math.Min(255, (int)(alpha * EdgeGain)), Tint); }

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
        using (GraphicsPath p = Round(r, rad * Shape)) g.FillPath(b, p);
    }

    public static Color White(int alpha) { return Color.FromArgb(alpha, 255, 255, 255); }
    public static Color Black(int alpha) { return Color.FromArgb(alpha, 0, 0, 0); }

    // Weiche Kanten und Schrift
    public static void Soft(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
    {
        using (SolidBrush b = new SolidBrush(c)) FillRound(g, b, r, rad);
    }

    // Linie von w Pixeln innen am Rand eines runden Kastens
    public static void EdgeRound(Graphics g, Color c, float w, RectangleF r, float rad)
    {
        using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad * Shape))
        using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
    }

    public static void Box(Graphics g, Color c, RectangleF r)
    {
        using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r);
    }

    public static void Frame(Graphics g, Color c, float w, float x, float y, float width, float height)
    {
        using (Pen p = new Pen(c, w)) g.DrawRectangle(p, x, y, width, height);
    }

    public static void Dot(Graphics g, Color c, float x, float y, float d)
    {
        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
    }

    public static void Ring(Graphics g, Color c, float w, float x, float y, float d)
    {
        using (Pen p = new Pen(c, w)) g.DrawEllipse(p, x, y, d, d);
    }

    // Stift mit runden Enden und Ecken
    public static Pen RoundPen(Color c, float w)
    {
        Pen p = new Pen(c, w);
        p.StartCap = LineCap.Round;
        p.EndCap = LineCap.Round;
        p.LineJoin = LineJoin.Round;
        return p;
    }

    // Bildausschnitt von in das Rechteck to skalieren; der gespiegelte Rand verhindert durchscheinende Kanten
    public static void Scale(Graphics g, Image img, Rectangle to, Rectangle from, InterpolationMode how)
    {
        using (ImageAttributes ia = new ImageAttributes())
        {
            ia.SetWrapMode(WrapMode.TileFlipXY);
            g.InterpolationMode = how;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(img, to, from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, ia);
        }
    }

    // Rohe Bildpunkte (32 Bit) lesen und schreiben
    public static void GetPixels(Bitmap b, byte[] to)
    {
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(d.Scan0, to, 0, b.Width * b.Height * 4);
        b.UnlockBits(d);
    }

    public static void SetPixels(Bitmap b, byte[] from)
    {
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(from, 0, d.Scan0, b.Width * b.Height * 4);
        b.UnlockBits(d);
    }

    public static void Tick(Graphics g, Color c, float w, RectangleF r)
    {
        using (Pen p = RoundPen(c, w))
            g.DrawLines(p, new PointF[] { new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.7f), new PointF(r.X + r.Width * 0.77f, r.Y + r.Height * 0.32f) });
    }

    // Haken in einem Kasten, leer nur der Rand
    public static void CheckBox(Graphics g, bool on, Color c, float w, RectangleF r)
    {
        if (on)
        {
            FillRound(g, Accent, r, r.Width * 0.22f);
            Tick(g, OnAccent, w, r);
        }
        else using (GraphicsPath p = Round(r, r.Width * 0.22f * Shape))
        using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
    }

    // Symbol aus Linien, siehe Overlay.IconLines
    public static void Icon(Graphics g, string lines, Pen p, Brush br, float x, float y, float s)
    {
        foreach (string part in lines.Split('|'))
        {
            string[] t = part.Split(' ');
            PointF[] q = new PointF[t.Length / 2];
            for (int k = 0; k < q.Length; k++)
                q[k] = new PointF(x + s * IconNum(t[2 * k + 1]), y + s * IconNum(t[2 * k + 2]));
            if (t[0] == "L") g.DrawLines(p, q);
            else if (t[0] == "S") g.DrawCurve(p, q);
            else if (t[0] != "")
            {
                RectangleF b = RectangleF.FromLTRB(q[0].X, q[0].Y, q[1].X, q[1].Y);
                if (t[0] == "R") g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
                else if (t[0] == "F") g.FillRectangle(br, b);
                else if (t[0] == "E") g.DrawEllipse(p, b);
                else using (GraphicsPath gp = Round(b, s * 0.15f)) g.DrawPath(p, gp);
            }
        }
    }

    public static void Icon(Graphics g, string lines, Color c, float w, float x, float y, float s)
    {
        using (Pen p = RoundPen(c, w))
        using (SolidBrush b = new SolidBrush(c)) Icon(g, lines, p, b, x, y, s);
    }

    public static void IconGif(Graphics g, Color c, float x, float y, float s)
    {
        using (Font ft = new Font("Segoe UI", s * 0.56f, FontStyle.Bold, GraphicsUnit.Pixel)) StrC(g, "GIF", ft, c, new RectangleF(x - s * 0.2f, y + s * 0.08f, s * 1.4f, s * 0.84f));
    }

    static float IconNum(string t) { return float.Parse(t, CultureInfo.InvariantCulture) / 100; }

    // Dunkles Paneel mit weichem Schatten (ragt hoechstens 4 Pixel ueber r hinaus)
    public static void PanelBg(Graphics g, RectangleF r, float rad)
    {
        Ui.FillRound(g, Ui.Black(16), new RectangleF(r.X - 3, r.Y - 1, r.Width + 6, r.Height + 5), rad + 3);
        Ui.FillRound(g, Ui.Black(36), new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height + 3), rad + 1);
        Ui.FillRound(g, Color.FromArgb(238, Panel), r, rad);
        Ui.EdgeRound(g, Ui.Edge(30), 1, r, rad);
    }

    // Kleines Etikett (Groesse der Auswahl, Fenstertitel)
    public static void Pill(Graphics g, RectangleF r, float rad)
    {
        Ui.FillRound(g, Color.FromArgb(235, Panel), r, rad);
        Ui.EdgeRound(g, Ui.Edge(44), 1, r, rad);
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
        Ui.FillRound(g, Ui.Black(Theme.Now.Light ? 40 : 120), new RectangleF(r.X, r.Y + 2, r.Width, r.Height), rad);
        Ui.FillRound(g, Key, r, rad);
        Ui.EdgeRound(g, Ui.Edge(45), 1, r, rad);
        StrC(g, s, f, Text, r);
    }

    public static void DarkTitle(IntPtr h)
    {
        try
        {
            int on = Theme.Now.Light ? 0 : 1;
            if (Native.DwmSetWindowAttribute(h, 20, ref on, 4) != 0) Native.DwmSetWindowAttribute(h, 19, ref on, 4);
            int bar = Theme.Now == Theme.All[0] || Theme.Now.FollowsPc ? -1 : ColorTranslator.ToWin32(Panel);      // Titelleiste (Windows 11), -1 = wie Windows
            Native.DwmSetWindowAttribute(h, 35, ref bar, 4);
        }
        catch { }
    }
}

// Dunkle Menues (Tray und Verlauf)
sealed class DarkColors : ProfessionalColorTable
{
    static Color Bg { get { return Ui.Menu; } }
    static Color Hot { get { return Ui.MenuHot; } }
    static Color Line { get { return Ui.MenuLine; } }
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

public sealed class DarkRenderer : ToolStripProfessionalRenderer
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
        float s = Math.Min(r.Width, r.Height);
        Ui.Tick(g, Ui.Accent, Math.Max(1.6f, s / 8f), new RectangleF(r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f, s, s));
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
    int users = 1;                              // Maske und GIF koennen sich eine Aufnahme teilen
    static int serial;

    // Eigener Dateiname je Aufnahme: ein GIF kann noch aus der letzten lesen, waehrend schon die naechste laeuft
    void OpenFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "snipshot_" + Process.GetCurrentProcess().Id + "_" + Interlocked.Increment(ref serial) + ".raw");
        fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);
    }

    // Zeichnet den echten Mauszeiger an seine Stelle im Bild (nur mit dem Schalter in den Einstellungen)
    static void DrawPointer(Graphics g, Rectangle b)
    {
        Native.CURSORINFO ci = new Native.CURSORINFO();
        ci.Size = Marshal.SizeOf(typeof(Native.CURSORINFO));
        if (!Native.GetCursorInfo(ref ci) || (ci.Flags & 1) == 0 || ci.Cursor == IntPtr.Zero) return;
        Native.ICONINFO ii;
        if (!Native.GetIconInfo(ci.Cursor, out ii)) return;
        if (ii.Mask != IntPtr.Zero) Native.DeleteObject(ii.Mask);
        if (ii.Color != IntPtr.Zero) Native.DeleteObject(ii.Color);
        IntPtr dc = g.GetHdc();
        try { Native.DrawIconEx(dc, ci.Pos.X - ii.HotX - b.X, ci.Pos.Y - ii.HotY - b.Y, ci.Cursor, 0, 0, 0, IntPtr.Zero, 3); }
        finally { g.ReleaseHdc(dc); }
    }

    // Ein vorhandenes Bild als Aufnahme mit einem einzigen Bild: mittig auf dunklem Grund, zu Grosses verkleinert.
    // at: Lage des Bildes in Maskenkoordinaten
    public static Recording FromImage(Rectangle b, Image img, out Rectangle at)
    {
        double sc = Math.Min(1.0, Math.Min((double)b.Width / img.Width, (double)b.Height / img.Height));
        int w = Math.Max(1, (int)Math.Round(img.Width * sc)), h = Math.Max(1, (int)Math.Round(img.Height * sc));
        at = new Rectangle((b.Width - w) / 2, (b.Height - h) / 2, w, h);
        Recording rec = new Recording();
        rec.Bounds = b;
        rec.FrameBytes = b.Width * b.Height * 4;
        using (Bitmap bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(18, 18, 20));
                g.FillRectangle(Brushes.White, at);          // hinter durchsichtigen Bildern
                Ui.Scale(g, img, at, new Rectangle(0, 0, img.Width, img.Height), sc < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor);
            }
            byte[] cur = new byte[rec.FrameBytes];
            Ui.GetPixels(bmp, cur);
            rec.OpenFile();
            rec.fs.Write(cur, 0, rec.FrameBytes);
            rec.fs.Flush();
        }
        rec.Times.Add(0);
        return rec;
    }

    // Mehrere Bilder als Aufnahme, eins je Sekunde: alle mittig auf der Flaeche des groessten
    public static Recording FromFiles(List<string> paths)
    {
        Size max = Size.Empty;
        foreach (string p in paths)
            using (Image img = Image.FromFile(p)) max = new Size(Math.Max(max.Width, img.Width), Math.Max(max.Height, img.Height));
        double sc = Math.Min(1.0, 2560.0 / Math.Max(max.Width, max.Height));
        Rectangle b = new Rectangle(0, 0, Math.Max(1, (int)(max.Width * sc)), Math.Max(1, (int)(max.Height * sc))), at;
        Recording all = null;
        foreach (string p in paths)
            using (Image img = Image.FromFile(p))
            using (Recording one = FromImage(b, img, out at))
            {
                byte[] buf = new byte[one.FrameBytes];
                one.Read(0, buf);
                if (all == null)
                {
                    all = new Recording();
                    all.Bounds = b;
                    all.FrameBytes = one.FrameBytes;
                    all.OpenFile();
                }
                all.fs.Write(buf, 0, buf.Length);
                all.Times.Add(all.Count);
            }
        all.fs.Flush();
        return all;
    }

    public int Count { get { return Times.Count; } }

    public static Recording Capture(Rectangle b, double seconds, int fps, bool pointer, Func<bool> stop)
    {
        Recording rec = new Recording();
        rec.Bounds = b;
        rec.FrameBytes = b.Width * b.Height * 4;
        rec.OpenFile();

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
                if (pointer) DrawPointer(g, b);
                double t = sw.Elapsed.TotalSeconds;
                Ui.GetPixels(bmp, cur);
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

    // Ein frisches Bild des Bildschirms
#if TEST
    public static Action<byte[]> Fake;           // auf der unsichtbaren Testflaeche gibt es keinen Bildschirm
#endif
    void Grab(byte[] cur)
    {
#if TEST
        if (Fake != null) { Fake(cur); return; }
#endif
        using (Bitmap bmp = new Bitmap(Bounds.Width, Bounds.Height, PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(Bounds.X, Bounds.Y, 0, 0, Bounds.Size, CopyPixelOperation.SourceCopy);
                if (Cfg.Cursor) DrawPointer(g, Bounds);
            }
            Ui.GetPixels(bmp, cur);
        }
    }

    void Put(byte[] cur)
    {
        lock (this)
        {
            fs.Position = (long)Count * FrameBytes;
            fs.Write(cur, 0, FrameBytes);
            fs.Flush();
        }
        Times.Add(Times[Count - 1] + 0.2);
    }

    bool Same(byte[] a, byte[] b) { return Native.memcmp(a, b, (UIntPtr)(uint)FrameBytes) == 0; }

    // Haengt ein frisches Bild des Bildschirms hinten an (nach Roll nur, wenn sich seither etwas geaendert hat).
    public void Append()
    {
        byte[] cur = new byte[FrameBytes], old = rolled;
        rolled = null;
        Grab(cur);
        if (old == null || !Same(cur, old)) Put(cur);
    }

    // ---- Weiter aufnehmen, solange die Maske per Leertaste versteckt ist ----
    // Fuenfmal je Sekunde, nur Aenderungen, bis die Temp-Datei 2 GB hat. Im RAM liegen dabei zwei Bilder.
    const long RollMax = 2L << 30;
    Thread roller;
    volatile bool rolling;
    byte[] rolled;                              // das zuletzt so angehaengte Bild

    // added: vor jedem neuen Bild, im Aufnahme-Thread
    public void Roll(Action added)
    {
        StopRoll();
        rolled = null;
        rolling = true;
        roller = new Thread((ThreadStart)delegate
        {
            try
            {
                byte[] cur = new byte[FrameBytes], prev = new byte[FrameBytes];
                Read(Count - 1, prev);
                Stopwatch sw = Stopwatch.StartNew();
                for (long due = 250; (Count + 1L) * FrameBytes <= RollMax; due = Math.Max(due + 200, sw.ElapsedMilliseconds + 50))
                {
                    while (rolling && sw.ElapsedMilliseconds < due) Thread.Sleep(10);
                    if (!rolling) return;
                    Grab(cur);
                    if (Same(cur, prev)) continue;
                    added();
                    Put(cur);
                    byte[] tmp = prev; prev = cur; cur = tmp;
                    rolled = prev;
                }
            }
            catch { }                           // Platte voll oder gesperrter Bildschirm: es bleibt, was da ist
        });
        roller.IsBackground = true;
        roller.Start();
    }

    public void StopRoll()
    {
        rolling = false;
        if (roller != null) { roller.Join(); roller = null; }
    }

    public void Read(int i, byte[] buf)
    {
        lock (this)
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
    }

    // Ein weiterer Nutzer: die Datei verschwindet erst, wenn alle Dispose gerufen haben
    public void Share() { Interlocked.Increment(ref users); }

    public void Dispose()
    {
        StopRoll();
        if (Interlocked.Decrement(ref users) > 0) return;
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
    bool stay;

    // Bleibt stehen, bis der Aufrufer sie schliesst (gefuehrter Test)
    // steps: Namen der Schritte; die ersten at sind abgehakt, der naechste ist dran
    public static Toast Hold(Rectangle screen, string text, string[] steps, int at, Func<Size, Point> place)
    {
        Toast t = new Toast(screen, text, false, steps, at);
        t.stay = true;
        t.Location = place(t.Size);
        t.Show();
        return t;
    }

    public static void Popup(Rectangle screen, string text) { Popup(screen, text, true); }

    // done: gruener Haken, sonst blauer Punkt (Arbeit laeuft noch)
    public static void Popup(Rectangle screen, string text, bool done)
    {
        try { new Toast(screen, text, done, null, 0).Show(); } catch { }
    }

    Toast(Rectangle screen, string text, bool done, string[] steps, int at)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        int f = Math.Max(13, Math.Min(screen.Width, screen.Height) / 85), pad = 6, h = steps == null ? f * 5 / 2 : f * 5, w;
        using (Font font = Ui.Strong(f))
        {
            using (Bitmap m = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
            using (Graphics mg = Graphics.FromImage(m))
            {
                mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                w = (int)Math.Ceiling(Ui.TextW(mg, text, font)) + f * 4;
                if (steps != null)
                {
                    float all = f * 1.8f;
                    foreach (string s in steps) all += Ui.TextW(mg, s, font) + f * 3;
                    w = Math.Max(w, (int)all);
                }
            }
            bmp = new Bitmap(w + 2 * pad, h + 2 * pad, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Ui.Soft(g);
                Ui.PanelBg(g, new RectangleF(pad, pad, w, h), steps == null ? h / 2f : f);
                float cx = pad + f * 1.45f, cy = pad + h / 2f, r = f * 0.65f, x = pad + f * 1.4f;
                if (steps != null)                                       // oben die Schritte, darunter, was jetzt zu tun ist
                {
                    for (int i = 0; i < steps.Length; i++)
                    {
                        RectangleF c = new RectangleF(x, pad + f * 0.85f, f * 1.3f, f * 1.3f);
                        if (i < at) { Ui.Dot(g, Ui.Green, c.X, c.Y, c.Width); Ui.Tick(g, Color.FromArgb(16, 40, 26), Math.Max(1.6f, f / 8f), c); }
                        else Ui.Ring(g, i == at ? Ui.Accent : Ui.Sub, i == at ? 2.5f : 1.5f, c.X, c.Y, c.Width);
                        Ui.Str(g, steps[i], font, i == at ? Ui.Text : i < at ? Ui.GreenText : Ui.Sub, x + f * 1.7f, pad + f * 0.5f, f * 2);
                        x += Ui.TextW(g, steps[i], font) + f * 3;
                    }
                    Ui.Str(g, text, font, Ui.Text, pad + f * 1.4f, pad + f * 2.6f, f * 2);
                }
                else
                {
                if (!done) r *= 0.6f;
                Ui.Dot(g, done ? Ui.Green : Ui.Accent, cx - r, cy - r, 2 * r);
                if (done) using (Pen p = Ui.RoundPen(Color.FromArgb(16, 40, 26), Math.Max(2f, f / 7f)))
                {
                    g.DrawLines(p, new PointF[] { new PointF(cx - r * 0.45f, cy), new PointF(cx - r * 0.1f, cy + r * 0.35f), new PointF(cx + r * 0.48f, cy - r * 0.32f) });
                }
                Ui.Str(g, text, font, Ui.Text, pad + f * 2.6f, pad, h);
                }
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
        if (stay && t >= 120) { t = 120; timer.Stop(); }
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

// Eine Zeichnung. Kind: 1 Stift, 2 Ellipse, 3 Rechteck, 4 Pfeil, 5 Textmarker, 6 Verpixeln, 7 Nummer, 8 Text, 9 Weichzeichnen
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
    public string Text = "";
    public float Size;           // Schriftgroesse

    public void DropCache()
    {
        if (Cache != null) { Cache.Dispose(); Cache = null; }
    }

    // Kopie ohne Zwischenspeicher (das GIF entsteht in einem anderen Thread)
    public Shape Copy()
    {
        Shape s = (Shape)MemberwiseClone();
        s.Cache = null;
        s.Arr = null;
        s.Pts = new List<Point>(Pts);
        return s;
    }
}

// Malt Zeichnungen auf ein Bild: fuer die Maske, den kopierten Ausschnitt und die Einzelbilder eines GIF.
sealed class Ink : IDisposable
{
    public readonly Bitmap Frame;               // gehoert Ink
    readonly int W, H, f;
    readonly Font fontNum;
    readonly Bitmap mbmp;
    readonly Graphics mg;                       // nur zum Messen von Text

    public Ink(int w, int h, int f)
    {
        W = w;
        H = h;
        this.f = f;
        Frame = new Bitmap(w, h, PixelFormat.Format32bppRgb);
        fontNum = new Font("Segoe UI", f * 1.05f, FontStyle.Bold, GraphicsUnit.Pixel);
        mbmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        mg = Graphics.FromImage(mbmp);
        mg.TextRenderingHint = TextRenderingHint.AntiAlias;
    }

    public void Load(Recording rec, int i, byte[] buf)
    {
        rec.Read(i, buf);
        Ui.SetPixels(Frame, buf);
    }

    public float PenWidth { get { return Math.Max(3f, f / 4f); } }
    public float HlWidth { get { return f * 1.25f; } }

    public static Rectangle Norm(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    static Point[] Points(Shape s)
    {
        if (s.Arr == null || s.Arr.Length != s.Pts.Count) s.Arr = s.Pts.ToArray();
        return s.Arr;
    }

    public Rectangle ShapeBounds(Shape s)
    {
        if (s.Kind == 8)
        {
            SizeF z = TextSize(s);
            int tp = (int)Math.Ceiling(s.Size * 0.3f) + 2;
            return new Rectangle(s.Pts[0].X - tp, s.Pts[0].Y - tp, (int)Math.Ceiling(z.Width) + 2 * tp, (int)Math.Ceiling(z.Height) + 2 * tp);
        }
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
        else if (s.Kind == 6 || s.Kind == 9) pad = 2;
        else if (s.Kind == 5) pad = (int)HlWidth + 3;
        else if (s.Kind == 4) pad = (int)(PenWidth * 5) + 4;
        else pad = (int)PenWidth + 3;
        return Rectangle.FromLTRB(x1 - pad, y1 - pad, x2 + pad + 1, y2 + pad + 1);
    }

    int MosaicBlock { get { return Math.Max(10, f * 4 / 5); } }

    // Tatsaechlich verpixelte Flaeche (leer, solange das Rechteck zu klein ist)
    public Rectangle MosaicArea(Shape s)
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
        Ui.Scale(g, Frame, new Rectangle(0, 0, cw, ch), new Rectangle(q.X, q.Y, q.Width, q.Height), fast ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBilinear);
        return m;
    }

    // Nur wenige Farbstufen je Feld: feine Unterschiede verrieten sonst durch Ausprobieren, welcher Text darunter stand
    static void Coarse(Bitmap m)
    {
        byte[] a = new byte[m.Width * m.Height * 4];
        Ui.GetPixels(m, a);
        for (int i = 0; i < a.Length; i++) a[i] = (byte)Math.Min(255, (a[i] + 16) / 32 * 32);
        Ui.SetPixels(m, a);
    }

    // Verpixeln: aus jedem groben Feld n x n Kacheln. Ihr Muster ist erfunden (haengt nur an der Lage) und verraet nichts vom Bild.
    static Bitmap Tiles(Bitmap m, int n, int x0, int y0)
    {
        int w = m.Width * n, h = m.Height * n;
        Bitmap t = new Bitmap(w, h, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(t)) Ui.Scale(g, m, new Rectangle(0, 0, w, h), new Rectangle(0, 0, m.Width, m.Height), InterpolationMode.Bilinear);
        byte[] a = new byte[w * h * 4];
        Ui.GetPixels(t, a);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                uint k = unchecked((uint)(x + x0) * 374761393u + (uint)(y + y0) * 668265263u);
                k = unchecked((k ^ k >> 13) * 1274126177u);
                int i = (y * w + x) * 4, d = (int)((k ^ k >> 16) % 45) - 22;
                for (int c = 0; c < 3; c++) a[i + c] = (byte)Ui.Clamp(a[i + c] + d, 0, 255);
            }
        Ui.SetPixels(t, a);
        return t;
    }

    // Weichzeichnen: die gemittelten Kacheln untereinander verwischen (1-2-1 in beiden Richtungen);
    // vergroessert wird danach weich statt in Kaestchen. Das Bild darunter laesst sich daraus nicht zurueckrechnen.
    static void Soften(Bitmap m)
    {
        int w = m.Width, h = m.Height;
        byte[] a = new byte[w * h * 4], b = new byte[w * h * 4];
        Ui.GetPixels(m, a);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4, l = x > 0 ? i - 4 : i, r = x < w - 1 ? i + 4 : i;
                for (int c = 0; c < 3; c++) b[i + c] = (byte)((a[l + c] + 2 * a[i + c] + a[r + c] + 2) / 4);
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4, o = y > 0 ? i - w * 4 : i, u = y < h - 1 ? i + w * 4 : i;
                for (int c = 0; c < 3; c++) a[i + c] = (byte)((b[o + c] + 2 * b[i + c] + b[u + c] + 2) / 4);
            }
        Ui.SetPixels(m, a);
    }

    // Verpixeln und Weichzeichnen
    void DrawMosaic(Graphics g, Shape s, bool fast)
    {
        Rectangle r = MosaicArea(s);
        if (r.IsEmpty) return;
        // Die Kacheln haengen an einem festen Raster des Bildes, nicht an der Ecke des Rechtecks:
        // beim Ziehen bleiben sie stehen, und der Zwischenspeicher gilt, bis eine neue Kachelreihe dazukommt.
        // Gemittelt wird ueber grobe Felder: mit Feldern so klein wie ein Buchstabe liesse sich kurzer Text erraten.
        int block = MosaicBlock * (s.Kind == 9 ? 2 : 4);
        Rectangle q = Rectangle.FromLTRB(r.X / block * block, r.Y / block * block,
            (r.Right + block - 1) / block * block, (r.Bottom + block - 1) / block * block);
        if (s.Cache == null || s.CacheRect != q || s.CacheFast != fast)
        {
            s.DropCache();
            s.Cache = MakeMosaic(q, block, fast);
            Coarse(s.Cache);
            if (s.Kind == 9) Soften(s.Cache);
            else using (Bitmap m = s.Cache) s.Cache = Tiles(m, 4, q.X / MosaicBlock, q.Y / MosaicBlock);
            s.CacheRect = q;
            s.CacheFast = fast;
        }
        GraphicsState st = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        g.SmoothingMode = SmoothingMode.None;
        // Der gespiegelte Rand in Scale ist hier wichtig: sonst schiene beim weichen Vergroessern das Original durch
        Ui.Scale(g, s.Cache, q, new Rectangle(0, 0, s.Cache.Width, s.Cache.Height), s.Kind == 9 ? InterpolationMode.Bilinear : InterpolationMode.NearestNeighbor);
        g.Restore(st);
    }

    void DrawNumber(Graphics g, Shape s)
    {
        if (s.Pts.Count < 1) return;
        Point c = s.Pts[0];
        float rad = f * 0.95f;
        RectangleF r = new RectangleF(c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
        Color tc = Light(s.Color) ? Color.Black : Color.White;
        Ui.Dot(g, s.Color, r.X, r.Y, 2 * rad);
        Ui.Ring(g, Color.FromArgb(200, tc), Math.Max(1.5f, f / 9f), r.X, r.Y, 2 * rad);
        Ui.StrC(g, s.Num.ToString(), fontNum, tc, r);
    }

    // ---- Text ----
    static Font TextFont(float size) { return new Font("Segoe UI Semibold", size, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static float LineH(float size) { return size * 1.3f; }

    SizeF TextSize(Shape s)
    {
        float w = 0;
        string[] lines = s.Text.Split('\n');
        using (Font ft = TextFont(s.Size))
            foreach (string l in lines) w = Math.Max(w, Ui.TextW(mg, l, ft));
        return new SizeF(w, lines.Length * LineH(s.Size));
    }

    // Schrift mit duennem Rand in Gegenfarbe, damit sie auf jedem Untergrund lesbar bleibt
    void DrawText(Graphics g, Shape s)
    {
        if (s.Text.Length == 0) return;
        float lh = LineH(s.Size), y = s.Pts[0].Y;
        using (Font ft = TextFont(s.Size))
        using (GraphicsPath p = new GraphicsPath())
        {
            foreach (string l in s.Text.Split('\n'))
            {
                if (l.Length > 0) p.AddString(l, ft.FontFamily, (int)ft.Style, s.Size, new RectangleF(s.Pts[0].X, y, 20000, lh), Ui.Tight);
                y += lh;
            }
            using (Pen edge = new Pen(Color.FromArgb(170, Light(s.Color) ? Color.Black : Color.White), Math.Max(2f, s.Size / 8f)))
            {
                edge.LineJoin = LineJoin.Round;
                g.DrawPath(edge, p);
            }
            using (SolidBrush b = new SolidBrush(s.Color)) g.FillPath(b, p);
        }
    }

    // Schreibmarke: Lage im Text s vor dem Zeichen at
    public RectangleF CaretRect(Shape s, int at)
    {
        string before = s.Text.Substring(0, at);
        int nl = before.LastIndexOf('\n'), line = 0;
        foreach (char c in before) if (c == '\n') line++;
        float lh = LineH(s.Size), x;
        using (Font ft = TextFont(s.Size)) x = Ui.TextW(mg, before.Substring(nl + 1), ft);
        return new RectangleF(s.Pts[0].X + x, s.Pts[0].Y + line * lh + lh * 0.1f, Math.Max(2f, s.Size / 12f), lh * 0.8f);
    }

    static bool Light(Color c) { return c.R * 3 + c.G * 6 + c.B > 1500; }

    // fast: nur die schnelle Vorschau waehrend des Ziehens
    void DrawShape(Graphics g, Shape s, bool fast)
    {
        if (s.Kind == 8) { DrawText(g, s); return; }
        if (s.Kind == 7) { DrawNumber(g, s); return; }
        if (s.Pts.Count < 2) return;
        Point a = s.Pts[0], b = s.Pts[s.Pts.Count - 1];
        Rectangle r = Norm(a, b);
        if (s.Kind == 6 || s.Kind == 9) { DrawMosaic(g, s, fast); return; }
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

    // clip: nur Formen zeichnen, die diese Flaeche beruehren; live: Form, die gerade gezogen wird
    public void DrawShapes(Graphics g, Rectangle clip, List<Shape> shapes, Shape live)
    {
        if (shapes.Count == 0 && live == null) return;
        SmoothingMode sm = g.SmoothingMode;
        TextRenderingHint th = g.TextRenderingHint;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        foreach (Shape s in shapes) if (s.B.IntersectsWith(clip)) DrawShape(g, s, false);
        if (live != null) DrawShape(g, live, true);
        g.SmoothingMode = sm;
        g.TextRenderingHint = th;
    }

    // Ausschnitt samt Zeichnungen
    public Bitmap Crop(Rectangle r, List<Shape> shapes, Shape live)
    {
        r.Intersect(new Rectangle(0, 0, W, H));
        if (r.Width < 1 || r.Height < 1) r = new Rectangle(0, 0, W, H);
        Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Frame, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.InterpolationMode = InterpolationMode.Default;
            g.TranslateTransform(-r.X, -r.Y);
            DrawShapes(g, r, shapes, live);
        }
        return b;
    }

    public void Dispose()
    {
        Frame.Dispose();
        fontNum.Dispose();
        mg.Dispose();
        mbmp.Dispose();
    }
}

// GIF aus den aufgenommenen Bildern. Laeuft nur auf Knopfdruck, in einem eigenen Thread mit niedriger Prioritaet.
// Damit es in Chats hochladbar bleibt: laengere Seite hoechstens 960 Pixel, hoechstens 100 Bilder, und wenn das
// Ergebnis trotzdem ueber 9 MB liegt, noch einmal kleiner. Jedes Bild speichert nur, was sich geaendert hat.
static class Gif
{
    const int MaxSide = 960, MaxFrames = 100, Tries = 5;
    const long MaxBytes = 19L * 1000 * 1000;     // Gratis-Limit von Discord: 20 MB
    public static Control Sync;                 // fuer die Rueckmeldung auf dem UI-Thread

    public static Recording Busy;               // Aufnahme, aus der gerade ein GIF entsteht

    // Die Maske darf waehrenddessen offen bleiben oder zugehen. shapes muessen Kopien sein.
    public static void Start(Recording rec, int from, int to, Rectangle crop, List<Shape> shapes, int f, Rectangle screen)
    {
        string path = History.NewPath(".gif");
        Thread t = new Thread((ThreadStart)delegate
        {
            string err = null;
            double mb = 0;
            try
            {
                byte[] data = Make(rec, from, to, crop, shapes, f);
                File.WriteAllBytes(path, data);
                mb = data.Length / 1048576.0;
                History.Prune();
            }
            catch (Exception ex) { err = ex.Message; }
            finally
            {
                foreach (Shape s in shapes) s.DropCache();
                rec.Dispose();
            }
            try { Sync.BeginInvoke((MethodInvoker)delegate { Done(rec, path, mb, err, screen); }); } catch { }
        });
        t.IsBackground = true;
        t.Priority = ThreadPriority.BelowNormal;
        rec.Share();
        try { t.Start(); }
        catch { rec.Dispose(); throw; }
        Busy = rec;
    }

    static void Done(Recording rec, string path, double mb, string err, Rectangle screen)
    {
        if (Busy == rec) Busy = null;
        if (History.Changed != null) History.Changed();
        if (err == null)
        {
            try { ToClipboard(path); }
            catch (Exception ex) { err = ex.Message; }
        }
        if (err == null) Overlay.Say(screen, L.GifCopied(Math.Max(0.1, mb)));
        else Overlay.Warn(L.GifFailed(err));
        App.Trim();
    }

    // Als Datei: so fuegen Chats das GIF samt Bewegung ein
    public static void ToClipboard(string path)
    {
        List<string> files = new List<string>();
        files.Add(path);
        Clip.SetFiles(files);
    }

    static byte[] Make(Recording rec, int from, int to, Rectangle crop, List<Shape> shapes, int f)
    {
        double side = Math.Min(MaxSide, Math.Max(crop.Width, crop.Height));
        int cap = MaxFrames;
        using (Ink ink = new Ink(rec.Bounds.Width, rec.Bounds.Height, f))
        {
            byte[] buf = new byte[rec.FrameBytes];
            for (int i = 1; ; i++)
            {
                byte[] data = Encode(rec, from, to, crop, shapes, ink, buf, side, cap, i < Tries ? MaxBytes : long.MaxValue);
                if (data != null) return data;
                side *= 0.7;
                cap = cap * 3 / 4;
            }
        }
    }

    // Liefert null, sobald die Datei groesser als limit wird
    static byte[] Encode(Recording rec, int from, int to, Rectangle crop, List<Shape> shapes, Ink ink, byte[] buf, double side, int cap, long limit)
    {
        double sc = Math.Min(1.0, side / Math.Max(crop.Width, crop.Height));
        int w = Math.Max(1, (int)Math.Round(crop.Width * sc)), h = Math.Max(1, (int)Math.Round(crop.Height * sc));
        int total = to - from + 1, n = Math.Min(total, cap);
        int[] cur = new int[w * h], prev = new int[w * h];
        List<long> delayPos = new List<long>();
        List<double> start = new List<double>();
        Quant q = new Quant();
        MemoryStream ms = new MemoryStream();

        ms.Write(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, 0, 6);       // GIF89a
        Word(ms, w); Word(ms, h);
        ms.WriteByte(0x70); ms.WriteByte(0); ms.WriteByte(0);                    // keine gemeinsame Farbtabelle
        ms.Write(new byte[] { 0x21, 0xFF, 11, 0x4E, 0x45, 0x54, 0x53, 0x43, 0x41, 0x50, 0x45, 0x32, 0x2E, 0x30, 3, 1, 0, 0, 0 }, 0, 19);   // NETSCAPE2.0: endlos

        using (Bitmap small = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        using (Graphics g = Graphics.FromImage(small))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            for (int k = 0; k < n; k++)
            {
                int i = from + (n > 1 ? (int)((long)k * (total - 1) / (n - 1)) : 0);
                ink.Load(rec, i, buf);
                foreach (Shape s in shapes) s.DropCache();       // Mosaik haengt vom Bild ab
                using (Bitmap full = ink.Crop(crop, shapes, null))
                    Ui.Scale(g, full, new Rectangle(0, 0, w, h), new Rectangle(0, 0, full.Width, full.Height), sc < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor);
                BitmapData d = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, cur, 0, cur.Length);
                small.UnlockBits(d);
                for (int p = 0; p < cur.Length; p++) cur[p] &= 0xFFFFFF;

                // geaenderte Flaeche; nichts geaendert: das vorige Bild steht einfach laenger
                Rectangle r = start.Count == 0 ? new Rectangle(0, 0, w, h) : Changed(cur, prev, w, h);
                if (r.IsEmpty) continue;
                start.Add(rec.Times[i]);
                int bits = q.Run(cur, start.Count == 1 ? null : prev, w, r);

                ms.WriteByte(0x21); ms.WriteByte(0xF9); ms.WriteByte(4);
                ms.WriteByte((byte)(4 | (q.Clear >= 0 ? 1 : 0)));                // stehen lassen; unveraenderte Punkte durchsichtig
                delayPos.Add(ms.Position);
                Word(ms, 0);
                ms.WriteByte((byte)Math.Max(0, q.Clear));
                ms.WriteByte(0);
                ms.WriteByte(0x2C);
                Word(ms, r.X); Word(ms, r.Y); Word(ms, r.Width); Word(ms, r.Height);
                ms.WriteByte((byte)(0x80 | (bits - 1)));
                ms.Write(q.Pal, 0, 3 << bits);
                Lzw(ms, q.Idx, r.Width * r.Height, Math.Max(2, bits));
                if (ms.Length > limit) return null;
                int[] t = prev; prev = cur; cur = t;
            }
        }
        ms.WriteByte(0x3B);

        // Anzeigedauern aus den echten Zeitpunkten; das letzte Bild bleibt eine Sekunde stehen
        byte[] data = ms.ToArray();
        for (int k = 0; k < start.Count; k++)
        {
            int cs = k + 1 < start.Count ? (int)Math.Round(start[k + 1] * 100) - (int)Math.Round(start[k] * 100) : 100;
            cs = Ui.Clamp(cs, 2, 65535);
            data[delayPos[k]] = (byte)cs;
            data[delayPos[k] + 1] = (byte)(cs >> 8);
        }
        return data;
    }

    static void Word(Stream s, int v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }

    static Rectangle Changed(int[] a, int[] b, int w, int h)
    {
        int x1 = w, x2 = -1, y1 = -1, y2 = -1;
        for (int y = 0; y < h; y++)
        {
            int o = y * w, l = 0, r = w - 1;
            while (l < w && a[o + l] == b[o + l]) l++;
            if (l == w) continue;
            while (a[o + r] == b[o + r]) r--;
            if (y1 < 0) y1 = y;
            y2 = y;
            if (l < x1) x1 = l;
            if (r > x2) x2 = r;
        }
        return y1 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x1, y1, x2 + 1, y2 + 1);
    }

    // LZW-Packer des GIF-Formats
    static void Lzw(Stream s, byte[] idx, int n, int min)
    {
        s.WriteByte((byte)min);
        byte[] block = new byte[256];
        int blockN = 0, acc = 0, accN = 0;
        int clear = 1 << min, size = min + 1, next = clear + 2;
        int[] keys = new int[8192];                 // offene Hashtabelle: (Vorgaenger, Farbe) + 1 -> Code
        ushort[] vals = new ushort[8192];
        Action<int> emit = delegate(int code)
        {
            acc |= code << accN;
            accN += size;
            while (accN >= 8)
            {
                block[++blockN] = (byte)acc;
                acc >>= 8;
                accN -= 8;
                if (blockN == 255) { block[0] = 255; s.Write(block, 0, 256); blockN = 0; }
            }
        };
        emit(clear);
        int pre = idx[0];
        for (int i = 1; i < n; i++)
        {
            int c = idx[i], key = ((pre << 8) | c) + 1;
            int slot = (int)(((uint)key * 2654435761u) >> 19);
            while (keys[slot] != 0 && keys[slot] != key) slot = (slot + 1) & 8191;
            if (keys[slot] == key) { pre = vals[slot]; continue; }
            emit(pre);
            if (next < 4096)
            {
                keys[slot] = key;
                vals[slot] = (ushort)next;
                if (next == 1 << size) size++;      // der Leser ist einen Eintrag zurueck und wechselt genau hier
                next++;
            }
            else
            {
                emit(clear);
                Array.Clear(keys, 0, keys.Length);
                size = min + 1;
                next = clear + 2;
            }
            pre = c;
        }
        emit(pre);
        if (next == 1 << size && size < 12) size++;
        emit(clear + 1);
        if (accN > 0) block[++blockN] = (byte)acc;
        if (blockN > 0) { block[0] = (byte)blockN; s.Write(block, 0, blockN + 1); }
        s.WriteByte(0);
    }

    // Sucht bis zu 255 Farben fuer die geaenderten Punkte (Median-Cut) und ordnet sie zu.
    sealed class Quant
    {
        const int Bins = 1 << 18;                   // 6 Bit je Farbe
        readonly int[] cnt = new int[Bins], sr = new int[Bins], sg = new int[Bins], sb = new int[Bins];
        readonly byte[] map = new byte[Bins];
        int[] used = new int[4096], sortKey = new int[4096];
        public byte[] Idx = new byte[0];
        public readonly byte[] Pal = new byte[768];
        public int Clear;                           // Nummer der durchsichtigen Farbe, -1: keine

        static int Bin(int c) { return ((c >> 6) & 0x3F000) | ((c >> 4) & 0xFC0) | ((c >> 2) & 0x3F); }
        static int Part(int bin, int ch) { return (bin >> (ch * 6)) & 63; }

        // liefert die Bits der Farbtabelle
        public int Run(int[] cur, int[] prev, int w, Rectangle r)
        {
            int n = 0, o = 0;
            bool same = false;
            if (Idx.Length < r.Width * r.Height) Idx = new byte[r.Width * r.Height];
            for (int y = r.Top; y < r.Bottom; y++)
                for (int p = y * w + r.Left, e = p + r.Width; p < e; p++)
                {
                    int c = cur[p];
                    if (prev != null && prev[p] == c) { same = true; continue; }
                    int b = Bin(c);
                    if (cnt[b]++ == 0)
                    {
                        if (n == used.Length) { Array.Resize(ref used, n * 2); Array.Resize(ref sortKey, n * 2); }
                        used[n++] = b;
                    }
                    sr[b] += (c >> 16) & 255; sg[b] += (c >> 8) & 255; sb[b] += c & 255;
                }

            int colors = Cut(n);
            Clear = same ? colors : -1;
            int all = colors + (same ? 1 : 0), bits = 1;
            while (1 << bits < all) bits++;

            for (int y = r.Top; y < r.Bottom; y++)
                for (int p = y * w + r.Left, e = p + r.Width; p < e; p++, o++)
                    Idx[o] = prev != null && prev[p] == cur[p] ? (byte)Clear : map[Bin(cur[p])];
            for (int i = 0; i < n; i++) { int b = used[i]; cnt[b] = 0; sr[b] = 0; sg[b] = 0; sb[b] = 0; }
            return bits;
        }

        int Cut(int n)
        {
            int[] from = new int[255], len = new int[255], ch = new int[255];
            double[] score = new double[255];
            int boxes = 1;
            len[0] = n;
            Rate(0, from, len, ch, score);
            while (boxes < 255)
            {
                int best = -1;
                for (int i = 0; i < boxes; i++) if (score[i] > 0 && (best < 0 || score[i] > score[best])) best = i;
                if (best < 0) break;                // jede Farbe hat schon ihren Platz
                int a = from[best], m = len[best];
                long sum = 0, half = 0;
                for (int i = a; i < a + m; i++) { sortKey[i] = Part(used[i], ch[best]); sum += cnt[used[i]]; }
                Array.Sort(sortKey, used, a, m);
                int cut = 1;
                half = cnt[used[a]];
                while (cut < m - 1 && half + cnt[used[a + cut]] <= sum / 2) half += cnt[used[a + cut++]];
                len[best] = cut;
                from[boxes] = a + cut;
                len[boxes] = m - cut;
                Rate(best, from, len, ch, score);
                Rate(boxes, from, len, ch, score);
                boxes++;
            }
            Array.Clear(Pal, 0, Pal.Length);
            for (int k = 0; k < boxes; k++)
            {
                long c = 0, R = 0, G = 0, B = 0;
                for (int i = from[k]; i < from[k] + len[k]; i++)
                {
                    int b = used[i];
                    c += cnt[b]; R += sr[b]; G += sg[b]; B += sb[b];
                    map[b] = (byte)k;
                }
                if (c == 0) continue;
                Pal[k * 3] = (byte)((R + c / 2) / c); Pal[k * 3 + 1] = (byte)((G + c / 2) / c); Pal[k * 3 + 2] = (byte)((B + c / 2) / c);
            }
            return boxes;
        }

        // Wie dringend muss ein Farbkasten geteilt werden, und entlang welcher Farbe
        void Rate(int k, int[] from, int[] len, int[] ch, double[] score)
        {
            score[k] = 0;
            if (len[k] < 2) return;
            long c = 0;
            int range = -1;
            int[] lo = new int[] { 63, 63, 63 }, hi = new int[3];
            for (int i = from[k]; i < from[k] + len[k]; i++)
            {
                c += cnt[used[i]];
                for (int q = 0; q < 3; q++)
                {
                    int v = Part(used[i], q);
                    if (v < lo[q]) lo[q] = v;
                    if (v > hi[q]) hi[q] = v;
                }
            }
            for (int q = 0; q < 3; q++) if (hi[q] - lo[q] > range) { range = hi[q] - lo[q]; ch[k] = q; }
            score[k] = range * Math.Sqrt(c);
        }
    }
}

// Zwischenablage: ersetzen oder ergaenzen. Gelesen wird sie nur beim Oeffnen der Maske und beim Ausloesen, nie laufend.
static class Clip
{
    class Item { public string Text, File; }    // eins von beiden

    static List<Item> mine;                     // was Snipshot zuletzt hineingelegt hat, in dieser Reihenfolge
    static uint mineSeq;                        // gilt nur, solange niemand sonst etwas kopiert hat

    // Dateien, die Snipshot zuletzt hineingelegt hat
    public static List<string> Held()
    {
        List<string> files = new List<string>();
        List<Item> now = mine;
        if (now != null) foreach (Item i in now) if (i.File != null) files.Add(i.File);
        return files;
    }

    static bool Mine()
    {
        if (mine == null || mineSeq == 0 || mineSeq != Native.GetClipboardSequenceNumber()) return false;
        foreach (Item i in mine) if (i.File != null && !File.Exists(i.File)) return false;
        return true;
    }

    public static bool IsImage(string path)
    {
        return Array.IndexOf(new string[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" }, Path.GetExtension(path).ToLowerInvariant()) >= 0 && File.Exists(path);
    }

    // Laesst sich der Inhalt eines anderen Programms ohne Verlust ergaenzen? Nur Text, Bilder und Bilddateien.
    static bool Usable(IDataObject d)
    {
        string[] files = d.GetDataPresent(DataFormats.FileDrop) ? d.GetData(DataFormats.FileDrop) as string[] : null;
        if (files != null) return files.Length > 0 && Array.TrueForAll(files, IsImage);
        return d.GetDataPresent(DataFormats.UnicodeText) || d.GetDataPresent(DataFormats.Bitmap);
    }

    // Liegt etwas drin, zu dem man etwas hinzufuegen kann?
    public static bool CanAdd()
    {
        try
        {
            if (Mine()) return true;
            IDataObject d = Clipboard.GetDataObject();
            return d != null && Usable(d);
        }
        catch { return false; }
    }

    // Aktueller Inhalt; null: etwas, das beim Ergaenzen verloren ginge
    static List<Item> Current()
    {
        if (Mine()) return new List<Item>(mine);
        List<Item> all = new List<Item>();
        IDataObject d = Clipboard.GetDataObject();
        if (d == null || d.GetFormats().Length == 0) return all;
        if (!Usable(d)) return null;
        if (d.GetDataPresent(DataFormats.UnicodeText))
        {
            string t = d.GetData(DataFormats.UnicodeText) as string;
            if (t == null) return null;
            all.Add(new Item { Text = t });
        }
        if (d.GetDataPresent(DataFormats.FileDrop))
            foreach (string p in (string[])d.GetData(DataFormats.FileDrop)) all.Add(new Item { File = p });
        else if (d.GetDataPresent(DataFormats.Bitmap))
            using (Bitmap b = d.GetData(DataFormats.Bitmap) as Bitmap)
            {
                if (b == null) return null;
                string p = History.NewPath();
                History.Save(b, p);
                all.Add(new Item { File = p });
            }
        return all;
    }

    // Ein Bild ersetzt den Inhalt. path: seine Datei, falls spaeter etwas dazukommt (darf noch im Hintergrund entstehen)
    public static void SetImage(Image img, string path)
    {
        DataObject d = new DataObject();
        d.SetImage(img);
        List<Item> all = null;
        if (path != null) { all = new List<Item>(); all.Add(new Item { File = path }); }
        Put(d, all);
    }

    public static void SetText(string text) { Fill(new List<Item>(), null, text); }
    public static void SetFiles(List<string> files) { Fill(new List<Item>(), files, null); }

    // Eintraege aus dem Verlauf, Texte als Text und in der gegebenen Reihenfolge; zwischen zwei Texten eine Leerzeile
    public static string FromHistory(List<string> paths, bool add)
    {
        History.WaitPending(10000);
        List<Item> all = add ? Current() : new List<Item>();
        if (all == null) return null;
        Item last = null;
        foreach (string p in paths)
        {
            string path = p;
            if (!History.IsText(p))
            {
                last = null;
                if (!all.Exists(delegate(Item i) { return i.File == path; })) all.Add(new Item { File = p });
            }
            else if (last != null) last.Text += "\r\n\r\n" + File.ReadAllText(p);
            else all.Add(last = new Item { Text = File.ReadAllText(p) });
        }
        return Fill(all, null, null);
    }

    // Ergaenzt den Inhalt und sagt, was jetzt drin ist; null: nicht moeglich, dann bleibt alles, wie es war
    public static string Add(List<string> files, string text)
    {
        History.WaitPending(10000);             // die Bilder muessen als Dateien fertig sein
        List<Item> all = Current();
        return all == null ? null : Fill(all, files, text);
    }

    static string Fill(List<Item> all, List<string> files, string text)
    {
        if (files != null)
            foreach (string p in files) if (!all.Exists(delegate(Item i) { return i.File == p; })) all.Add(new Item { File = p });
        if (text != null) all.Add(new Item { Text = text });

        List<string> texts = new List<string>();
        System.Collections.Specialized.StringCollection images = new System.Collections.Specialized.StringCollection();
        foreach (Item i in all) if (i.Text != null) texts.Add(i.Text); else images.Add(i.File);
        DataObject d = new DataObject();
        Image one = null;
        try
        {
            if (texts.Count > 0) d.SetData(DataFormats.UnicodeText, string.Join("\r\n", texts.ToArray()));
            if (images.Count == 1 && Path.GetExtension(images[0]).ToLowerInvariant() != ".gif") d.SetImage(one = Image.FromFile(images[0]));
            else if (images.Count > 0) d.SetFileDropList(images);         // Chats fuegen alle ein; ein GIF behaelt seine Bewegung
            if (texts.Count > 0 && images.Count > 0)
            {
                // Beides in der Reihenfolge des Hinzufuegens, fuer Programme mit formatiertem Text
                d.SetData(DataFormats.Html, new MemoryStream(Html(all)));
                d.SetData(DataFormats.Rtf, Rtf(all));
            }
            Put(d, all);
        }
        finally { if (one != null) one.Dispose(); }
        return L.ClipNow(images.Count, texts.Count > 0);
    }

    static void Put(DataObject d, List<Item> all)
    {
        mine = null;
        Clipboard.SetDataObject(d, true, 4, 30);
        mine = all;
        mineSeq = Native.GetClipboardSequenceNumber();
    }

    // HTML mit eingebetteten Bildern; der Kopf nennt die Stellen in Bytes
    static byte[] Html(List<Item> all)
    {
        const string Head = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string Open = "<html><body><!--StartFragment-->", End = "<!--EndFragment--></body></html>";
        StringBuilder sb = new StringBuilder();
        foreach (Item i in all)
        {
            if (i.Text != null) sb.Append("<p>").Append(System.Net.WebUtility.HtmlEncode(i.Text).Replace("\r\n", "<br>").Replace("\n", "<br>")).Append("</p>");
            else if (Path.GetExtension(i.File).ToLowerInvariant() == ".gif") sb.Append("<p><img src=\"data:image/gif;base64,").Append(Convert.ToBase64String(File.ReadAllBytes(i.File))).Append("\"></p>");
            else using (Image img = Image.FromFile(i.File)) sb.Append("<p><img src=\"data:image/png;base64,").Append(Convert.ToBase64String(Png(img))).Append("\"></p>");
        }
        string body = sb.ToString();
        int start = string.Format(Head, 0, 0, 0, 0).Length, from = start + Open.Length, to = from + Encoding.UTF8.GetByteCount(body);
        return Encoding.UTF8.GetBytes(string.Format(Head, start, to + End.Length, from, to) + Open + body + End);
    }

    // Dasselbe als RTF fuer Textprogramme, die in HTML eingebettete Bilder nicht annehmen
    static string Rtf(List<Item> all)
    {
        StringBuilder sb = new StringBuilder("{\\rtf1\\ansi\\uc1 ");
        foreach (Item i in all)
        {
            if (i.Text != null)
                foreach (char c in i.Text)
                {
                    if (c == '\n') sb.Append("\\line ");
                    else if (c == '\\' || c == '{' || c == '}') sb.Append('\\').Append(c);
                    else if (c > 126) sb.Append("\\u").Append((short)c).Append('?');
                    else if (c != '\r') sb.Append(c);
                }
            else using (Image img = Image.FromFile(i.File))
            {
                int w = Math.Min(img.Width * 15, 9000), h = (int)((long)w * img.Height / img.Width);      // Twips, hoechstens Seitenbreite
                sb.Append("{\\pict\\pngblip\\picw").Append(img.Width).Append("\\pich").Append(img.Height).Append("\\picwgoal").Append(w).Append("\\pichgoal").Append(Math.Max(1, h)).Append(' ');
                foreach (byte b in Png(img)) sb.Append("0123456789abcdef"[b >> 4]).Append("0123456789abcdef"[b & 15]);
                sb.Append('}');
            }
            sb.Append("\\par ");
        }
        return sb.Append('}').ToString();
    }

    static byte[] Png(Image img)
    {
        using (MemoryStream m = new MemoryStream()) { img.Save(m, ImageFormat.Png); return m.ToArray(); }
    }
}

// Texterkennung von Windows (Windows.Media.Ocr): laeuft auf dem PC, ohne Netz. Windows laedt sie erst beim ersten Aufruf.
static class Ocr
{
    // Zeilen von oben nach unten; null: keine Erkennungssprache installiert
    public static List<string> Read(Bitmap b)
    {
        Windows.Media.Ocr.OcrEngine engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null)
            foreach (Windows.Globalization.Language l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages)
            {
                engine = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(l);
                if (engine != null) break;
            }
        if (engine == null) return null;

        // Kleine Schrift wird doppelt so gross besser gelesen; ein Rand hilft bei knapp gezogenen Bereichen
        const int Pad = 20;
        double most = Windows.Media.Ocr.OcrEngine.MaxImageDimension - 2 * Pad;
        double k = Math.Max(1.0, Math.Min(2.0, Math.Sqrt(8e6 / b.Width / b.Height)));      // grosse Bereiche weniger: spart Speicher
        k = Math.Min(k, most / Math.Max(b.Width, b.Height));
        int w = Math.Max(1, (int)(b.Width * k)), h = Math.Max(1, (int)(b.Height * k));
        byte[] px;
        using (Bitmap big = new Bitmap(w + 2 * Pad, h + 2 * Pad, PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(big))
            {
                g.Clear(b.GetPixel(0, 0));
                Ui.Scale(g, b, new Rectangle(Pad, Pad, w, h), new Rectangle(0, 0, b.Width, b.Height), InterpolationMode.HighQualityBicubic);
            }
            px = new byte[big.Width * big.Height * 4];
            Ui.GetPixels(big, px);
        }
        List<string> lines = new List<string>();
        using (Windows.Graphics.Imaging.SoftwareBitmap sb = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(
            Windows.Security.Cryptography.CryptographicBuffer.CreateFromByteArray(px), Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
            w + 2 * Pad, h + 2 * Pad, Windows.Graphics.Imaging.BitmapAlphaMode.Ignore))
        {
            Windows.Foundation.IAsyncOperation<Windows.Media.Ocr.OcrResult> op = engine.RecognizeAsync(sb);
            while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(10);
            if (op.Status == Windows.Foundation.AsyncStatus.Error) throw op.ErrorCode;
            foreach (Windows.Media.Ocr.OcrLine l in op.GetResults().Lines) lines.Add(l.Text);
        }
        return lines;
    }
}

sealed class Overlay : Form
{
    const int Sh = 4;            // Rand um die Paneele fuer den Schatten
    // Reihenfolge wie im Ablauf: auswaehlen, markieren, ausgeben. Kopieren steht immer am Ende der Aktionen.
    const int BtnCount = 24;
    const int BTool = 3, BColor = 12, BUndo = 13, BRedo = 14, BOcr = 15, BGif = 16, BPin = 17, BSave = 18, BAdd = 19, BShare = 20, BCopy = 21, BAfter = 22, BClose = 23;
    const int BSwatch = BtnCount;               // ab hier die Felder der aufgeklappten Farben
    static readonly int[] ToolOf = new int[] { 4, 3, 2, 1, 5, 8, 7, 6, 9 };      // Werkzeug je Knopf ab BTool
    const int MinSel = 8;
    const byte FadeFrom = 40;

    // Werkzeuge: 0 Auswahl, 1 Stift, 2 Ellipse, 3 Rechteck, 4 Pfeil, 5 Textmarker, 6 Verpixeln, 7 Nummer, 8 Text, 9 Weichzeichnen
    // Namen und Tasten der Knoepfe in der aktuellen Sprache (InitTexts; die Buchstaben und Ziffern sind ueberall gleich)
    string[] BtnName;
    string[][] BtnKeys;
    static readonly Color[] Palette = new Color[] {
        Color.FromArgb(255, 50, 50), Color.FromArgb(255, 214, 0), Color.FromArgb(60, 220, 90),
        Color.FromArgb(60, 150, 255), Color.White, Color.Black };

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
    readonly Ink ink;
    readonly Bitmap frame;                      // gehoert ink
    readonly Rectangle still;                   // geoeffnetes Bild: seine Lage; leer bei einer Aufnahme
    readonly Rectangle lim;                     // so weit darf die Auswahl reichen
    readonly byte[] buf;
    readonly int W, H, f, u, capH;
    Font font, fontCap;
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
    int drag;                                   // 0 nichts, 1 neuer Bereich, 2 verschieben, 3 Griff, 4 Zeitleiste, 5 Form, 6 Knopf, 7 Text verschieben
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
    Shape txt;                                  // Text, der gerade geschrieben wird (noch nicht in shapes)
    int caret;
    Point txtStart;
    static float textScale = 1.6f;              // Schriftgroesse im Verhaeltnis zu f; bleibt fuer die naechste Maske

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
    Color toastDot;
    bool palOpen;                               // Farben aufgeklappt
    bool reading;                               // Texterkennung laeuft
    bool canAdd;                                // Zwischenablage laesst sich ergaenzen
    MarkKey lastKey;                            // zuletzt kopierter Ausschnitt und seine Datei
    string lastFile;
    static Overlay shown;
    Rectangle toastRect;

    // Mausrad-Klick: gemerkte Stellen (landen im Verlauf), Maske bleibt offen
    readonly List<string> marked = new List<string>();
    readonly List<int> markedIdx = new List<int>();
    readonly List<MarkKey> markKeys = new List<MarkKey>();

    public Rectangle Area { get { return rec.Bounds; } }      // der aufgenommene Monitor
    public bool Busy { get { return busy; } }                 // eine Meldung ist offen: Tasten gehoeren ihr

    public bool Typing { get { return txt != null; } }        // Tasten gehen als Text an die Maske
    public bool CanPeek { get { return still.IsEmpty; } }

    public Overlay(Recording rec, WinInfo[] wins, Rectangle still)
    {
        this.rec = rec;
        this.still = still;
        W = rec.Bounds.Width;
        H = rec.Bounds.Height;
        f = Math.Max(13, Math.Min(W, H) / 85);      // kurze Seite: auch hochkant bleibt alles gleich gross
        u = f / 2;
        capH = (int)(f * 1.5f);
        baseCount = rec.Count;
        winLists.Add(wins != null ? wins : new WinInfo[0]);
        lim = still.IsEmpty ? new Rectangle(0, 0, W, H) : still;
        mode = Cfg.Mode == 1 && still.IsEmpty ? 1 : 0;
        if (!still.IsEmpty) { sel = still; hasSel = true; }
        colorIdx = Ui.Clamp(Cfg.Color, 0, Palette.Length - 1);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        Bounds = rec.Bounds;

        font = Ui.Regular(f);
        fontCap = Ui.Strong(f * 0.85f);
        mbmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        mg = Graphics.FromImage(mbmp);
        mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        ink = new Ink(W, H, f);
        frame = ink.Frame;
        buf = new byte[rec.FrameBytes];

        InitToolbar();
        InitTexts();
        InitHints();
        LayoutPanel();

        fadeTimer.Interval = 15;
        fadeTimer.Tick += delegate { FadeTick(); };
        tipTimer.Interval = 250;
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

    // Meldung in der offenen Maske, sonst als kleines Fenster
    public static void Say(Rectangle screen, string text)
    {
        if (shown == null || shown.peekHidden) { Toast.Popup(screen, text); return; }
        shown.CheckClip();
        shown.ShowToast(text);
    }

    public static void Warn(string text)
    {
        if (shown == null || shown.peekHidden) MessageBox.Show(text, "Snipshot"); else shown.Fail(text);
    }

    void CheckClip()
    {
        bool can = Clip.CanAdd();
        if (can == canAdd) return;
        canAdd = can;
        ToolbarChanged();
    }

    // Nach jeder Aktion: Maske zu (Haken gesetzt) oder offen lassen; die Bestaetigung kommt so oder so
    void Finish(string text, bool done)
    {
        if (!Cfg.CloseAfter)
        {
            CheckClip();
            if (tool != 0) SetTool(0);                          // gleich der naechste Bereich
            if (text != null) ShowToast(text, done ? Ui.Green : Ui.Accent);
            return;
        }
        Rectangle screen = rec.Bounds;
        Close();
        if (text != null) Toast.Popup(screen, text, done);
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
        shown = this;
        Bounds = rec.Bounds;
        Activate();
        Native.SetForegroundWindow(Handle);
        Track(MousePt());
        CheckClip();                                         // liegt etwas Ergaenzbares drin?
        Update();
        StartFade();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        shown = null;
        fadeTimer.Dispose();
        tipTimer.Dispose();
        toastTimer.Dispose();
        int keepMode = still.IsEmpty ? mode : Cfg.Mode;
        if (keepMode != Cfg.Mode || colorIdx != Cfg.Color)
        {
            Cfg.Mode = keepMode;
            Cfg.Color = colorIdx;
            Cfg.Save();
        }
        foreach (Shape s in shapes) DropCache(s);
        foreach (Shape s in redo) DropCache(s);
        if (curShape != null) DropCache(curShape);
        if (tbBmp != null) { tbBmp.Dispose(); tbBmp = null; }
        if (panelBmp != null) { panelBmp.Dispose(); panelBmp = null; }
        if (updRgn != null) { updRgn.Dispose(); updRgn = null; }
        ink.Dispose();
        mg.Dispose();
        mbmp.Dispose();
        font.Dispose();
        fontCap.Dispose();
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
        ink.Load(rec, i, buf);
        bool first = idx < 0;
        idx = i;
        if (!first) Tour.Tell(Tour.Wheel);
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
        return c.Width > 0 && c.Height > 0 ? c : lim;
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
        SetPal(false);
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
        CommitText();
        Region rg = BeginChange();
        tool = 0;
        sel = lim;
        pickRect = Rectangle.Empty;
        hasSel = true;
        tbDirty = true;
        EndChange(rg);
        Track(MousePt());
    }

    void SetMode(int m)
    {
        if (drag != 0 || (m == 1 && !still.IsEmpty)) return;      // ein geoeffnetes Bild hat keine Fenster
        CommitText();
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
        CommitText();
        Region rg = BeginChange();
        tool = t;
        if (!Pick) SetHoverRaw(-1);
        tbDirty = true;
        EndChange(rg);
        Track(MousePt());
    }

    // ---- Formen ----
    float PenWidth { get { return ink.PenWidth; } }
    float HlWidth { get { return ink.HlWidth; } }
    static Rectangle Norm(Point a, Point b) { return Ink.Norm(a, b); }
    static void DropCache(Shape s) { s.DropCache(); }
    Rectangle ShapeBounds(Shape s) { return ink.ShapeBounds(s); }
    Rectangle MosaicArea(Shape s) { return ink.MosaicArea(s); }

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

    // ---- Text schreiben ----
    void InvText()
    {
        if (txt != null) Invalidate(Rectangle.Inflate(ShapeBounds(txt), 3, 3));
    }

    // Klick mit dem Text-Werkzeug: in den offenen Text (verschieben) oder an eine neue Stelle
    void TextDown(Point pt)
    {
        if (txt == null || !ShapeBounds(txt).Contains(pt))
        {
            CommitText();
            txt = new Shape();
            txt.Kind = 8;
            txt.Color = Palette[colorIdx];
            txt.Size = f * textScale;
            txt.Pts.Add(new Point(pt.X, pt.Y - (int)(Ink.LineH(txt.Size) / 2)));
            caret = 0;
            InvText();
        }
        drag = 7;
        dragStart = pt;
        txtStart = txt.Pts[0];
        // Die Zeichen kommen als normale Tastatureingabe: dafuer muss die Maske vorn sein
        Activate();
        Native.SetForegroundWindow(Handle);
    }

    void TextMove(Point pt)
    {
        if (txt == null) return;
        Point p = new Point(txtStart.X + pt.X - dragStart.X, txtStart.Y + pt.Y - dragStart.Y);
        if (p == txt.Pts[0]) return;
        InvText();
        txt.Pts[0] = p;
        InvText();
    }

    void SetText(string t, int at)
    {
        InvText();
        txt.Text = t;
        caret = at;
        InvText();
    }

    void InsertText(string t)
    {
        if (txt.Text.Length + t.Length > 1000) return;
        SetText(txt.Text.Insert(caret, t), caret + t.Length);
    }

    // Ein Zeichen vor (-1) oder nach (1) der Schreibmarke; Emojis bestehen aus zwei
    int CharStep(int dir)
    {
        int to = caret + dir;
        if (to < 0 || to > txt.Text.Length) return caret;
        if (to > 0 && to < txt.Text.Length && char.IsLowSurrogate(txt.Text[to]) && char.IsHighSurrogate(txt.Text[to - 1])) to += dir;
        return to;
    }

    void ScaleText(int steps)
    {
        textScale = (float)Math.Max(0.8, Math.Min(10, textScale * Math.Pow(1.12, steps)));
        InvText();
        txt.Size = f * textScale;
        InvText();
    }

    // Offenen Text abschliessen: ab hier eine Zeichnung wie jede andere (keep false: verwerfen)
    void CommitText() { EndText(true); }

    void EndText(bool keep)
    {
        Shape s = txt;
        if (s == null) return;
        InvText();
        txt = null;
        if (drag == 7) drag = 0;
        if (!keep || s.Text.Trim().Length == 0) return;
        s.B = ShapeBounds(s);
        shapes.Add(s);
        editVer++;
        ClearRedo();
        ToolbarChanged();
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (txt == null || e.KeyChar < ' ' || e.KeyChar == 127) return;
        InsertText(e.KeyChar.ToString());
        e.Handled = true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (txt == null) return base.ProcessCmdKey(ref msg, keyData);
        Keys k = keyData & Keys.KeyCode;
        bool shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;
        if ((keyData & Keys.Control) != 0 && !alt)
        {
            if (k == Keys.C) CopyImage(shift);
            else if (k == Keys.S) SaveAndClose();
            else if (k == Keys.V)
            {
                try { if (Clipboard.ContainsText()) InsertText(Clipboard.GetText().Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ')); } catch { }
            }
            return k == Keys.C || k == Keys.S || k == Keys.V;
        }
        if (alt) return base.ProcessCmdKey(ref msg, keyData);
        if (k == Keys.Escape) EndText(false);
        else if (k == Keys.Return) { if (shift) InsertText("\n"); else CommitText(); }
        else if (k == Keys.Back) { int a = CharStep(-1); SetText(txt.Text.Remove(a, caret - a), a); }
        else if (k == Keys.Delete) { int b = CharStep(1); SetText(txt.Text.Remove(caret, b - caret), caret); }
        else if (k == Keys.Left) SetText(txt.Text, CharStep(-1));
        else if (k == Keys.Right) SetText(txt.Text, CharStep(1));
        else if (k == Keys.Home) SetText(txt.Text, 0);
        else if (k == Keys.End) SetText(txt.Text, txt.Text.Length);
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    void DrawCaret(Graphics g)
    {
        RectangleF c = ink.CaretRect(txt, caret);
        g.SmoothingMode = SmoothingMode.None;
        Ui.Frame(g, Ui.Black(150), 1, c.X - 1, c.Y - 1, c.Width + 1, c.Height + 1);
        g.FillRectangle(Brushes.White, c);
        Rectangle b = ShapeBounds(txt);
        using (Pen p = new Pen(Color.FromArgb(190, Ui.Mark), 1)) { p.DashStyle = DashStyle.Dash; g.DrawRectangle(p, b.X, b.Y, b.Width - 1, b.Height - 1); }
    }

    void ClearRedo()
    {
        foreach (Shape s in redo) DropCache(s);
        redo.Clear();
    }

    void Undo()
    {
        if (drag != 0) return;
        CommitText();
        if (shapes.Count == 0) return;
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
        if (drag != 0) return;
        CommitText();
        if (redo.Count == 0) return;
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
                if (s.Kind == 6 || s.Kind == 9)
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
        else if (s.Kind == 6 || s.Kind == 9) keep = Math.Abs(a.X - z.X) > 3 && Math.Abs(a.Y - z.Y) > 3;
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
        if (s.Kind == 6 || s.Kind == 9)
        {
            // die schnelle Vorschau durch das sauber gemittelte Mosaik ersetzen
            DropCache(s);
            Invalidate(b);
        }
        ClearRedo();
        ToolbarChanged();
    }

    // ---- Werkzeugleiste ----
    static bool GroupStart(int i) { return i == BTool || i == BColor || i == BOcr || i == BAfter; }

    void InitToolbar()
    {
        int bs = 2 * f, pad = Math.Max(4, u / 2 + 1), sep = 2 * u + 1, x = pad;
        for (int i = 0; i < BtnCount; i++)
        {
            if (GroupStart(i)) x += sep;
            int w = i == BColor || i == BCopy ? bs + u : bs;
            btn[i] = new Rectangle(x, pad, w, bs);
            x += w;
        }
        // Der Haken steht mit Text da, wo Platz ist (hochkant nur der Kasten, der Text steht im Tipp)
        int label = (int)Math.Ceiling(Ui.TextW(mg, L.CloseAfter, fontCap)) + u;
        if (x + label + pad + 2 * u <= W)
        {
            btn[BAfter].Width += label;
            btn[BClose].X += label;
            x += label;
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

    Rectangle BtnRect(int i)
    {
        Rectangle r;
        if (i >= BSwatch)
        {
            r = PalRect();
            return new Rectangle(r.X + u / 2 + (i - BSwatch) * 2 * f, r.Y + u / 2, 2 * f, 2 * f);
        }
        r = btn[i];
        r.Offset(ToolbarRect().Location);
        return r;
    }

    // Aufgeklappte Farben, mittig am Farbfeld
    Rectangle PalRect()
    {
        Rectangle c = BtnRect(BColor);
        int w = 12 * f + u, h = 2 * f + u;
        return new Rectangle(Ui.Clamp(c.X + c.Width / 2 - w / 2, 2, Math.Max(2, W - w - 2)), Beside(ToolbarRect(), h), w, h);
    }

    // Platz fuer Tipp, Farben oder Meldung neben der Leiste: auf der Seite, auf der die Auswahl frei bleibt
    int Beside(Rectangle bar, int h)
    {
        int up = bar.Y - h - u, down = bar.Bottom + u;
        return up < 2 || (hasSel && bar.Y >= sel.Bottom && down + h <= panel.Y) ? down : up;
    }

    bool OverBar(Point pt) { return TbVisible && (ToolbarRect().Contains(pt) || (palOpen && PalRect().Contains(pt))); }

    // Naechster Knopf: die Leiste hat keine toten Luecken
    int BtnAt(Point pt)
    {
        if (!OverBar(pt)) return -1;
        bool pal = palOpen && PalRect().Contains(pt);
        int best = -1, dist = int.MaxValue;
        for (int i = pal ? BSwatch : 0; i < (pal ? BSwatch + Palette.Length : BtnCount); i++)
        {
            Rectangle r = BtnRect(i);
            int d = Math.Max(0, Math.Max(r.X - pt.X, pt.X - r.Right + 1));
            if (d < dist) { dist = d; best = i; }
        }
        return best;
    }

    void SetPal(bool open)
    {
        if (palOpen == open) return;
        HideTip();
        palOpen = open;
        Invalidate(Rectangle.Inflate(PalRect(), Sh + 1, Sh + 1));
    }

    void ToolbarChanged()
    {
        tbDirty = true;
        if (TbVisible) Invalidate(Rectangle.Inflate(ToolbarRect(), Sh, Sh));
        if (palOpen) Invalidate(PalRect());
    }

    bool BtnActive(int i)
    {
        if (i <= 1) return tool == 0 && mode == i;
        if (i >= BTool && i < BColor) return tool == ToolOf[i - BTool];
        if (i >= BSwatch) return colorIdx == i - BSwatch;
        return false;
    }

    bool BtnDisabled(int i)
    {
        return (i == BUndo && shapes.Count == 0) || (i == BRedo && redo.Count == 0) || (i == BGif && rec.Count < 2) || (i == 1 && !still.IsEmpty) || (i == BAdd && !canAdd)
            || (i == BColor && txt == null && (tool == 0 || tool == 6 || tool == 9));      // ohne Farbe
    }

    void Press(int b)
    {
        if (b == 0) SetMode(0);
        else if (b == 1) SetMode(1);
        else if (b == 2) FullSel();
        else if (b < BColor)
        {
            int t = ToolOf[b - BTool];
            SetTool(tool == t ? 0 : t);                         // noch einmal: zurueck zur Auswahl
        }
        else if (b >= BSwatch)
        {
            colorIdx = b - BSwatch;
            if (txt != null) { txt.Color = Palette[colorIdx]; InvText(); }
            SetPal(false);
            ToolbarChanged();
        }
        else if (b == BUndo) Undo();
        else if (b == BRedo) Redo();
        else if (b == BCopy) CopyImage(false);
        else if (b == BAdd) CopyImage(true);
        else if (b == BSave) SaveAndClose();
        else if (b == BShare) ShareMenu();
        else if (b == BOcr) ReadText((ModifierKeys & Keys.Shift) != 0);
        else if (b == BAfter)
        {
            Cfg.CloseAfter = !Cfg.CloseAfter;
            Cfg.Save();
            ToolbarChanged();
        }
        else if (b == BGif) GifAndClose();
        else if (b == BPin) PinAndClose();
        else Close();
    }

    void SetHotBtn(int b)
    {
        if (b == hotBtn) return;
        bool now = tipOn;                                       // Tipp ist schon da: beim Nachbarn sofort zeigen
        HideTip();
        hotBtn = b;
        if (b == BAdd) CheckClip();
        ToolbarChanged();
        if (b >= 0) { if (now) TipTick(); else tipTimer.Start(); }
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
        if (toastText != null) { tipTimer.Start(); return; }    // gleiche Stelle: erst die Meldung
        tipRect = TipRect(hotBtn);
        tipOn = true;
        Invalidate(Rectangle.Inflate(tipRect, Sh + 1, Sh + 1));
    }

    int SepW(string sep) { return (int)Math.Ceiling(Ui.TextW(mg, sep, font)) + u; }

    int TipCapH { get { return (int)(f * 1.35f); } }

    Rectangle TipRect(int i)
    {
        Rectangle tb = ToolbarRect();
        Rectangle b = BtnRect(i);
        if (palOpen) tb = Rectangle.Union(tb, PalRect());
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
        return new Rectangle(x, Beside(tb, th), tw, th);
    }

    void DrawTip(Graphics g)
    {
        Rectangle r = tipRect;
        Ui.Soft(g);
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

    void DrawSwatch(Graphics g, Color c, RectangleF r, bool on)
    {
        float d = f * 0.9f, x = r.X + (r.Width - d) / 2f, y = r.Y + (r.Height - d) / 2f;
        Ui.Dot(g, c, x, y, d);
        Ui.Ring(g, Ui.Hover(80), 1, x, y, d);
        if (on) Ui.Ring(g, Ui.Bright, 2, x - 3.5f, y - 3.5f, d + 7);
    }

    void DrawPalette(Graphics g)
    {
        Ui.Soft(g);
        Ui.PanelBg(g, PalRect(), f * 0.6f);
        for (int i = BSwatch; i < BSwatch + Palette.Length; i++)
        {
            RectangleF r = BtnRect(i);
            if (i == hotBtn) Ui.FillRound(g, Ui.Hover(28), RectangleF.Inflate(r, -1.5f, -1.5f), f * 0.35f);
            DrawSwatch(g, Palette[i - BSwatch], r, BtnActive(i));
        }
    }

    void DrawIcon(Graphics g, int i, Rectangle r, Color c, float pw)
    {
        float s = Math.Min(r.Width, r.Height) * 0.5f;
        if (i == BColor)                                        // aktuelle Farbe mit kleinem Pfeil
        {
            DrawSwatch(g, Color.FromArgb(c.A < 255 ? 90 : 255, Palette[colorIdx]), new RectangleF(r.X, r.Y, 2 * f, r.Height), false);
            float ax = r.X + 2 * f + 1, ay = r.Y + r.Height / 2f;
            using (Pen p = Ui.RoundPen(c, pw)) g.DrawLines(p, new PointF[] { new PointF(ax - u * 0.35f, ay - u * 0.2f), new PointF(ax, ay + u * 0.2f), new PointF(ax + u * 0.35f, ay - u * 0.2f) });
            return;
        }
        if (i == BAfter)
        {
            Ui.CheckBox(g, Cfg.CloseAfter, c, pw, new RectangleF(r.X + (2 * f - s) / 2f, r.Y + (r.Height - s) / 2f, s, s));
            if (r.Width > 2 * f) Ui.Str(g, L.CloseAfter, fontCap, c, r.X + 2 * f - 1, r.Y, r.Height);
            return;
        }
        LineIcon(g, i, r, c, pw, fontCap);
    }

    // Alles ausser Farbe und Haken; auch fuer den Rundgang der Einrichtung
    public static void LineIcon(Graphics g, int i, RectangleF r, Color c, float pw, Font fontCap)
    {
        float s = Math.Min(r.Width, r.Height) * 0.5f;
        float x = r.X + (r.Width - s) / 2f, y = r.Y + (r.Height - s) / 2f, cx = x + s / 2, cy = y + s / 2;
        using (Pen p = Ui.RoundPen(c, pw))
        using (SolidBrush br = new SolidBrush(c))
        using (SolidBrush dim = new SolidBrush(Color.FromArgb(c.A * 90 / 255, c)))
        {
            Ui.Icon(g, IconLines[i], p, br, x, y, s);
            // Was sich nicht als Linien beschreiben laesst
            if (i == 7) using (Pen hp = new Pen(Color.FromArgb(c.A * 110 / 255, c), s * 0.55f)) g.DrawLine(hp, x, cy, x + s, cy);     // Textmarker
            else if (i == 10)                                                    // Verpixeln: Kacheln
            {
                float q = s / 3f;
                for (int a = 0; a < 9; a++) g.FillRectangle(a % 2 == 0 ? br : dim, x + a / 3 * q + 0.5f, y + a % 3 * q + 0.5f, q - 1, q - 1);
            }
            else if (i == 11)                                                    // Weichzeichnen: Tropfen
                using (GraphicsPath dp = new GraphicsPath())
                {
                    dp.AddBezier(cx, y - s * 0.08f, cx + s * 0.12f, y + s * 0.2f, cx + s * 0.4f, y + s * 0.38f, cx + s * 0.4f, y + s * 0.66f);
                    dp.AddArc(cx - s * 0.4f, y + s * 0.28f, s * 0.8f, s * 0.78f, 0, 180);
                    dp.AddBezier(cx - s * 0.4f, y + s * 0.66f, cx - s * 0.4f, y + s * 0.38f, cx - s * 0.12f, y + s * 0.2f, cx, y - s * 0.08f);
                    dp.CloseFigure();
                    g.FillPath(dim, dp);
                    g.DrawPath(p, dp);
                }
            else if (i == 9) Ui.StrC(g, "1", fontCap, c, new RectangleF(x - s * 0.12f, y - s * 0.12f, s * 1.24f, s * 1.24f));
            else if (i == BGif) Ui.IconGif(g, c, x, y, s);
            else if (i == BUndo || i == BRedo)
            {
                GraphicsState st = g.Save();
                if (i == BRedo)                                                 // gespiegelt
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
            }
        }
    }

    public const string IconText = "L -5 20 -5 0 15 0|L 85 0 105 0 105 20|L 105 80 105 100 85 100|L 15 100 -5 100 -5 80|L 22 32 78 32|L 22 50 78 50|L 22 68 56 68";
    public const string IconGif = "Q -20 8 120 92";
    public const string IconPin = "L 24 0 76 0|L 34 0 34 36 14 60 86 60 66 36 66 0|L 50 60 50 105";
    public const string IconSave = "L 50 0 50 62|L 26 38 50 62 74 38|L 0 72 0 100 100 100 100 72";
    public const string IconAdd = "L 28 6 8 6 8 104 92 104 92 6 72 6|R 32 -6 68 16|L 50 38 50 86|L 26 62 74 62";
    public const string IconShare = "L 36 14 0 14 0 100 86 100 86 72|L 68 -4 100 26 68 56|S 100 26 66 28 42 42 30 72";
    public const string IconCopy = "L 28 15.4 28 0 100 0 100 72 84.6 72|Q 0 28 72 100";

    // Symbole der Knoepfe als Linien in Prozent der Symbolgroesse, Teile mit | getrennt:
    // L Linienzug, S weiche Kurve, R Rechteck, F gefuelltes Rechteck, E Ellipse, Q rundes Rechteck (jeweils links oben, rechts unten)
    static readonly string[] IconLines = new string[] {
        "L 0 34 0 0 34 0|L 66 0 100 0 100 34|L 100 66 100 100 66 100|L 34 100 0 100 0 66",      // Bereich
        "R 0 8 100 92|F 0 8 100 35",                                                            // Fenster
        "R 0 0 100 70|L 50 70 50 100|L 22 100 78 100",                                          // Vollbild
        "L 0 100 100 0|L 50 0 100 0 100 50",                                                    // Pfeil
        "R 0 10 100 90", "E 0 0 100 100",                                                       // Rechteck, Ellipse
        "S 0 100 33.33 25 66.67 75 100 0",                                                      // Stift
        "L 15 50 85 50",                                                                        // Textmarker
        "L 8 20 8 0 92 0 92 20|L 50 0 50 100|L 32 100 68 100",                                  // Text
        "E -12 -12 112 112",                                                                    // Nummer
        "", "", "", "", "",                                                                     // Verpixeln, Weichzeichnen, Farbe, Zurueck, Wiederholen
        IconText,      // Text erkennen
        IconGif,                                                                       // GIF
        IconPin,                       // Anheften
        IconSave,                         // Speichern
        IconAdd,          // Hinzufuegen: Klemmbrett mit Plus
        IconShare,
        IconCopy,                                    // Kopieren
        "",                                                                                     // Haken "Nach Aktion schliessen"
        "L 10 10 90 90|L 90 10 10 90" };                                                        // Schliessen

    void RenderToolbar()
    {
        if (tbBmp == null) tbBmp = new Bitmap(tbSize.Width + 2 * Sh, tbSize.Height + 2 * Sh, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(tbBmp))
        {
            g.Clear(Color.Transparent);
            Ui.Soft(g);
            g.TranslateTransform(Sh, Sh);
            Ui.PanelBg(g, new RectangleF(0, 0, tbSize.Width, tbSize.Height), f * 0.6f);
            float pw = Math.Max(1.5f, f / 8f), rad = f * 0.35f;
            using (Pen line = new Pen(Ui.Edge(30), 1))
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
                    if (on && i < BColor)
                    {
                        Ui.FillRound(g, Color.FromArgb(64, Ui.Accent), br, rad);
                        Ui.FillRound(g, Ui.Accent, new RectangleF(r.X + r.Width * 0.3f, r.Bottom - 4.5f, r.Width * 0.4f, 2.5f), 1.25f);
                    }
                    if (i == BCopy) Ui.FillRound(g, Ui.Accent, br, rad);          // Hauptaktion
                    if (!dis)
                    {
                        if (i == downBtn || i == hotBtn) Ui.FillRound(g, Ui.Hover(i == downBtn ? 52 : 28), br, rad);
                    }
                    Color c = dis ? Color.FromArgb(80, Ui.Text) : (i == BCopy ? Ui.OnAccent : on ? Ui.Bright : Ui.Text);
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
        BtnName = L.ButtonNames();
        BtnKeys = AllKeys();
    }

    public static string[][] AllKeys()
    {
        string ctrl = L.KeyCtrl;
        return new string[][] {
            new string[] { "R" }, new string[] { "F" }, new string[] { "V" },
            new string[] { "5" }, new string[] { "4" }, new string[] { "3" }, new string[] { "2" }, new string[] { "6" }, new string[] { "9" }, new string[] { "8" }, new string[] { "7" }, new string[] { "0" },
            null, new string[] { ctrl, "Z" }, new string[] { ctrl, "Y" },
            new string[] { "T" }, new string[] { "G" }, new string[] { "P" }, new string[] { ctrl, "S" }, new string[] { ctrl, L.KeyShift, "C" }, new string[] { "S" }, new string[] { ctrl, "C" },
            null, new string[] { L.KeyEsc },
            null, null, null, null, null, null };
    }

    // Reihenfolge = Anzeige von links nach rechts; Prio: je groesser, desto eher faellt der Hinweis bei Platzmangel weg
    void InitHints()
    {
        string ctrl = L.KeyCtrl;
        hints.Clear();
        AddHint(3, L.Region, null, L.CapDrag);
        if (still.IsEmpty) AddHint(8, L.Window, null, "F");
        AddHint(9, L.FullScreen, null, "V");
        AddHint(6, L.Browse, null, L.CapWheel).Multi = true;
        AddHint(5, L.Mark, null, L.CapWheelClick).Count = true;
        if (still.IsEmpty) AddHint(4, L.HoldSwitch, null, L.KeySpace);
        AddHint(11, L.Tool, "–", "1", "0");
        AddHint(10, L.Undo, "+", ctrl, "Z");
        AddHint(1, L.Copy, "+", ctrl, "C");
        AddHint(7, L.Save, "+", ctrl, "S");
        AddHint(11, L.ReadText, null, "T");
        AddHint(12, "GIF", null, "G").Multi = true;
        AddHint(13, L.Pin, null, "P");
        AddHint(2, L.Close, null, L.KeyEsc);
    }

    // Die Sprache wurde gewechselt, waehrend die Maske offen (oder per Leertaste versteckt) ist:
    // alles neu aufbauen, was Text enthaelt oder mit Text vermessen wurde.
    public void ThemeChanged()
    {
        if (IsDisposed) return;
        Font a = font, b = fontCap;
        font = Ui.Regular(f);
        fontCap = Ui.Strong(f * 0.85f);
        a.Dispose(); b.Dispose();
        LangChanged();
    }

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
        if (Tour.Now == Tour.Wheel)                          // gefuehrter Test: hier bewegt das Mausrad etwas
        {
            RectangleF on = new RectangleF(panel.X + f * 0.35f, cy - f * 1.35f, panel.Width - f * 0.7f, f * 2.5f);
            Ui.FillRound(g, Color.FromArgb(50, Ui.Accent), on, f * 0.5f);
            Ui.EdgeRound(g, Ui.Accent, 2, on, f * 0.5f);
        }
        Ui.Str(g, L.ImageOf(idx + 1, rec.Count), font, Ui.Sub, panel.X + f, track.Y, track.Height);
        string ts = rec.Times[idx].ToString("0.0", L.Num) + " s";
        Ui.Str(g, ts, font, Ui.Sub, panel.Right - f - (float)Math.Ceiling(Ui.TextW(mg, ts, font)), track.Y, track.Height);

        float bh = Math.Max(2, u / 2);
        Ui.FillRound(g, Ui.Hover(30), new RectangleF(track.X - bh, cy - bh / 2, track.Width + 2 * bh, bh), bh / 2);

        float tw = Math.Max(2f, f / 6f), th = f, dot = Math.Max(3f, f / 4f);
        {
            for (int i = 0; i < rec.Count; i++)
            {
                if (i == idx) continue;
                float x = TickX(i);
                bool mk = markedIdx.Contains(i);
                Ui.Box(g, mk ? Ui.Green : Ui.Hover(i == hotTick ? 235 : 120), new RectangleF(x - tw / 2, cy - th / 2, tw, th));
                if (mk) Ui.Dot(g, Ui.Green, x - dot / 2, cy + th / 2 + 2, dot);
            }
            // Abspielkopf
            float px = TickX(idx), ph = f * 1.5f, kd = f * 0.7f;
            Ui.FillRound(g, Ui.Accent, new RectangleF(px - tw, cy - ph / 2, tw * 2, ph), tw);
            Ui.Dot(g, Ui.Accent, px - kd / 2, cy - ph / 2 - kd * 0.6f, kd);
            if (markedIdx.Contains(idx)) Ui.Dot(g, Ui.Green, px - dot / 2, cy + ph / 2 + 2, dot);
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
                Ui.FillRound(g, Ui.Green, pr, ph / 2f);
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
            Ui.Soft(g);
            g.TranslateTransform(Sh - panel.X, Sh - panel.Y);   // ab hier in Maskenkoordinaten
            Ui.PanelBg(g, panel, f * 0.6f);
            if (rec.Count > 1) DrawTimeline(g);
            DrawHints(g);
        }
        panelDirty = false;
    }

    public void PanelChanged()
    {
        panelDirty = true;
        Invalidate(PanelBox());
    }

    // Platz fuer den Hinweis des gefuehrten Tests (auf dem Bildschirm): moeglichst dicht ueber der Leiste,
    // aber nie auf der Auswahl, der Knopfleiste oder keep. Passt es nirgends, oben in die Mitte.
    public Point HintSpot(Size s, Rectangle keep)
    {
        Rectangle bar = ToolbarRect();
        keep.Offset(-Bounds.X, -Bounds.Y);
        for (int y = Math.Min(panel.Y, hasSel ? panel.Y : bar.Y) - s.Height - u / 2; y >= u; y -= u * 2)
            foreach (int x in new int[] { (W - s.Width) / 2, u, W - s.Width - u })
            {
                Rectangle r = new Rectangle(x, y, s.Width, s.Height);
                if (!r.IntersectsWith(bar) && !r.IntersectsWith(keep) && !(hasSel && r.IntersectsWith(sel))) return new Point(Bounds.X + x, Bounds.Y + y);
            }
        return new Point(Bounds.X + (W - s.Width) / 2, Bounds.Y + u);
    }

    // ---- kurze Meldung oben in der Maske ----
    void ShowToast(string text) { ShowToast(text, Ui.Green); }

    void ShowToast(string text, Color dot)
    {
        toastDot = dot;
        if (toastText != null) Invalidate(Rectangle.Inflate(toastRect, Sh + 1, Sh + 1));
        toastText = text;
        int w = (int)Math.Ceiling(Ui.TextW(mg, text, fontCap)) + (int)(f * 2.8f), h = 2 * f;
        HideTip();
        Rectangle bar = ToolbarRect();                          // gleich neben der Leiste, wo man gerade hinsieht
        toastRect = new Rectangle(bar.X + (bar.Width - w) / 2, Beside(bar, h), w, h);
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
        Ui.Soft(g);
        Ui.PanelBg(g, r, r.Height / 2f);
        float d = f * 0.6f;
        Ui.Dot(g, toastDot, r.X + f * 0.8f, r.Y + (r.Height - d) / 2f, d);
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
        Ui.Frame(g, Ui.Black(90), 1, x1 - 1, y1 - 1, x2 - x1 + 2, y2 - y1 + 2);
        using (Pen pen = new Pen(Ui.Mark, 1))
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
        Ui.Soft(g);
        Ui.Pill(g, lr, f * 0.35f);
        Ui.StrC(g, SizeText(), fontCap, Ui.Text, lr);
    }

    void DrawHover(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.None;
        Rectangle r = hoverRect;
        Ui.Box(g, Color.FromArgb(26, Ui.Mark), r);
        Ui.Frame(g, Ui.Mark, 2, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
        if (hoverLbl == null) return;
        Ui.Soft(g);
        Ui.Pill(g, hoverLblRect, f * 0.35f);
        Ui.StrC(g, hoverLbl, fontCap, Ui.Text, hoverLblRect);
    }

    // ---- Maus ----
    // Mauszeiger ohne gedrueckte Taste: Knopf unter der Maus, Zeiger, Fenster-Hervorhebung
    void Track(Point pt)
    {
        if (drag != 0 || IsDisposed) return;
        bool overTb = OverBar(pt);
        SetHotBtn(overTb ? BtnAt(pt) : -1);
        bool overPanel = !overTb && ScrubRect().Contains(pt);
        int tick = overPanel ? NearestTick(pt.X) : -1;
        if (tick != hotTick)
        {
            hotTick = tick;
            PanelChanged();
        }
        Cursor c = tool == 8 ? (txt != null && ShapeBounds(txt).Contains(pt) ? Cursors.SizeAll : Cursors.IBeam) : Cursors.Cross;
        if (overTb) c = Cursors.Default;
        else if (overPanel) c = Cursors.Hand;
        else if (tool == 0 && hasSel)
        {
            int h = HandleAt(pt);
            if (h >= 0) c = HandleCursor(h);
            else if (sel != lim && sel.Contains(pt)) c = Cursors.SizeAll;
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
            if (palOpen) SetPal(false);
            else if (txt != null) CommitText();
            else if (hasSel) ClearSel(); else Close();
            return;
        }
        if (e.Button == MouseButtons.Middle) { Mark(); return; }
        if (e.Button != MouseButtons.Left) return;
        HideTip();
        if (OverBar(pt))
        {
            drag = 6;
            downBtn = BtnAt(pt);
            // Farben klappen schon beim Druecken auf: ziehen und loslassen waehlt in einem Zug
            if (downBtn < BSwatch) SetPal(downBtn == BColor && !palOpen && !BtnDisabled(BColor));
            ToolbarChanged();
            return;
        }
        SetPal(false);
        if (ScrubRect().Contains(pt))
        {
            drag = 4;
            ScrubTo(pt.X);
            return;
        }
        if (tool == 8) { TextDown(pt); return; }
        if (tool != 0) { BeginShape(pt); return; }
        drag = 1;
        if (hasSel)
        {
            int h = HandleAt(pt);
            if (h >= 0) { drag = 3; dragHandle = h; }
            else if (sel.Contains(pt))
            {
                // Doppelklick in die Auswahl: kopieren - aber nur, wenn schon der erste Klick ruhig in der Auswahl lag
                if (e.Clicks == 2 && armed) { drag = 0; CopyImage(false); return; }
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
        if (drag == 6) { if (downBtn == BColor) SetHotBtn(BtnAt(pt)); return; }
        if (drag == 7) { TextMove(pt); return; }
        int dx = pt.X - dragStart.X, dy = pt.Y - dragStart.Y;
        if (!dragMoved && Math.Abs(dx) + Math.Abs(dy) < 4) return;
        if (drag == 2 && selStart == lim) drag = 1;             // alles ausgewaehlt: da gibt es nichts zu verschieben, also neu ziehen
        Rectangle n;
        if (drag == 1)
        {
            int ax = Ui.Clamp(dragStart.X, lim.Left, lim.Right), ay = Ui.Clamp(dragStart.Y, lim.Top, lim.Bottom), bx = Ui.Clamp(pt.X, lim.Left, lim.Right), by = Ui.Clamp(pt.Y, lim.Top, lim.Bottom);
            int x1 = Math.Min(ax, bx), x2 = Math.Max(ax, bx), y1 = Math.Min(ay, by), y2 = Math.Max(ay, by);
            if (x2 == x1) { if (x2 < lim.Right) x2++; else x1--; }
            if (y2 == y1) { if (y2 < lim.Bottom) y2++; else y1--; }
            n = Rectangle.FromLTRB(x1, y1, x2, y2);
        }
        else if (drag == 2)
        {
            n = new Rectangle(Ui.Clamp(selStart.X + dx, lim.Left, lim.Right - selStart.Width), Ui.Clamp(selStart.Y + dy, lim.Top, lim.Bottom - selStart.Height), selStart.Width, selStart.Height);
        }
        else
        {
            int l = selStart.Left, t = selStart.Top, r = selStart.Right, b = selStart.Bottom, hd = dragHandle;
            if (hd == 0 || hd == 6 || hd == 7) l = Ui.Clamp(l + dx, lim.Left, r - MinSel);
            if (hd == 2 || hd == 3 || hd == 4) r = Ui.Clamp(r + dx, l + MinSel, lim.Right);
            if (hd == 0 || hd == 1 || hd == 2) t = Ui.Clamp(t + dy, lim.Top, b - MinSel);
            if (hd == 4 || hd == 5 || hd == 6) b = Ui.Clamp(b + dy, t + MinSel, lim.Bottom);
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
            int at = BtnAt(pt);
            if (b == BColor) b = at >= BSwatch ? at : -1;
            if (!lost && b >= 0 && !BtnDisabled(b) && at == b) Press(b);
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
        if (d == 4 || d == 7)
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
        if (hasSel && !lost) Tour.Tell(Tour.Area);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Feine Mausraeder und Touchpads schicken viele kleine Schritte: erst ein voller Rastschritt blaettert
        clickArmed = false;
        wheelAcc += e.Delta;
        int n = wheelAcc / 120;
        wheelAcc -= n * 120;
        if (n == 0) return;
        if (txt != null) ScaleText(n); else Step(-n);        // beim Schreiben: Schriftgroesse
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (drag != 0 || IsDisposed) return;
        SetHotBtn(-1);
        if (hotTick != -1) { hotTick = -1; PanelChanged(); }
    }

    // ---- Leertaste halten: Maske weg, Fenster wechseln, dabei laeuft die Aufnahme weiter; loslassen: letztes Bild ----
    public void BeginPeek()
    {
        if (IsDisposed || busy || peekHidden || !CanPeek) return;
        if (shareMenu != null) shareMenu.Close();
        CommitText();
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
        SetPal(false);
        fadeTimer.Stop();
        Hide();
        peekHidden = true;
        peekTick = Environment.TickCount;
        rec.Roll(delegate { AddWins(); });
    }

    // Fensterliste zu einem angehaengten Bild
    void AddWins()
    {
        WinInfo[] w = null;
        try { w = WinList.Capture(rec.Bounds); } catch { }
        winLists.Add(w != null ? w : new WinInfo[0]);
    }

    // fresh: ein neues Bild des Bildschirms anhaengen (sonst nur die Maske zurueckholen)
    public void EndPeek(bool fresh)
    {
        if (IsDisposed || !peekHidden) return;
        peekHidden = false;
        rec.StopRoll();
        string failed = null;
        if (fresh)
        {
            // Kurz nach dem Verstecken abwarten, bis der Bildschirm einmal ohne die Maske zusammengesetzt wurde,
            // sonst kann sie noch im neuen Bild stehen (Leertaste nur angetippt, waehrend die Maske beschaeftigt war)
            if (unchecked(Environment.TickCount - peekTick) < 250)
            {
                try { Native.DwmFlush(); Native.DwmFlush(); } catch { }
            }
            int before = rec.Count;
            try { rec.Append(); } catch (Exception ex) { failed = L.CaptureFailed(ex.Message); }
            if (rec.Count > before) AddWins();
        }
        LayoutPanel();
        if (fresh) LoadFrame(rec.Count - 1);
        SetAlpha(FadeFrom);
        Show();
        Bounds = rec.Bounds;
        Activate();
        Native.SetForegroundWindow(Handle);
        Invalidate();
        Track(MousePt());
        CheckClip();                                         // liegt etwas Ergaenzbares drin?
        Update();
        StartFade();
        if (failed != null) ShowToast(failed, Ui.Mark);
        else if (fresh) Tour.Tell(Tour.Space);
        Tour.Tell(Tour.Refresh);                             // Hinweis wieder ueber die Maske
    }

    // ---- Tasten (kommen ueber den globalen Tastatur-Hook) ----
    public static bool WantsKey(Keys k, bool ctrl)
    {
        if (k == Keys.Escape || k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || k == Keys.Return) return true;
        if (!ctrl && ((k >= Keys.D1 && k <= Keys.D9) || k == Keys.D0 || k == Keys.R || k == Keys.F || k == Keys.V || k == Keys.T || k == Keys.G || k == Keys.P || k == Keys.S)) return true;
        return ctrl && (k == Keys.C || k == Keys.S || k == Keys.Z || k == Keys.Y || k == Keys.A);
    }

    public void HandleKey(Keys k, bool ctrl, bool shift)
    {
        if (IsDisposed || busy || peekHidden) return;
        if (shareMenu != null) { shareMenu.Close(); if (k == Keys.Escape) return; }
        clickArmed = false;
        bool pal = palOpen;
        SetPal(false);
        if (k == Keys.Escape) { if (!pal) Close(); }
        else if (k == Keys.Left) Step(-1);
        else if (k == Keys.Right) Step(1);
        else if (k == Keys.Home) LoadFrame(0);
        else if (k == Keys.End) LoadFrame(rec.Count - 1);
        else if (k == Keys.Return || (ctrl && k == Keys.C)) CopyImage(ctrl && shift && k == Keys.C);
        else if (ctrl && k == Keys.S) SaveAndClose();
        else if (ctrl && k == Keys.Z) Undo();
        else if (ctrl && k == Keys.Y) Redo();
        else if (ctrl && k == Keys.A) FullSel();
        else if (ctrl) return;
        else if (k == Keys.V) FullSel();
        else if (k == Keys.R) SetMode(0);
        else if (k == Keys.F) SetMode(1);
        else if (k == Keys.T) ReadText(shift);
        else if (k == Keys.G) GifAndClose();
        else if (k == Keys.P) PinAndClose();
        else if (k == Keys.S) ShareAndClose(shift && Discord.On);
        else if (k == Keys.D0) SetTool(9);
        else if (k >= Keys.D1 && k <= Keys.D9) SetTool(k - Keys.D1);
    }

    // ---- Ergebnis ----
    Bitmap Crop(Rectangle r) { return ink.Crop(r, shapes, curShape); }

    // Fehlermeldung; solange sie offen ist, gehen Enter und Esc an sie und nicht an die Maske
    void Fail(string text)
    {
        busy = true;
        try { MessageBox.Show(this, text, "Snipshot"); }
        finally { busy = false; }
    }

    MarkKey KeyOf(Rectangle r)
    {
        MarkKey k = new MarkKey();
        k.Idx = idx;
        k.Ver = editVer;
        k.R = r;
        return k;
    }

    // Datei, in der genau dieser Ausschnitt (Bild, Flaeche, Zeichnungen) schon liegt, sonst null
    string FileOf(MarkKey k)
    {
        int i = markKeys.IndexOf(k);
        return i >= 0 ? marked[i] : (lastFile != null && lastKey.Equals(k) ? lastFile : null);
    }

    void Mark()
    {
        CommitText();
        try
        {
            Rectangle cr = CropRect();
            string path = History.NewPath();
            Bitmap b = Crop(cr);
            marked.Add(path);
            markKeys.Add(KeyOf(cr));
            if (!markedIdx.Contains(idx)) markedIdx.Add(idx);
            History.SaveAsync(b, path);      // PNG entsteht im Hintergrund, die Maske bleibt sofort bedienbar
            LayoutHints();
            PanelChanged();
            ShowToast(L.Marked(marked.Count));
            Tour.Tell(Tour.Mark);
        }
        catch (Exception ex) { Fail(L.MarkFailed(ex.Message)); }
    }

    // Text im Ausschnitt erkennen und kopieren. Gelesen wird das Original ohne Markierungen; verpixelte und
    // weichgezeichnete Stellen sind vorher einfarbig uebermalt. Die Maske bleibt offen, bis das Ergebnis da ist:
    // wird kein Text gefunden, kann man gleich einen anderen Bereich waehlen.
    void ReadText(bool add)
    {
        if (drag != 0 || reading) return;
        CommitText();
        Bitmap b;
        try { b = ink.Crop(CropRect(), NoShapes, null); }
        catch (Exception ex) { Fail(L.OcrFailed(ex.Message)); return; }
        Point at = CropRect().Location;
        using (Graphics g = Graphics.FromImage(b))
        using (Bitmap dot = new Bitmap(1, 1, PixelFormat.Format24bppRgb))
        using (Graphics dg = Graphics.FromImage(dot))
            foreach (Shape s in shapes)
            {
                Rectangle r = s.Kind == 6 || s.Kind == 9 ? MosaicArea(s) : Rectangle.Empty;
                if (r.IsEmpty) continue;
                Ui.Scale(dg, frame, new Rectangle(0, 0, 1, 1), r, InterpolationMode.HighQualityBilinear);     // mittlere Farbe
                r.Offset(-at.X, -at.Y);
                Ui.Box(g, dot.GetPixel(0, 0), r);
            }
        reading = true;
        ShowToast(L.OcrBusy, Ui.Accent);
        ThreadPool.QueueUserWorkItem(delegate
        {
            List<string> lines = null;
            string err = null;
            try { lines = Ocr.Read(b); }
            catch (Exception ex) { err = ex.Message; }
            finally { b.Dispose(); }
            try { BeginInvoke((MethodInvoker)delegate { ReadDone(lines, err, add); }); } catch { }      // Maske schon zu: verwerfen
        });
    }

    void ReadDone(List<string> lines, string err, bool add)
    {
        reading = false;
        if (IsDisposed) return;
        if (err != null) { Fail(L.OcrFailed(err)); return; }
        if (lines == null) { Fail(L.NoOcr); return; }
        if (lines.Count == 0) { ShowToast(L.NoText, Ui.Sub); return; }
        string text = string.Join("\r\n", lines.ToArray()), done = L.TextCopied(lines.Count);
        History.SaveText(text);
        try
        {
            if (!add) Clip.SetText(text);
            else if ((done = Clip.Add(null, text)) == null) { ShowToast(L.ClipOther, Ui.Sub); return; }
        }
        catch (Exception ex) { Fail(L.CopyFailed(ex.Message)); return; }
        Finish(done, true);
    }

    // Die aufgenommenen Bilder (oder die zwischen der ersten und letzten gemerkten Stelle) als GIF.
    // Gerechnet wird erst jetzt und in einem eigenen Thread; die Maske ist sofort weg oder bleibt bedienbar.
    void GifAndClose()
    {
        if (drag != 0 || rec.Count < 2) return;
        if (Gif.Busy == rec) { ShowToast(L.GifBusy, Ui.Accent); return; }
        CommitText();
        int from = 0, to = rec.Count - 1;
        if (markedIdx.Count >= 2)
        {
            from = to;
            to = 0;
            foreach (int i in markedIdx) { from = Math.Min(from, i); to = Math.Max(to, i); }
        }
        List<Shape> copy = new List<Shape>();
        foreach (Shape s in shapes) copy.Add(s.Copy());
        try { Gif.Start(rec, from, to, CropRect(), copy, f, rec.Bounds); }
        catch (Exception ex) { Fail(L.GifFailed(ex.Message)); return; }
        Finish(L.GifBusy, false);
    }

    // Ausschnitt als kleines Fenster genau dort stehen lassen, wo er aufgenommen wurde
    void PinAndClose()
    {
        if (drag != 0) return;
        CommitText();
        Rectangle cr = CropRect();
        try { new PinForm(Crop(cr), new Point(rec.Bounds.X + cr.X, rec.Bounds.Y + cr.Y)).Show(); }
        catch (Exception ex) { Fail(L.Error(ex.Message)); return; }
        if (!Cfg.CloseAfter) BringToFront();                 // es wartet hinter der Maske, bis sie zugeht
        Finish(Cfg.CloseAfter ? null : L.Pinned, true);
    }

    // Ausschnitt und alle gemerkten Stellen kopieren. add: zum Inhalt der Zwischenablage dazu, statt ihn zu ersetzen
    void CopyImage(bool add)
    {
        CommitText();
        string done = null;
        Bitmap b = null;
        try
        {
            MarkKey key = KeyOf(CropRect());
            b = Crop(key.R);
            string path = FileOf(key);
            bool fresh = path == null;
            if (fresh)
            {
                try { path = History.NewPath(); } catch { if (add) throw; }
            }
            List<string> files = new List<string>(marked);
            if (path != null && !files.Contains(path)) files.Add(path);
            if (add || files.Count > 1)
            {
                // Mehrere Stellen: als Dateien in die Zwischenablage (Discord fuegt alle ein);
                // dafuer muessen alle fertig geschrieben sein
                if (fresh && path != null) History.Save(b, path);
                History.WaitPending(10000);
                files.RemoveAll(delegate(string p) { return !File.Exists(p); });
                if (add) done = Clip.Add(files, null);
                else { Clip.SetFiles(files); done = L.ImagesCopied(files.Count); }
            }
            else
            {
                Clip.SetImage(b, path);
                done = L.Copied;
                // fuer den Verlauf im Hintergrund speichern (gibt das Bild danach frei)
                if (fresh && path != null) { Bitmap give = b; b = null; History.SaveAsync(give, path); }
            }
            lastKey = key;
            lastFile = path;
        }
        catch (Exception ex)
        {
            Fail(L.CopyFailed(ex.Message));
            if (Cfg.CloseAfter) Close();
            return;
        }
        finally { if (b != null) b.Dispose(); }
        if (done == null) ShowToast(L.ClipOther, Ui.Sub); else { Finish(done, true); Tour.Tell(Tour.Copy); }
    }

    // Ausschnitt und alle gemerkten Stellen teilen. Die Maske geht immer zu, sie laege sonst ueber dem Fenster von Windows.
    ContextMenuStrip shareMenu;

    void ShareAndClose(bool discord)
    {
        if (drag != 0) return;
        CommitText();
        try
        {
            MarkKey key = KeyOf(CropRect());
            string path = FileOf(key);
            if (path == null)
            {
                path = History.NewPath();
                using (Bitmap b = Crop(key.R)) History.Save(b, path);
                lastKey = key;
                lastFile = path;
            }
            List<string> files = new List<string>(marked);
            if (!files.Contains(path)) files.Add(path);
            History.WaitPending(10000);
            files.RemoveAll(delegate(string p) { return !File.Exists(p); });
            if (discord && Discord.Copy(files)) { Finish(L.ForDiscord, true); return; }
            if (!discord) ShareForm.Open(rec.Bounds, files, "", null);
        }
        catch (Exception ex) { Fail(L.Error(ex.Message)); return; }
        Close();
    }

    // Mit dem Extra "Fuer Discord verkleinern" fragt der Knopf, wohin; die Tasten S und Umschalt+S gehen direkt
    void ShareMenu()
    {
        if (!Discord.On) { ShareAndClose(false); return; }
        ContextMenuStrip m = shareMenu = Discord.Menu(delegate { ShareAndClose(true); }, delegate { ShareAndClose(false); });
        m.Closed += delegate { shareMenu = null; try { BeginInvoke((MethodInvoker)m.Dispose); } catch { } };
        Rectangle b = BtnRect(BShare);
        m.Show(this, new Point(b.X, b.Y), ToolStripDropDownDirection.AboveRight);
    }

    void SaveAndClose()
    {
        CommitText();
        try
        {
            Directory.CreateDirectory(Cfg.SaveDir);
            string stem = Path.Combine(Cfg.SaveDir, "Snipshot_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")), path = stem + ".png";
            for (int n = 2; File.Exists(path); n++) path = stem + "_" + n + ".png";       // zweimal in derselben Sekunde
            using (Bitmap b = Crop(CropRect()))
            {
                b.Save(path, ImageFormat.Png);
                Clip.SetImage(b, path);
            }
        }
        catch (Exception ex)
        {
            Fail(L.SaveFailed(ex.Message));
            if (Cfg.CloseAfter) Close();
            return;
        }
        Finish(L.SavedCopied, true);
    }

    // ---- Zeichnen ----
    protected override void OnPaintBackground(PaintEventArgs e) { }

    static readonly List<Shape> NoShapes = new List<Shape>();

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

        ink.DrawShapes(g, clip, shapes, curShape);
        if (txt != null) ink.DrawShapes(g, clip, NoShapes, txt);

        // Abdunklung: kraeftig um Auswahl oder hervorgehobenes Fenster, sonst nur leicht
        g.SmoothingMode = SmoothingMode.None;
        if (Strong)
        {
            Rectangle c = ClearArea();
            using (SolidBrush dim = new SolidBrush(Ui.Black(110)))
            {
                g.FillRectangle(dim, 0, 0, W, c.Top);
                g.FillRectangle(dim, 0, c.Bottom, W, H - c.Bottom);
                g.FillRectangle(dim, 0, c.Top, c.Left, c.Height);
                g.FillRectangle(dim, c.Right, c.Top, W - c.Right, c.Height);
            }
        }
        else
        {
            Ui.Box(g, Ui.Black(40), clip);
        }

        if (txt != null) DrawCaret(g);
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
        if (palOpen && TbVisible) DrawPalette(g);
        if (tipOn && hotBtn >= 0) DrawTip(g);
        if (toastText != null) DrawToast(g);
    }
}

// Teilen-Fenster von Windows; wohin es geht, waehlt der Mensch dort. Snipshot selbst schickt nichts.
// Es braucht ein Fenster als Besitzer, das lebt, bis das Ziel die Bilder geholt hat: dieses hier, unsichtbar und 1 Pixel gross.
// Windows laedt seine Teile dafuer erst beim ersten Aufruf.
sealed class ShareForm : Form
{
    // Zugang fuer Programme ohne Store-Paket (shobjidl_core.h)
    [ComImport, Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IInterop
    {
        [return: MarshalAs(UnmanagedType.IInspectable)]
        object GetForWindow(IntPtr hwnd, [In] ref Guid iid);
        void ShowShareUIForWindow(IntPtr hwnd);
    }

    const int OpenMs = 8000, LifeMs = 600000;       // so lange auf Windows warten; so lange darf ein Ziel lesen
#if TEST
    public static Action<List<string>, string> Fake;
#endif
    static ShareForm last;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Stopwatch sw = Stopwatch.StartNew();
    readonly List<Windows.Storage.IStorageItem> items;
    readonly string title, text;
    readonly Action<bool> end;
    Windows.ApplicationModel.DataTransfer.DataTransferManager manager;      // festhalten, sonst kommt die Anfrage nicht an
    IntPtr sheet;                                   // Teilen-Fenster
    int gone;
    bool asked, chosen, ended;

    // over: Bildschirm oder Fenster, ueber dem es aufgeht. end: true geteilt, false abgebrochen
    public static void Open(Rectangle over, List<string> files, string text, Action<bool> end)
    {
#if TEST
        if (Fake != null) { Fake(files, text); if (end != null) end(true); return; }
#endif
        ShareForm f = new ShareForm(over, files, text, end);
        if (last != null && !last.chosen) last.Finish(false);
        last = f;
        f.Show();
        f.Activate();
        f.BeginInvoke((MethodInvoker)f.Begin);      // erst wenn die Maske zu ist
    }

    ShareForm(Rectangle over, List<string> files, string text, Action<bool> end)
    {
        items = Items(files);
        this.text = text;
        this.end = end;
        title = files.Count == 0 ? "Text" : files.Count == 1 ? Path.GetFileName(files[0]) : "Snipshot (" + files.Count + ")";
        Text = "Snipshot";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        Opacity = 0;
        MinimumSize = new Size(1, 1);
        Bounds = new Rectangle(over.X + over.Width / 2, over.Y + over.Height / 2, 1, 1);
        timer.Interval = 500;
        timer.Tick += delegate { Check(); };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80; // TOOLWINDOW: nicht in Alt+Tab
            return cp;
        }
    }

    static List<Windows.Storage.IStorageItem> Items(List<string> files)
    {
        List<Windows.Storage.IStorageItem> list = new List<Windows.Storage.IStorageItem>();
        foreach (string p in files)
        {
            Windows.Foundation.IAsyncOperation<Windows.Storage.StorageFile> op = Windows.Storage.StorageFile.GetFileFromPathAsync(Path.GetFullPath(p));
            while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(2);
            if (op.Status == Windows.Foundation.AsyncStatus.Error) throw op.ErrorCode;
            list.Add(op.GetResults());
        }
        return list;
    }

    void Begin()
    {
        try
        {
            Activate();
            Native.SetForegroundWindow(Handle);
            IInterop io = (IInterop)System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(Windows.ApplicationModel.DataTransfer.DataTransferManager));
            Guid iid = new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");
            manager = (Windows.ApplicationModel.DataTransfer.DataTransferManager)io.GetForWindow(Handle, ref iid);
            manager.DataRequested += delegate(Windows.ApplicationModel.DataTransfer.DataTransferManager m, Windows.ApplicationModel.DataTransfer.DataRequestedEventArgs e)
            {
                asked = true;
                Fill(e.Request.Data, items, title, text);
                e.Request.Data.ShareCompleted += delegate { Later(true); };
                e.Request.Data.ShareCanceled += delegate { Later(false); };
            };
            manager.TargetApplicationChosen += delegate { chosen = true; };
            io.ShowShareUIForWindow(Handle);
            timer.Start();
        }
        catch (Exception ex) { Fail(L.Error(ex.Message)); }
    }

    public static void Fill(Windows.ApplicationModel.DataTransfer.DataPackage d, List<Windows.Storage.IStorageItem> items, string title, string text)
    {
        d.Properties.Title = title;                 // ohne Titel zeigt Windows nichts an
        d.RequestedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
        if (items.Count > 0) d.SetStorageItems(items);
        if (text != "") d.SetText(text);
        // Manche Ziele nehmen nur ein Bild und keine Dateien. Ein GIF bleibt Datei, sonst stuende es still.
        Windows.Storage.StorageFile one = items.Count == 1 ? items[0] as Windows.Storage.StorageFile : null;
        if (one != null && one.FileType.ToLowerInvariant() != ".gif") d.SetBitmap(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(one));
    }

    void Check()
    {
        if (!asked && sw.ElapsedMilliseconds > OpenMs) Fail(L.ShareNone);
        else if (sw.ElapsedMilliseconds > LifeMs) Finish(false);
        else if (asked && !chosen)
        {
            // Nicht jedes Schliessen meldet Windows als Abbruch: ist das Teilen-Fenster ohne Wahl eine Sekunde weg, ist es einer
            if (sheet == IntPtr.Zero)
            {
                IntPtr h = Native.GetForegroundWindow();
                StringBuilder name = new StringBuilder(64);
                Native.GetClassName(h, name, 64);
                if (name.ToString() == "ApplicationFrameWindow") sheet = h;
                return;
            }
            int cloaked;
            bool there = Native.IsWindowVisible(sheet) && !(Native.DwmGetWindowAttribute(sheet, 14, out cloaked, 4) == 0 && cloaked != 0);
            gone = there ? 0 : gone + 1;
            if (gone > 2) Finish(false);
        }
    }

    void Fail(string s)
    {
        timer.Stop();
        MessageBox.Show(s, "Snipshot");
        Finish(false);
    }

    void Later(bool ok) { try { BeginInvoke((MethodInvoker)delegate { Finish(ok); }); } catch { } }     // Fenster schon zu

    void Finish(bool ok)
    {
        if (ended) return;
        ended = true;
        if (last == this) last = null;
        timer.Dispose();
        Close();
        if (end != null) end(ok);
        App.Trim();
    }
}

// Verlauf: jede kopierte oder markierte Aufnahme als PNG, die neuesten 100 bleiben.
static class History
{
    const int Keep = 100;
    public static string Dir { get { return Path.Combine(Cfg.SaveDir, "History"); } }

    // Kommt eine Art nicht in den Verlauf, liegen ihre Dateien hier: die Zwischenablage braucht sie trotzdem
    // (GIF, mehrere Bilder, Hinzufuegen). Begrenzt wie der Verlauf und beim naechsten Start geleert.
#if TEST
    public static string TempDir { get { return Path.Combine(Cfg.SaveDir, "temp"); } }
#else
    public static string TempDir { get { return Path.Combine(Path.GetTempPath(), "Snipshot-Clipboard"); } }
#endif

    static readonly object gate = new object();
    public static Action Changed;               // offenes Verlauf-Fenster auffrischen
    static int pending;
    static string lastPath;

    // Legt den Dateinamen fuer eine neue Aufnahme fest (die Datei selbst entsteht erst beim Speichern).
    public static string NewPath() { return NewPath(".png"); }

    public static string NewPath(string ext)
    {
        string dir = (ext == ".gif" ? Cfg.KeepGifs : ext == ".txt" || Cfg.KeepImages) ? Dir : TempDir;
        Directory.CreateDirectory(dir);
        lock (gate)
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff");
            string path = Path.Combine(dir, stamp + ext);
            for (int n = 2; path == lastPath || File.Exists(path); n++) path = Path.Combine(dir, stamp + "_" + n + ext);
            lastPath = path;
            return path;
        }
    }

    public static void Save(Bitmap b, string path)
    {
        b.Save(path, ImageFormat.Png);
        Prune();
    }

    // Erkannter Text als eigener Eintrag; derselbe Text direkt noch einmal wird nicht doppelt abgelegt.
    // Der Text ist da schon in der Zwischenablage oder auf dem Weg dorthin, ein Fehler hier haelt nichts auf.
    public static void SaveText(string text)
    {
        if (!Cfg.KeepTexts) return;
        try
        {
            string last = Array.Find(All(), IsText);
            if (last != null && File.ReadAllText(last) == text) return;
            File.WriteAllText(NewPath(".txt"), text, Encoding.UTF8);
        }
        catch { return; }
        Prune();
        if (Changed != null) Changed();
    }

    public static bool IsText(string path) { return path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase); }

    // Nur eigene Texte (Name beginnt mit dem Zeitpunkt), also weder Categories.txt noch fremde Notizen
    static bool IsOwnText(string path)
    {
        DateTime t;
        string n = Path.GetFileName(path);
        return IsText(n) && n.Length > 19 && DateTime.TryParseExact(n.Substring(0, 19), "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
    }

    // Zwischenlager auf die neuesten keep Dateien kuerzen; was in der Zwischenablage liegt, bleibt
    static void PruneTemp(int keep, List<string> held)
    {
        try
        {
            if (!Directory.Exists(TempDir)) return;
            string[] files = Directory.GetFiles(TempDir);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length - keep; i++)
            {
                string p = files[i];
                if (!held.Exists(delegate(string h) { return string.Equals(h, p, StringComparison.OrdinalIgnoreCase); })) try { File.Delete(p); } catch { }
            }
        }
        catch { }
    }

    // Beim Start, auf dem UI-Thread. Laesst sich die Zwischenablage nicht lesen, bleibt alles liegen.
    public static void CleanTemp()
    {
        if (!Directory.Exists(TempDir)) return;
        List<string> held = InClipboard();
        if (held != null) PruneTemp(0, held);
    }

    // Dateien, auf die die Zwischenablage gerade zeigt; null: nicht lesbar, dann lieber nichts loeschen
    public static List<string> InClipboard()
    {
        List<string> held = new List<string>();
        try { if (Clipboard.ContainsFileDropList()) foreach (string p in Clipboard.GetFileDropList()) held.Add(p); }
        catch { return null; }
        return held;
    }

    public static void Prune()
    {
        PruneTemp(Keep, Clip.Held());
        // Einsortiertes zaehlt nicht mit und bleibt. Laesst sich die Liste nicht lesen, wird lieber nichts geloescht.
        List<string> files;
        try
        {
            Dictionary<string, string> cats = CatMap();
            files = new List<string>(All());
            files.RemoveAll(delegate(string p) { return cats.ContainsKey(Path.GetFileName(p)); });
        }
        catch { return; }
        int texts = 0, images = 0;                       // getrennt gezaehlt: Texte verdraengen keine Bilder
        foreach (string p in files)
        {
            if ((IsText(p) ? ++texts : ++images) <= Keep) continue;
            try { File.Delete(p); } catch { }            // eine gerade geoeffnete Datei haelt den Rest nicht auf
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
    public static string[] All()
    {
        if (!Directory.Exists(Dir)) return new string[0];
        List<string> all = new List<string>(Directory.GetFiles(Dir, "*.png"));
        all.AddRange(Directory.GetFiles(Dir, "*.gif"));
        all.AddRange(Array.FindAll(Directory.GetFiles(Dir, "*.txt"), IsOwnText));
        string[] files = all.ToArray();
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        Array.Reverse(files);
        return files;
    }

    // ---- Kategorien: Textdatei im Verlauf, "[Name]" und darunter die Dateien ----
    static string CatFile { get { return Path.Combine(Dir, "Categories.txt"); } }

    // Name -> Dateien. Unbekannte Zeilen werden uebergangen; fehlt die Datei, gilt die letzte Sicherung.
    static SortedDictionary<string, List<string>> ReadCats()
    {
        SortedDictionary<string, List<string>> cats = new SortedDictionary<string, List<string>>(StringComparer.CurrentCultureIgnoreCase);
        string path = File.Exists(CatFile) ? CatFile : CatFile + ".bak";
        if (!File.Exists(path)) return cats;
        List<string> now = null;
        foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
        {
            string t = line.Trim();
            if (t.StartsWith("[") && t.EndsWith("]"))
            {
                string name = SafeName(t.Substring(1, t.Length - 2));
                now = null;
                if (name != null && !cats.TryGetValue(name, out now)) cats[name] = now = new List<string>();
            }
            else if (now != null && t.Length > 0) now.Add(t);
        }
        return cats;
    }

    // Erst daneben schreiben, dann in einem Schritt tauschen: ein Abbruch laesst die alte Liste heil
    static void WriteCats(SortedDictionary<string, List<string>> cats)
    {
        List<string> lines = new List<string>();
        foreach (KeyValuePair<string, List<string>> c in cats)
        {
            lines.Add("[" + c.Key + "]");
            foreach (string f in c.Value)
            {
                bool there = true;
                try { there = File.Exists(Path.Combine(Dir, f)); } catch { there = false; }
                if (there && !lines.Contains(f)) lines.Add(f);
            }
        }
        Directory.CreateDirectory(Dir);
        string tmp = CatFile + ".tmp";
        File.WriteAllLines(tmp, lines.ToArray(), Encoding.UTF8);
        if (File.Exists(CatFile)) File.Replace(tmp, CatFile, CatFile + ".bak");
        else File.Move(tmp, CatFile);
    }

    public static List<string> Categories()
    {
        lock (gate) try { return new List<string>(ReadCats().Keys); } catch { return new List<string>(); }
    }

    // Dateiname -> Kategorie
    public static Dictionary<string, string> CatMap()
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        lock (gate)
            foreach (KeyValuePair<string, List<string>> c in ReadCats())
                foreach (string f in c.Value) map[f] = c.Key;
        return map;
    }

    // Fuer die Liste brauchbar machen; null: nichts uebrig
    public static string SafeName(string name)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in name) sb.Append(char.IsControl(c) || c == '[' || c == ']' ? ' ' : c);
        name = sb.ToString().Trim();
        if (name.Length > 30) name = name.Substring(0, 30).Trim();
        return name.Length == 0 ? null : name;
    }

    public static void AddCategory(string name) { Assign(new List<string>(), name); }

    // cat null: ohne Kategorie. Die Dateien selbst bleiben, wo sie sind.
    public static void Assign(List<string> paths, string cat)
    {
        List<string> names = paths.ConvertAll<string>(Path.GetFileName);
        lock (gate)
        {
            SortedDictionary<string, List<string>> cats = ReadCats();
            foreach (List<string> l in cats.Values) l.RemoveAll(names.Contains);
            if (cat != null)
            {
                if (!cats.ContainsKey(cat)) cats[cat] = new List<string>();
                cats[cat].AddRange(names);
            }
            WriteCats(cats);
        }
    }

    // to null: aufloesen; gibt es to schon, kommen beide zusammen
    public static void RenameCategory(string old, string to)
    {
        lock (gate)
        {
            SortedDictionary<string, List<string>> cats = ReadCats();
            List<string> l;
            if (!cats.TryGetValue(old, out l)) return;
            cats.Remove(old);
            if (to != null)
            {
                if (cats.ContainsKey(to)) cats[to].AddRange(l); else cats[to] = l;
            }
            WriteCats(cats);
        }
    }

    // In den Papierkorb, nicht endgueltig
    public static void Recycle(List<string> paths)
    {
        Native.SHFILEOPSTRUCT op = new Native.SHFILEOPSTRUCT();
        op.Func = 3;                                              // loeschen
        op.From = string.Join("\0", paths.ToArray()) + "\0";
        op.Flags = 0x0040 | 0x0010 | 0x0004 | 0x0400;             // Papierkorb, ohne Nachfrage, still
#if TEST
        foreach (string p in paths) File.Delete(p);
#else
        Native.SHFileOperation(ref op);
#endif
    }
}

// Verlauf als dunkles Kachelfenster: Klick kopiert, der Kreis (oder Strg/Umschalt + Klick) waehlt mehrere aus,
// Rechtsklick oeffnet das Menue. Erkannte Texte stehen als eigene Karten dazwischen. Reiter oben filtern, Strg+F sucht in den Texten, die Leiste unten wirkt auf die Auswahl.
sealed class HistoryForm : Form
{
    sealed class Item
    {
        public string Path, Dim, Cat, Text;  // Cat: Kategorie oder null; Text: Inhalt, erst bei Bedarf gelesen
        public DateTime When;                // Text dazu entsteht beim Zeichnen (L.Stamp), folgt also der Sprache
        public bool HasWhen, Asked, Sel;
        public volatile int Seen;            // zuletzt sichtbar bei diesem Zeichnen: danach richtet sich, was zuerst geladen wird
        public Bitmap Thumb;
    }

    sealed class Tab
    {
        public string Key, Name;             // Key: "" alle, "i" Bilder, "g" GIFs, "t" Texte, "c" + Name eigene Kategorie, "+" neue
        public Rectangle R;
    }

    // Aktionen der Leiste unten, zugleich ihre Reihenfolge: ordnen, dann wie in der Maske, Kopieren am Ende
    const int AEdit = 0, ACat = 1, ADelete = 2, AText = 3, AGif = 4, APin = 5, ASave = 6, AAdd = 7, AShare = 8, ACopy = 9, ActCount = 10;
    static readonly string[] Icons = new string[] {
        "L 0 100 6 72 74 4 96 26 28 94 0 100",
        "L 0 14 36 14 47 28 100 28 100 90 0 90 0 14",
        "L 6 20 94 20|L 34 20 34 4 66 4 66 20|L 17 20 23 102 77 102 83 20|L 41 40 41 82|L 59 40 59 82",
        Overlay.IconText, Overlay.IconGif, Overlay.IconPin, Overlay.IconSave, Overlay.IconAdd, Overlay.IconShare, Overlay.IconCopy };

    readonly List<Item> all = new List<Item>(), want = new List<Item>();
    List<Item> items = new List<Item>(), flashed = new List<Item>(), keep = new List<Item>();
    readonly List<Tab> tabs = new List<Tab>();
    readonly Rectangle[] bar = new Rectangle[ActCount];
    Rectangle tickRect, band;            // band: aufgezogener Rahmen, in Fensterkoordinaten
    readonly TextBox find = new TextBox();
    readonly System.Windows.Forms.Timer flashTimer = new System.Windows.Forms.Timer();
    Font font, fontCap, fontTitle;
    readonly Bitmap mbmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
    readonly Graphics mg;
    readonly int f, u, tw, th, cardW, cardH, titleH, footH, capH;
    int headH, cols = 1, x0, scroll, hot = -1, cur = -1, anchor = -1, downIdx = -1, hotTab = -1, hotBar = -1, downBar = -1, thumbGrab, paints, loaded, picked;
    string tab = "";
    Point downAt, bandFrom;              // bandFrom: mitgerollt
    bool thumbDrag, cardDrag, banding, downNew, onRing, working, reading, wasShown;
    volatile bool closed;
    public Action<string> Edit;          // Bild in der Maske oeffnen

    public HistoryForm()
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f = Math.Max(13, Math.Min(wa.Width, wa.Height) / 88);
        u = f / 2;
        tw = Math.Max(160, Math.Min(256, wa.Width / 10));
        th = tw * 9 / 16;
        cardW = tw + 2 * u;
        cardH = u + th + (int)(f * 2.2f);
        titleH = headH = footH = f * 3;
        capH = (int)(f * 1.5f);
        Dress();
        mg = Graphics.FromImage(mbmp);

        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Native.SetIcons(this);
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Text = L.HistoryTitle;
        MinimumSize = new Size(f * 42, f * 24);
        Size = new Size(Math.Max(MinimumSize.Width, Math.Min(wa.Width * 2 / 3, 1700)), Math.Min(wa.Height * 2 / 3, 1000));
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);

        flashTimer.Tick += delegate
        {
            flashTimer.Stop();
            flashed.Clear();
            Invalidate();
        };
        flashTimer.Interval = 350;
        find.Visible = false;
        find.BorderStyle = BorderStyle.FixedSingle;
        find.TextChanged += delegate { scroll = 0; Filter(); };
        Controls.Add(find);
        History.Changed = delegate { if (!closed) Reload(); };
        Reload();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitle(Handle);
    }

    // Farben und Schriften des Designs
    void Dress()
    {
        font = Ui.Regular(f);
        fontCap = Ui.Strong(f * 0.85f);
        fontTitle = Ui.Strong(f * 1.2f);
        BackColor = Ui.Panel;
        ForeColor = Ui.Text;
        find.Font = font;
        find.BackColor = Ui.Card;
        find.ForeColor = Ui.Text;
    }

    public void ThemeChanged()
    {
        if (IsDisposed) return;
        Font a = font, b = fontCap, c = fontTitle;
        Dress();
        a.Dispose(); b.Dispose(); c.Dispose();
        if (IsHandleCreated) Ui.DarkTitle(Handle);
        LangChanged();
    }

    // Die Sprache wurde gewechselt, waehrend das Fenster offen ist
    public void LangChanged()
    {
        if (IsDisposed) return;
        Text = L.HistoryTitle;
        Relayout();
        Invalidate();
    }

    // Wieder im Vordergrund: inzwischen kann etwas dazugekommen sein
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (wasShown && !closed) Reload();
        wasShown = true;
    }

    // ---- Inhalt ----
    void Reload()
    {
        Dictionary<string, Item> old = new Dictionary<string, Item>();
        foreach (Item it in all) old[it.Path] = it;
        Dictionary<string, string> cats;
        try { cats = History.CatMap(); } catch { cats = new Dictionary<string, string>(); }
        Item now = cur >= 0 && cur < items.Count ? items[cur] : null;
        all.Clear();
        foreach (string p in History.All())
        {
            Item it;
            if (old.TryGetValue(p, out it)) old.Remove(p);
            else
            {
                it = new Item();
                it.Path = p;
                try { it.When = File.GetLastWriteTime(p); it.HasWhen = true; } catch { }
            }
            if (!cats.TryGetValue(Path.GetFileName(p), out it.Cat)) it.Cat = null;
            all.Add(it);
        }
        foreach (Item it in old.Values) Drop(it);
        if (tab.StartsWith("c") && !History.Categories().Contains(tab.Substring(1))) tab = "";
        Filter();
        cur = now == null ? -1 : items.IndexOf(now);
    }

    void Drop(Item it)
    {
        if (it.Thumb == null) return;
        it.Thumb.Dispose();
        it.Thumb = null;
        loaded--;
    }

    static bool Fits(Item it, string key)
    {
        if (key == "") return true;
        if (key == "i" || key == "g" || key == "t") return key == (IsGif(it.Path) ? "g" : IsText(it) ? "t" : "i");
        return it.Cat != null && it.Cat == key.Substring(1);
    }

    static bool IsText(Item it) { return History.IsText(it.Path); }

    static string TextOf(Item it)
    {
        if (it.Text == null) try { it.Text = File.ReadAllText(it.Path); } catch { it.Text = ""; }
        return it.Text;
    }

    bool Matches(Item it)
    {
        return Fits(it, tab) && (find.TextLength == 0 || (IsText(it) && TextOf(it).IndexOf(find.Text, StringComparison.CurrentCultureIgnoreCase) >= 0));
    }

    // Suchfeld auf oder zu; zu heisst: wieder alles zeigen
    void ShowFind(bool on)
    {
        find.Visible = on;
        if (on) { find.Focus(); find.SelectAll(); }
        else { find.Text = ""; LeaveFind(); }
        Invalidate();
    }

    // Die Tasten gelten wieder den Karten
    void LeaveFind()
    {
        ActiveControl = null;
        Focus();
    }

    void Filter()
    {
        items = all.FindAll(Matches);
        foreach (Item it in all) if (!items.Contains(it)) it.Sel = false;       // nichts Unsichtbares bleibt ausgewaehlt
        cur = hot = anchor = downIdx = -1;
        banding = false;
        Relayout();
        SelChanged();
        Invalidate();
    }

    void SetTab(string key)
    {
        if (key == tab) return;
        tab = key;
        scroll = 0;
        Filter();
    }

    // Vorschaubilder im Hintergrund laden, das Sichtbare zuerst
    void Ask(Item it)
    {
        if (it.Asked) return;
        it.Asked = true;
        lock (want)
        {
            want.Add(it);
            if (working) return;
            working = true;
        }
        ThreadPool.QueueUserWorkItem(delegate { LoadThumbs(); });
    }

    void LoadThumbs()
    {
        while (true)
        {
            Item item = null;
            lock (want)
            {
                foreach (Item it in want) if (item == null || it.Seen > item.Seen) item = it;
                if (closed || item == null) { working = false; return; }
                want.Remove(item);
            }
            Bitmap thumb = null;
            string dim = null;
            try
            {
                // Datei erst ganz einlesen und dann aus dem Speicher dekodieren: so bleibt sie nicht gesperrt
                // (Loeschen und Aufraeumen des Verlaufs gehen auch waehrend des Ladens)
                using (MemoryStream ms = new MemoryStream(ReadShared(item.Path)))
                using (Image img = Image.FromStream(ms))
                {
                    float sc = Math.Min(1f, Math.Min((float)tw / img.Width, (float)th / img.Height));
                    int w = Math.Max(1, (int)(img.Width * sc)), h = Math.Max(1, (int)(img.Height * sc));
                    dim = (IsGif(item.Path) ? "GIF  " : "") + img.Width + " × " + img.Height;
                    thumb = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(thumb))
                        Ui.Scale(g, img, new Rectangle(0, 0, w, h), new Rectangle(0, 0, img.Width, img.Height), InterpolationMode.HighQualityBilinear);
                }
            }
            catch { if (thumb != null) { thumb.Dispose(); thumb = null; } }
            if (thumb == null) continue;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (closed || !all.Contains(item)) { thumb.Dispose(); return; }
                    item.Thumb = thumb;
                    item.Dim = dim;
                    if (++loaded > 150)                          // sehr langer Verlauf: laenger nicht Gesehenes wieder freigeben
                    {
                        Item far = null;
                        foreach (Item it in all) if (it.Thumb != null && it.Seen < paints && it != item && (far == null || it.Seen < far.Seen)) far = it;
                        if (far != null) { Drop(far); far.Asked = false; }
                    }
                    InvCard(items.IndexOf(item));
                });
            }
            catch { thumb.Dispose(); }
        }
    }

    public static bool IsGif(string path) { return path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase); }

    public static byte[] ReadShared(string path)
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
    int TextW(string s, Font ft) { return (int)Math.Ceiling(Ui.TextW(mg, s, ft)); }

    void Relayout()
    {
        if (cardW == 0) return;
        int cw = ClientSize.Width;
        LayoutTabs(cw);
        find.Bounds = new Rectangle(cw - f * 21, (titleH - find.Height) / 2, f * 20, find.Height);
        cols = Math.Max(1, (cw - 2 * f + f) / (cardW + f));
        x0 = Math.Max(f, (cw - (cols * cardW + (cols - 1) * f)) / 2);
        scroll = Ui.Clamp(scroll, 0, MaxScroll());
        // Leiste unten, rechtsbuendig wie in der Maske: Aktionen, dann der Haken
        int w = 2 * f + TextW(L.CloseAfter, fontCap), bs = 2 * f, bx = cw - w - 2 * f, by = View + (footH - bs) / 2;
        tickRect = new Rectangle(cw - w - f, by, w, bs);
        for (int a = ActCount - 1; a >= 0; a--)
        {
            bx -= a == ACopy ? bs + u : bs;
            bar[a] = new Rectangle(bx, by, a == ACopy ? bs + u : bs, bs);
            if (a == AText) bx -= 2 * u;
        }
    }

    void AddTab(string key, string name)
    {
        Tab t = new Tab();
        t.Key = key;
        t.Name = name;
        if (key != "+") t.Name += "  " + all.FindAll(delegate(Item it) { return Fits(it, key); }).Count;
        tabs.Add(t);
    }

    bool HasAny(string key) { return tab == key || all.Exists(delegate(Item it) { return Fits(it, key); }); }

    // Reiter in so vielen Zeilen, wie sie brauchen
    void LayoutTabs(int cw)
    {
        tabs.Clear();
        AddTab("", L.AllItems);
        if (Cfg.KeepImages || HasAny("i")) AddTab("i", L.ImageFiles);        // ausgeschaltet: nur solange noch etwas da ist
        if (Cfg.KeepGifs || HasAny("g")) AddTab("g", "GIFs");
        if (Cfg.KeepTexts || HasAny("t")) AddTab("t", L.TextFiles);
        foreach (string c in History.Categories()) AddTab("c" + c, c);
        AddTab("+", "+ " + L.Category);
        int x = f, y = titleH + u, h = 2 * f;
        foreach (Tab t in tabs)
        {
            int w = TextW(t.Name, font) + 2 * f;
            if (x > f && x + w > cw - f) { x = f; y += h + u; }
            t.R = new Rectangle(x, y, w, h);
            x += w + u;
        }
        headH = y + h + u;
    }

    string BarName(int a)
    {
        string ctrl = "   " + L.KeyCtrl + "+";
        return a == AEdit ? L.Edit : a == ACat ? L.Category : a == ADelete ? L.Delete + "   " + L.KeyDel : a == AText ? L.ReadTip + "   T" : a == AGif ? L.MakeGif + "   G"
            : a == APin ? L.Pin + "   P" : a == ASave ? L.SaveTo + ctrl + "S" : a == AAdd ? L.AddClip + ctrl + L.KeyShift + "+C" : a == AShare ? L.Share + "   S" : L.Copy + ctrl + "C";
    }

    int View { get { return ClientSize.Height - footH; } }           // untere Kante der Kachelflaeche
    int ContentH { get { return f + ((items.Count + cols - 1) / cols) * (cardH + f); } }
    int MaxScroll() { return Math.Max(0, headH + ContentH - View); }

    Rectangle CardRect(int i)
    {
        return new Rectangle(x0 + (i % cols) * (cardW + f), headH + f + (i / cols) * (cardH + f) - scroll, cardW, cardH);
    }

    // Kreis zum Auswaehlen, oben links im Vorschaubild
    Rectangle RingRect(Rectangle card) { return new Rectangle(card.X + u, card.Y + u, 2 * f, 2 * f); }

    int CardAt(Point p)
    {
        if (p.Y < headH || p.Y >= View) return -1;
        for (int i = 0; i < items.Count; i++) if (CardRect(i).Contains(p)) return i;
        return -1;
    }

    int TabAt(Point p) { return tabs.FindIndex(delegate(Tab t) { return t.R.Contains(p); }); }
    int BarAt(Point p) { return Array.FindIndex(bar, delegate(Rectangle r) { return r.Contains(p); }); }

    void InvCard(int i)
    {
        if (i >= 0 && i < items.Count) Invalidate(Rectangle.Inflate(CardRect(i), 3, 3));
    }

    Rectangle ThumbRect()
    {
        int view = View - headH, trackH = view - 2 * u, max = MaxScroll();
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
        int trackH = View - headH - 2 * u;
        if (t.IsEmpty || trackH - t.Height <= 0) return;
        ScrollTo((int)((long)(y - thumbGrab - headH - u) * MaxScroll() / (trackH - t.Height)));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (mg == null) return;
        Relayout();
        Invalidate();
    }

    // ---- Auswahl ----
    // Aelteste zuerst: so kommen sie beim Einfuegen in der Reihenfolge der Aufnahme an
    List<Item> Picked()
    {
        List<Item> l = items.FindAll(delegate(Item it) { return it.Sel; });
        l.Reverse();
        return l;
    }

    // Worauf eine Taste wirkt: die Auswahl, sonst die Kachel mit Rahmen oder unter der Maus
    List<Item> Targets()
    {
        List<Item> l = Picked();
        int i = cur >= 0 ? cur : hot;
        if (l.Count == 0 && i >= 0 && i < items.Count) l.Add(items[i]);
        return l;
    }

    void SelChanged()
    {
        picked = Picked().Count;
        Invalidate();
    }

    // Aufgezogener Rahmen: alles, was er beruehrt; keep bleibt dazu ausgewaehlt
    void BandTo(Point p)
    {
        int y0 = bandFrom.Y - scroll;
        band = Rectangle.FromLTRB(Math.Min(bandFrom.X, p.X), Math.Min(y0, p.Y), Math.Max(bandFrom.X, p.X) + 1, Math.Max(y0, p.Y) + 1);
        for (int i = 0; i < items.Count; i++) items[i].Sel = keep.Contains(items[i]) || CardRect(i).IntersectsWith(band);
        SelChanged();
    }

    void Toggle(int i)
    {
        items[i].Sel = !items[i].Sel;
        anchor = i;
        SelChanged();
    }

    void SelectAll(bool on)
    {
        foreach (Item it in items) it.Sel = on;
        SelChanged();
    }

    // Umschalt: alles vom letzten Klick bis hier
    void SelectTo(int i)
    {
        if (anchor < 0 || anchor >= items.Count) anchor = i;
        for (int k = Math.Min(anchor, i); k <= Math.Max(anchor, i); k++) items[k].Sel = true;
        SelChanged();
    }

    // ---- Aktionen ----
    void Fail(string text) { MessageBox.Show(this, text, "Snipshot"); }

    static List<string> Paths(List<Item> t) { return t.ConvertAll(delegate(Item it) { return it.Path; }); }

    // Danach schliessen (Haken) oder offen bleiben; die Kacheln leuchten kurz gruen
    void Finish(List<Item> t, string text)
    {
        if (Cfg.CloseAfter)
        {
            Rectangle screen = Screen.FromControl(this).Bounds;
            Close();
            Toast.Popup(screen, text);
            return;
        }
        flashed = t;
        flashTimer.Stop();
        flashTimer.Start();
        SelectAll(false);
        Toast.Popup(Bounds, text);
    }

    static bool Can(int a, List<Item> t)
    {
        if (a == AEdit) return t.Count == 1 && !IsText(t[0]);
        if (a == AText || a == APin) return Images(t).Count > 0;
        return a == AGif ? Stills(t).Count > 1 : t.Count > 0;
    }

    static List<Item> Stills(List<Item> t) { return t.FindAll(delegate(Item it) { return !IsGif(it.Path) && !IsText(it); }); }
    static List<Item> Images(List<Item> t) { return t.FindAll(delegate(Item it) { return !IsText(it); }); }

    void Run(int a, List<Item> t, bool shift)
    {
        if (!Can(a, t)) return;
        try
        {
            if (a == ACopy) Copy(t);
            else if (a == AAdd) Added(t, Clip.FromHistory(Paths(t), true));
            else if (a == AText) ReadText(Images(t), shift);
            else if (a == AEdit) { string path = t[0].Path; Close(); if (Edit != null) Edit(path); }
            else if (a == AGif) MakeGif(t);
            else if (a == APin) PinAll(Images(t));
            else if (a == AShare && shift && Discord.On) ForDiscord(Images(t));
            else if (a == AShare) Share(t);
            else if (a == ASave) SaveAll(t);
            else if (a == ACat) { ContextMenuStrip m = NewMenu(); FillCats(m.Items, t); m.Show(this, new Point(bar[ACat].X, bar[ACat].Y), ToolStripDropDownDirection.AboveRight); }
            else if (a == ADelete) Delete(t);
        }
        catch (Exception ex) { Fail(a == ASave ? L.SaveFailed(ex.Message) : a == ACopy || a == AAdd ? L.CopyFailed(ex.Message) : L.Error(ex.Message)); }
    }

    // Der Verlauf bleibt offen, bis geteilt ist, aber nicht ganz oben: er laege sonst ueber dem Fenster von Windows
    void Share(List<Item> t)
    {
        string text = string.Join("\r\n\r\n", t.FindAll(IsText).ConvertAll<string>(TextOf).ToArray());
        TopMost = false;
        try
        {
            ShareForm.Open(Bounds, Paths(Images(t)), text, delegate(bool ok)
            {
                if (closed) return;
                TopMost = true;
                if (ok && Cfg.CloseAfter) Close();
            });
        }
        catch { TopMost = true; throw; }
    }

    void ForDiscord(List<Item> t)
    {
        if (t.Count == 0) return;
        History.WaitPending(10000);
        if (Discord.Copy(Paths(t))) Finish(t, L.ForDiscord); else Close();      // sonst laege der Verlauf ueber dem anderen Fenster
    }

    void ShareMenu(List<Item> t)
    {
        ContextMenuStrip m = Discord.Menu(delegate { Run(AShare, t, true); }, delegate { Run(AShare, t, false); });
        m.Closed += delegate { try { BeginInvoke((MethodInvoker)m.Dispose); } catch { } };
        m.Show(this, new Point(bar[AShare].X, bar[AShare].Y), ToolStripDropDownDirection.AboveRight);
    }

    void Added(List<Item> t, string now)
    {
        if (now == null) Toast.Popup(Bounds, L.ClipOther, false); else Finish(t, now);
    }

    void Copy(List<Item> t)
    {
        if (t.Exists(IsText)) { Finish(t, Clip.FromHistory(Paths(t), false)); return; }
        if (t.Count > 1 || IsGif(t[0].Path)) Clip.SetFiles(Paths(t));          // als Dateien; ein GIF behaelt so seine Bewegung
        else using (Image img = Image.FromFile(t[0].Path)) Clip.SetImage(img, t[0].Path);
        Finish(t, t.Count > 1 ? L.ImagesCopied(t.Count) : L.Copied);
    }

    static Bitmap LoadBitmap(string path)
    {
        using (MemoryStream ms = new MemoryStream(ReadShared(path)))
        using (Image img = Image.FromStream(ms))
        {
            Bitmap b = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.DrawImage(img, 0, 0, img.Width, img.Height); }
            return b;
        }
    }

    // Text aus allen gewaehlten Bildern, dazwischen eine Leerzeile
    void ReadText(List<Item> t, bool add)
    {
        if (reading) return;
        reading = true;
        Toast.Popup(Bounds, L.OcrBusy, false);
        List<string> paths = Paths(t);
        ThreadPool.QueueUserWorkItem(delegate
        {
            List<string> texts = new List<string>();
            int count = 0;
            string err = null;
            try
            {
                foreach (string p in paths)
                {
                    if (closed) return;
                    List<string> lines;
                    using (Bitmap b = LoadBitmap(p)) lines = Ocr.Read(b);
                    if (lines == null) { err = L.NoOcr; break; }
                    count += lines.Count;
                    if (lines.Count > 0) texts.Add(string.Join("\r\n", lines.ToArray()));
                }
            }
            catch (Exception ex) { err = L.OcrFailed(ex.Message); }
            try { BeginInvoke((MethodInvoker)delegate { ReadDone(t, string.Join("\r\n\r\n", texts.ToArray()), count, err, add); }); } catch { }
        });
    }

    void ReadDone(List<Item> t, string text, int count, string err, bool add)
    {
        reading = false;
        if (closed) return;
        if (err != null) { Fail(err); return; }
        if (count == 0) { Toast.Popup(Bounds, L.NoText, false); return; }
        History.SaveText(text);
        try
        {
            if (add) { Added(t, Clip.Add(null, text)); return; }
            Clip.SetText(text);
        }
        catch (Exception ex) { Fail(L.CopyFailed(ex.Message)); return; }
        Finish(t, L.TextCopied(count));
    }

    // Die gewaehlten Bilder in zeitlicher Folge, jedes eine Sekunde
    void MakeGif(List<Item> t)
    {
        if (Gif.Busy != null) { Toast.Popup(Bounds, L.GifBusy, false); return; }
        List<string> paths = Paths(Stills(t));
        Rectangle screen = Screen.FromControl(this).Bounds;
        int size = f;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string err = null;
            try
            {
                using (Recording rec = Recording.FromFiles(paths))
                    Gif.Start(rec, 0, rec.Count - 1, rec.Bounds, new List<Shape>(), size, screen);
            }
            catch (Exception ex) { err = L.GifFailed(ex.Message); }
            if (err != null) try { Gif.Sync.BeginInvoke((MethodInvoker)delegate { Overlay.Warn(err); }); } catch { }
        });
        if (Cfg.CloseAfter) Finish(t, L.GifBusy); else { SelectAll(false); Toast.Popup(Bounds, L.GifBusy, false); }
    }

    // Leicht versetzt in der Bildschirmmitte, Grosses verkleinert
    void PinAll(List<Item> t)
    {
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        for (int i = 0; i < t.Count; i++)
        {
            PinForm p = new PinForm(LoadBitmap(t[i].Path), wa.Location);
            p.Place(wa, i * 2 * f);
            p.Show();
        }
        Finish(t, L.Pinned);
    }

    void SaveAll(List<Item> t)
    {
        Directory.CreateDirectory(Cfg.SaveDir);
        foreach (Item it in t)
        {
            string to = Path.Combine(Cfg.SaveDir, "Snipshot_" + Path.GetFileName(it.Path));
            if (!File.Exists(to)) File.Copy(it.Path, to);         // schon gespeichert: dieselbe Aufnahme
        }
        Finish(t, L.SavedTo);
    }

    void Delete(List<Item> t)
    {
        if (t.Count > 1 && MessageBox.Show(this, L.RecycleAsk(t.Count), "Snipshot", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        History.Recycle(Paths(t));
        int n = t.FindAll(delegate(Item it) { return !File.Exists(it.Path); }).Count, at = cur;
        Reload();
        if (at >= 0 && items.Count > 0) cur = Math.Min(at, items.Count - 1);
        if (n > 0) Toast.Popup(Bounds, L.Recycled(n));
    }

    // ---- Kategorien ----
    void MoveTo(List<Item> t, string cat)
    {
        try { History.Assign(Paths(t), cat); }
        catch (Exception ex) { Fail(L.Error(ex.Message)); return; }
        foreach (Item it in all) it.Sel = false;
        Reload();
        if (cat != null) Toast.Popup(Bounds, L.MovedTo(cat));
    }

    // Namen erfragen; null: abgebrochen
    string AskName(string title, string old)
    {
        using (NameForm d = new NameForm(title, old))
            return d.ShowDialog(this) == DialogResult.OK ? History.SafeName(d.Value) : null;
    }

    void NewCat(List<Item> t)
    {
        string c = AskName(L.NewCategory, "");
        if (c == null) return;
        try { History.AddCategory(c); }
        catch (Exception ex) { Fail(L.Error(ex.Message)); return; }
        if (t != null && t.Count > 0) MoveTo(t, c);
        else { Reload(); SetTab("c" + c); }
    }

    // Gibt es den neuen Namen schon, kommen beide zusammen. to null: aufloesen, die Bilder bleiben im Verlauf
    void ChangeCat(string old, string to)
    {
        try { History.RenameCategory(old, to); }
        catch (Exception ex) { Fail(L.Error(ex.Message)); return; }
        if (tab == "c" + old) tab = to == null ? "" : "c" + History.SafeName(to);
        Reload();
    }

    void RenameCat(string old)
    {
        string c = AskName(L.Rename, old);
        if (c != null && c != old) ChangeCat(old, c);
    }

    void DissolveCat(string c)
    {
        if (MessageBox.Show(this, L.Dissolve(c), "Snipshot", MessageBoxButtons.OKCancel) == DialogResult.OK) ChangeCat(c, null);
    }

    // ---- Menues ----
    ContextMenuStrip NewMenu()
    {
        ContextMenuStrip m = new ContextMenuStrip();
        m.Renderer = new DarkRenderer();
        m.Closed += delegate { try { BeginInvoke((MethodInvoker)m.Dispose); } catch { } };
        return m;
    }

    static void AddItem(ToolStripItemCollection to, string text, string keys, MethodInvoker run)
    {
        ToolStripMenuItem i = new ToolStripMenuItem(text.Replace("&", "&&"));
        i.ShortcutKeyDisplayString = keys;
        i.Click += delegate { run(); };
        to.Add(i);
    }

    void AddRun(ToolStripItemCollection to, string text, string keys, int a, List<Item> t, bool shift)
    {
        AddItem(to, text, keys, delegate { Run(a, t, shift); });
        to[to.Count - 1].Enabled = Can(a, t);
    }

    void FillCats(ToolStripItemCollection to, List<Item> t)
    {
        foreach (string c in History.Categories())
        {
            string cat = c;
            AddItem(to, c, null, delegate { MoveTo(t, cat); });
            ((ToolStripMenuItem)to[to.Count - 1]).Checked = t.TrueForAll(delegate(Item it) { return it.Cat == cat; });
        }
        if (to.Count > 0) to.Add(new ToolStripSeparator());
        if (t.Exists(delegate(Item it) { return it.Cat != null; })) AddItem(to, L.NoCategory, null, delegate { MoveTo(t, null); });
        AddItem(to, L.NewCategory + " …", null, delegate { NewCat(t); });
    }

    // Auf einer ausgewaehlten Kachel gilt das Menue fuer die ganze Auswahl
    void ShowMenu(int i, Point at)
    {
        List<Item> t = new List<Item>();
        if (items[i].Sel) t = Picked(); else t.Add(items[i]);
        string path = t[0].Path, ctrl = L.KeyCtrl + "+", shift = L.KeyShift + "+";
        ContextMenuStrip m = NewMenu();
        if (Can(AGif, t)) AddRun(m.Items, L.MakeGif, "G", AGif, t, false);
        AddRun(m.Items, L.Copy, ctrl + "C", ACopy, t, false);
        AddRun(m.Items, L.AddClip, ctrl + shift + "C", AAdd, t, false);
        AddRun(m.Items, L.ReadText, "T", AText, t, false);
        AddRun(m.Items, L.AddText, shift + "T", AText, t, true);
        AddRun(m.Items, L.Pin, "P", APin, t, false);
        AddRun(m.Items, L.SaveTo, ctrl + "S", ASave, t, false);
        AddRun(m.Items, L.Share, "S", AShare, t, false);
        if (Discord.On && Images(t).Count > 0) AddRun(m.Items, L.PackName("Shrink"), shift + "S", AShare, t, true);
        m.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem cats = new ToolStripMenuItem(L.Category);
        ((ToolStripDropDownMenu)cats.DropDown).Renderer = m.Renderer;
        FillCats(cats.DropDownItems, t);
        m.Items.Add(cats);
        m.Items.Add(new ToolStripSeparator());
        if (t.Count == 1)
        {
            AddRun(m.Items, L.Edit, null, AEdit, t, false);
            AddItem(m.Items, L.Open, null, delegate { try { Process.Start(path); } catch { } });
            AddItem(m.Items, L.ShowInFolder, null, delegate { try { Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { } });
        }
        AddRun(m.Items, L.Delete, L.KeyDel, ADelete, t, false);
        m.Show(this, at);
    }

    void ShowTabMenu(string cat, Point at)
    {
        ContextMenuStrip m = NewMenu();
        AddItem(m.Items, L.Rename + " …", null, delegate { RenameCat(cat); });
        AddItem(m.Items, L.DissolveItem + " …", null, delegate { DissolveCat(cat); });
        m.Show(this, at);
    }

    void MoveCur(int d, bool select)
    {
        if (items.Count == 0) return;
        if (cur < 0) cur = hot >= 0 ? hot : 0;
        else cur = Ui.Clamp(cur + d, 0, items.Count - 1);
        if (select) SelectTo(cur); else anchor = cur;
        Rectangle r = CardRect(cur);
        int bottom = View;
        if (r.Y < headH + u) scroll = Ui.Clamp(scroll - (headH + f - r.Y), 0, MaxScroll());
        else if (r.Bottom > bottom - u) scroll = Ui.Clamp(scroll + r.Bottom - bottom + f, 0, MaxScroll());
        Invalidate();
    }

    // ---- Maus und Tasten ----
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (thumbDrag) { ScrollToThumb(e.Y); return; }
        if (banding) { BandTo(e.Location); return; }
        // Kacheln auf einen Reiter ziehen
        if (downIdx >= 0 && !cardDrag && Math.Abs(e.X - downAt.X) + Math.Abs(e.Y - downAt.Y) > f) cardDrag = true;
        int h = cardDrag ? hot : CardAt(e.Location), t = TabAt(e.Location), b = cardDrag ? -1 : BarAt(e.Location);
        if (cardDrag && t >= 0 && tabs[t].Key != "+" && !tabs[t].Key.StartsWith("c")) t = -1;
        bool ring = h >= 0 && RingRect(CardRect(h)).Contains(e.Location);
        if (h != hot || ring != onRing)
        {
            InvCard(hot);
            hot = h;
            onRing = ring;
            InvCard(hot);
        }
        if (t != hotTab || b != hotBar)
        {
            hotTab = t;
            hotBar = b;
            Invalidate(new Rectangle(0, 0, ClientSize.Width, headH));
            Invalidate(new Rectangle(0, View - 3 * f, ClientSize.Width, footH + 3 * f));
        }
        Cursor c = cardDrag ? (t >= 0 ? Cursors.Hand : Cursors.SizeAll) : h >= 0 || t >= 0 || b >= 0 || tickRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        if (Cursor != c) Cursor = c;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hot < 0 && hotTab < 0 && hotBar < 0) return;
        hot = hotTab = hotBar = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        downIdx = downBar = -1;
        downNew = cardDrag = false;
        if (find.Focused) LeaveFind();
        int i = CardAt(e.Location), t = TabAt(e.Location);
        if (e.Button == MouseButtons.Left)
        {
            Rectangle r = ThumbRect();
            if (!r.IsEmpty && e.X >= ClientSize.Width - 2 * u - 4 && e.Y >= headH)
            {
                thumbDrag = true;
                thumbGrab = r.Contains(e.Location) ? e.Y - r.Y : r.Height / 2;
                ScrollToThumb(e.Y);
                return;
            }
            downIdx = i;
            downAt = e.Location;
            downBar = BarAt(e.Location);
            downNew = t >= 0 && tabs[t].Key == "+";                // beides wirkt erst beim Loslassen
            if (downNew) return;
            if (t >= 0) SetTab(tabs[t].Key);
            else if (tickRect.Contains(e.Location))
            {
                Cfg.CloseAfter = !Cfg.CloseAfter;
                Cfg.Save();
                Invalidate();
            }
            else if (i < 0 && e.Y >= headH && e.Y < View)
            {
                // freie Flaeche: Rahmen aufziehen; ohne Strg faengt die Auswahl neu an
                keep = (ModifierKeys & Keys.Control) != 0 ? Picked() : new List<Item>();
                bandFrom = new Point(e.X, e.Y + scroll);
                banding = true;
                BandTo(e.Location);
            }
        }
        else if (e.Button == MouseButtons.Right)
        {
            if (t >= 0 && tabs[t].Key.StartsWith("c")) ShowTabMenu(tabs[t].Key.Substring(1), e.Location);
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
        if (banding) { banding = false; Invalidate(); return; }
        int i = downIdx, t = TabAt(e.Location);
        bool dragged = cardDrag;
        downIdx = -1;
        cardDrag = false;
        int b = downBar;
        bool add = downNew && t >= 0 && tabs[t].Key == "+";
        downBar = -1;
        downNew = false;
        if (add) { NewCat(null); return; }
        if (b == AShare && BarAt(e.Location) == b && Discord.On && Images(Targets()).Count > 0) { ShareMenu(Targets()); return; }
        if (b >= 0) { if (BarAt(e.Location) == b) Run(b, Targets(), (ModifierKeys & Keys.Shift) != 0); return; }
        if (i < 0 || i >= items.Count) return;
        List<Item> one = new List<Item>();
        one.Add(items[i]);
        if (dragged)
        {
            if (t < 0) return;
            if (items[i].Sel) one = Picked();
            if (tabs[t].Key == "+") NewCat(one);
            else if (tabs[t].Key.StartsWith("c")) MoveTo(one, tabs[t].Key.Substring(1));
            return;
        }
        if (CardAt(e.Location) != i) return;
        // Ist schon etwas ausgewaehlt, waehlt jeder Klick weiter aus; sonst kopiert er wie bisher
        if ((ModifierKeys & Keys.Shift) != 0) SelectTo(i);
        else if ((ModifierKeys & Keys.Control) != 0 || picked > 0 || RingRect(CardRect(i)).Contains(e.Location)) Toggle(i);
        else Run(ACopy, one, false);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ScrollTo(scroll - e.Delta * (cardH + f) / 240);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode;
        bool shift = (keyData & Keys.Shift) != 0;
        if ((keyData & Keys.Alt) != 0) return base.ProcessCmdKey(ref msg, keyData);
        if (find.Focused)                    // beim Suchen gehoeren die Tasten dem Feld
        {
            if (k == Keys.Escape) ShowFind(false);
            else if (k == Keys.Return || k == Keys.Down) { LeaveFind(); MoveCur(0, false); }
            else return base.ProcessCmdKey(ref msg, keyData);
            return true;
        }
        if ((keyData & Keys.Control) != 0)
        {
            if (k == Keys.F) ShowFind(true);
            else if (k == Keys.C) Run(shift ? AAdd : ACopy, Targets(), false);
            else if (k == Keys.S) Run(ASave, Targets(), false);
            else if (k == Keys.A) SelectAll(true);
            else if (k == Keys.Tab)
            {
                int n = tabs.Count - 1, i = tabs.FindIndex(delegate(Tab t) { return t.Key == tab; });
                SetTab(tabs[(i + (shift ? n - 1 : 1)) % n].Key);
            }
            else return base.ProcessCmdKey(ref msg, keyData);
            return true;
        }
        if (k == Keys.Escape) { if (picked > 0) SelectAll(false); else if (find.Visible) ShowFind(false); else Close(); }
        else if (k == Keys.Left) MoveCur(-1, shift);
        else if (k == Keys.Right) MoveCur(1, shift);
        else if (k == Keys.Up) MoveCur(-cols, shift);
        else if (k == Keys.Down) MoveCur(cols, shift);
        else if (k == Keys.Space) { if (cur >= 0) Toggle(cur); }
        else if (k == Keys.Return) { if (cur >= 0 || picked > 0) Run(ACopy, Targets(), false); }
        else if (k == Keys.T) Run(AText, Targets(), shift);
        else if (k == Keys.G) Run(AGif, Targets(), false);
        else if (k == Keys.P) Run(APin, Targets(), false);
        else if (k == Keys.S) Run(AShare, Targets(), shift);
        else if (k == Keys.Delete) Run(ADelete, Targets(), false);
        else if (k == Keys.PageUp) ScrollTo(scroll - (View - headH));
        else if (k == Keys.PageDown) ScrollTo(scroll + (View - headH));
        else if (k == Keys.Home) ScrollTo(0);
        else if (k == Keys.End) ScrollTo(MaxScroll());
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    // ---- Zeichnen ----
    void DrawCard(Graphics g, int i, Rectangle r)
    {
        Item it = items[i];
        it.Seen = paints;
        bool isHot = i == hot, green = flashed.Contains(it);
        Ui.FillRound(g, isHot || it.Sel ? Ui.CardHot : Ui.Card, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), f * 0.5f);
        if (green || it.Sel || i == cur) Ui.EdgeRound(g, green ? Ui.Green : Ui.Accent, 2, r, f * 0.5f);
        else if (isHot) Ui.EdgeRound(g, Color.FromArgb(130, Ui.Accent), 1, r, f * 0.5f);
        Rectangle ta = new Rectangle(r.X + u, r.Y + u, tw, th);
        Ui.Box(g, Ui.Well, ta);
        if (IsText(it))
        {
            string text = TextOf(it);
            it.Dim = L.Chars(text.Length);
            if (text.Length > 600) text = text.Substring(0, 600);
            using (SolidBrush b = new SolidBrush(Ui.Text))
            using (StringFormat sf = new StringFormat(StringFormatFlags.LineLimit))
            {
                sf.Trimming = StringTrimming.EllipsisWord;
                g.DrawString(text, fontCap, b, new RectangleF(ta.X + 2 * f, ta.Y + u / 2f, tw - 2 * f - u, th - u), sf);
            }
        }
        else if (it.Thumb == null) Ask(it);
        else
        {
            Bitmap t = it.Thumb;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(t, new Rectangle(ta.X + (tw - t.Width) / 2, ta.Y + (th - t.Height) / 2, t.Width, t.Height), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }
        if (it.Cat != null && !tab.StartsWith("c"))                           // Kategorie als kleines Schild
        {
            string c = it.Cat.Length > 20 ? it.Cat.Substring(0, 19) + "…" : it.Cat;
            RectangleF p = new RectangleF(ta.X + 4, ta.Bottom - capH - 4, TextW(c, fontCap) + f, capH);
            Ui.FillRound(g, Ui.Black(190), p, capH / 2f);
            Ui.StrC(g, c, fontCap, Color.FromArgb(236, 236, 240), p);
        }
        if (isHot || it.Sel || picked > 0)
        {
            RectangleF c = RectangleF.Inflate(RingRect(r), -f * 0.35f, -f * 0.35f);
            Ui.Dot(g, it.Sel ? Ui.Accent : Ui.Black(isHot && onRing ? 200 : 130), c.X, c.Y, c.Width);
            Ui.Ring(g, Ui.White(isHot && onRing || it.Sel ? 255 : 170), 1.5f, c.X, c.Y, c.Width);
            if (it.Sel) Ui.Tick(g, Ui.OnAccent, Math.Max(1.6f, f / 8f), c);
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
        float x = (float)Math.Round(right - lw - u - cw), y = (titleH - capH) / 2;
        Ui.Cap(g, fontCap, cap, new RectangleF(x, y, cw, capH));
        Ui.Str(g, label, font, Ui.Sub, x + cw + u, y, capH);
        return x - f * 1.4f;
    }

    float HintW(Graphics g, string cap, string label)
    {
        return (float)Math.Ceiling(Ui.TextW(g, label, font)) + u + Ui.CapW(g, fontCap, cap, capH) + f * 1.4f;
    }

    void DrawHead(Graphics g, int cw)
    {
        Ui.Box(g, Ui.Panel, new RectangleF(0, 0, cw, headH));
        using (Pen line = new Pen(Ui.Rule, 1)) g.DrawLine(line, 0, headH - 0.5f, cw, headH - 0.5f);
        string head = L.History;
        Ui.Str(g, head, fontTitle, Ui.Text, f, 0, titleH);
        float left = f + (float)Math.Ceiling(Ui.TextW(g, head, fontTitle)) + 2 * f;

        float right = cw - f;
        string[] caps = new string[] { L.KeyEsc, L.CapRightClick, L.KeyCtrl + " + " + L.CapClick, L.CapClick, L.KeyCtrl + " + F" };
        string[] labels = new string[] { L.Close, L.Menu, L.Select, L.Copy, L.Find };
        for (int i = 0; i < caps.Length && !find.Visible; i++)
        {
            if (right - HintW(g, caps[i], labels[i]) + f * 1.4f < left) break;     // kein Platz mehr: Rest weglassen
            right = DrawHintRight(g, right, caps[i], labels[i]);
        }

        for (int i = 0; i < tabs.Count; i++)
        {
            Tab t = tabs[i];
            bool on = t.Key == tab;
            Color back = on ? Color.FromArgb(64, Ui.Accent) : i == hotTab ? Ui.CardHot : Ui.Card;
            if (cardDrag && i == hotTab) back = Ui.Accent;                         // hier fallen lassen
            Ui.FillRound(g, back, t.R, f * 0.5f);
            Ui.StrC(g, t.Name, font, cardDrag && i == hotTab ? Ui.OnAccent : on || i == hotTab ? Ui.Text : Ui.Sub, t.R);
        }
    }

    void DrawFoot(Graphics g, int cw)
    {
        Ui.Box(g, Ui.Panel, new RectangleF(0, View, cw, footH));
        using (Pen line = new Pen(Ui.Rule, 1)) g.DrawLine(line, 0, View + 0.5f, cw, View + 0.5f);
        if (picked > 0 && bar[0].X > f + TextW(L.Selected(picked), font)) Ui.Str(g, L.Selected(picked), font, Ui.Text, f, View, footH);
        List<Item> t = Picked();
        if (t.Count == 0 && cur >= 0 && cur < items.Count) t.Add(items[cur]);
        float pw = Math.Max(1.5f, f / 8f), s = f;
        for (int a = 0; a < ActCount; a++)
        {
            Rectangle r = bar[a];
            bool can = Can(a, t);
            RectangleF b = new RectangleF(r.X + 1.5f, r.Y + 1.5f, r.Width - 3, r.Height - 3);
            if (a == ACopy) Ui.FillRound(g, can ? Ui.Accent : Color.FromArgb(70, Ui.Accent), b, f * 0.35f);
            if (a == hotBar && can) Ui.FillRound(g, Ui.Hover(28), b, f * 0.35f);
            Color c = can ? (a == ACopy ? Ui.OnAccent : Ui.Text) : Color.FromArgb(80, Ui.Text);
            float x = r.X + (r.Width - s) / 2f, y = r.Y + (r.Height - s) / 2f;
            Ui.Icon(g, Icons[a], c, pw, x, y, s);
            if (a == AGif) Ui.IconGif(g, c, x, y, s);
        }
        Ui.CheckBox(g, Cfg.CloseAfter, Ui.Text, pw, new RectangleF(tickRect.X, tickRect.Y + (tickRect.Height - s) / 2f, s, s));
        Ui.Str(g, L.CloseAfter, fontCap, Ui.Text, tickRect.X + f * 1.5f, tickRect.Y, tickRect.Height);
        if (hotBar < 0) return;
        string tip = BarName(hotBar);
        int w = TextW(tip, font) + 2 * f;
        Rectangle tr = new Rectangle(Ui.Clamp(bar[hotBar].X + bar[hotBar].Width / 2 - w / 2, 4, Math.Max(4, cw - w - 4)), View - 2 * f - u, w, 2 * f);
        Ui.PanelBg(g, tr, f * 0.45f);
        Ui.StrC(g, tip, font, Ui.Text, tr);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        int cw = ClientSize.Width, ch = View;
        paints++;
        g.Clear(Ui.Panel);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (items.Count == 0)
        {
            float cy = headH + (ch - headH) / 2f;
            Ui.StrC(g, all.Count == 0 ? L.NoCaptures : find.TextLength > 0 ? L.NotFound : L.EmptyTab, fontTitle, Ui.Sub, new RectangleF(0, cy - f * 2.4f, cw, f * 2));
            if (all.Count == 0)
            {
                string l = L.StartCapture, key = Hot.Name;
                int kw = Ui.CapW(g, fontCap, key, capH);
                float lw = (float)Math.Ceiling(Ui.TextW(g, l, font));
                float x = (float)Math.Round((cw - kw - u - lw) / 2f), y = (float)Math.Round(cy + f * 0.2f);
                Ui.Cap(g, fontCap, key, new RectangleF(x, y, kw, capH));
                Ui.Str(g, l, font, Ui.Sub, x + kw + u, y, capH);
            }
            else if (tab.StartsWith("c") && find.TextLength == 0) Ui.StrC(g, L.DropHere, font, Ui.Sub, new RectangleF(0, cy, cw, f * 2));
        }
        for (int i = 0; i < items.Count; i++)
        {
            Rectangle r = CardRect(i);
            if (r.Bottom < headH || r.Y > View) continue;
            if (!Rectangle.Inflate(r, 3, 3).IntersectsWith(e.ClipRectangle)) continue;
            DrawCard(g, i, r);
        }
        if (banding && band.Width + band.Height > 6)
        {
            Ui.Box(g, Color.FromArgb(40, Ui.Accent), band);
            Ui.Frame(g, Ui.Accent, 1, band.X, band.Y, band.Width - 1, band.Height - 1);
        }
        DrawHead(g, cw);                                         // liegt ueber den gerollten Kacheln
        DrawFoot(g, cw);

        Rectangle tr = ThumbRect();
        if (!tr.IsEmpty)
        {
            Ui.FillRound(g, Ui.Hover(thumbDrag ? 110 : 60), tr, tr.Width / 2f);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        closed = true;
        base.OnFormClosed(e);
        flashTimer.Dispose();
        History.Changed = null;
        foreach (Item it in all) Drop(it);
        mg.Dispose();
        mbmp.Dispose();
        font.Dispose();
        fontCap.Dispose();
        fontTitle.Dispose();
    }
}

// Angehefteter Ausschnitt: randloses Fenster, immer vorn. Ziehen verschiebt, Mausrad vergroessert, Strg+C kopiert,
// Doppelklick, Rechtsklick oder Esc schliesst. Solange es nur dasteht, laeuft nichts.
sealed class PinForm : Form
{
    readonly Bitmap bmp;
    double scale = 1;
    int wheelAcc;
    bool moving;
    Point grab;

    // bmp gehoert ab hier dem Fenster
    public PinForm(Bitmap bmp, Point at)
    {
        this.bmp = bmp;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Text = "Snipshot";
        Cursor = Cursors.SizeAll;
        Bounds = new Rectangle(at, bmp.Size);
    }

    // Aus dem Verlauf: mittig, hoechstens gut halb so gross wie der Bildschirm
    public void Place(Rectangle wa, int offset)
    {
        scale = Math.Min(1.0, Math.Min(wa.Width * 0.6 / bmp.Width, wa.Height * 0.6 / bmp.Height));
        int w = Math.Max(1, (int)(bmp.Width * scale)), h = Math.Max(1, (int)(bmp.Height * scale));
        offset %= Math.Max(1, wa.Height / 5);
        Bounds = new Rectangle(wa.X + (wa.Width - w) / 2 + offset, wa.Y + (wa.Height - h) / 2 + offset, w, h);
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80; // TOOLWINDOW: nicht in Alt+Tab
            return cp;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        if (e.Button != MouseButtons.Left) return;
        if (e.Clicks == 2) { Close(); return; }
        moving = true;
        grab = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (moving) Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e) { moving = false; }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        wheelAcc += e.Delta;
        int n = wheelAcc / 120;
        wheelAcc -= n * 120;
        if (n == 0) return;
        double big = Math.Max(bmp.Width, bmp.Height);
        double s = scale * Math.Pow(1.1, n);
        s = Math.Max(Math.Min(1, 48 / big), Math.Min(Math.Max(1, Math.Min(8, 6000 / big)), s));
        if (Math.Abs(s - 1) < 0.04) s = 1;             // bei 100 % einrasten
        int w = Math.Max(1, (int)Math.Round(bmp.Width * s)), h = Math.Max(1, (int)Math.Round(bmp.Height * s));
        // der Punkt unter dem Mauszeiger bleibt stehen
        int x = Left + e.X - (int)Math.Round((double)e.X * w / Width), y = Top + e.Y - (int)Math.Round((double)e.Y * h / Height);
        scale = s;
        Bounds = new Rectangle(x, y, w, h);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == (Keys.Control | Keys.C))
        {
            try
            {
                Clip.SetImage(bmp, null);
                Toast.Popup(Screen.FromControl(this).Bounds, L.Copied);
            }
            catch (Exception ex) { MessageBox.Show(L.CopyFailed(ex.Message), "Snipshot"); }
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        int w = ClientSize.Width, h = ClientSize.Height;
        Ui.Scale(g, bmp, new Rectangle(0, 0, w, h), new Rectangle(0, 0, bmp.Width, bmp.Height), scale == 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear);
            g.PixelOffsetMode = PixelOffsetMode.Default;
        Ui.Frame(g, Ui.Mark, 1, 0, 0, w - 1, h - 1);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        bmp.Dispose();
        if (Gif.Sync != null) try { Gif.Sync.BeginInvoke((MethodInvoker)App.Trim); } catch { }
    }
}
// Kleines dunkles Fenster fuer eine Eingabe
public class DarkDialog : Form
{
    protected readonly int f, w, bh, bw;
    protected readonly Font font, big;

    protected DarkDialog(string title, float lines)
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f = Math.Max(13, Math.Min(wa.Width, wa.Height) / 88);
        font = Ui.Regular(f);
        big = Ui.Strong(f * 1.25f);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.Manual;
        MaximizeBox = false;
        MinimizeBox = false;
        Native.SetIcons(this);
        TopMost = true;
        BackColor = Ui.Panel;
        ForeColor = Ui.Text;
        Font = font;
        Text = title;
        w = f * 30;
        bh = (int)(f * 2.4f);
        bw = f * 11;
        ClientSize = new Size(w, (int)(f * lines) + bh);
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
    }

    protected Label MakeLabel(string text, Font ft, Color c, int y, int h, int w)
    {
        Label l = new Label();
        l.Text = text;
        l.Font = ft;
        l.ForeColor = c;
        l.TextAlign = ContentAlignment.MiddleCenter;
        l.UseMnemonic = false;
        l.Bounds = new Rectangle(0, y, w, h);
        Controls.Add(l);
        return l;
    }

    protected Button MakeButton(string text, int x, int y, int w, int h)
    {
        Button b = new Button();
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Ui.Border;
        b.FlatAppearance.MouseOverBackColor = Ui.Key;
        b.BackColor = Ui.Card;
        b.Bounds = new Rectangle(x, y, w, h);
        Controls.Add(b);
        return b;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitle(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        font.Dispose();
        big.Dispose();
    }
}

// Name einer Kategorie
sealed class NameForm : DarkDialog
{
    readonly TextBox box = new TextBox();
    public string Value { get { return box.Text; } }

    public NameForm(string title, string old) : base("Snipshot", 8)
    {
        MakeLabel(title, big, Ui.Text, f, f * 2, w);
        box.Text = old;
        box.MaxLength = 30;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.BackColor = Ui.Card;
        box.ForeColor = Ui.Text;
        box.Bounds = new Rectangle(f * 3, f * 4, w - f * 6, f * 2);
        Controls.Add(box);
        box.SelectAll();
        AcceptButton = MakeButton("OK", w / 2 - bw - f / 2, f * 7, bw, bh);
        CancelButton = MakeButton(L.Cancel, w / 2 + f / 2, f * 7, bw, bh);
        ((Button)AcceptButton).DialogResult = DialogResult.OK;
    }
}

// "Taste aendern": die naechste Taste oder Kombination wird genommen. Die Tasten liefert der Hook (App.HookCb).
sealed class HotkeyForm : DarkDialog
{
    readonly Func<int, int, string> take;     // uebernimmt die Taste und nennt den Text fuer den Hinweis; null: schon belegt
    readonly Label hint;

    public HotkeyForm(string title, string now, int resetVk, int resetMods, Func<int, int, string> take) : base(title, 12)
    {
        this.take = take;
        MakeLabel(L.KeyPress, big, Ui.Text, f * 2, f * 2, w);
        MakeLabel(now, font, Ui.Sub, f * 5, f * 2, w);
        hint = MakeLabel("", font, Ui.Warn, f * 15 / 2, f * 2, w);
        Button reset = MakeButton(L.KeyReset, w / 2 - bw - f / 2, f * 21 / 2, bw, bh);
        reset.Click += delegate { Take(resetVk, resetMods); };
        Button cancel = MakeButton(L.Cancel, w / 2 + f / 2, f * 21 / 2, bw, bh);
        cancel.Click += delegate { Close(); };
        CancelButton = cancel;
    }

    public void Got(int vk, int mods)
    {
        if (IsDisposed) return;
        int bad = Hot.Check(vk, mods);
        if (bad == 0) Take(vk, mods);
        else hint.Text = bad == 1 ? L.KeyNeedsMod : L.KeyTaken;
    }

    void Take(int vk, int mods)
    {
        string done = take(vk, mods);
        if (done == null) { hint.Text = L.KeyTaken; return; }
        Rectangle screen = Screen.FromControl(this).Bounds;
        Close();
        Toast.Popup(screen, done);
    }
}

// ---- Addons ----
// Ein Addon ist eine DLL im Ordner "Addons" neben Snipshot.exe mit einer Klasse, die von Addon erbt.
// Gebaut wird sie mit /r:Snipshot.exe (siehe build.ps1). Snipshot laedt sie beim Start; ohne den Ordner passiert nichts.
// Alle Aufrufe kommen auf dem UI-Thread. Farben und Zeichenhilfen stehen in Ui.
public abstract class Addon
{
    public abstract int Api { get; }               // immer: return AddonHost.Version;
    public abstract string Name { get; }           // Name in den Einstellungen, in der aktuellen Sprache
    public abstract void Start(AddonHost host);
    // Eigene Eintraege fuer den Bereich "Extras" der Einstellungen, jedes Mal neu: AddonHost.Toggle wird ein Schalter,
    // ein Eintrag mit Untermenue oder ohne ein Knopf
    public virtual void Menu(ToolStripItemCollection items) { }
    public virtual void LangChanged() { }
    public virtual void Installed() { }            // einmal, direkt nach dem Nachladen
    public virtual void Stop() { }                 // ausgeschaltet oder Snipshot endet: Fenster schliessen, speichern
}

// Was Snipshot einem Addon anbietet
public sealed class AddonHost
{
    public const int Version = 1;                  // hochzaehlen, wenn sich hier oder in Addon etwas Bestehendes aendert

    internal readonly string File;
    internal Addon Addon;
    internal string Error;
    internal int Vk, Mods, DefVk, DefMods;
    internal static Control Sync;
    internal static Action<AddonHost> AskKey;
    Action pressed;
    readonly Dictionary<string, string> set = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    internal AddonHost(string dll)
    {
        File = dll;
        try
        {
            if (System.IO.File.Exists(IniPath))
                foreach (string line in System.IO.File.ReadAllLines(IniPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) set[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
        }
        catch { }
    }

    string IniPath { get { return Path.ChangeExtension(File, ".ini"); } }

    // Sprache: 0 Deutsch, 1 English, 2 Español
    public int Lang { get { return L.Lang; } }

    // Eigener Ordner fuer Daten: Addons\<Name der DLL>. Anlegen muss ihn das Addon.
    public string Folder { get { return Path.Combine(Path.GetDirectoryName(File), Path.GetFileNameWithoutExtension(File)); } }

    // Einstellungen, einzeilig, in Addons\<Name der DLL>.ini
    public string Get(string key, string def)
    {
        string v;
        return set.TryGetValue(key, out v) ? v : def;
    }

    public void Set(string key, string value)
    {
        set[key] = value;
        try
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> k in set) lines.Add(k.Key + "=" + k.Value);
            System.IO.File.WriteAllLines(IniPath, lines.ToArray());
        }
        catch { }
    }

    // Eine Taste fuer das ganze System, Schreibweise "Win+Alt+V". Hat der Nutzer eine andere gewaehlt, gilt die.
    public void SetKey(string def, Action pressed)
    {
        if (!Hot.Read(def, out DefVk, out DefMods)) throw new ArgumentException(def);
        if (!Hot.Read(Get("Hotkey", def), out Vk, out Mods)) { Vk = DefVk; Mods = DefMods; }
        this.pressed = pressed;
    }

    public string KeyName { get { return Vk == 0 ? "" : Hot.NameOf(Vk, Mods); } }

    // Schalter fuer Menu; flip schaltet um
    public ToolStripMenuItem Toggle(string text, bool on, Action flip)
    {
        return new ToolStripMenuItem(text, null, delegate { flip(); }) { Checked = on, Tag = Flag };
    }
    internal static readonly object Flag = new object();

    // Etwas hat sich ausserhalb von Menu geaendert: offene Einstellungen lesen neu. Aus jedem Thread.
    public void Changed() { Post(Addons.Tell); }

    // Fenster "Taste aendern"
    public void ChangeKey() { if (Vk != 0) AskKey(this); }

    // Kurzer Hinweis unten auf dem Bildschirm mit dem Mauszeiger; done: gruener Haken, sonst blauer Punkt
    public void Say(string text, bool done) { Toast.Popup(Screen.FromPoint(Cursor.Position).Bounds, text, done); }

    // Aus einem anderen Thread auf den UI-Thread
    public void Post(Action what) { try { Sync.BeginInvoke(what); } catch { } }

    // Speicher freigeben, etwa nach dem Schliessen eines Fensters
    public void Trim() { Post(App.Trim); }

    internal void TakeKey(int vk, int mods)
    {
        Vk = vk;
        Mods = mods;
        Set("Hotkey", Hot.Store(vk, mods));
        Addons.Tell();
    }

    internal void Press()
    {
        if (pressed != null) try { pressed(); } catch (Exception ex) { Say(ex.Message, false); }
    }

    internal bool Old;                             // passt nicht zu dieser Version, siehe Pack.Old
    internal bool On { get { return Get("On", "1") != "0"; } }

    internal void Start()
    {
        Error = null;
        try
        {
            foreach (Type t in Assembly.LoadFrom(File).GetTypes())
                if (!t.IsAbstract && typeof(Addon).IsAssignableFrom(t)) { Addon = (Addon)Activator.CreateInstance(t); break; }
            if (Addon == null) throw new Exception("no Addon class");
            if (Addon.Api != Version) throw new Exception("API " + Addon.Api + " <> " + Version);
            Addon.Start(this);
        }
        catch (Exception ex)
        {
            Stop();
            ReflectionTypeLoadException many = ex as ReflectionTypeLoadException;
            Error = (many != null && many.LoaderExceptions.Length > 0 ? many.LoaderExceptions[0] : ex).Message;
        }
    }

    internal void Stop()
    {
        Addon a = Addon;
        Addon = null;
        Vk = 0;
        pressed = null;
        if (a != null) try { a.Stop(); } catch { }
    }

    internal void Turn(bool on)
    {
        if (on == (Addon != null)) return;
        Set("On", on ? "1" : "0");
        if (on) Start(); else Stop();
        Addons.Tell();
    }

    internal string Name { get { return Addon != null ? Addon.Name : Path.GetFileNameWithoutExtension(File); } }

    // Eintraege des laufenden Addons fuer die Einstellungen
    internal ContextMenuStrip Items()
    {
        ContextMenuStrip m = new ContextMenuStrip();
        try { Addon.Menu(m.Items); }
        catch (Exception ex) { Error = ex.Message; }
        string id = Path.GetFileNameWithoutExtension(File);
        if (Array.Exists(Packs.All, delegate(Pack p) { return p.Id == id; })) m.Items.Add(Help.Menu("snipshot-" + id.ToLowerInvariant()));
        return m;
    }
}

static class Addons
{
    static readonly List<AddonHost> all = new List<AddonHost>();
    public static Action Renew;                    // Einrichtung bei den Extras oeffnen
    public static Action Changed;                  // offene Einstellungen neu lesen
    public static void Tell() { if (Changed != null) Changed(); }
    public static AddonHost[] All { get { return all.ToArray(); } }

    // Im Hintergrund: passen die Extras noch zu dieser Version? found kommt je Version nur einmal.
    public static void Check(Action found)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            List<string> old = new List<string>();
            foreach (Pack p in Packs.All) if (p.Old) old.Add(p.Dll);
            if (old.Count == 0) return;
            Post(delegate
            {
                bool tell = false;
                foreach (string dll in old)
                {
                    AddonHost h = Of(dll);
                    if (h == null) continue;
                    h.Old = true;
                    if (!h.On || h.Get("Asked", "") == Packs.Tag) continue;
                    h.Set("Asked", Packs.Tag);
                    tell = true;
                }
                if (tell) found();
            });
        });
    }

    public static void Load(Control sync, Action<AddonHost> askKey)
    {
        AddonHost.Sync = sync;
        AddonHost.AskKey = askKey;
        string[] files;
        try { files = Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Addons"), "*.dll"); }
        catch { return; }                          // kein Ordner, keine Addons
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (string f in files)
        {
            AddonHost h = new AddonHost(f);
            all.Add(h);
            if (h.On) h.Start();
        }
    }

    public static AddonHost Of(string dll) { return all.Find(delegate(AddonHost h) { return string.Equals(h.File, dll, StringComparison.OrdinalIgnoreCase); }); }
    public static bool IsOn(string dll) { AddonHost h = Of(dll); return h != null && h.On; }
    // Gewaehlte Taste, auch wenn das Addon aus oder noch nicht da ist; sonst bleiben die uebergebenen Werte
    public static void ReadKey(string dll, ref int vk, ref int mods)
    {
        AddonHost h = Of(dll);
        int v, m;
        if (h != null && Hot.Read(h.Get("Hotkey", ""), out v, out m)) { vk = v; mods = m; }
    }
    public static void TakeKey(string dll, int vk, int mods) { AddonHost h = Of(dll); if (h != null && h.Addon != null) h.TakeKey(vk, mods); }
    public static void Turn(string dll, bool on) { AddonHost h = Of(dll); if (h != null) h.Turn(on); }
    public static void Post(Action what) { try { AddonHost.Sync.BeginInvoke(what); } catch { } }

    // Gerade nachgeladen: sofort starten. Liefert den Fehler oder null.
    public static string Installed(string dll)
    {
        AddonHost h = Of(dll);
        if (h == null) all.Add(h = new AddonHost(dll));
        h.Turn(true);
        if (h.Addon != null) try { h.Addon.Installed(); } catch (Exception ex) { return ex.Message; }
        return h.Error;
    }

    public static AddonHost Find(int vk)
    {
        foreach (AddonHost h in all) if (h.Vk == vk && vk != 0 && h.Mods == Hot.ModsDown()) return h;
        return null;
    }

    public static bool UsesKey(int vk, int mods, AddonHost except)
    {
        return all.Exists(delegate(AddonHost h) { return h != except && h.Vk == vk && h.Mods == mods; });
    }

    public static void LangChanged() { foreach (AddonHost h in all) if (h.Addon != null) try { h.Addon.LangChanged(); } catch { } }
    public static void StopAll() { foreach (AddonHost h in all) h.Stop(); }
}

// ---- Hilfe auf GitHub ----
// Oeffnet nur Seiten im Browser; Snipshot selbst schickt nichts. Jedes Extra hat sein eigenes Repo.
static class Help
{
    const string Owner = "https://github.com/dominikca32-maker/";
    public static Action<string> Open = delegate(string url) { try { using (Process.Start(url)) { } } catch { } };

    public static string Read(string repo) { return Owner + repo + "/blob/main/README" + (L.Lang == L.De ? ".de" : L.Lang == L.Es ? ".es" : "") + ".md"; }
    public static string Issue(string repo, string label) { return Owner + repo + "/issues/new?labels=" + label + "&body=" + Uri.EscapeDataString("\n\n---\nSnipshot " + Packs.Tag); }

    public static string Release(string tag) { return Owner + "snipshot/releases/tag/" + tag; }
    public static readonly string Latest = Owner + "snipshot/releases/latest";

    public static ToolStripMenuItem Menu(string repo)
    {
        ToolStripMenuItem top = new ToolStripMenuItem(L.Help);
        top.DropDownItems.Add(L.HelpRead, null, delegate { Open(Read(repo)); });
        top.DropDownItems.Add(L.HelpBug, null, delegate { Open(Issue(repo, "bug")); });
        top.DropDownItems.Add(L.HelpIdea, null, delegate { Open(Issue(repo, "enhancement")); });
        return top;
    }
}

// ---- Nach Updates suchen ----
// Fragt nur nach der Nummer des neuesten Releases: GitHub leitet "latest" auf dessen Seite um. Geladen und ersetzt wird nichts.
static class News
{
    public const int Idle = 0, Busy = 1, Current = 2, Newer = 3, Failed = 4;
    public static int State;
    public static string Tag;                      // neueste Version, wenn State == Newer
#if TEST
    public static Func<string> Source;             // Tests: Ziel der Umleitung ohne Internet
#endif

    // done laeuft auf dem UI-Thread
    public static void Check(Action done)
    {
        if (State == Busy) return;
        State = Busy;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string tag = null;
            try { tag = TagOf(Ask()); } catch { }
            Addons.Post(delegate
            {
                Tag = tag;
                State = tag == null ? Failed : Number(tag) > Number(Packs.Tag) ? Newer : Current;
                done();
            });
        });
    }

    static string Ask()
    {
#if TEST
        if (Source != null) return Source();
#endif
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;      // TLS 1.2
        HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Help.Latest);
        q.AllowAutoRedirect = false;
        q.UserAgent = "Snipshot";
        q.Timeout = q.ReadWriteTimeout = 15000;
        using (WebResponse a = q.GetResponse()) return a.Headers["Location"];
    }

    // Nur eine Nummer wie v1.3.0 zaehlt; die Adresse zum Oeffnen baut Snipshot daraus selbst
    public static string TagOf(string url)
    {
        string t = url == null ? "" : url.Substring(url.LastIndexOf('/') + 1);
        return System.Text.RegularExpressions.Regex.IsMatch(t, @"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") ? t : null;
    }

    static Version Number(string tag) { return new Version(tag.Substring(1)); }
}

// ---- Fuer Discord verkleinern ----
// Nur da, wenn das Extra "Shrink" an ist. Was schon passt, kommt gleich in die Zwischenablage; nur zu Grosses geht an sein Fenster.
static class Discord
{
    static string Dll { get { return Path.Combine(Packs.Folder, "Shrink.dll"); } }
    static string Dir { get { return Path.Combine(Packs.Folder, "Shrink"); } }
    static string Exe { get { return Path.Combine(Dir, "Snipshot-Shrink.exe"); } }
#if TEST
    static string Temp { get { return Path.Combine(Path.GetTempPath(), "Snipshot-Discord-Test"); } }      // nicht die Dateien des laufenden Snipshot anfassen
#else
    static string Temp { get { return Path.Combine(Path.GetTempPath(), "Snipshot-Discord"); } }
#endif
    public static bool On { get { AddonHost h = Addons.Of(Dll); return h != null && h.Addon != null && File.Exists(Exe); } }

    // Groesse, die im Fenster des Verkleinerers eingestellt ist (MB zu 1.000.000 Bytes)
    static long Limit
    {
        get
        {
            int mb = 20, n;
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(Dir, "shrink.ini")))
                    if (line.StartsWith("Target=") && int.TryParse(line.Substring(7), out n) && n >= 1 && n <= 1000) mb = n;
            }
            catch { }
            return mb * 1000000L;
        }
    }

    // true: liegt in der Zwischenablage; false: das Fenster des Verkleinerers ist offen und kopiert, sobald es fertig ist
    public static bool Copy(List<string> files)
    {
        long limit = Limit;
        if (files.TrueForAll(delegate(string p) { return new FileInfo(p).Length <= limit; })) { Clip.SetFiles(files); return true; }
        // Die Kopie entsteht neben ihrer Quelle; im Verlauf soll sie nicht auftauchen
        Clean();
        Directory.CreateDirectory(Temp);
        StringBuilder args = new StringBuilder();
        foreach (string p in files)
        {
            string use = p;
            if (new FileInfo(p).Length > limit) File.Copy(p, use = Path.Combine(Temp, Path.GetFileName(p)), true);
            args.Append('"').Append(use).Append("\" ");
        }
        using (Process.Start(new ProcessStartInfo(Exe, args.ToString()) { UseShellExecute = false })) { }
        return false;
    }

    // Beim Start und vor jeder neuen Kopie: alles weg, was nicht mehr in der Zwischenablage liegt.
    // Solange das Fenster des Verkleinerers offen ist, bleibt alles, es arbeitet noch damit.
    public static void Clean()
    {
        try
        {
            if (!Directory.Exists(Temp)) return;
            Mutex busy;
            if (Mutex.TryOpenExisting("SnipshotShrink", out busy)) { busy.Dispose(); return; }
            List<string> held = History.InClipboard();
            if (held == null) return;
            foreach (string p in Directory.GetFiles(Temp))
                if (!held.Exists(delegate(string h) { return string.Equals(h, p, StringComparison.OrdinalIgnoreCase); })) try { File.Delete(p); } catch { }
        }
        catch { }
    }

    // Auswahl am Teilen-Knopf
    public static ContextMenuStrip Menu(MethodInvoker discord, MethodInvoker windows)
    {
        ContextMenuStrip m = new ContextMenuStrip();
        m.Renderer = new DarkRenderer();
        Add(m, L.PackName("Shrink"), L.KeyShift + "+S", discord);
        Add(m, L.ShareWin, "S", windows);
        return m;
    }

    static void Add(ContextMenuStrip m, string text, string keys, MethodInvoker run)
    {
        ToolStripMenuItem i = new ToolStripMenuItem(text);
        i.ShortcutKeyDisplayString = keys;
        i.Click += delegate { run(); };
        m.Items.Add(i);
    }
}

// ---- Nachladen ----
// Extras liegen als einzelne Dateien im GitHub-Release von Snipshot und kommen nur, wenn man sie auswaehlt.
// Geladen wird nur ueber HTTPS von GitHub, und nur, was genau die Pruefsumme aus Packs.cs hat, landet auf der Platte.
sealed class Pack
{
    public string Id;
    public string[] Files = {};                         // "Datei Groesse SHA-256", die DLL zuletzt
    public string Dll { get { return Path.Combine(Packs.Folder, Id + ".dll"); } }
    public bool Here { get { return File.Exists(Dll); } }
    public bool Waits { get { return File.Exists(Dll + ".new"); } }      // geladen, wird beim naechsten Start getauscht

    // Da, aber nicht das, was zu dieser Version gehoert: aelter oder selbst gebaut. Getauscht wird nur auf Wunsch.
    public bool Old
    {
        get
        {
            if (!Here || Waits) return false;
            try { return !Array.TrueForAll(Files, delegate(string f) { return Packs.Matches(f, ""); }); }
            catch { return false; }
        }
    }

    public int Bytes
    {
        get
        {
            int n = 0;
            foreach (string f in Files) n += int.Parse(f.Split(' ')[1]);
            return n;
        }
    }
}

static partial class Packs
{
    public static string Folder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Addons"); } }
#if TEST
    public static Func<string, byte[]> Source;     // Tests: Dateien ohne Internet
#endif

    static string PathOf(string file) { return Path.Combine(Folder, file.Split(' ')[0].Replace('/', '\\')); }

    public static bool Matches(string file, string end)
    {
        string[] f = file.Split(' ');
        string p = PathOf(file) + end;
        return File.Exists(p) && Good(File.ReadAllBytes(p), int.Parse(f[1]), f[2]);
    }

    public static void SwapAll() { foreach (Pack p in All) try { Swap(p); } catch { } }

    // Setzt geladene Dateien (.new) ein, alle oder keine. false: eine alte ist gerade in Benutzung, dann beim naechsten Start.
    static bool Swap(Pack p)
    {
        if (!Array.TrueForAll(p.Files, delegate(string f) { return Matches(f, ".new"); }))
        {
            foreach (string f in p.Files) File.Delete(PathOf(f) + ".new");      // unvollstaendig oder fuer eine andere Version
            return true;
        }
        foreach (string f in p.Files)
            if (File.Exists(PathOf(f)))
                try { using (new FileStream(PathOf(f), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
        foreach (string f in p.Files)
        {
            File.Delete(PathOf(f));
            File.Move(PathOf(f) + ".new", PathOf(f));
        }
        return true;
    }

    // Laedt und prueft alles, bevor die erste Datei geschrieben wird. Laeuft in einem eigenen Thread.
    // Liefert false, wenn erst der naechste Start tauschen kann.
    public static bool Get(Pack p, Func<bool> stop)
    {
        byte[][] data = new byte[p.Files.Length][];
        for (int i = 0; i < data.Length; i++)
        {
            string[] f = p.Files[i].Split(' ');
            data[i] = Fetch(f[0].Substring(f[0].IndexOf('/') + 1), int.Parse(f[1]), stop);
            if (!Good(data[i], int.Parse(f[1]), f[2])) throw new InvalidDataException(L.BadSum(f[0]));
        }
        if (stop()) throw new OperationCanceledException();
        for (int i = 0; i < data.Length; i++)
        {
            string to = PathOf(p.Files[i]);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.WriteAllBytes(to + ".new", data[i]);
        }
        return Swap(p);
    }

    public static bool Good(byte[] b, int size, string sum)
    {
        if (b.Length != size) return false;
        using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create())
            return string.Equals(BitConverter.ToString(h.ComputeHash(b)).Replace("-", ""), sum, StringComparison.OrdinalIgnoreCase);
    }

    static byte[] Fetch(string name, int size, Func<bool> stop)
    {
#if TEST
        if (Source != null) return Source(name);
#endif
#if LOCALPACKS
        // Probefassung: die Dateien liegen neben der exe statt auf GitHub
        return File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Release", name));
#else
        return Download("https://github.com/dominikca32-maker/snipshot/releases/download/" + Tag + "/" + name, size, stop);
#endif
    }

    // Auch jede Weiterleitung muss HTTPS sein und bei GitHub bleiben. Liest hoechstens ein Byte mehr als erwartet.
    public static byte[] Download(string url, int size, Func<bool> stop)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;      // TLS 1.2
        for (int hop = 0; hop < 6; hop++)
        {
            Uri u = new Uri(url);
            if (u.Scheme != "https" || !(u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com"))) throw new WebException(u.Host);
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u);
            q.AllowAutoRedirect = false;
            q.UserAgent = "Snipshot";
            q.Timeout = q.ReadWriteTimeout = 15000;
            using (HttpWebResponse a = (HttpWebResponse)q.GetResponse())
            {
                if ((int)a.StatusCode >= 300)
                {
                    url = new Uri(u, a.Headers["Location"]).AbsoluteUri;
                    continue;
                }
                using (Stream s = a.GetResponseStream())
                {
                    byte[] b = new byte[size + 1];
                    int n = 0, r;
                    while (n < b.Length && (r = s.Read(b, n, b.Length - n)) > 0)
                    {
                        n += r;
                        if (stop()) throw new OperationCanceledException();
                    }
                    Array.Resize(ref b, n);
                    return b;
                }
            }
        }
        throw new WebException("redirect");
    }
}

// Gefuehrter Test: Maske und Verlauf melden, was der Nutzer gerade getan hat
static class Tour
{
    public const int Refresh = -1, Snap = 0, Wheel = 1, Area = 2, Copy = 3, Space = 4, Mark = 5, Paste = 6;
    public static Overlay Mask;                    // offene Maske
    public static int Now = Refresh;               // Schritt, der in der Maske gerade dran ist
    public static bool Busy;                       // Aufnahme laeuft
    public static Action<int> Did;
    public static Action Began;
    public static void Tell(int what) { if (Did != null) Did(what); }
}

// ---- Gezeichnete Fenster ----
// Gemeinsames von Einrichtung und Einstellungen. Alles ist gezeichnet; Paint sammelt dabei die anklickbaren Flaechen (Spot).
abstract class DrawnForm : Form
{
    protected sealed class Spot { public RectangleF R; public string Id; public Action Do; }

    protected readonly List<Spot> spots = new List<Spot>();
    protected readonly StringFormat wrap = new StringFormat(StringFormat.GenericTypographic);
    protected readonly int f, w, h, pad;
    protected Font font, strong, big, small;
    protected string hot, focus;
    protected volatile bool gone;

    // Groesse in Schrifthoehen. Am Ende des eigenen Konstruktors Dress aufrufen.
    protected DrawnForm(int wide, int high)
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f = Math.Max(13, Math.Min(wa.Width, wa.Height) / 80);
        pad = f * 5 / 2;
        w = f * wide;
        h = f * high;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        StartPosition = FormStartPosition.Manual;
        MaximizeBox = false;
        Native.SetIcons(this);
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        ClientSize = new Size(w, h);
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + Math.Max(0, (wa.Height - Height) / 2));
    }

    protected abstract string Title { get; }

    // Farben, Schriften und Titel; auch nach einem Wechsel von Design oder Sprache
    public virtual void Dress()
    {
        Font[] old = { font, strong, big, small };
        font = Ui.Regular(f);
        strong = Ui.Strong(f * 1.1f);
        big = Ui.Strong(f * 1.8f);
        small = Ui.Regular(f * 0.88f);
        foreach (Font o in old) if (o != null) o.Dispose();
        BackColor = Ui.Panel;
        Text = Title;
        if (IsHandleCreated) Ui.DarkTitle(Handle);
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Ui.DarkTitle(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        gone = true;
        base.OnFormClosed(e);
        foreach (Font o in new Font[] { font, strong, big, small }) o.Dispose();
        wrap.Dispose();
    }

    // Alle Designs als kleine Fenster, drei je Zeile; liefert die untere Kante
    protected float Looks(Graphics g, float x, float y, float width, float ch, Action<Theme> pick)
    {
        const int cols = 3;
        float gap = f, cw = (width - (cols - 1) * gap) / cols, end = y;
        for (int i = 0; i < Theme.All.Length; i++)
        {
            Theme t = Theme.All[i];
            RectangleF r = new RectangleF(x + i % cols * (cw + gap), y + i / cols * (ch + gap), cw, ch);
            Card(g, r, "look" + i, Theme.Now == t, delegate { pick(t); });
            Sample(g, t, new RectangleF(r.X + f * 0.7f, r.Y + f * 0.7f, cw - f * 1.4f, ch - f * 3.2f));
            Ui.Str(g, t.Name, font, Ui.Text, r.X + f, r.Bottom - f * 2.3f, f * 2);
            end = r.Bottom;
        }
        return end;
    }

    // Kleines Fenster in den Farben des Designs
    protected void Sample(Graphics g, Theme t, RectangleF r)
    {
        if (t.FollowsPc) t.FromWindows();
        Color[] c = Array.ConvertAll(t.Colors.Split(' '), delegate(string x) { return ColorTranslator.FromHtml("#" + x); });
        float rad = f * 0.5f * t.Shape, x0 = r.X + f * 0.8f;
        Fill(g, c[0], r, rad);
        using (GraphicsPath p = Ui.Round(r, rad)) using (Pen e = new Pen(c[14], 1)) g.DrawPath(e, p);
        using (Font a = new Font(t.FaceStrong, f * 1.5f, GraphicsUnit.Pixel)) Ui.Str(g, "Aa", a, c[4], x0, r.Y + f * 0.5f, f * 2);
        Fill(g, c[1], new RectangleF(x0, r.Y + f * 2.9f, r.Width - f * 1.6f, f * 1.3f), rad * 0.6f);
        Fill(g, c[5], new RectangleF(x0 + f * 0.5f, r.Y + f * 3.4f, r.Width * 0.4f, f * 0.3f), 0);
        RectangleF b = new RectangleF(r.Right - f * 4.6f, r.Bottom - f * 2.1f, f * 3.8f, f * 1.4f);
        Fill(g, c[6], b, rad * 0.6f);
        Fill(g, c[7], new RectangleF(b.X + f, b.Y + f * 0.55f, b.Width - 2 * f, f * 0.3f), 0);
        Ui.Dot(g, c[10], x0, b.Y + f * 0.3f, f * 0.8f);
        Ui.Dot(g, c[9], x0 + f * 1.2f, b.Y + f * 0.3f, f * 0.8f);
    }

    protected static void Fill(Graphics g, Color c, RectangleF r, float rad)
    {
        using (GraphicsPath p = Ui.Round(r, rad)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
    }

    // Knopf, rechtsbuendig an right; liefert seine linke Kante
    protected float Btn(Graphics g, string text, string id, float right, float y, float bh, bool main, Action what)
    {
        float bw = Math.Max(f * 8, Ui.TextW(g, text, font) + f * 3);
        RectangleF r = new RectangleF(right - bw, y, bw, bh);
        Ui.FillRound(g, main ? Ui.Accent : Ui.Card, r, f * 0.5f);
        if (hot == id) Ui.FillRound(g, Ui.Hover(28), r, f * 0.5f);
        if (!main) Ui.EdgeRound(g, Ui.Border, 1, r, f * 0.5f);
        Ui.StrC(g, text, font, main ? Ui.OnAccent : Ui.Text, r);
        Add(g, r, id, what);
        return r.X;
    }

    protected void Card(Graphics g, RectangleF r, string id, bool on, Action what)
    {
        Ui.FillRound(g, hot == id ? Ui.CardHot : Ui.Card, r, f * 0.6f);
        Ui.EdgeRound(g, on ? Ui.Accent : Ui.Edge(26), on ? 2 : 1, r, f * 0.6f);
        Add(g, r, id, what);
    }

    protected void Add(Graphics g, RectangleF r, string id, Action what)
    {
        spots.Add(new Spot { R = r, Id = id, Do = what });
        if (focus == id) Ui.EdgeRound(g, Ui.Text, 1.5f, RectangleF.Inflate(r, f * 0.25f, f * 0.25f), f * 0.7f);
    }

    protected void Wrap(Graphics g, string s, Font ft, Color c, RectangleF r)
    {
        using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, ft, b, r, wrap);
    }

    // ---- Bedienen ----
    protected virtual Spot SpotAt(Point p) { return spots.FindLast(delegate(Spot s) { return s.R.Contains(p); }); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Spot s = SpotAt(e.Location);
        string id = s == null ? null : s.Id;
        if (id == hot) return;
        hot = id;
        Cursor = s == null ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { hot = null; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Spot s = e.Button == MouseButtons.Left ? SpotAt(e.Location) : null;
        focus = null;
        if (s != null) s.Do();
        if (!gone) Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        int at = spots.FindIndex(delegate(Spot s) { return s.Id == focus; }), n = spots.Count;
        if (k == Keys.Escape) Close();
        else if ((k == Keys.Enter || k == Keys.Space) && at >= 0) spots[at].Do();
        else if (n > 0 && (k == Keys.Tab || k == Keys.Down || k == Keys.Right)) focus = spots[(at + 1) % n].Id;
        else if (n > 0 && (k == (Keys.Tab | Keys.Shift) || k == Keys.Up || k == Keys.Left)) focus = spots[at < 0 ? n - 1 : (at + n - 1) % n].Id;
        else return base.ProcessCmdKey(ref m, k);
        if (!gone) Invalidate();
        return true;
    }
}

// ---- Einrichtung ----
// Beim ersten Start und in den Einstellungen: gefuehrter Test (oder gleich weiter), Design, Extras.
sealed class SetupForm : DrawnForm
{
    public Action AskKey;                          // Fenster "Taste aendern" fuer die Aufnahmetaste
    public Action OpenSettings;
    public Action<AddonHost, string, int, int, Action<int, int>> AskAddonKey;
    public Action<Theme> Pick;                     // Design gewaehlt
    readonly bool[] want = new bool[Packs.All.Length], old = new bool[Packs.All.Length], renew = new bool[Packs.All.Length];
    readonly bool first = !Cfg.Setup;    // erste Einrichtung
    bool? auto;                          // Haken "Mit Windows starten", sobald ihn jemand anfasst
    // Beim ersten Mal vorausgewaehlt, spaeter der wirkliche Stand. Eingetragen wird erst mit "Fertig".
    bool Auto { get { return auto ?? (first || App.AutostartOn()); } }
    bool? news;                          // Haken "Beim Start nach Updates suchen", gilt ebenso erst mit "Fertig"
    bool Asks { get { return news ?? Cfg.Updates; } }
    int keyVk = 0x56, keyMods = Hot.Win; // Taste fuer den Zwischenablage-Verlauf
    int page;                                      // 0 Auswahl, 1 Design, 2 Tasten, 3 gefuehrter Test, 4 Extras, 5 Schluss
    bool guided;
#if TEST
    public static int Still = -1;                  // Tests halten die Bewegung an
    static int Clock { get { return Still >= 0 ? Still : Environment.TickCount; } }
#else
    static int Clock { get { return Environment.TickCount; } }
#endif
    int part;                                      // im Test: 0 und 1 selbst ausprobieren, 2 einfuegen, 3 bis 5 Rundgang durch die Knopfleiste
    List<Image> pasted;                            // eingefuegte Bilder (verkleinert), null = noch nicht eingefuegt
    int pastedAll;                                 // wie viele es wirklich sind
    readonly bool[] did = new bool[8];                // vier Schritte je Uebungsseite
    readonly System.Windows.Forms.Timer ball = new System.Windows.Forms.Timer();
    Toast hint;
    string hintText;
    string busy, error;

    protected override string Title { get { return L.SetupTitle; } }

    public SetupForm() : base(50, 36)
    {
        for (int i = 0; i < want.Length; i++) want[i] = Addons.IsOn(Packs.All[i].Dll) || first && Best(Packs.All[i]) && !Packs.All[i].Here;      // Empfohlenes beim ersten Mal; Abgeschaltetes bleibt aus
        Addons.ReadKey(ClipDll, ref keyVk, ref keyMods);
        ball.Interval = 40;
        ball.Tick += delegate
        {
            if (Tour.Mask != null || WindowState == FormWindowState.Minimized) return;      // niemand sieht hin
            Invalidate(Rectangle.Ceiling(part == 2 ? Field : Lane));
            if (part < 2 && Turn >= 0) Invalidate(Rectangle.Ceiling(RowOf(Turn)));
        };
        Tour.Did = Done;
        Tour.Began = delegate { if (page != 3) return; Refresh(); Native.DwmFlush(); };
        for (int i = 0; i < old.Length; i++) old[i] = Packs.All[i].Old;
        Dress();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        gone = true;
        Tour.Did = null;
        Tour.Began = null;
        ShowHint(false);
        DropPasted();
        ball.Dispose();
        base.OnFormClosed(e);
    }

    // ---- Zeichnen ----
    protected override void OnPaint(PaintEventArgs pe)
    {
        Graphics g = pe.Graphics;
        g.Clear(Ui.Panel);
        Ui.Soft(g);
        spots.Clear();
        string[] title = { L.SetupHello, L.SetupLook, L.KeysTitle, L.TourTitle, L.SetupExtras, L.EndTitle },
            sub = { L.SetupHelloSub, L.SetupLookSub, L.KeysSub, At == 4 ? (part == 0 ? L.TourNext : L.TourDone) : At > 0 && !Copied && Tour.Mask == null ? L.TourAgain : L.TourSub, L.SetupExtrasSub, L.EndSub };
        if (page == 3 && part == 1) title[3] = L.TourTitle2;
        if (page == 3 && part == 2) { title[3] = L.PasteTitle; sub[3] = L.PasteSub; }
        if (page == 3 && part > 2) { title[3] = L.TourBar[4 * part - 12]; sub[3] = L.TourHover; }
        Ui.Str(g, title[page], big, Ui.Text, pad, f * 1.6f, f * 3);
        Ui.Str(g, sub[page], font, Ui.Sub, pad, f * 4.4f, f * 2);
        if (page == 0) PaintStart(g); else if (page == 1) PaintLooks(g); else if (page == 2) PaintAsk(g); else if (page == 4) PaintExtras(g); else if (page == 5) PaintEnd(g); else if (part < 2) PaintTour(g); else if (part == 2) PaintPaste(g); else PaintRound(g);
        PaintFoot(g);
    }

    void PaintStart(Graphics g)
    {
        string[] t = { L.SetupTour, L.SetupTourText, L.SetupPro, L.SetupProText };
        for (int i = 0; i < 2; i++)
        {
            bool tour = i == 0;
            RectangleF r = new RectangleF(pad, f * (8 + i * 9.5f), w - 2 * pad, f * 8.3f);
            Card(g, r, "way" + i, false, delegate { Choose(tour); });
            Ui.Str(g, t[2 * i], strong, Ui.Text, r.X + f * 1.6f, r.Y + f * 1.4f, f * 2);
            Wrap(g, t[2 * i + 1], font, Ui.Sub, new RectangleF(r.X + f * 1.6f, r.Y + f * 3.8f, r.Width - f * 3.2f, f * 4));
        }
    }

    // Aufnahmetaste mit "Aendern"; die fuer den Verlauf haengt an ihr
    void PaintAsk(Graphics g)
    {
        for (int i = 0; i < (Hot.HistoryKey ? 2 : 1); i++)
        {
            RectangleF r = new RectangleF(pad, f * (8 + i * 6.4f), w - 2 * pad, f * 5.4f);
            float mid = r.Y + r.Height / 2, tx = r.X + f * 15.4f;
            Ui.FillRound(g, Ui.Card, r, f * 0.6f);
            Ui.EdgeRound(g, Ui.Edge(26), 1, r, f * 0.6f);
            PaintCombo(g, i == 0 ? Hot.Name : Hot.HistoryName, r.X + f * 1.6f, mid, 0);
            Ui.Str(g, i == 0 ? L.KeysSnap : L.KeysHist, strong, Ui.Text, tx, mid - f, f * 2);
            if (i == 0) Btn(g, L.KeysChange, "change", r.Right - f * 1.4f, mid - f * 1.25f, f * 2.5f, false, AskKey);
            else Ui.Str(g, L.KeysFollow, small, Ui.Sub, r.Right - f * 1.4f - Ui.TextW(g, L.KeysFollow, small), mid - f, f * 2);
        }
    }

    // Schluss: womit es losgeht, wo Snipshot steckt und ob es nach einem Neustart wieder da ist
    void PaintEnd(Graphics g)
    {
        for (int i = 0; i < 2; i++)
        {
            RectangleF r = new RectangleF(pad, f * (i == 0 ? 7.2f : 12.4f), w - 2 * pad, f * (i == 0 ? 4.4f : 7.4f));
            float mid = r.Y + r.Height / 2, tx = r.X + f * 15.4f, box = f * 3.2f;
            Ui.FillRound(g, Ui.Card, r, f * 0.6f);
            Ui.EdgeRound(g, Ui.Edge(26), 1, r, f * 0.6f);
            if (i == 0) { PaintCombo(g, Hot.Name, r.X + f * 1.6f, mid, 0); Ui.Str(g, L.EndSnap, strong, Ui.Text, tx, mid - f, f * 2); continue; }
            IntPtr icon = Native.AppIcon((int)box);
            if (icon != IntPtr.Zero) using (Icon o = Icon.FromHandle(icon)) g.DrawIcon(o, new Rectangle((int)(r.X + f * 1.6f), (int)(mid - box / 2), (int)box, (int)box));
            float edge = Btn(g, L.Settings, "settings", r.Right - f * 1.4f, mid - f * 1.25f, f * 2.5f, false, OpenSettings);
            Ui.Str(g, L.EndTray, strong, Ui.Text, tx, r.Y + f * 0.7f, f * 2);
            Wrap(g, L.EndTrayText, small, Ui.Sub, new RectangleF(tx, r.Y + f * 2.8f, edge - f - tx, f * 4.4f));
        }
        EndTick(g, 20.6f, "auto", Auto, L.Autostart, L.EndAuto, delegate { auto = !Auto; });
        EndTick(g, 26, "news", Asks, L.UpdateAuto, L.UpdateAutoText, delegate { news = !Asks; });
    }

    void EndTick(Graphics g, float y, string id, bool on, string text, string sub, Action flip)
    {
        RectangleF a = new RectangleF(pad, f * y, w - 2 * pad, f * 4.6f);
        float my = a.Y + a.Height / 2, ax = a.X + f * 15.4f;
        Card(g, a, id, on, flip);
        Ui.CheckBox(g, on, Ui.Sub, Math.Max(1.5f, f / 9f), new RectangleF(a.X + f * 2.45f, my - f * 0.75f, f * 1.5f, f * 1.5f));
        Ui.Str(g, text, strong, Ui.Text, ax, my - f * 1.9f, f * 2);
        Ui.Str(g, sub, small, Ui.Sub, ax, my + f * 0.1f, f * 1.6f);
    }

    // ---- Gefuehrter Test ----
    static readonly int[] Steps = { Tour.Snap, Tour.Wheel, Tour.Area, Tour.Copy, Tour.Snap, Tour.Mark, Tour.Space, Tour.Copy };
    int Base { get { return part == 1 ? 4 : 0; } }
    int At { get { int i = Array.IndexOf(did, false, Base, 4); return i < 0 ? 4 : i - Base; } }       // aktueller Schritt der Seite, 4 = fertig
    bool Copied { get { return did[Base + 3]; } }
    // Hervorgehobene Zeile: ohne Maske geht es immer mit einer Aufnahme weiter. Waehrend der Aufnahme keine, das Bild wuerde sie behalten.
    int Turn { get { return Tour.Busy || Tour.Mask != null || At == 4 ? -1 : 0; } }
    RectangleF Lane { get { return new RectangleF(pad, f * 27.2f, w - 2 * pad, f * 3.6f); } }

    RectangleF RowOf(int i) { return new RectangleF(pad, f * (7.2f + i * 4.8f), w - 2 * pad, f * 4.4f); }

    static string KeyOf(int what)
    {
        return what == Tour.Snap ? Hot.Name : what == Tour.Wheel ? L.CapWheel : what == Tour.Area ? L.CapDrag : what == Tour.Copy ? L.KeyCtrl + "+C"
            : what == Tour.Mark ? L.CapMiddle : what == Tour.Paste ? L.KeyCtrl + "+V" : L.KeySpace;
    }

    void PaintTour(Graphics g)
    {
        float tx = pad + f * 15.4f;
        for (int i = 0; i < 4; i++)
        {
            bool now = i == Turn, ok = did[Base + i];
            RectangleF r = RowOf(i);
            float mid = r.Y + r.Height / 2;
            if (now) { Ui.FillRound(g, Color.FromArgb(36, Ui.Accent), r, f * 0.5f); Ui.EdgeRound(g, Ui.Accent, 1.5f, r, f * 0.5f); }
            RectangleF c = new RectangleF(pad + f * 0.9f, mid - f * 0.7f, f * 1.4f, f * 1.4f);
            if (ok) { Ui.Dot(g, Ui.Green, c.X, c.Y, c.Width); Ui.Tick(g, Color.FromArgb(16, 40, 26), Math.Max(1.6f, f / 8f), c); }
            else Ui.Ring(g, now ? Ui.Accent : Ui.Sub, 1.5f, c.X, c.Y, c.Width);
            int what = Steps[Base + i];
            PaintKeys(g, what, pad + f * 3, mid, now ? Clock % 1600 / 1600f : 0);
            Ui.Str(g, L.Tour[2 * (Base + i)], strong, ok ? Ui.Sub : Ui.Text, tx, mid - f * 1.8f, f * 1.8f);
            Ui.Str(g, L.Tour[2 * (Base + i) + 1], small, Ui.Sub, tx, mid + f * 0.1f, f * 1.6f);
        }
        // Ein Ball rollt jede Sekunde einmal durch den Ring: etwas, das man im richtigen Moment erwischen will
        RectangleF l = Lane;
        float d = f * 1.6f, cy = l.Y + l.Height / 2, x = (float)(l.X + l.Width / 2 + Math.Sin(Clock % 2000 / 1000.0 * Math.PI) * (l.Width / 2 - d));
        Ui.FillRound(g, Ui.Well, l, f * 0.5f);
        Ui.Ring(g, Ui.Sub, 2, l.X + l.Width / 2 - f * 1.3f, cy - f * 1.3f, f * 2.6f);
        Ui.Dot(g, Ui.Mark, x - d / 2, cy - d / 2, d);
    }

    // ---- Tasten und Maus als Koerper, nur mit Verlaeufen gezeichnet. t: 0 = ruhig, sonst Zeit im Ablauf (0 bis 1) ----
    static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

    // Wie weit etwas gedrueckt ist: ab from hinunter, bis 0.7 gehalten, dann wieder hoch
    static float Push(float t, float from)
    {
        float v = Math.Max(0, Math.Min(1, Math.Min((t - from) / 0.08f, (0.8f - t) / 0.1f)));
        return v * v * (3 - 2 * v);
    }

    void PaintKeys(Graphics g, int what, float x, float mid, float t)
    {
        string text = KeyOf(what);
        if (what == Tour.Wheel || what == Tour.Area || what == Tour.Mark)
        {
            float go = what == Tour.Area ? Ease((t - 0.15f) / 0.45f) * Ease((1 - t) / 0.1f) : 0;     // ziehen, halten, zurueck
            if (what == Tour.Area && t == 0) go = 1;
            Mouse3(g, x + f * (1.5f + (what == Tour.Area ? 0.9f * go - 0.2f : 0)), mid + (what == Tour.Area ? f * (0.3f * go - 0.15f) : 0), what, t);
            float tw = Ui.TextW(g, text, small);
            if (what == Tour.Mark) { Ui.Str(g, text, small, Ui.Text, x + f * 3.3f, mid - f, f * 2); return; }
            RectangleF s = new RectangleF(x + f * 4.6f, mid - f * 1.6f, f * 7, f * 3.2f);
            if (what == Tour.Area)                                                     // der Rahmen waechst mit der Maus
            {
                RectangleF q = new RectangleF(s.X, s.Y, Math.Max(f * 0.3f, s.Width * go), Math.Max(f * 0.2f, s.Height * go));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(46, Ui.Accent))) g.FillRectangle(b, q);
                using (Pen p = new Pen(Ui.Accent, Math.Max(1.5f, f / 10f))) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height);
                Ui.Str(g, text, small, Ui.Text, s.X + (s.Width - tw) / 2, mid - f, f * 2);
                return;
            }
            // Kleine Bilderleiste: ihr Abspielkopf laeuft mit dem Rad
            Ui.Str(g, text, small, Ui.Text, s.X, mid - f * 1.9f, f * 2);
            float cy = mid + f * 1.05f, bar = Math.Max(2, f / 6f), hx = s.X + s.Width * (0.5f + 0.42f * (float)Math.Sin(t * Math.PI * 2));
            Ui.FillRound(g, Ui.Hover(50), new RectangleF(s.X, cy - bar / 2, s.Width, bar), bar / 2);
            for (int i = 0; i < 9; i++) Ui.Box(g, Ui.Hover(120), new RectangleF(s.X + (s.Width - bar) * i / 8, cy - f * 0.4f, bar, f * 0.8f));
            Ui.FillRound(g, Ui.Accent, new RectangleF(hx - bar, cy - f * 0.65f, bar * 2, f * 1.3f), bar);
            Ui.Dot(g, Ui.Accent, hx - f * 0.32f, cy - f * 1.05f, f * 0.64f);
            return;
        }
        if (what == Tour.Space)                                                    // breite Taste, die lange unten bleibt
        {
            Key3(g, small, text, new RectangleF(x, mid - f * 1.25f, f * 11.5f, f * 2.5f), Push(t, 0.1f));
            return;
        }
        PaintCombo(g, text, x, mid, t);
    }

    void PaintCombo(Graphics g, string text, float x, float mid, float t)
    {
        string[] keys = text.Split('+');
        float all = 0, kh = f * 2.5f;
        foreach (string k in keys) all += Ui.CapW(g, small, k, kh) + f * 0.4f;
        if (all > f * 12.2f) keys = new string[] { text };
        for (int i = 0; i < keys.Length; i++)
        {
            float kw = Ui.CapW(g, small, keys[i], kh);
            Key3(g, small, keys[i], new RectangleF(x, mid - kh / 2, kw, kh), Push(t, 0.3f + 0.12f * i));      // erst Strg, dann die Taste
            x += kw + f * 0.4f;
        }
    }

    // Tastenkappe von schraeg oben: Sockel, schraege Flanken, Oberseite; down: 0 oben, 1 gedrueckt
    void Key3(Graphics g, Font ft, string s, RectangleF r, float down)
    {
        Color top = Mix(Ui.Key, Color.White, 0.13f), side = Mix(Ui.Key, Color.Black, Theme.Now.Light ? 0.2f : 0.35f);
        if (down > 0) { top = Mix(top, Ui.Accent, 0.55f * down); side = Mix(side, Ui.Accent, 0.4f * down); }
        float rad = f * 0.45f, dy = f * 0.32f * down;
        Ui.FillRound(g, Ui.Black(Theme.Now.Light ? 40 : 110), new RectangleF(r.X - f * 0.05f, r.Y + f * 0.35f, r.Width + f * 0.1f, r.Height - f * 0.1f), rad);
        RectangleF b = new RectangleF(r.X, r.Y + dy, r.Width, r.Height - dy);
        Shade(g, b, rad, Mix(side, Color.White, 0.12f), Mix(side, Color.Black, 0.25f), 90);
        Ui.EdgeRound(g, Ui.Edge(26), 1, b, rad);
        RectangleF c = new RectangleF(b.X + f * 0.24f, b.Y + f * 0.1f, b.Width - f * 0.48f, r.Height - f * 0.72f);
        Shade(g, c, rad * 0.8f, top, Mix(top, Color.Black, 0.14f), 60);
        Ui.EdgeRound(g, Ui.White(Theme.Now.Light ? 200 : 46), 1, c, rad * 0.8f);
        Ui.StrC(g, s, ft, Ui.Text, c);
    }

    static void Shade(Graphics g, RectangleF r, float rad, Color a, Color b, float angle)
    {
        using (LinearGradientBrush br = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), a, b, angle)) Ui.FillRound(g, br, r, rad);
    }

    static float Ease(float v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }

    // Umriss der Maus um den Nullpunkt: vorn schmaler, leichte Taille, breiter Handballen
    static GraphicsPath MouseBody(float w, float h)
    {
        GraphicsPath p = new GraphicsPath();
        p.AddBezier(0, -0.5f * h, 0.3f * w, -0.5f * h, 0.45f * w, -0.45f * h, 0.46f * w, -0.24f * h);
        p.AddBezier(0.46f * w, -0.24f * h, 0.47f * w, -0.06f * h, 0.42f * w, 0, 0.46f * w, 0.16f * h);
        p.AddBezier(0.46f * w, 0.16f * h, 0.52f * w, 0.4f * h, 0.27f * w, 0.5f * h, 0, 0.5f * h);
        p.AddBezier(0, 0.5f * h, -0.27f * w, 0.5f * h, -0.52f * w, 0.4f * h, -0.46f * w, 0.16f * h);
        p.AddBezier(-0.46f * w, 0.16f * h, -0.42f * w, 0, -0.47f * w, -0.06f * h, -0.46f * w, -0.24f * h);
        p.AddBezier(-0.46f * w, -0.24f * h, -0.45f * w, -0.45f * h, -0.3f * w, -0.5f * h, 0, -0.5f * h);
        p.CloseFigure();
        return p;
    }

    // Eine der beiden Tasten als eigenes Teil mit Fuge; side: -1 links, 1 rechts
    static GraphicsPath MouseKey(float w, float h, int side)
    {
        GraphicsPath p = new GraphicsPath();
        float s = side;
        p.AddBezier(s * 0.035f * w, -0.475f * h, s * 0.28f * w, -0.475f * h, s * 0.41f * w, -0.43f * h, s * 0.425f * w, -0.24f * h);
        p.AddBezier(s * 0.425f * w, -0.24f * h, s * 0.43f * w, -0.16f * h, s * 0.42f * w, -0.1f * h, s * 0.4f * w, -0.05f * h);
        p.AddBezier(s * 0.4f * w, -0.05f * h, s * 0.28f * w, 0, s * 0.15f * w, 0.02f * h, s * 0.035f * w, 0.02f * h);
        p.CloseFigure();
        return p;
    }

    // Maus von schraeg oben, leicht gedreht. Das Rad ist eine Walze: ihre Rillen laufen beim Drehen darueber.
    void Mouse3(Graphics g, float cx, float cy, int what, float t)
    {
        bool light = Theme.Now.Light;
        float mw = f * 2.7f, mh = f * 3.9f, pw = Math.Max(1, f / 14f);
        Color body = light ? Color.White : Mix(Ui.Key, Color.White, 0.3f), dark = Mix(Ui.Key, Color.Black, light ? 0.3f : 0.5f);
        float held = what == Tour.Area ? t == 0 ? 1 : Ease(t / 0.1f) * Ease((1 - t) / 0.1f) : 0;
        RectangleF r = new RectangleF(-mw / 2, -mh / 2, mw, mh);
        GraphicsState st = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-9);
        using (GraphicsPath p = MouseBody(mw, mh))
        {
            g.TranslateTransform(f * 0.1f, f * 0.3f);                              // Schatten
            using (SolidBrush b = new SolidBrush(Ui.Black(light ? 40 : 110))) g.FillPath(b, p);
            g.TranslateTransform(-f * 0.1f, -f * 0.14f);                           // Flanke
            using (SolidBrush b = new SolidBrush(dark)) g.FillPath(b, p);
            g.TranslateTransform(0, -f * 0.16f);                                   // Oberseite
            using (LinearGradientBrush b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), body, Mix(body, Color.Black, light ? 0.16f : 0.42f), 60)) g.FillPath(b, p);
            using (Pen e = new Pen(light ? Ui.Black(60) : Ui.White(50), pw)) g.DrawPath(e, p);
        }
        for (int side = -1; side < 2; side += 2)
        {
            float down = side < 0 ? held : 0;
            Color top = Mix(Mix(body, Color.White, 0.16f), Ui.Accent, down), low = Mix(Mix(body, Color.Black, light ? 0.1f : 0.25f), Mix(Ui.Accent, Color.Black, 0.25f), down);
            using (GraphicsPath p = MouseKey(mw, mh, side))
            {
                using (Pen e = new Pen(Ui.Black(light ? 90 : 170), pw * 2)) g.DrawPath(e, p);                // Fuge
                g.TranslateTransform(0, f * 0.1f * down);
                using (LinearGradientBrush b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), top, low, 75)) g.FillPath(b, p);
                g.TranslateTransform(0, -f * 0.1f * down);
            }
        }
        // Rad
        bool wheel = what == Tour.Wheel || what == Tour.Mark;
        float push = what == Tour.Mark ? Push(t, 0.35f) : 0, wr = f * 0.62f, ww = f * (0.56f - 0.08f * push), wy = -mh * 0.25f + f * 0.08f * push;
        Ui.FillRound(g, Ui.Black(light ? 150 : 190), new RectangleF(-f * 0.38f, wy - wr - f * 0.1f, f * 0.76f, 2 * wr + f * 0.2f), f * 0.38f);
        Color c = wheel ? Mix(Ui.Accent, Color.Black, 0.3f * push) : Mix(body, Color.Black, light ? 0.25f : 0.1f), rim = Mix(c, Color.Black, light ? 0.3f : 0.55f);
        RectangleF wb = new RectangleF(-ww / 2, wy - wr, ww, 2 * wr);
        Shade(g, new RectangleF(wb.X, wb.Y, ww, wr + 1), f * 0.2f, rim, c, 90);
        Shade(g, new RectangleF(wb.X, wy - 1, ww, wr + 1), f * 0.2f, c, rim, 90);
        double turn = what == Tour.Wheel ? Math.Sin(t * Math.PI * 2) * 1.6 : 0;      // hin und her
        using (Pen e = new Pen(Ui.Black(120), Math.Max(1, f / 11f)))
            for (int k = -9; k <= 9; k++)
            {
                double a = k * 0.45 + turn;
                if (Math.Abs(a) < 1.4) { float y = wy + (float)Math.Sin(a) * wr; g.DrawLine(e, wb.X + 1, y, wb.Right - 1, y); }
            }
        if (push > 0) Ui.Ring(g, Color.FromArgb((int)(220 * push), Ui.Accent), Math.Max(1.5f, f / 9f), -f * (0.7f + 0.25f * push), wy - f * (0.7f + 0.25f * push), f * (1.4f + 0.5f * push));
        g.Restore(st);
    }

    // ---- Einfuegen ausprobieren ----
    RectangleF Field { get { return new RectangleF(pad, f * 7.6f, w - 2 * pad, f * 22.6f); } }

    void PaintPaste(Graphics g)
    {
        RectangleF r = Field;
        Card(g, r, "paste", false, Paste);
        if (pasted == null)
        {
            PaintKeys(g, Tour.Paste, w / 2 - f * 3.2f, r.Y + r.Height / 2, Clock % 1600 / 1600f);
            return;
        }
        int n = pasted.Count, cols = Math.Min(3, n), rows = n > 3 ? 2 : 1;
        float gap = f, foot = f * 3, cw = (r.Width - gap) / Math.Max(1, cols) - gap, ch = (r.Height - foot - gap) / rows - gap;
        for (int i = 0; i < n; i++)
        {
            Image img = pasted[i];
            float sc = Math.Min(1, Math.Min(cw / img.Width, ch / img.Height)), iw = img.Width * sc, ih = img.Height * sc;
            RectangleF to = new RectangleF(r.X + gap + i % cols * (cw + gap) + (cw - iw) / 2, r.Y + gap + i / cols * (ch + gap) + (ch - ih) / 2, iw, ih);
            g.DrawImage(img, to);
            using (Pen p = new Pen(Ui.Edge(60))) g.DrawRectangle(p, to.X, to.Y, to.Width, to.Height);
        }
        string t = n == 0 ? L.PasteNone : pastedAll == 1 ? L.PasteOne : string.Format(L.PasteMany, pastedAll);
        Ui.Str(g, t, font, Ui.Text, r.X + (r.Width - Ui.TextW(g, t, font)) / 2, n == 0 ? r.Y + r.Height / 2 - f : r.Bottom - foot, f * 2);
    }

    // Liest die Zwischenablage wie jedes andere Programm: mehrere Bilder liegen dort als Dateien, ein einzelnes als Bild
    void Paste()
    {
        DropPasted();
        pasted = new List<Image>();
        try
        {
            if (Clipboard.ContainsFileDropList())
                foreach (string p in Clipboard.GetFileDropList())
                {
                    if (!Clip.IsImage(p)) continue;
                    try { if (pastedAll < 6) using (Image img = Image.FromFile(p)) pasted.Add(Small(img)); pastedAll++; }
                    catch { }                      // kaputtes Bild
                }
            else if (Clipboard.ContainsImage()) using (Image img = Clipboard.GetImage()) { pasted.Add(Small(img)); pastedAll = 1; }
        }
        catch { }                                  // Zwischenablage gerade gesperrt: gilt als leer, noch mal druecken geht
        ball.Enabled = false;
        Invalidate();
    }

    Image Small(Image img)
    {
        float sc = Math.Min(1, Math.Min(w / (float)img.Width, f * 20f / img.Height));
        Bitmap b = new Bitmap(Math.Max(1, (int)(img.Width * sc)), Math.Max(1, (int)(img.Height * sc)));
        using (Graphics g = Graphics.FromImage(b)) Ui.Scale(g, img, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(0, 0, img.Width, img.Height), InterpolationMode.HighQualityBicubic);
        return b;
    }

    void DropPasted()
    {
        if (pasted != null) foreach (Image i in pasted) i.Dispose();
        pasted = null;
        pastedAll = 0;
    }

    // Nach der Aufnahme liegt oft ein anderes Fenster vorn, vor allem nach einem Wechsel mit der Leertaste
    void Front()
    {
        foreach (Form o in Application.OpenForms) if (o is ShareForm) return;      // das Teilen-Fenster nicht verdecken
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        TopMost = true;                            // hebt es auch dann ueber alles, wenn Windows den Fokus verweigert
        TopMost = false;
        Activate();
        Native.SetForegroundWindow(Handle);
    }

    // Rundgang: die Knopfleiste, eine Gruppe davon hervorgehoben, dazu ihre drei wichtigsten Knoepfe
    void PaintRound(Graphics g)
    {
        int[] first = { 0, 3, 15, 22 };
        int at = part - 3;
        int[] show = at == 0 ? new int[] { 0, 1, 2 } : at == 1 ? new int[] { 3, 8, 10 } : new int[] { 15, 16, 17 };
        string[][] keys = Overlay.AllKeys();
        float bs = f * 1.88f, gap = f * 0.8f, bh = f * 2.6f, y = f * 8, x = pad + (w - 2 * pad - 22 * bs - 2 * gap) / 2, pw = Math.Max(1.5f, f / 9f);
        Ui.FillRound(g, Ui.Card, new RectangleF(pad - f * 0.3f, y - f * 0.4f, w - 2 * pad + f * 0.6f, bh + f * 0.8f), f * 0.6f);
        for (int k = 0; k < 3; k++, x += gap)
        {
            bool on = k == at;
            RectangleF all = new RectangleF(x, y, (first[k + 1] - first[k]) * bs, bh);
            if (on) { Ui.FillRound(g, Color.FromArgb(36, Ui.Accent), all, f * 0.5f); Ui.EdgeRound(g, Ui.Accent, 1.5f, all, f * 0.5f); }
            for (int i = first[k]; i < first[k + 1]; i++, x += bs)
            {
                RectangleF b = new RectangleF(x, y, bs, bh);
                if (i == 12) Ui.Dot(g, Color.FromArgb(on ? 255 : 90, 255, 50, 50), x + bs / 4, y + (bh - bs / 2) / 2, bs / 2);
                else Overlay.LineIcon(g, i, b, on ? Ui.Text : Color.FromArgb(80, Ui.Text), pw, small);
            }
        }
        y = f * 14;
        for (int i = 0; i < 3; i++, y += f * 5)
        {
            float box = f * 3.6f, kh = f * 2.6f;
            RectangleF b = new RectangleF(pad, y, box, box);
            Ui.FillRound(g, Ui.Card, b, f * 0.6f);
            Overlay.LineIcon(g, show[i], b, Ui.Accent, Math.Max(2, f / 7f), strong);
            Ui.Str(g, L.TourBar[4 * at + 1 + i], strong, Ui.Text, pad + box + f * 1.4f, y, box);
            string key = keys[show[i]][0];
            float kw = Ui.CapW(g, font, key, kh);
            Key3(g, font, key, new RectangleF(w - pad - kw, y + (box - kh) / 2, kw, kh), 0);
        }
    }

    // Meldung von Maske oder Verlauf. Wer beim ersten Mal gleich kopiert, ist mit allem davor fertig;
    // auf der zweiten Seite zaehlt Kopieren erst, wenn etwas gemerkt und einmal das Fenster gewechselt ist.
    void Done(int what)
    {
        if (page == 3 && part < 3 && what == Tour.Refresh && Tour.Mask == null) Front();
        if (page != 3 || part > 1) return;
        for (int i = 0; i < 4; i++)
            if (part == 0 && what == Tour.Copy || Steps[Base + i] == what && (part == 0 || what != Tour.Copy || did[5] && did[6])) did[Base + i] = true;
        ShowHint(what == Tour.Refresh || what == Tour.Snap || what == Tour.Area);
        if (part == 1 && At == 4 && Tour.Mask == null) { part = 2; Go(3); }        // kopiert: gleich einfuegen
        Invalidate();
    }

    // Der aktuelle Schritt als Hinweis ueber der Maske; sie verdeckt ja dieses Fenster
    void ShowHint(bool fresh)
    {
        int at = At;
        string t = gone || page != 3 || part > 1 || Tour.Mask == null || at == 0 ? null : Copied ? L.TourEsc : KeyOf(Steps[Base + at]) + ": " + L.Tour[2 * (Base + at) + 1];
        Tour.Now = t == null ? Tour.Refresh : at < 4 ? Steps[Base + at] : Tour.Refresh;
        if (Tour.Mask != null) Tour.Mask.PanelChanged();
        if (t == hintText && !fresh) return;
        hintText = t;
        if (hint != null) { hint.Close(); hint.Dispose(); hint = null; }
        if (t != null) hint = Toast.Hold(Tour.Mask.Area, t, new string[] { L.Tour[2 * Base], L.Tour[2 * Base + 2], L.Tour[2 * Base + 4], L.Tour[2 * Base + 6] }, at, delegate(Size z) { return Tour.Mask.HintSpot(z, WindowState == FormWindowState.Minimized ? Rectangle.Empty : RectangleToScreen(Rectangle.Ceiling(RectangleF.Inflate(Lane, 0, f)))); });
    }

    void Choose(bool tour)
    {
        guided = tour;
        Go(1);
    }

    void Way(bool tour)
    {
        guided = tour;
        Array.Clear(did, 0, did.Length);
        part = 0;
        Go(tour ? 3 : 4);
    }

    void PaintLooks(Graphics g) { Looks(g, pad, f * 7.4f, w - 2 * pad, f * 10.6f, Pick); }

    static bool Best(Pack p) { return p.Id == "Clipboard"; }
    static string ClipDll { get { return Path.Combine(Packs.Folder, "Clipboard.dll"); } }

    void PaintExtras(Graphics g)
    {
        float y = f * 7.4f, ch = f * 10.4f;
        for (int i = 0; i < Packs.All.Length; i++, y += ch + f, ch = f * 7.8f)
        {
            int at = i;
            Pack p = Packs.All[i];
            RectangleF r = new RectangleF(pad, y, w - 2 * pad, ch);
            Card(g, r, "pack" + i, want[i], delegate { if (busy == null) { want[at] = !want[at]; error = null; } });
            Ui.CheckBox(g, want[i], Ui.Sub, Math.Max(1.5f, f / 9f), new RectangleF(r.X + f * 1.2f, r.Y + f * 1.2f, f * 1.5f, f * 1.5f));
            float tx = r.X + f * 4;
            Ui.Str(g, L.PackName(p.Id), strong, Ui.Text, tx, r.Y + f * 0.9f, f * 2);
            if (Best(p) && !p.Here)
            {
                RectangleF b = new RectangleF(tx + Ui.TextW(g, L.PackName(p.Id), strong) + f, r.Y + f * 0.95f, Ui.TextW(g, L.PackBest, small) + f * 1.4f, f * 1.8f);
                Ui.FillRound(g, Color.FromArgb(36, Ui.Accent), b, f * 0.5f);
                Ui.EdgeRound(g, Ui.Accent, 1, b, f * 0.5f);
                Ui.StrC(g, L.PackBest, small, Ui.Text, b);
            }
            string size = old[i] ? L.PackNew : p.Waits ? L.PackWaits : p.Here ? L.PackHere : p.Bytes / 1024 + " KB";
            float sw = Ui.TextW(g, size, small);
            if (old[i])                                    // nur auf Wunsch, es koennte selbst gebaut sein
            {
                RectangleF b = new RectangleF(r.Right - f * 2.8f - sw, r.Y + f * 0.7f, sw + f * 1.8f, f * 2.1f);
                Ui.FillRound(g, renew[i] ? Ui.Accent : hot == "new" + i ? Ui.Hover(28) : Ui.Panel, b, f * 0.5f);
                if (!renew[i]) Ui.EdgeRound(g, Ui.Border, 1, b, f * 0.5f);
                Ui.StrC(g, size, small, renew[i] ? Ui.OnAccent : Ui.Text, b);
                Add(g, b, "new" + i, delegate { if (busy != null) return; renew[at] = !renew[at]; if (renew[at]) want[at] = true; error = null; });
            }
            else Ui.Str(g, size, small, p.Here ? Ui.Text : Ui.Sub, r.Right - f * 1.2f - sw, r.Y + f * 0.9f, f * 2);
            Wrap(g, L.PackText(p.Id), font, Ui.Sub, new RectangleF(tx, r.Y + f * 3.1f, r.Right - f * 1.2f - tx, ch - f * 3.3f));
            if (p.Id == "Clipboard")                       // Win+V gehoert sonst Windows: klar dazusagen
            {
                float ky = r.Bottom - f * 2.9f;
                Ui.Str(g, L.PackKey, small, want[i] ? Ui.Text : Ui.Sub, tx, ky, f * 2.1f);
                tx += Ui.TextW(g, L.PackKey, small) + f;
                int[] mods = { Hot.Win, Hot.Alt | Hot.Win };
                int sel = keyVk == 0x56 ? Array.IndexOf(mods, keyMods) : -1;
                for (int k = 0; k < 3; k++)
                {
                    int now = k;
                    string t = k == 2 ? (sel < 0 ? Hot.NameOf(keyVk, keyMods) : L.PackKeyOther) : Hot.NameOf(0x56, mods[k]) + (k == 0 ? L.PackKeyWin : "");
                    RectangleF b = new RectangleF(tx, ky, Ui.TextW(g, t, small) + f * 1.8f, f * 2.1f);
                    bool on = want[i] && (sel < 0 ? k == 2 : k == sel);
                    Ui.FillRound(g, on ? Ui.Accent : hot == "key" + k ? Ui.Hover(28) : Ui.Panel, b, f * 0.5f);
                    if (!on) Ui.EdgeRound(g, Ui.Border, 1, b, f * 0.5f);
                    Ui.StrC(g, t, small, on ? Ui.OnAccent : want[i] ? Ui.Text : Ui.Sub, b);
                    Add(g, b, "key" + k, delegate
                    {
                        if (busy != null) return;
                        if (now == 2) AskAddonKey(Addons.Of(ClipDll), Hot.NameOf(keyVk, keyMods), 0x56, mods[0], ClipKey);
                        else if (!Hot.Uses(0x56, mods[now])) ClipKey(0x56, mods[now]);
                    });
                    tx = b.Right + f * 0.7f;
                }
            }
        }
        if (error != null) Wrap(g, error, font, Ui.Warn, new RectangleF(pad, y, w - 2 * pad, h - f * 4.4f - y));
    }

    void PaintFoot(Graphics g)
    {
        float bh = f * 2.5f, by = h - bh - f * 1.5f, x = pad;
        x = PaintDots(g, x + f * 0.6f, by + bh / 2);
        if (busy != null) { Ui.Str(g, busy, font, Ui.Sub, x + f, by, bh); return; }
        if (page == 0) return;
        bool skip = page == 3 && (part < 2 ? At < 4 : part == 2 && pasted == null);
        string next = skip ? L.TourSkip : page == 5 ? L.SetupDone : error != null ? L.SetupRetry : page == 4 && Missing() ? L.SetupLoad : L.SetupNext;
        x = Btn(g, next, "next", w - pad, by, bh, !skip, Next);
        if (error != null) Btn(g, L.SetupLater, "later", x - f * 0.8f, by, bh, false, delegate { Go(5); });
        else x = Btn(g, L.SetupBack, "back", x - f * 0.8f, by, bh, false, Back);
        if (page == 3 && part > 2) Btn(g, L.TourSkip, "skip", x - f * 0.8f, by, bh, false, delegate { Go(4); });
    }

    // Fortschritt: grosse Punkte fuer die Seiten, die beiden Uebungen und das Einfuegen, kleine dazwischen fuer den Rundgang.
    // Erledigt = voll, aktuell = voll mit Ring darum, offen = hohl; auch ohne Farbe zu unterscheiden. Liefert die rechte Kante.
    float PaintDots(Graphics g, float x, float cy)
    {
        bool tour = page > 0 && guided;                              // erst zeigen, wenn der gefuehrte Test gewaehlt ist
        int now = page < 3 ? page : page == 3 ? part + 3 : page + 5;
        float line = Math.Max(1.5f, f / 9f), last = 0;
        for (int i = 0; i < 11; i++)
        {
            bool small = i > 5 && i < 9;
            if (!tour && i > 2 && i < 9) continue;
            float d = f * (small ? 0.55f : 1), gap = i == 0 ? 0 : f * (small || i == 9 && tour ? 1.35f : 1.6f), r = d / 2;
            float from = x + last;
            x += gap;
            Color c = i <= now ? Ui.Accent : Ui.Sub;
            if (i > 0) using (Pen p = new Pen(i <= now ? Ui.Accent : Color.FromArgb(110, Ui.Sub), line)) g.DrawLine(p, from + f * 0.15f, cy, x - r - f * (i == now ? 0.45f : 0.15f), cy);
            if (i <= now) Ui.Dot(g, c, x - r, cy - r, d); else Ui.Ring(g, c, line, x - r + line / 2, cy - r + line / 2, d - line);
            if (i == now) Ui.Ring(g, Ui.Text, line, x - r - f * 0.28f, cy - r - f * 0.28f, d + f * 0.56f);
            last = r + (i == now ? f * 0.3f : 0);
        }
        return x + f;
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == (Keys.Control | Keys.V) && page == 3 && part == 2) Paste();
        else if (k == Keys.Enter && !spots.Exists(delegate(Spot s) { return s.Id == focus; }))
        {
            if (busy == null && (page != 3 || (part < 2 ? At == 4 : part > 2 || pasted != null))) Next();
        }
        else return base.ProcessCmdKey(ref m, k);
        if (!gone) Invalidate();
        return true;
    }

    void Back()
    {
        if (page == 3 && part > 0) { part--; Go(3); }
        else Go(page == 4 && !guided ? 2 : page - 1);
    }

    // id: dieses Extra gleich anhaken, zum Laden oder Aktualisieren
    public void Extras(string id = null)
    {
        if (busy != null) return;
        int at = Array.FindIndex(Packs.All, delegate(Pack p) { return p.Id == id; });
        if (at >= 0) { want[at] = true; renew[at] = old[at]; }
        guided = false;
        Go(4);
    }

    void Go(int to)
    {
        page = to;
        focus = hot = error = null;
        DropPasted();
        ball.Enabled = page == 3 && part < 3;
        ShowHint(false);
        Invalidate();
    }

    bool Missing()
    {
        for (int i = 0; i < want.Length; i++) if (want[i] && (!Packs.All[i].Here || renew[i])) return true;
        return false;
    }

    void Next()
    {
        if (page == 0) { Choose(true); return; }
        if (page == 2) { Way(guided); return; }
        if (page == 3 && part < 5 && (part > 0 || At == 4)) { part++; Go(3); return; }        // wer gleich die erste Uebung ueberspringt, ueberspringt alles
        if (page < 4) { Go(page + 1); return; }
        if (page == 5)
        {
            if (Auto != App.AutostartOn()) App.SetAutostart(Auto);       // ein vorhandener Eintrag bleibt, wie er ist, auch fuer eine andere exe
            if (Asks != Cfg.Updates) { Cfg.Updates = Asks; Cfg.Save(); Addons.Tell(); }
            Close();
            return;
        }
        error = null;
        List<Pack> load = new List<Pack>();
        for (int i = 0; i < want.Length; i++)
        {
            Pack p = Packs.All[i];
            if (want[i] && (renew[i] || !p.Here)) load.Add(p);
            else if (p.Here) { Addons.Turn(p.Dll, want[i]); SetClipKey(p); }
        }
        GetNext(load);
    }

    void SetClipKey(Pack p) { if (p.Id == "Clipboard") Addons.TakeKey(p.Dll, keyVk, keyMods); }

    void ClipKey(int vk, int mods)
    {
        keyVk = vk;
        keyMods = mods;
        for (int i = 0; i < want.Length; i++) if (Packs.All[i].Id == "Clipboard") want[i] = true;
        error = null;
        Invalidate();
    }

    // Eins nach dem anderen; was fertig ist, laeuft sofort. Das Fenster bleibt bedienbar.
    void GetNext(List<Pack> todo)
    {
        if (todo.Count == 0) { Go(5); return; }
        Pack p = todo[0];
        busy = L.PackLoading(p.Id);
        focus = null;
        Invalidate();
        ThreadPool.QueueUserWorkItem(delegate
        {
            string why = null;
            bool now = true;
            try { now = Packs.Get(p, delegate { return gone; }); }
            catch (WebException) { why = L.SetupNoNet; }
            catch (Exception ex) { why = ex.Message + " " + L.SetupStillRuns; }
            Action done = delegate
            {
                if (why == null && now) { why = Addons.Installed(p.Dll); SetClipKey(p); }       // laeuft auch, wenn das Fenster gerade zugeht
                if (gone) return;
                busy = null;
                int at = Array.IndexOf(Packs.All, p);
                if (why == null) { old[at] = renew[at] = false; AddonHost h = Addons.Of(p.Dll); if (h != null) h.Old = false; }
                if (why != null) { error = why; Invalidate(); return; }
                todo.RemoveAt(0);
                GetNext(todo);
            };
            Addons.Post(done);
        });
    }
}

// ---- Einstellungen ----
// Im Tray-Menue: fuenf Bereiche, jede Aenderung gilt sofort. Das Fenster gibt es nur, solange es offen ist.
// Die Extras liefern ihre Eintraege selbst (Addon.Menu); Schalter, Knoepfe und Untermenues entstehen daraus.
sealed class SettingsForm : DrawnForm
{
    sealed class Row
    {
        public string Text;
        public ToolStripItem Item;
        public bool Flag, On;                      // Schalter und sein Stand
        public ContextMenuStrip Drop;              // Untermenue
    }

    sealed class Extra
    {
        public Pack Pack;                          // null: fremdes Addon
        public AddonHost Host;                     // null: noch nicht geladen
        public ContextMenuStrip Strip;             // haelt die Eintraege am Leben
        public readonly List<Row> Rows = new List<Row>();
        public string Name { get { return Pack != null ? L.PackName(Pack.Id) : Host.Name; } }
        public string Key { get { return Pack != null ? Pack.Id : Path.GetFileName(Host.File); } }
        public bool On { get { return Host != null && Host.Addon != null; } }
    }

    public Action AskKey, OpenSetup;
    public Action<Theme> Pick;
    public Action<string> Speak, GetPack;          // Sprache gewaehlt; Extra laden oder aktualisieren
    readonly List<Extra> extras = new List<Extra>();
    readonly float nav, left, wide, top;           // Breite der Leiste, dann der Inhalt
    int page;                                      // 0 Aufnahme, 1 Aussehen, 2 Extras, 3 Allgemein, 4 Hilfe und Update
    float scroll, full;                            // nur wenn die Extras nicht ins Fenster passen

    public SettingsForm() : base(50, 36)
    {
        nav = f * 12.5f;
        left = nav + f * 2;
        wide = w - left - f * 2;
        top = f * 6;
        Dress();
    }

    protected override string Title { get { return "Snipshot – " + L.Settings; } }

    public override void Dress() { Fresh(); base.Dress(); }

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); Fresh(); }      // vielleicht hat die Einrichtung etwas geaendert

    protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); Drop(); }

    void Go(int to)
    {
        page = to;
        scroll = 0;
        Fresh();
    }

    void Drop()
    {
        foreach (Extra x in extras)
        {
            foreach (Row r in x.Rows) if (r.Drop != null) r.Drop.Dispose();
            if (x.Strip != null) x.Strip.Dispose();
        }
        extras.Clear();
    }

    // Stand der Extras neu lesen
    public void Fresh()
    {
        if (gone) return;
        Drop();
        if (page == 2)
        {
            foreach (Pack p in Packs.All) extras.Add(new Extra { Pack = p, Host = p.Here ? Addons.Of(p.Dll) : null });
            foreach (AddonHost a in Addons.All) if (!extras.Exists(delegate(Extra x) { return x.Host == a; }) && File.Exists(a.File)) extras.Add(new Extra { Host = a });
            foreach (Extra x in extras) if (x.On) Fill(x);
        }
        Invalidate();
    }

    static void Fill(Extra x)
    {
        x.Strip = x.Host.Items();
        foreach (ToolStripItem i in x.Strip.Items)
        {
            if (i is ToolStripSeparator) continue;
            ToolStripMenuItem m = i as ToolStripMenuItem;
            Row r = new Row { Item = i, Text = (i.Text ?? "").Replace("&&", "&"), On = m != null && m.Checked };
            r.Flag = r.On || i.Tag == AddonHost.Flag;
            if (m != null && m.HasDropDownItems)
            {
                ToolStripItem[] all = new ToolStripItem[m.DropDownItems.Count];
                m.DropDownItems.CopyTo(all, 0);
                r.Drop = new ContextMenuStrip();
                r.Drop.Renderer = new DarkRenderer();
                r.Drop.Items.AddRange(all);
            }
            x.Rows.Add(r);
        }
    }

    // ---- Zeichnen ----
    protected override void OnPaint(PaintEventArgs pe)
    {
        Graphics g = pe.Graphics;
        g.Clear(Ui.Panel);
        Ui.Soft(g);
        spots.Clear();
        string[] name = { L.TabCapture, L.TabLook, L.SetupExtrasTab, L.TabGeneral, L.TabHelp };
        Ui.Box(g, Ui.Card, new RectangleF(0, 0, nav, h));
        int box = (int)(f * 2.2f);
        IntPtr icon = Native.AppIcon(box);
        if (icon != IntPtr.Zero) using (Icon o = Icon.FromHandle(icon)) g.DrawIcon(o, new Rectangle((int)(f * 1.4f), (int)(f * 1.9f), box, box));
        Ui.Str(g, "Snipshot", strong, Ui.Text, f * 4.2f, f * 1.9f, box);
        for (int i = 0; i < name.Length; i++)
        {
            int to = i;
            RectangleF r = new RectangleF(f * 0.8f, top + i * f * 3.2f, nav - f * 1.6f, f * 2.8f);
            if (i == page) Ui.FillRound(g, Ui.Accent, r, f * 0.5f);
            else if (hot == "nav" + i) Ui.FillRound(g, Ui.Hover(28), r, f * 0.5f);
            Ui.Str(g, name[i], font, i == page ? Ui.OnAccent : Ui.Text, r.X + f, r.Y, r.Height);
            Add(g, r, "nav" + i, delegate { Go(to); });
        }
        Ui.Str(g, Packs.Tag, small, Ui.Sub, f * 1.8f, h - f * 3, f * 2);
        Ui.Str(g, name[page], big, Ui.Text, left, f * 1.6f, f * 3);
        if (page == 0) PaintCapture(g); else if (page == 1) PaintLook(g); else if (page == 2) PaintExtras(g); else if (page == 3) PaintGeneral(g); else PaintHelp(g);
    }

    void PaintCapture(Graphics g)
    {
        float y = top;
        double[] secs = { 0, 1, 2, 3, 5, 10 };
        int[] fps = { 5, 10, 15, 20 };
        RectangleF r = Group(g, ref y, 6.2f);
        Head(g, r, L.Duration, null);
        Segments(g, r, "dur", Array.ConvertAll(secs, delegate(double s) { return s == 0 ? L.Image1 : s + " s"; }), Array.FindIndex(secs, delegate(double s) { return Math.Abs(Cfg.Seconds - s) < 0.01; }),
            delegate(int i) { Cfg.Seconds = secs[i]; Cfg.Save(); });
        r = Group(g, ref y, 6.2f);
        Head(g, r, L.PerSecond, null);
        Segments(g, r, "fps", Array.ConvertAll(fps, delegate(int n) { return n.ToString(); }), Array.IndexOf(fps, Cfg.Fps), delegate(int i) { Cfg.Fps = fps[i]; Cfg.Save(); });
        Flip(g, ref y, "cursor", L.WithCursor, null, Cfg.Cursor, delegate { Cfg.Cursor = !Cfg.Cursor; Cfg.Save(); });
        r = Group(g, ref y, 4.8f);
        Head(g, r, L.SnapKey + ": " + Hot.Name, Hot.HistoryKey ? L.History + ": " + Hot.HistoryName : L.HistoryByTray);
        Btn(g, L.KeysChange, "change", r.Right - f * 1.2f, r.Y + f * 1.15f, f * 2.5f, false, AskKey);
    }

    void PaintLook(Graphics g)
    {
        float y = Looks(g, left, top, wide, f * 9.6f, Pick) + f;
        RectangleF r = Group(g, ref y, 6.2f);
        Head(g, r, L.Language, null);
        string[] names = new string[L.Codes.Length];
        for (int i = 0; i < names.Length; i++) names[i] = L.CodeName(i);
        Segments(g, r, "lang", names, Array.IndexOf(L.Codes, Cfg.Language), delegate(int i) { Speak(L.Codes[i]); });
    }

    void PaintGeneral(Graphics g)
    {
        float y = top;
        Flip(g, ref y, "auto", L.Autostart, L.EndAuto, App.AutostartOn(), delegate { App.SetAutostart(!App.AutostartOn()); });
        RectangleF r = Group(g, ref y, 6.2f);
        Head(g, r, L.KeepIn, null);
        float x = r.X + f * 1.2f;
        x = Keep(g, "keep0", L.ImageFiles, Cfg.KeepImages, x, r, delegate { Cfg.KeepImages = !Cfg.KeepImages; });
        x = Keep(g, "keep1", "GIFs", Cfg.KeepGifs, x, r, delegate { Cfg.KeepGifs = !Cfg.KeepGifs; });
        Keep(g, "keep2", L.TextFiles, Cfg.KeepTexts, x, r, delegate { Cfg.KeepTexts = !Cfg.KeepTexts; });
        r = Group(g, ref y, 4.8f);
        float edge = Btn(g, L.Open, "folder", r.Right - f * 1.2f, r.Y + f * 1.15f, f * 2.5f, false, delegate
        {
            try { Directory.CreateDirectory(Cfg.SaveDir); Process.Start(Cfg.SaveDir); } catch { }
        });
        Head(g, r, L.FolderName, null);
        using (StringFormat cut = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisPath, LineAlignment = StringAlignment.Center })
        using (SolidBrush b = new SolidBrush(Ui.Sub))
            g.DrawString(Cfg.SaveDir, small, b, new RectangleF(r.X + f * 1.05f, r.Y + f * 2.5f, edge - r.X - f * 2, f * 1.6f), cut);
        r = Group(g, ref y, 4.8f);
        Head(g, r, L.SetupMenu, L.SetupAgain);
        Btn(g, L.Open, "setup", r.Right - f * 1.2f, r.Y + f * 1.15f, f * 2.5f, false, OpenSetup);
    }

    void PaintHelp(Graphics g)
    {
        float y = top;
        int now = News.State;
        bool found = now == News.Newer;
        RectangleF r = Group(g, ref y, 5.8f);
        Ui.Str(g, "Snipshot " + Packs.Tag, strong, Ui.Text, r.X + f * 1.2f, r.Y + f * 0.8f, f * 2.5f);
        if (now != News.Busy) Btn(g, found ? L.UpdateOpen : L.UpdateFind, "update", r.Right - f * 1.2f, r.Y + f * 0.8f, f * 2.5f, found, delegate
        {
            if (found) Help.Open(Help.Release(News.Tag)); else News.Check(Addons.Tell);
        });
        Ui.Str(g, found ? L.UpdateNew(News.Tag) : now == News.Busy ? L.UpdateBusy : now == News.Current ? L.UpdateNone : now == News.Failed ? L.UpdateFail : L.UpdateHint,
            small, found ? Ui.Text : now == News.Failed ? Ui.Warn : Ui.Sub, r.X + f * 1.2f, r.Y + f * 3.7f, f * 1.6f);
        Flip(g, ref y, "updates", L.UpdateAuto, L.UpdateAutoText, Cfg.Updates, delegate { Cfg.Updates = !Cfg.Updates; Cfg.Save(); });

        string[] text = { L.HelpRead, L.HelpBug, L.HelpIdea }, url = { Help.Read("snipshot"), Help.Issue("snipshot", "bug"), Help.Issue("snipshot", "enhancement") };
        RectangleF[] at = new RectangleF[3];
        float x = left + f * 1.2f, line = 3;
        for (int i = 0; i < 3; i++)
        {
            float bw = Ui.TextW(g, text[i], font) + f * 1.8f;
            if (x + bw > left + wide - f * 1.2f) { x = left + f * 1.2f; line += 2.9f; }
            at[i] = new RectangleF(x, y + f * line, bw, f * 2.3f);
            x += bw + f * 0.6f;
        }
        r = Group(g, ref y, line + 3.2f);
        Head(g, r, L.Help, null);
        for (int i = 0; i < 3; i++)
        {
            string to = url[i];
            Ui.FillRound(g, hot == "help" + i ? Ui.CardHot : Ui.Panel, at[i], f * 0.5f);
            Ui.EdgeRound(g, Ui.Border, 1, at[i], f * 0.5f);
            Ui.StrC(g, text[i], font, Ui.Text, at[i]);
            Add(g, at[i], "help" + i, delegate { Help.Open(to); });
        }
    }

    // Kasten ueber die ganze Breite; y rueckt weiter
    RectangleF Group(Graphics g, ref float y, float high)
    {
        RectangleF r = new RectangleF(left, y, wide, f * high);
        Ui.FillRound(g, Ui.Card, r, f * 0.6f);
        Ui.EdgeRound(g, Ui.Edge(26), 1, r, f * 0.6f);
        y = r.Bottom + f * 0.8f;
        return r;
    }

    void Head(Graphics g, RectangleF r, string text, string sub)
    {
        Ui.Str(g, text, strong, Ui.Text, r.X + f * 1.2f, r.Y + f * 0.6f, f * 2);
        if (sub != null) Ui.Str(g, sub, small, Ui.Sub, r.X + f * 1.2f, r.Y + f * 2.5f, f * 1.6f);
    }

    // Kasten, der als Ganzes ein Schalter ist
    void Flip(Graphics g, ref float y, string id, string text, string sub, bool on, Action what)
    {
        RectangleF r = Group(g, ref y, sub == null ? 3.4f : 4.8f);
        Card(g, r, id, false, what);
        Head(g, sub == null ? new RectangleF(r.X, r.Y + f * 0.1f, r.Width, r.Height) : r, text, sub);
        Tick(g, on, r.Right - f * 2.7f, r.Y + r.Height / 2);
    }

    void Tick(Graphics g, bool on, float x, float mid) { Ui.CheckBox(g, on, Ui.Sub, Math.Max(1.5f, f / 9f), new RectangleF(x, mid - f * 0.75f, f * 1.5f, f * 1.5f)); }

    // Eins aus mehreren, zweite Zeile eines Kastens
    void Segments(Graphics g, RectangleF r, string id, string[] text, int sel, Action<int> what)
    {
        float x = r.X + f * 1.2f;
        for (int i = 0; i < text.Length; i++)
        {
            int at = i;
            RectangleF b = new RectangleF(x, r.Y + f * 3, Math.Max(f * 3.4f, Ui.TextW(g, text[i], font) + f * 1.8f), f * 2.3f);
            Ui.FillRound(g, i == sel ? Ui.Accent : hot == id + i ? Ui.CardHot : Ui.Panel, b, f * 0.5f);
            if (i != sel) Ui.EdgeRound(g, Ui.Border, 1, b, f * 0.5f);
            Ui.StrC(g, text[i], font, i == sel ? Ui.OnAccent : Ui.Text, b);
            Add(g, b, id + i, delegate { what(at); });
            x = b.Right + f * 0.6f;
        }
    }

    // Was in den Verlauf kommt. Schon Gespeichertes bleibt.
    float Keep(Graphics g, string id, string text, bool on, float x, RectangleF r, Action flip)
    {
        return Check(g, id, text, on, x, r.Y + f * 3, delegate
        {
            flip();
            Cfg.Save();
            if (History.Changed != null) History.Changed();
        }) + f;
    }

    // Kaestchen mit Text; liefert die rechte Kante
    float Check(Graphics g, string id, string text, bool on, float x, float y, Action what)
    {
        RectangleF b = new RectangleF(x - f * 0.4f, y, Ui.TextW(g, text, font) + f * 3.2f, f * 2.3f);
        if (hot == id) Ui.FillRound(g, Ui.CardHot, b, f * 0.5f);
        Tick(g, on, x, y + b.Height / 2);
        Ui.Str(g, text, font, Ui.Text, x + f * 2.2f, y, b.Height);
        Add(g, b, id, what);
        return b.Right;
    }

    // ---- Extras ----
    void PaintExtras(Graphics g)
    {
        float room = h - top - f, y = top - scroll;
        GraphicsState st = g.Save();
        g.SetClip(new RectangleF(left - f, top - f * 0.4f, w - left + f, room + f * 0.8f));
        foreach (Extra x in extras)
        {
            float high = Body(g, x, y, false);
            RectangleF r = Group(g, ref y, high / f);
            Body(g, x, r.Y, true);
        }
        g.Restore(st);
        full = y + scroll - top - f * 0.8f;
        if (full <= room) return;
        float bar = room * room / full;
        Ui.FillRound(g, Ui.Hover(90), new RectangleF(w - f, top + scroll / full * room, f * 0.35f, bar), f * 0.17f);
    }

    // Ein Extra: oben Name und Schalter, darunter was es selbst mitbringt. Liefert die Hoehe; draw: false misst nur.
    float Body(Graphics g, Extra x, float y0, bool draw)
    {
        float inner = left + f * 1.2f, right = left + wide - f * 1.2f, y = y0 + f * 0.6f;
        string key = x.Key;
        if (x.Host == null)                        // noch nicht geladen
        {
            string size = x.Pack.Bytes / 1024 + " KB";
            if (draw)
            {
                Ui.Str(g, x.Name, strong, Ui.Text, inner, y, f * 2);
                float l = Btn(g, L.PackGet, "get" + key, right, y, f * 2.5f, false, delegate { GetPack(x.Pack.Id); });
                Ui.Str(g, size, small, Ui.Sub, l - f * 0.8f - Ui.TextW(g, size, small), y, f * 2.5f);
            }
            return y + f * 2.8f + About(g, x, inner, y + f * 2.8f, right - inner, draw) + f * 0.9f - y0;
        }
        if (draw)
        {
            RectangleF head = new RectangleF(left + f * 0.4f, y0 + f * 0.4f, wide - f * 0.8f, f * 2.4f);
            if (hot == "on" + key) Ui.FillRound(g, Ui.CardHot, head, f * 0.5f);
            Ui.Str(g, x.Name, strong, Ui.Text, inner, y, f * 2);
            Tick(g, x.On, right - f * 1.5f, y + f);
            Add(g, head, "on" + key, delegate { x.Host.Turn(!x.On); Fresh(); });
        }
        y += f * 2.5f;
        if (!x.On && x.Pack != null) y += About(g, x, inner, y + f * 0.2f, right - inner, draw) + f * 0.4f;
        foreach (Row r in x.Rows)
        {
            if (!r.Flag) continue;
            Row now = r;
            if (draw) Check(g, key + ":" + r.Text, r.Text, r.On, inner, y, delegate { Press(now, 0, 0); });
            y += f * 2.6f;
        }
        float bx = inner, bh = f * 2.3f;
        bool any = false;
        List<Row> knobs = x.Rows.FindAll(delegate(Row r) { return !r.Flag; });
        if (x.Host.Old) knobs.Insert(0, new Row { Text = L.PackNew + " …" });
        foreach (Row r in knobs)
        {
            Row now = r;
            float bw = Ui.TextW(g, r.Text, font) + f * (r.Drop == null ? 1.8f : 3);
            if (bx > inner && bx + bw > right) { bx = inner; y += bh + f * 0.6f; }
            if (!any) y += f * 0.4f;
            any = true;
            RectangleF b = new RectangleF(bx, y, bw, bh);
            string id = key + ":" + r.Text;
            bool live = r.Item == null || r.Item.Enabled;
            if (draw)
            {
                Ui.FillRound(g, live && hot == id ? Ui.CardHot : Ui.Panel, b, f * 0.5f);
                Ui.EdgeRound(g, Ui.Border, 1, b, f * 0.5f);
                Ui.Str(g, r.Text, font, live ? Ui.Text : Ui.Sub, b.X + f * 0.9f, b.Y, b.Height);
                if (r.Drop != null) Ui.Icon(g, "L 20 35 50 65 80 35", Ui.Sub, Math.Max(1.5f, f / 9f), b.Right - f * 1.8f, b.Y + f * 0.7f, f);
                if (live) Add(g, b, id, delegate { if (now.Item == null) GetPack(x.Pack.Id); else Press(now, b.X, b.Bottom); });
            }
            bx = b.Right + f * 0.6f;
        }
        if (any) y += bh + f * 0.4f;
        string note = x.Host.Error != null ? x.Host.Error.Split('\n')[0] : x.Pack != null && x.Pack.Waits ? L.PackWaits : null;
        if (note != null)
        {
            SizeF s = g.MeasureString(note, small, (int)(right - inner), wrap);
            if (draw) Wrap(g, note, small, x.Host.Error != null ? Ui.Warn : Ui.Sub, new RectangleF(inner, y + f * 0.3f, right - inner, s.Height + f));
            y += s.Height + f * 0.5f;
        }
        return y + f * 0.6f - y0;
    }

    float About(Graphics g, Extra x, float at, float y, float width, bool draw)
    {
        string t = L.PackText(x.Pack.Id);
        float high = g.MeasureString(t, font, (int)width, wrap).Height;
        if (draw) Wrap(g, t, font, Ui.Sub, new RectangleF(at, y, width, high + f));
        return high;
    }

    // Erst nach dem Mausklick: manche Eintraege oeffnen ein Fenster und warten darauf
    void Press(Row r, float x, float y)
    {
        BeginInvoke((MethodInvoker)delegate
        {
            if (gone || r.Item.IsDisposed) return;
            if (r.Drop != null) { r.Drop.Show(this, new Point((int)x, (int)y + 2)); return; }
            r.Item.PerformClick();
            Fresh();
        });
    }

    // ---- Bedienen ----
    float Most { get { return page == 2 ? Math.Max(0, full - (h - top - f)) : 0; } }

    protected override Spot SpotAt(Point p) { return p.X > nav && p.Y < top - f * 0.4f ? null : base.SpotAt(p); }      // weggeschoben heisst nicht anklickbar

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll = Math.Max(0, Math.Min(Most, scroll - e.Delta / 120f * f * 3));
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        bool done = base.ProcessCmdKey(ref m, k);
        Spot s = gone || focus == null || focus.StartsWith("nav") ? null : spots.Find(delegate(Spot q) { return q.Id == focus; });
        if (s != null && Most > 0)
        {
            if (s.R.Y < top) scroll -= top - s.R.Y;
            else if (s.R.Bottom > h - f) scroll += s.R.Bottom - (h - f);
            scroll = Math.Max(0, Math.Min(Most, scroll));
        }
        return done;
    }
}

sealed class App : ApplicationContext
{
    SetupForm setup;

    void ShowSetup()
    {
        if (setup != null) { setup.Activate(); return; }
        setup = new SetupForm();
        setup.Pick = SetTheme;
        setup.AskKey = ChangeKey;
        setup.OpenSettings = ShowSettings;
        setup.AskAddonKey = AskAddonKey;
        setup.FormClosed += delegate
        {
            setup = null;
            if (!Cfg.Setup) { Cfg.Setup = true; Cfg.Save(); }
            sync.BeginInvoke((MethodInvoker)Trim);
        };
        setup.Show();
        setup.Activate();
        Native.SetForegroundWindow(setup.Handle);
    }

    SettingsForm settings;

    void ShowSettings()
    {
        if (settings != null)
        {
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.Activate();
            return;
        }
        settings = new SettingsForm();
        settings.Pick = SetTheme;
        settings.Speak = SetLanguage;
        settings.AskKey = ChangeKey;
        settings.OpenSetup = ShowSetup;
        settings.GetPack = delegate(string id) { ShowSetup(); setup.Extras(id); };
        Addons.Changed = settings.Fresh;
        settings.FormClosed += delegate
        {
            settings = null;
            Addons.Changed = null;
            sync.BeginInvoke((MethodInvoker)Trim);
        };
        settings.Show();
        settings.Activate();
        Native.SetForegroundWindow(settings.Handle);
    }

    HistoryForm history;

    void ShowHistory()
    {
        if (overlay != null) { EndPeekNow(true); return; }   // versteckte Maske zurueckholen statt nichts zu tun
        if (recording) return;
        if (history != null) { history.Activate(); return; }
        History.WaitPending(1500);                           // gerade kopierte Bilder sollen schon in der Liste stehen
        history = new HistoryForm();
        history.Edit = delegate(string p) { sync.BeginInvoke((MethodInvoker)delegate { OpenImage(p); }); };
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
    bool peeking, picking;
    int eatVk, typedVk;                // geschluckte Taste bis zum Loslassen; zuletzt beim Schreiben gedrueckte Taste
    HotkeyForm hotDlg;
    volatile bool recording, stopReq;
    Overlay overlay;
    Indicator indicator;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public App()
    {
        IntPtr h = sync.Handle; // Handle auf dem UI-Thread anlegen
        Gif.Sync = sync;
        using (Process me = Process.GetCurrentProcess()) ownPid = (uint)me.Id;
        deskProc = OnDeskSwitch;
        hookProc = HookCb;
        hook = Native.SetWindowsHookEx(13, hookProc, Native.GetModuleHandle(null), 0);

        SystemEvents.UserPreferenceChanged += PcChanged;
        tray.Icon = MakeIcon(SystemInformation.SmallIconSize.Width);
        SetTip();
        tray.Visible = true;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowHistory(); };
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Renderer = new DarkRenderer();
        tray.ContextMenuStrip.Opening += delegate { BuildMenu(); };
        Addons.Load(sync, ChangeAddonKey);
        Addons.Renew = delegate { ShowSetup(); setup.Extras(); };
        tray.BalloonTipClosed += delegate { onTip = null; };
        tray.BalloonTipClicked += delegate { Action go = onTip; onTip = null; if (go != null) go(); };
        Addons.Check(delegate { onTip = Addons.Renew; tray.ShowBalloonTip(6000, "Snipshot", L.PackOffer, ToolTipIcon.Info); });
        if (Cfg.Updates) FindUpdate(StartWait);
        BuildMenu();
        if (hook == IntPtr.Zero)
            tray.ShowBalloonTip(4000, "Snipshot", L.HookFailed, ToolTipIcon.Warning);
        if (!Cfg.Setup) sync.BeginInvoke((MethodInvoker)ShowSetup);       // nur beim ersten Start
    }

    Action onTip;                      // was ein Klick auf den Hinweis am Tray-Symbol tut
#if TEST
    public static int StartWait = 50;
#else
    const int StartWait = 30000;       // nach dem Anmelden ist das Netz oft noch nicht da
#endif

    // Einmal je Start, nur wenn eingeschaltet. Je Version gibt es einen Hinweis; danach steht sie nur in den Einstellungen.
    void FindUpdate(int wait)
    {
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = wait };
        t.Tick += delegate
        {
            t.Dispose();
            if (!Cfg.Updates) return;
            News.Check(delegate
            {
                Addons.Tell();
                if (News.State != News.Newer || Cfg.Told == News.Tag || onTip != null) return;
                Cfg.Told = News.Tag;
                Cfg.Save();
                string url = Help.Release(News.Tag);
                onTip = delegate { Help.Open(url); };
                tray.ShowBalloonTip(6000, "Snipshot", L.UpdateTip(News.Tag), ToolTipIcon.Info);
            });
        };
        t.Start();
    }

    static Icon MakeIcon(int size)
    {
        IntPtr h = Native.AppIcon(size);
        return h == IntPtr.Zero ? SystemIcons.Application : Icon.FromHandle(h);
    }

    void BuildMenu()
    {
        ContextMenuStrip m = tray.ContextMenuStrip;
        m.Items.Clear();
        m.Items.Add(L.CaptureNow, null, delegate { OnSnap(); });
        m.Items.Add(L.HistoryMenu, null, delegate { ShowHistory(); });
        m.Items.Add(L.OpenImage, null, delegate { PickImage(); });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(L.Settings + " …", null, delegate { ShowSettings(); });
        m.Items.Add(Help.Menu("snipshot"));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(L.Exit, null, delegate { ExitThread(); });
    }

    // Design wechseln: gilt sofort, auch in offenen Fenstern
    void SetTheme(Theme t)
    {
        Cfg.Theme = t.Id;
        Cfg.Save();
        ApplyTheme(t);
    }

    // Windows meldet geaenderte Einstellungen, oft mehrfach hintereinander
    void PcChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!Theme.Now.FollowsPc) return;
        try { sync.BeginInvoke((MethodInvoker)delegate { if (Theme.Now.FollowsPc && Theme.Now.FromWindows()) ApplyTheme(Theme.Now); }); } catch { }
    }

    void ApplyTheme(Theme t)
    {
        Theme.Use(t);
        Theme.Publish();
        if (hotDlg != null) hotDlg.Close();
        if (overlay != null) overlay.ThemeChanged();
        if (history != null) history.ThemeChanged();
        if (setup != null) setup.Dress();
        if (settings != null) settings.Dress();
        Addons.LangChanged();                      // offene Fenster der Addons neu zeichnen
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
        SetTip();
        Overlay o = overlay;
        if (o != null) o.LangChanged();
        HistoryForm hf = history;
        if (hf != null) hf.LangChanged();
        if (setup != null) setup.Dress();
        if (settings != null) settings.Dress();
        Addons.LangChanged();
    }

    void SetTip()
    {
        string t = L.TrayTip;
        tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;      // laenger erlaubt Windows nicht
    }

    // ---- Taste frei belegen ----
    void ChangeKey()
    {
        if (hotDlg != null) { hotDlg.Activate(); return; }
        ShowKeyDialog(new HotkeyForm(L.KeyTitle, L.KeyNow, Hot.Prt, 0, delegate(int vk, int mods)
        {
            if (Addons.UsesKey(vk, mods, null)) return null;
            Hot.Vk = vk;
            Hot.Mods = mods;
            Cfg.Save();
            SetTip();
            if (history != null) history.Invalidate();
            if (setup != null) setup.Invalidate();
            if (settings != null) settings.Invalidate();
            return L.KeySet;
        }));
    }

    void ShowKeyDialog(HotkeyForm dlg)
    {
        hotDlg = dlg;
        hotDlg.FormClosed += delegate { hotDlg = null; };
        hotDlg.Show();
        hotDlg.Activate();
        Native.SetForegroundWindow(hotDlg.Handle);
    }

    // Taste eines Addons
    void ChangeAddonKey(AddonHost a) { AskAddonKey(a, a.KeyName, a.DefVk, a.DefMods, a.TakeKey); }

    // a: null, solange das Addon noch nicht geladen ist
    void AskAddonKey(AddonHost a, string now, int defVk, int defMods, Action<int, int> take)
    {
        if (hotDlg != null) { hotDlg.Activate(); return; }
        ShowKeyDialog(new HotkeyForm(L.KeyTitle, L.KeyNowOf(now), defVk, defMods, delegate(int vk, int mods)
        {
            if (Hot.Uses(vk, mods) || Addons.UsesKey(vk, mods, a)) return null;
            take(vk, mods);
            return L.KeySetOf(Hot.NameOf(vk, mods));
        }));
    }

    // ---- Vorhandenes Bild oeffnen ----
    void PickImage()
    {
        if (overlay != null || recording || picking) return;
        string path = null;
        picking = true;
        try
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Snipshot";
                d.Filter = L.ImageFiles + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (d.ShowDialog() == DialogResult.OK) path = d.FileName;
            }
        }
        catch (Exception ex) { MessageBox.Show(L.OpenFailed(ex.Message), "Snipshot"); }
        finally { picking = false; }
        if (path != null) OpenImage(path);
    }

    void OpenImage(string path)
    {
        if (overlay != null || recording) return;
        Recording rec = null;
        Rectangle at;
        try
        {
            using (MemoryStream ms = new MemoryStream(HistoryForm.ReadShared(path)))
            using (Image img = Image.FromStream(ms))
            {
                Upright(img);
                rec = Recording.FromImage(Screen.FromPoint(Cursor.Position).Bounds, img, out at);
            }
        }
        catch (Exception ex)
        {
            // GDI+ meldet kaputte Bilder als "Nicht genuegend Speicher" oder "Ungueltiger Parameter": Dateiname dazu
            MessageBox.Show(L.OpenFailed(Path.GetFileName(path) + "\n" + ex.Message), "Snipshot");
            Trim();
            return;
        }
        ShowMask(rec, null, at);
    }

    // Handyfotos liegen oft quer in der Datei und tragen nur einen Vermerk zur Drehung
    static void Upright(Image img)
    {
        try
        {
            if (Array.IndexOf(img.PropertyIdList, 0x0112) < 0) return;
            int o = img.GetPropertyItem(0x0112).Value[0];
            if (o == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (o == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (o == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
        }
        catch { }
    }

#if TEST
    public static int Writes; static bool testAuto;      // Tests fassen den Autostart des PCs nicht an
    public static bool AutostartOn() { return testAuto; }
    public static void SetAutostart(bool on) { testAuto = on; Writes++; }
#else
    public static bool AutostartOn()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("Snipshot") != null;
        }
        catch { return false; }
    }

    public static void SetAutostart(bool on)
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
#endif

    IntPtr HookCb(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int msg = (int)w;
            int vk = Marshal.ReadInt32(l);
            bool down = msg == 0x100 || msg == 0x104;
            bool up = msg == 0x101 || msg == 0x105;
            bool ctrl = Native.Down(0x11);
            // Eine geschluckte Taste bleibt geschluckt, bis sie losgelassen wird (Wiederholungen, frueher geloestes Strg)
            if (vk == eatVk)
            {
                if (up) eatVk = 0;
                return (IntPtr)1;
            }
            HotkeyForm dlg = hotDlg;
            if (dlg != null && down && !Hot.IsModifier(vk) && Native.GetForegroundWindow() == dlg.Handle)
            {
                // Fenster "Taste aendern": die naechste Taste gehoert ihm. Esc, Tab, Enter und Leertaste allein bedienen das Fenster.
                int m = Hot.ModsDown();
                if ((m & ~Hot.Shift) != 0 || (vk != 0x1B && vk != 0x09 && vk != 0x0D && vk != 0x20))
                {
                    eatVk = vk;
                    sync.BeginInvoke((MethodInvoker)delegate { CalmMods(m); dlg.Got(vk, m); });
                    return (IntPtr)1;
                }
            }
            else if (down && vk == Hot.Vk)
            {
                int m = Hot.ModsDown();
                bool snap = m == Hot.Mods, hist = Hot.HistoryKey && m == (Hot.Mods | Hot.Ctrl);
                if (snap || hist)
                {
                    eatVk = vk;
                    sync.BeginInvoke((MethodInvoker)delegate { CalmMods(m); if (snap) OnSnap(); else ShowHistory(); });
                    return (IntPtr)1;
                }
            }
            else if (down && overlay == null && !recording)
            {
                AddonHost a = Addons.Find(vk);
                if (a != null)
                {
                    int m = Hot.ModsDown();
                    eatVk = vk;
                    sync.BeginInvoke((MethodInvoker)delegate { CalmMods(m); a.Press(); });
                    return (IntPtr)1;
                }
            }
            Overlay ov = overlay;
            if (ov != null && ov.Typing)
            {
                // Text wird geschrieben: alle Tasten gehen ganz normal an die Maske (auch ´ + e, AltGr, Rueck)
                if (down) typedVk = vk;
                return Native.CallNextHookEx(hook, code, w, l);
            }
            if (vk == typedVk)
            {
                // Enter oder Esc hat den Text beendet und ist noch gedrueckt: Wiederholungen duerfen die Maske nicht schliessen
                if (up) typedVk = 0;
                else if (ov != null && down) return (IntPtr)1;
            }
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
                    if (!ctrl && ov.CanPeek && MaskInput(ov))
                    {
                        SetPeeking(true);
                        sync.BeginInvoke((MethodInvoker)ov.BeginPeek);
                        return (IntPtr)1;
                    }
                }
                else if (Overlay.WantsKey((Keys)vk, ctrl) && MaskInput(ov))
                {
                    Keys k = (Keys)vk;
                    bool shift = Native.Down(0x10);
                    sync.BeginInvoke((MethodInvoker)delegate { ov.HandleKey(k, ctrl, shift); });
                    return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }

    // Wird eine Taste zu Alt oder Win geschluckt, sieht Windows nur Alt bzw. Win allein und oeffnet beim Loslassen
    // die Menueleiste oder das Startmenue. Eine unbelegte Taste dazwischen verhindert das.
    static void CalmMods(int m)
    {
        if ((m & (Hot.Alt | Hot.Win)) == 0) return;
        Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
        Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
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
        Tour.Busy = true;
        if (Tour.Began != null) Tour.Began();        // die Einrichtung soll nicht mit dem alten Schritt aufs Bild
        Rectangle b = Screen.FromPoint(Cursor.Position).Bounds;
        double secs = Cfg.Seconds;
        int fps = Cfg.Fps;
        bool pointer = Cfg.Cursor;
        if (secs >= 0.5)
        {
            indicator = new Indicator(b, secs);
            indicator.Show();
        }
        ThreadPool.QueueUserWorkItem(delegate
        {
            Recording rec = null;
            Exception err = null;
            try { rec = Recording.Capture(b, secs, fps, pointer, delegate { return stopReq; }); }
            catch (Exception ex) { err = ex; }
            sync.BeginInvoke((MethodInvoker)delegate { Done(rec, err); });
        });
    }

    void Done(Recording rec, Exception err)
    {
        if (indicator != null) { indicator.Close(); indicator.Dispose(); indicator = null; }
        recording = Tour.Busy = false;
        if (err != null || rec == null || rec.Count == 0)
        {
            Tour.Tell(Tour.Refresh);
            if (rec != null) rec.Dispose();
            tray.ShowBalloonTip(4000, "Snipshot", L.CaptureFailed(err != null ? err.Message : null), ToolTipIcon.Error);
            Trim();
            return;
        }
        // Fensterliste fuer den Modus "Fenster": direkt vor dem Zeigen der Maske (passt zum letzten Bild)
        WinInfo[] wins = null;
        try { wins = WinList.Capture(rec.Bounds); } catch { }
        ShowMask(rec, wins, Rectangle.Empty);
    }

    void ShowMask(Recording rec, WinInfo[] wins, Rectangle still)
    {
        try { overlay = new Overlay(rec, wins, still); }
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
            Tour.Mask = null;
            Tour.Tell(Tour.Refresh);
            SetPeeking(false);
            rec.Dispose();                     // liest ein GIF noch daraus, bleibt sie bis dahin
            if (o != null) o.Dispose();
            sync.BeginInvoke((MethodInvoker)Trim); // erst wenn das Fenster wirklich weg ist
        };
        overlay.Show();
        Tour.Mask = overlay;
        Tour.Tell(Tour.Snap);
        if (rec.Count == 1) Tour.Tell(Tour.Wheel);          // ein einzelnes Bild: nichts zu blaettern
    }

    // Speicher nach jeder Aufnahme wieder freigeben
    public static void Trim()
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
        SystemEvents.UserPreferenceChanged -= PcChanged;
        SetPeeking(false);
        Addons.StopAll();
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
            Theme.Use(Theme.Find(Cfg.Theme));
            Theme.Publish();
            History.CleanTemp();
            Discord.Clean();
            Packs.SwapAll();                     // vor dem Laden der Addons
            Application.Run(new App());
            Trim0(mx);
        }
    }

    static void Trim0(Mutex mx) { GC.KeepAlive(mx); }
}
