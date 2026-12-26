// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 E71BD3866B27D0E0B583884B9A735A3D55D65853D8929F8285712B05EB2921D8" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79360 68FC114438463D067D1126CE8454233321A14B951E8CE8D0851259F201E6CD3A", "Shrink.dll 6656 1B44A1976C1BCEF31AC2BE1793175305B0E63A18F0835BDA2F8312417FABD7D9" } }
    };
}
