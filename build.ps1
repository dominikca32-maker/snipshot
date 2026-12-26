# Baut mit dem in Windows enthaltenen C#-Compiler (keine Installation noetig).
#   .\build.ps1                   Snipshot.exe
#   .\build.ps1 -Addons           dazu die Extras in den Ordner Addons, ohne Nachladen
#   .\build.ps1 -Release v1.3.0   Ordner Release mit allen Dateien fuer dieses GitHub-Release; schreibt ihre Pruefsummen in Packs.cs
#   -Step extras / -Step app      teilt -Release, damit die Extras vor dem Berechnen der Pruefsummen signiert werden koennen
param([switch]$Addons, [string]$Release, [string]$Define = 'RELEASE', [ValidateSet('all', 'extras', 'app')][string]$Step = 'all')
$ErrorActionPreference = 'Stop'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $root = $PSScriptRoot
# Beschreibungen der Windows-Schnittstellen fuer Texterkennung und Teilen; liegen in jedem Windows 10 und 11
$winmd = 'ApplicationModel', 'Foundation', 'Globalization', 'Graphics', 'Media', 'Security', 'Storage' | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$base = '/nologo', '/codepage:65001', '/optimize+', '/platform:anycpu', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', "/r:$net\System.Runtime.dll", "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll"

# Angaben fuer Eigenschaften > Details der exe und DLLs. Die Version kommt aus -Release, sonst aus Packs.cs.
# Nur die Dateiversion: AssemblyVersion bleibt fest, damit Extras und Snipshot verschiedener Versionen zusammenpassen.
$ver = if ($Release) { $Release } else { [regex]::Match((Get-Content "$root\Packs.cs" -Raw), 'Tag = "(v[\d.]+)"').Groups[1].Value }
$ver = $ver.TrimStart('v')
if ($ver -notmatch '^\d+\.\d+\.\d+$') { throw "Version: $ver" }
# Produktname und Version sind in allen Dateien gleich, das verlangt SignPath fuer die Signatur.
function New-Info($title, $about) {
    $f = "$env:TEMP\Snipshot-Info-$title.cs"
    @"
using System.Reflection;
[assembly: AssemblyTitle("$about")]
[assembly: AssemblyProduct("Snipshot")]
[assembly: AssemblyCompany("dominikca32-maker")]
[assembly: AssemblyCopyright("(c) 2026 dominikca32-maker, MIT License")]
[assembly: AssemblyDescription("https://github.com/dominikca32-maker")]
[assembly: AssemblyFileVersion("$ver.0")]
[assembly: AssemblyInformationalVersion("$ver")]
"@ | Out-File $f -Encoding utf8
    $f
}

function Invoke-Csc { & "$net\csc.exe" @args; if ($LASTEXITCODE) { throw 'csc' } }
function Build-Snipshot($to) { Invoke-Csc @base $winmd /target:winexe "/win32manifest:$root\app.manifest" "/define:$Define" "/win32icon:$root\Snipshot.ico" "/out:$to\Snipshot.exe" "$root\Snipshot.cs" "$root\Packs.cs" (New-Info "Snipshot" "Snipshot screenshot tool") }
function Build-Extras($to, $exeTo) {
    foreach ($a in Get-ChildItem "$root\Addons\*.cs") {
        Invoke-Csc @base /target:library "/out:$to\$($a.BaseName).dll" /r:System.Security.dll "/r:$root\Snipshot.exe" $a.FullName (New-Info "Snipshot $($a.BaseName)" "Snipshot extra: $($a.BaseName)")
    }
    Invoke-Csc @base $winmd /target:winexe "/win32manifest:$root\app.manifest" "/win32icon:$root\Shrink\Shrink.ico" "/out:$exeTo\Snipshot-Shrink.exe" "$root\Shrink\Shrink.cs" "$root\Shrink\Engine.cs" "$root\Shrink\Shared.cs" (New-Info "Snipshot Shrink" "Snipshot Shrink")
}

Build-Snipshot $root
if ($Addons) {
    New-Item -ItemType Directory -Force "$root\Addons\Shrink" | Out-Null
    Build-Extras "$root\Addons" "$root\Addons\Shrink"
}
if ($Release) {
    $out = "$root\Release"
    New-Item -ItemType Directory -Force $out | Out-Null
    if ($Step -ne 'app') { Build-Extras $out $out }
    if ($Step -eq 'extras') { return }
    # Die DLL steht je Extra zuletzt: Ist sie da, ist alles da
    $line = { param($file, $as) $i = Get-Item "$out\$file"; "`"$as $($i.Length) $((Get-FileHash $i -Algorithm SHA256).Hash)`"" }
    @"
// Von build.ps1 -Release geschrieben: was Snipshot nachladen darf, mit Groesse und Pruefsumme (SHA-256). Nicht von Hand aendern.
static partial class Packs
{
    public const string Tag = "$Release";
    public static readonly Pack[] All =
    {
        new Pack { Id = "Clipboard", Files = new string[] { $(& $line 'Clipboard.dll' 'Clipboard.dll') } },
        new Pack { Id = "Shrink", Files = new string[] { $(& $line 'Snipshot-Shrink.exe' 'Shrink/Snipshot-Shrink.exe'), $(& $line 'Shrink.dll' 'Shrink.dll') } }
    };
}
"@ | Out-File "$root\Packs.cs" -Encoding utf8
    Build-Snipshot $root
    Copy-Item "$root\Snipshot.exe" $out
}
