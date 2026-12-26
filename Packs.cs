// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 CE581E8BEC5E1304E659D093E27B6EC06D65FB6C0E83353D88C2BD62B86A1633" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79872 E2BB3E5B259E78E54DAA52BE0FB973184FBF5541280E208D6E90294C7D7CCE00", "Shrink.dll 7168 4E4F9855F75610ADDF78506781EA4FD46F38FAEA5F4B570861C35FD36BF14F37" } }
    };
}
