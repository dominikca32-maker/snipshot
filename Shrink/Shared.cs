// Aussehen und GIF-Packer aus Snipshot.cs (v1.2.1), damit der Schrumpfer allein laeuft. Dazu: Farben aus theme.ini.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Drawing.Text;

// Windows-DLLs nur aus System32, nie aus dem Ordner der exe: dort koennte jemand eine gleichnamige ablegen
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Native
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]
    static extern IntPtr LoadImage(IntPtr module, IntPtr id, uint type, int w, int h, uint flags);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    // Icon aus der eigenen exe in genau dieser Groesse (Windows raeumt es auf)
    public static IntPtr AppIcon(int size) { return LoadImage(GetModuleHandle(null), (IntPtr)32512, 1, size, size, 0x8000); }

    // Fuer Titelleiste und Taskleiste je das passende Bild, nicht ein verkleinertes
    public static void SetIcons(System.Windows.Forms.Form f)
    {
        EventHandler set = delegate
        {
            SendMessage(f.Handle, 0x80, (IntPtr)0, AppIcon(System.Windows.Forms.SystemInformation.SmallIconSize.Width));
            SendMessage(f.Handle, 0x80, (IntPtr)1, AppIcon(System.Windows.Forms.SystemInformation.IconSize.Width));
        };
        f.HandleCreated += set;
        f.Shown += set;
    }
    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(int ev, int flags, IntPtr a, IntPtr b);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SHParseDisplayName(string name, IntPtr ctx, out IntPtr pidl, uint attrs, out uint got);
    [DllImport("shell32.dll")]
    public static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint n, IntPtr[] items, uint flags);
}

// Gemeinsames Aussehen: Farben, runde Paneele, Tastenrahmen.
static class Ui
{
    public static Color Panel = Color.FromArgb(24, 24, 27);
    public static Color Card = Color.FromArgb(36, 36, 40);
    public static Color CardHot = Color.FromArgb(44, 44, 50);
    public static Color Key = Color.FromArgb(52, 52, 58);
    public static Color Text = Color.FromArgb(236, 236, 240);
    public static Color Sub = Color.FromArgb(160, 160, 170);
    public static Color Accent = Color.FromArgb(76, 156, 255);
    public static Color Green = Color.FromArgb(70, 210, 120);
    // Gruen fuer Schrift: auf hellem Grund so weit abgedunkelt, dass es gut lesbar ist (wie in Snipshot)
    public static Color GreenText
    {
        get
        {
            Color c = Green;
            for (int i = 0; i < 20 && Lum(Panel) > 0.5 && (Lum(Panel) + 0.05) / (Lum(c) + 0.05) < 5.5; i++) c = Color.FromArgb(c.R * 9 / 10, c.G * 9 / 10, c.B * 9 / 10);
            return c;
        }
    }
    static double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
    static double Lum(Color c) { return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B); }
    public static Color OnAccent = Color.FromArgb(11, 26, 46), Warn = Color.FromArgb(255, 170, 80), Tint = Color.White;
    public static float Shape = 1, EdgeGain = 1;       // Rundung und Deckkraft der Raender
    public static string Face = "Segoe UI", FaceStrong = "Segoe UI Semibold";

    // Design von Snipshot: theme.ini neben Snipshot.exe. Ohne die Datei bleibt es dunkel.
    public static void LoadTheme()
    {
        string path = T.Beside("theme.ini");
        if (path == null) return;
        try
        {
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq < 1) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (k == "Font") Face = v;
                else if (k == "FontStrong") FaceStrong = v;
                else if (k == "Shape") Shape = float.Parse(v, CultureInfo.InvariantCulture);
                else if (k == "EdgeGain") EdgeGain = float.Parse(v, CultureInfo.InvariantCulture);
                else if (v.StartsWith("#"))
                {
                    System.Reflection.FieldInfo fi = typeof(Ui).GetField(k);
                    if (fi != null && fi.FieldType == typeof(Color)) fi.SetValue(null, ColorTranslator.FromHtml(v));
                }
            }
        }
        catch { }
    }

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
        float d = Math.Min(rad * 2 * Shape, Math.Min(r.Width, r.Height));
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

    public static Color White(int alpha) { return Color.FromArgb(Math.Min(255, (int)(alpha * EdgeGain)), Tint); }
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
        using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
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
            Tick(g, c, w, r);
        }
        else using (GraphicsPath p = Round(r, r.Width * 0.22f))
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
        Ui.EdgeRound(g, Ui.White(30), 1, r, rad);
    }

    // Kleines Etikett (Groesse der Auswahl, Fenstertitel)
    public static void Pill(Graphics g, RectangleF r, float rad)
    {
        Ui.FillRound(g, Color.FromArgb(235, Panel), r, rad);
        Ui.EdgeRound(g, Ui.White(44), 1, r, rad);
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
        Ui.FillRound(g, Ui.Black(120), new RectangleF(r.X, r.Y + 2, r.Width, r.Height), rad);
        Ui.FillRound(g, Key, r, rad);
        Ui.EdgeRound(g, Ui.White(45), 1, r, rad);
        StrC(g, s, f, Text, r);
    }

    public static void DarkTitle(IntPtr h)
    {
        try
        {
            int on = Panel.GetBrightness() < 0.5f ? 1 : 0;
            if (Native.DwmSetWindowAttribute(h, 20, ref on, 4) != 0) Native.DwmSetWindowAttribute(h, 19, ref on, 4);
        }
        catch { }
    }
}

static partial class Gif
{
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
