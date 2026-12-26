// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 7B9449BDE10470B629D3F971F0A9D2A49A1A7E10CD227D331207F9961A0F2AAC" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79872 963201C21A484EBA4B307E3C76ECFA5F658BB4B4B316A7380F8ECFF5EF04A6BE", "Shrink.dll 6656 7BE2E60DD47C6B5289E2BA18EF4310D1B6035E1109507E4189990B608137B53D" } }
    };
}
