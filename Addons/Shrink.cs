// Addon "Shrink" fuer Snipshot: ergaenzt nur die Einstellungen. Die Arbeit macht Addons\Shrink\Snipshot-Shrink.exe,
// die auch ohne Snipshot laeuft; darum kostet das Addon im Leerlauf nichts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

public sealed class ShrinkAddon : Addon
{
    AddonHost host;

    public override int Api { get { return AddonHost.Version; } }
    public override string Name { get { return P("Verkleinern", "Shrink", "Reducir"); } }
    public override void Start(AddonHost h)
    {
        host = h;
        if (!File.Exists(Exe)) throw new FileNotFoundException("Snipshot-Shrink.exe");
    }

    string P(string de, string en, string es) { return host.Lang == 0 ? de : (host.Lang == 1 ? en : es); }
    string Exe { get { return Path.Combine(host.Folder, "Snipshot-Shrink.exe"); } }

    bool InMenu
    {
        get
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(@"Software\Classes\SystemFileAssociations\video\shell\SnipshotShrink\command"))
                return r != null && ((r.GetValue("") as string) ?? "").StartsWith("\"" + Exe + "\"", StringComparison.OrdinalIgnoreCase);
        }
    }

    void Run(string args)
    {
        try { using (Process.Start(new ProcessStartInfo(Exe, args) { UseShellExecute = false })) { } }
        catch (Exception ex) { host.Say(ex.Message, false); }
    }

    // Den Eintrag schreibt das andere Programm; ist es fertig, zeigen offene Einstellungen den neuen Stand
    void SetMenu(bool on)
    {
        try
        {
            Process p = Process.Start(new ProcessStartInfo(Exe, on ? "/menu-on" : "/menu-off") { UseShellExecute = false });
            p.Exited += delegate { host.Changed(); p.Dispose(); };
            p.EnableRaisingEvents = true;          // danach: meldet auch, wenn es schon fertig ist
        }
        catch (Exception ex) { host.Say(ex.Message, false); }
    }

    public override void Menu(ToolStripItemCollection items)
    {
        items.Add(new ToolStripMenuItem(P("Dateien wählen...", "Choose files...", "Elegir archivos..."), null, delegate { Choose(); }));
        bool on = InMenu;
        items.Add(host.Toggle(P("Eintrag im Rechtsklick-Menü", "Entry in the right-click menu", "Entrada en el menú contextual"), on, delegate { SetMenu(!on); }));
    }

    // Wer das Extra waehlt, will den Rechtsklick; abschalten geht in den Einstellungen
    public override void Installed() { SetMenu(true); }

    // Der Text im Rechtsklick-Menue folgt der Sprache
    public override void LangChanged() { if (InMenu) SetMenu(true); }

    void Choose()
    {
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Multiselect = true;
            d.Title = Name;
            d.Filter = P("Videos und Bilder", "Videos and images", "Vídeos e imágenes") + "|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.avi;*.wmv;*.mpg;*.mpeg;*.ts;*.m2ts;*.mts;*.3gp;*.asf;*.png;*.jpg;*.jpeg;*.jfif;*.bmp;*.webp;*.heic;*.heif;*.avif;*.tif;*.tiff;*.gif;*.jxr";
            if (d.ShowDialog() != DialogResult.OK) return;
            List<string> q = new List<string>();
            foreach (string f in d.FileNames) q.Add("\"" + f + "\"");
            Run(string.Join(" ", q.ToArray()));
        }
    }
}
