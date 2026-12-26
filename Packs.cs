// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38400 808AB95CF2F8149BB453BF0A3EFACE0ED6A1C9B53EE33BCAEA7D40C7EB396DFC" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 55296 A94DBD2E447AEB482145CCE8475E8C83FE53A6FDEA68A9D3793CB4126FE313DF", "Shrink.dll 6656 19E9F62827408970FEF571C44C3BE42E5DEA8A3375F5ED5B4B30A5C07CB8AE57" } }
    };
}
