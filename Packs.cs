// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 74B89FA55EA224C4233BB8A3501B3D52481207459C1D61BB26D6CF9A2AEC968E" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79872 47D14B07FE011B71735703E79BD3C71C76D43262CC23D00AB732812F7D5D7344", "Shrink.dll 6656 0495798B1E141F1775BBC3B685AE23A687CDEC3F946FB1F7967D939C6F80A61D" } }
    };
}
