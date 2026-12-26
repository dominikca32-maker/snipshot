// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38400 1A63DFAD96AEAFB41BD0E82F9DFD1B5EDC60E6225BBB15B178021912066A0EA0" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 77824 E11A3E8A5E0B950E5703A4EF2DDD15FACBBD9BC244D710538BBFF12FF45C6DA1", "Shrink.dll 6656 B56901D0F040D6777E1C745ADE182E97A365C21E0D44A0224E56D9D71F7F0261" } }
    };
}
