// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "v1.3.0";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { "Clipboard.dll 38912 3201D4564EDD67222870F3EFB94405EDF548F60F11DE316DB9E9FBAE4598AD18" } },
        new Pack { Id = "Shrink", Files = new string[] { "Shrink/Snipshot-Shrink.exe 79872 DD6255DEBAA6FBD634F22F2509E9F8238AF0F4F8416C4699FDAED9E49EC5AF0C", "Shrink.dll 7168 8A82092ABACC3CA4B920D25FC8D00819730B2AEDD2945F9A71FD086ABCCF4382" } }
    };
}
