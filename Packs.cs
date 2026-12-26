// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 8B76D8BF5BB5AB0D1261949C04C26B9EC1C54C45FC27C52A299A9AB9E963F071" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 78848 F8CFA8F83D05E5FF3F9400F2B96D395D5F081F9D4AB6209F3F3840089D577248", "Shrink.dll 6656 DB171EAC9D99F18507872C251749C40DAD5A7EB2E60DD754F24B27548DB04732" } }
    };
}
