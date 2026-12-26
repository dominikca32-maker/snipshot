// Das eigentliche Verkleinern: Videos ueber den Umwandler von Windows (Windows.Media.Transcoding),
// Bilder ueber die Bildleser von Windows, GIFs mit dem Packer aus Snipshot. Kein Netz, keine Zusatzprogramme.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

// Fehler mit fertigem Text fuer die Oberflaeche
sealed class ShrinkException : Exception
{
    public ShrinkException(string text) : base(text) { }
}

sealed class Job
{
    public string Source, Result;           // Result: fertige Datei; bei "passt schon" die Quelle selbst
    public long SourceSize, ResultSize;
    public string Info = "", Error;         // Info: z. B. "720p, 60 fps"
    public double Progress;
    public int State;                       // siehe unten
    public volatile bool Cancel;
    public const int Waiting = 0, Running = 1, Done = 2, Fits = 3, Failed = 4, Canceled = 5;
}

static class Engine
{
    public static readonly string[] VideoExt = { ".mp4", ".m4v", ".mov", ".mkv", ".webm", ".avi", ".wmv", ".mpg", ".mpeg", ".ts", ".m2ts", ".mts", ".3gp", ".asf" };
    public static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".jfif", ".bmp", ".webp", ".heic", ".heif", ".avif", ".tif", ".tiff", ".gif", ".jxr" };

    // MB zaehlt hier 1.000.000 Bytes: so passt die Datei auch dann, wenn eine Seite anders rechnet als Windows
    public static long Limit(int mb) { return mb * 1000000L; }

    static string Ext(string p) { return Path.GetExtension(p).ToLowerInvariant(); }
    public static bool IsVideo(string p) { return Array.IndexOf(VideoExt, Ext(p)) >= 0; }
    public static bool Known(string p) { return IsVideo(p) || Array.IndexOf(ImageExt, Ext(p)) >= 0; }

    public static void Run(Job j, int mb)
    {
        string temp = null;
        try
        {
            long limit = Limit(mb);
            j.SourceSize = new FileInfo(j.Source).Length;
            if (!Known(j.Source)) throw new ShrinkException(T.Unknown);
            if (j.SourceSize <= limit)
            {
                j.Result = j.Source;
                j.ResultSize = j.SourceSize;
                j.State = Job.Fits;
                return;
            }
            string dir = Path.Combine(Path.GetTempPath(), "Snipshot-Shrink");
            Directory.CreateDirectory(dir);
            temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
            string ext = IsVideo(j.Source) ? Video.Shrink(j, temp, limit, mb) : (Ext(j.Source) == ".gif" ? Gif.Shrink(j, temp, limit) : Picture.Shrink(j, temp, limit));
            Check(j);
            if (ext == ".mp4") Mp4.Strip(temp);
            j.ResultSize = new FileInfo(temp).Length;
            if (j.ResultSize > limit) throw new ShrinkException(T.NotSmall);
            j.Result = Place(temp, j.Source, mb, ext);
            j.State = Job.Done;
        }
        catch (OperationCanceledException) { j.State = Job.Canceled; }
        catch (Exception ex)
        {
            j.State = j.Cancel ? Job.Canceled : Job.Failed;
            j.Error = ex is ShrinkException ? ex.Message : T.Failed(ex.Message.Trim());
        }
        finally
        {
            if (temp != null) try { File.Delete(temp); } catch { }
        }
    }

    public static void Check(Job j) { if (j.Cancel) throw new OperationCanceledException(); }

    // Neben das Original; ist der Ordner gesperrt, in den Video- oder Bilderordner. Ueberschreibt nie etwas.
    static string Place(string temp, string source, int mb, string ext)
    {
        string name = Path.GetFileNameWithoutExtension(source) + "-" + mb + "MB";
        string other = Environment.GetFolderPath(IsVideo(source) ? Environment.SpecialFolder.MyVideos : Environment.SpecialFolder.MyPictures);
        try { return Move(temp, Path.GetDirectoryName(source), name, ext); }
        catch (UnauthorizedAccessException) { return Move(temp, other, name, ext); }
        catch (IOException) { return Move(temp, other, name, ext); }
    }

    static string Move(string temp, string dir, string name, string ext)
    {
        for (int i = 1; ; i++)
        {
            string p = Path.Combine(dir, name + (i > 1 ? " (" + i + ")" : "") + ext);
            if (File.Exists(p)) continue;
            File.Move(temp, p);
            return p;
        }
    }

    // Auf Windows warten, mit Abbruch
    public static R Wait<R>(IAsyncOperation<R> op, Job j)
    {
        while (op.Status == AsyncStatus.Started)
        {
            if (j.Cancel) op.Cancel();
            Thread.Sleep(5);
        }
        if (op.Status == AsyncStatus.Canceled) throw new OperationCanceledException();
        if (op.Status == AsyncStatus.Error) throw op.ErrorCode;
        return op.GetResults();
    }

    public static StorageFile Open(string path, Job j) { return Wait(StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)), j); }
}

// Titel, Namen, Kommentare und Standort: Windows uebernimmt sie beim Umwandeln, in Discord haben sie nichts zu suchen.
// Die Bloecke werden geleert und als "free" (unbenutzt) markiert; so verschiebt sich in der Datei nichts.
static class Mp4
{
    public static void Strip(string file)
    {
        using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.ReadWrite)) Walk(s, 0, s.Length);
    }

    static long Num(Stream s, int n) { long v = 0; while (n-- > 0) v = v << 8 | (long)(byte)s.ReadByte(); return v; }

    static void Walk(Stream s, long at, long end)
    {
        while (at + 8 <= end)
        {
            s.Position = at;
            long size = Num(s, 4), head = 8;
            byte[] b = new byte[4];
            s.Read(b, 0, 4);
            string type = Encoding.ASCII.GetString(b);
            if (size == 1) { size = Num(s, 8); head = 16; }
            if (size == 0) size = end - at;
            if (size < head || size > end - at) return;
            if (type == "moov" || type == "trak") Walk(s, at + head, at + size);
            else if (type == "udta" || type == "meta" || type == "uuid")
            {
                s.Position = at + 4;
                s.Write(Encoding.ASCII.GetBytes("free"), 0, 4);
                s.Position = at + head;
                byte[] zero = new byte[65536];
                for (long left = size - head; left > 0; left -= zero.Length) s.Write(zero, 0, (int)Math.Min(left, zero.Length));
            }
            at += size;
        }
    }
}

static class Video
{
    static readonly int[] Sides = { 2160, 1440, 1080, 900, 720, 540, 480, 360, 240 };
    const double MinTotal = 150000;         // darunter ist nichts mehr zu erkennen

    public sealed class Plan
    {
        public int W, H;
        public double Fps, Video, Audio;    // Bit je Sekunde
    }

    // Bitrate, die ein Bild dieser Groesse braucht, um noch ordentlich auszusehen
    static double Need(double w, double h, double fps) { return 0.055 * w * h * 30 * Math.Pow(fps / 30, 0.6); }

    // Verteilt den Platz auf Bild und Ton und waehlt die groesste Aufloesung, die damit noch gut aussieht
    static Plan Make(int w, int h, double fps, bool sound, double total)
    {
        Plan p = new Plan();
        p.Audio = !sound ? 0 : (total > 1500000 ? 160000 : (total > 700000 ? 128000 : 96000));      // mehr Stufen hat der AAC-Packer von Windows nicht
        p.Video = Math.Max(total - p.Audio, 50000);
        int shorter = Math.Min(w, h);
        double low = Math.Min(fps, 30);
        List<int> sides = new List<int>();
        sides.Add(shorter);
        foreach (int s in Sides) if (s < shorter) sides.Add(s);
        foreach (int s in sides)
        {
            double k = (double)s / shorter;
            p.W = Even(w * k); p.H = Even(h * k); p.Fps = low;
            if (s >= 720 && Need(p.W, p.H, fps) <= p.Video) { p.Fps = fps; break; }
            if (Need(p.W, p.H, low) <= p.Video) break;
        }
        if (p.Video < 120000) p.Fps = Math.Min(p.Fps, 15);
        return p;
    }

    static int Even(double v) { return Math.Max(2, (int)Math.Round(v / 2) * 2); }

    public static string Shrink(Job j, string temp, long limit, int mb)
    {
        bool hevc = false;
        try { return ByWindows(j, temp, limit, mb, ref hevc); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            ShrinkException se = ex as ShrinkException;
            if (se != null && se.Message != T.CantRead) throw;
            Engine.Check(j);
            // Was Windows nicht lesen kann, meistens HEVC, uebernimmt ffmpeg, falls es auf dem PC ist
            string exe = Ffmpeg.Find();
            if (exe != null) return Ffmpeg.Shrink(exe, j, temp, limit, mb);
            if (hevc) throw new ShrinkException(T.NeedHevc);
            throw;
        }
    }

    static string ByWindows(Job j, string temp, long limit, int mb, ref bool hevc)
    {
        StorageFile src = Engine.Open(j.Source, j);
        MediaEncodingProfile from;
        try { from = Engine.Wait(MediaEncodingProfile.CreateFromFileAsync(src), j); }
        catch (OperationCanceledException) { throw; }
        catch { throw new ShrinkException(T.CantRead); }
        Windows.Storage.FileProperties.VideoProperties vp = Engine.Wait(src.Properties.GetVideoPropertiesAsync(), j);
        double sec = vp.Duration.TotalSeconds;
        if (from.Video == null || from.Video.Width == 0 || sec <= 0) throw new ShrinkException(T.CantRead);
        hevc = from.Video.Subtype.StartsWith("HEVC", StringComparison.OrdinalIgnoreCase);

        int w = (int)from.Video.Width, h = (int)from.Video.Height;
        double fps = from.Video.FrameRate.Denominator > 0 ? (double)from.Video.FrameRate.Numerator / from.Video.FrameRate.Denominator : 30;
        // Bei WebM raet Windows die Bildrate und nennt 15
        if (fps < 1 || (fps < 30 && j.Source.EndsWith(".webm", StringComparison.OrdinalIgnoreCase))) fps = 30;
        bool sound = from.Audio != null && from.Audio.SampleRate > 0;
        return Rounds(j, temp, limit, mb, sec, w, h, fps, sound, delegate(Plan p) { Encode(j, src, temp, p, sound); });
    }

    // Umwandeln, nachmessen und bei Bedarf mit weniger Bitrate noch einmal
    public static string Rounds(Job j, string temp, long limit, int mb, double sec, int w, int h, double fps, bool sound, Action<Plan> encode)
    {
        double total = limit * 8 * 0.96 / sec;
        if (total < MinTotal) throw new ShrinkException(T.TooLong(mb, (int)(limit * 8 * 0.96 / MinTotal / 60)));
        for (int round = 1; ; round++)
        {
            Plan p = Make(w, h, Math.Min(fps, 60), sound, total);
            j.Info = Math.Min(p.W, p.H) + "p, " + Math.Round(p.Fps) + " fps";
            j.Progress = 0;
            encode(p);
            long size = new FileInfo(temp).Length;
            if (size <= limit) return ".mp4";
            if (round == 4) throw new ShrinkException(T.NotSmall);
            total *= 0.95 * limit / size;       // der Packer hat sich nicht an die Vorgabe gehalten
        }
    }

    static void Encode(Job j, StorageFile src, string temp, Plan p, bool sound)
    {
        MediaEncodingProfile to = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
        to.Video.Width = (uint)p.W;
        to.Video.Height = (uint)p.H;
        to.Video.Bitrate = (uint)p.Video;
        to.Video.FrameRate.Numerator = (uint)Math.Round(p.Fps * 1000);
        to.Video.FrameRate.Denominator = 1000;
        to.Video.PixelAspectRatio.Numerator = 1;
        to.Video.PixelAspectRatio.Denominator = 1;
        to.Video.ProfileId = H264ProfileIds.High;
        to.Audio = sound ? AudioEncodingProperties.CreateAac(48000, 2, (uint)p.Audio) : null;

        File.WriteAllBytes(temp, new byte[0]);
        MediaTranscoder tc = new MediaTranscoder();
        tc.HardwareAccelerationEnabled = true;
        tc.AlwaysReencode = true;
        PrepareTranscodeResult ready = Engine.Wait(tc.PrepareFileTranscodeAsync(src, Engine.Open(temp, j), to), j);
        if (!ready.CanTranscode) throw new ShrinkException(T.CantRead);
        IAsyncActionWithProgress<double> op = ready.TranscodeAsync();
        op.Progress = delegate(IAsyncActionWithProgress<double> a, double v) { j.Progress = v / 100; };
        bool stop = false;
        while (op.Status == AsyncStatus.Started)
        {
            if (j.Cancel && !stop) { stop = true; op.Cancel(); }
            Thread.Sleep(30);
        }
        if (op.Status == AsyncStatus.Canceled) throw new OperationCanceledException();
        if (op.Status == AsyncStatus.Error) throw op.ErrorCode;
        op.GetResults();
    }
}

// Nur als Ersatz: ein ffmpeg, das schon auf dem PC ist. Mitgeliefert oder heruntergeladen wird keins.
static class Ffmpeg
{
    public static string Find()
    {
        List<string> dirs = new List<string>();
        dirs.Add(AppDomain.CurrentDomain.BaseDirectory);
        dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
        foreach (string d in dirs)
            try
            {
                string p = Path.Combine(d.Trim().Trim('"'), "ffmpeg.exe");
                if (Path.IsPathRooted(p) && File.Exists(p)) return p;
            }
            catch (ArgumentException) { }
        return null;
    }

    // Nur echte Videoformate: eine als Video getarnte Abspielliste koennte sonst andere Dateien ins Ergebnis holen
    const string Only = "-format_whitelist mov,matroska,avi,asf,mpeg,mpegvideo,mpegts ";

    static Process Start(string exe, string args)
    {
        ProcessStartInfo si = new ProcessStartInfo(exe, "-hide_banner -nostdin " + args);
        si.UseShellExecute = false;
        si.CreateNoWindow = true;
        si.RedirectStandardError = true;
        Process p = Process.Start(si);
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        return p;
    }

    static double Num(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

    public static string Shrink(string exe, Job j, string temp, long limit, int mb)
    {
        string about;
        using (Process p = Start(exe, Only + "-i \"" + j.Source + "\"")) { about = p.StandardError.ReadToEnd(); p.WaitForExit(); }
        Match d = Regex.Match(about, @"Duration: (\d+):(\d+):([\d.]+)"), v = Regex.Match(about, @"Stream #0[^\n]*Video:[^\n]*?[ ,](\d{2,5})x(\d{2,5})[^\n]*"), r = Regex.Match(v.Value, @"([\d.]+) fps");
        if (!d.Success || !v.Success) throw new ShrinkException(T.CantRead);
        double sec = Num(d.Groups[1].Value) * 3600 + Num(d.Groups[2].Value) * 60 + Num(d.Groups[3].Value);
        if (sec <= 0) throw new ShrinkException(T.CantRead);
        bool sound = Regex.IsMatch(about, @"Stream #0[^\n]*Audio:"), hdr = Regex.IsMatch(v.Value, "smpte2084|arib-std-b67");
        return Video.Rounds(j, temp, limit, mb, sec, int.Parse(v.Groups[1].Value), int.Parse(v.Groups[2].Value), r.Success ? Num(r.Groups[1].Value) : 30, sound, delegate(Video.Plan p)
        {
            int s = Math.Min(p.W, p.H), k = (int)(p.Video / 1000);
            string vf = "fps=" + p.Fps.ToString("0.###", CultureInfo.InvariantCulture) + ",scale='if(gt(iw,ih),-2," + s + ")':'if(gt(iw,ih)," + s + ",-2)'";
            if (hdr) vf += ",zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv";
            string a = "-y " + Only + "-i \"" + j.Source + "\" -map 0:v:0 -map 0:a:0? -map_metadata -1 -map_chapters -1 -sn -dn -vf \"" + vf + ",format=yuv420p\" -c:v libx264 -preset veryfast -b:v " + k + "k -maxrate " + k * 3 / 2 + "k -bufsize " + k * 3 + "k"
                + (sound ? " -c:a aac -ac 2 -ar 48000 -b:a " + (int)(p.Audio / 1000) + "k" : "") + " -movflags +faststart -f mp4 \"" + temp + "\"";
            Run(exe, a, j, sec);
        });
    }

    static void Run(string exe, string args, Job j, double sec)
    {
        using (Process p = Start(exe, args))
        {
            string last = "";
            p.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e)
            {
                if (string.IsNullOrEmpty(e.Data)) return;
                Match m = Regex.Match(e.Data, @"time=(\d+):(\d+):([\d.]+)");
                if (m.Success) j.Progress = (Num(m.Groups[1].Value) * 3600 + Num(m.Groups[2].Value) * 60 + Num(m.Groups[3].Value)) / sec;
                else last = e.Data;
            };
            p.BeginErrorReadLine();
            while (!p.WaitForExit(100))
                if (j.Cancel) { try { p.Kill(); } catch { } p.WaitForExit(); }
            p.WaitForExit();
            Engine.Check(j);
            if (p.ExitCode != 0) throw new ShrinkException(T.Failed("ffmpeg: " + last.Trim()));
        }
    }
}

static class Picture
{
    public static string Shrink(Job j, string temp, long limit)
    {
        StorageFile f = Engine.Open(j.Source, j);
        using (Windows.Storage.Streams.IRandomAccessStream s = Engine.Wait(f.OpenAsync(FileAccessMode.Read), j))
        {
            BitmapDecoder dec;
            try { dec = Engine.Wait(BitmapDecoder.CreateAsync(s), j); }
            catch (OperationCanceledException) { throw; }
            catch { throw new ShrinkException(T.CantRead); }
            if (dec.FrameCount > 1 && Path.GetExtension(j.Source).ToLowerInvariant() == ".webp") throw new ShrinkException(T.Moving);

            double k = 1;
            // GDI+ kann hoechstens 65535 Punkte je Seite
            k = Math.Min(k, 65000.0 / Math.Max(dec.PixelWidth, dec.PixelHeight));
            bool clear = false;
            for (int round = 0; round < 8; round++)
            {
                Engine.Check(j);
                long size = 0;
                using (Bitmap b = Read(dec, k, j, ref clear))
                {
                    j.Info = b.Width + " × " + b.Height;
                    if (clear)
                    {
                        b.Save(temp, ImageFormat.Png);
                        size = new FileInfo(temp).Length;
                        if (size <= limit) return ".png";
                    }
                    else foreach (long q in new long[] { 93, 88, 82, 75 })
                    {
                        Engine.Check(j);
                        Jpeg(b, temp, q);
                        size = new FileInfo(temp).Length;
                        if (size <= limit) return ".jpg";
                    }
                }
                k *= Math.Min(0.9, Math.Sqrt((double)limit / size) * 0.97);
                j.Progress = (round + 1) / 8.0;
            }
        }
        throw new ShrinkException(T.NotSmall);
    }

    static void Jpeg(Bitmap b, string path, long quality)
    {
        foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
            if (c.FormatID == ImageFormat.Jpeg.Guid)
                using (EncoderParameters ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                    b.Save(path, c, ep);
                    return;
                }
    }

    // Liest das Bild gleich verkleinert, richtig herum gedreht und in normalen Farben. clear: hat durchsichtige Stellen
    static Bitmap Read(BitmapDecoder dec, double k, Job j, ref bool clear)
    {
        BitmapTransform t = new BitmapTransform();
        t.ScaledWidth = (uint)Math.Max(1, Math.Round(dec.PixelWidth * k));
        t.ScaledHeight = (uint)Math.Max(1, Math.Round(dec.PixelHeight * k));
        t.InterpolationMode = BitmapInterpolationMode.Fant;
        PixelDataProvider pd = Engine.Wait(dec.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, t, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb), j);
        byte[] px = pd.DetachPixelData();
        bool turned = dec.OrientedPixelWidth != dec.PixelWidth;
        int w = (int)(turned ? t.ScaledHeight : t.ScaledWidth), h = (int)(turned ? t.ScaledWidth : t.ScaledHeight);
        if (!clear) for (long i = 3; i < px.LongLength; i += 4) if (px[i] != 255) { clear = true; break; }
        PixelFormat pf = clear ? PixelFormat.Format32bppArgb : PixelFormat.Format32bppRgb;
        Bitmap b = new Bitmap(w, h, pf);
        BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, pf);
        for (int y = 0; y < h; y++) Marshal.Copy(px, y * w * 4, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w * 4);
        b.UnlockBits(d);
        return b;
    }
}

static partial class Gif
{
    public static string Shrink(Job j, string temp, long limit)
    {
        using (Image img = Image.FromFile(j.Source))
        {
            int n = img.GetFrameCount(FrameDimension.Time);
            int[] delay = new int[n];               // Hundertstelsekunden
            try
            {
                byte[] v = img.GetPropertyItem(0x5100).Value;
                for (int i = 0; i < n; i++) delay[i] = BitConverter.ToInt32(v, i * 4);
            }
            catch (ArgumentException) { }
            for (int i = 0; i < n; i++) if (delay[i] < 2) delay[i] = 10;       // so zeigen es auch die Browser

            double k = Math.Min(0.95, Math.Sqrt((double)limit / j.SourceSize));
            int step = 1;
            for (int round = 0; round < 10; round++)
            {
                if (Encode(j, img, temp, limit, k, step, delay)) return ".gif";
                if (round % 3 == 2 && n / step > 20) step++;
                else k *= 0.82;
            }
        }
        throw new ShrinkException(T.NotSmall);
    }

    // false, sobald die Datei zu gross wird
    static bool Encode(Job j, Image img, string temp, long limit, double k, int step, int[] delay)
    {
        int w = Math.Max(1, (int)Math.Round(img.Width * k)), h = Math.Max(1, (int)Math.Round(img.Height * k));
        j.Info = w + " × " + h;
        int[] cur = new int[w * h], prev = new int[w * h];
        List<long> pos = new List<long>();
        List<int> show = new List<int>();
        Quant q = new Quant();
        using (FileStream s = File.Create(temp))
        using (Bitmap small = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        using (Graphics g = Graphics.FromImage(small))
        {
            s.Write(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, 0, 6);
            Word(s, w); Word(s, h);
            s.WriteByte(0x70); s.WriteByte(0); s.WriteByte(0);
            s.Write(new byte[] { 0x21, 0xFF, 11, 0x4E, 0x45, 0x54, 0x53, 0x43, 0x41, 0x50, 0x45, 0x32, 0x2E, 0x30, 3, 1, 0, 0, 0 }, 0, 19);
            for (int i = 0; i < delay.Length; i++)
            {
                Engine.Check(j);
                j.Progress = (double)i / delay.Length;
                if (i % step != 0) { show[show.Count - 1] += delay[i]; continue; }
                img.SelectActiveFrame(FrameDimension.Time, i);
                g.Clear(Color.White);
                Ui.Scale(g, img, new Rectangle(0, 0, w, h), new Rectangle(0, 0, img.Width, img.Height), InterpolationMode.HighQualityBilinear);
                BitmapData d = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, cur, 0, cur.Length);
                small.UnlockBits(d);
                for (int p = 0; p < cur.Length; p++) cur[p] &= 0xFFFFFF;
                Rectangle r = show.Count == 0 ? new Rectangle(0, 0, w, h) : Changed(cur, prev, w, h);
                if (r.IsEmpty) { show[show.Count - 1] += delay[i]; continue; }
                show.Add(delay[i]);
                int bits = q.Run(cur, show.Count == 1 ? null : prev, w, r);
                s.WriteByte(0x21); s.WriteByte(0xF9); s.WriteByte(4);
                s.WriteByte((byte)(4 | (q.Clear >= 0 ? 1 : 0)));
                pos.Add(s.Position);
                Word(s, 0);
                s.WriteByte((byte)Math.Max(0, q.Clear));
                s.WriteByte(0);
                s.WriteByte(0x2C);
                Word(s, r.X); Word(s, r.Y); Word(s, r.Width); Word(s, r.Height);
                s.WriteByte((byte)(0x80 | (bits - 1)));
                s.Write(q.Pal, 0, 3 << bits);
                Lzw(s, q.Idx, r.Width * r.Height, Math.Max(2, bits));
                if (s.Position > limit - 1) return false;
                int[] t = prev; prev = cur; cur = t;
            }
            s.WriteByte(0x3B);
            for (int i = 0; i < pos.Count; i++) { s.Position = pos[i]; Word(s, Math.Min(show[i], 65535)); }
        }
        return true;
    }
}
