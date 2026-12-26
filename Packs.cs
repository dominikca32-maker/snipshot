// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 B6EDC9C4F94987F76054D7250B87D0CC1226CF4ABB5BCD1D74547C83B1EF599A" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79872 065040C9F24E7545A3DFAABFE7874257B9123F326F093B9864D6EBCD48BAFCDD", "Shrink.dll 7168 CA321AF1686D1A5E75DE6C7BF6993313CCD9F27D1F0D78B0143F6E3E0BDB0404" } }
    };
}
