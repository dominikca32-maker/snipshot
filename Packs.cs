// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.1";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 39424 4A992544AD34CDE3F0C60149C709B9D6F61AA554DF918DEED81BE391A6D17104" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 80896 6956B62957639C096F61416B5D7D6616BC90B23EFE2EAB0E67E412CB3E2F8D55", "Shrink.dll 7680 EAEE92EF9D5A66A7819AB1FA467C22AAA11A46954D5081A87BF0EF61E9DE5F40" } }
    };
}
