# Vorher: .\build.ps1 -Release <Version>. Baut und startet die Pruefung der Einrichtung, unsichtbar.
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $t = $PSScriptRoot; $s = Split-Path $t; $lauf = "$t\lauf"
Remove-Item $lauf -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $lauf, "$lauf\quelle" | Out-Null
Copy-Item "$s\Release\*" "$lauf\quelle"
# Attrappe statt Snipshot-Shrink.exe, damit der Test den Rechtsklick-Eintrag des PCs nicht anfasst
'using System; using System.IO; static class A { static void Main(string[] a) { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "args.txt"), string.Join(" ", a)); } }' | Out-File "$lauf\Attrappe.cs" -Encoding utf8
& $net\csc.exe /nologo /target:winexe "/out:$lauf\quelle\Snipshot-Shrink.exe" "$lauf\Attrappe.cs"
$i = Get-Item "$lauf\quelle\Snipshot-Shrink.exe"
(Get-Content "$s\Packs.cs" -Raw -Encoding UTF8) -replace 'Snipshot-Shrink\.exe \d+ \w+', "Snipshot-Shrink.exe $($i.Length) $((Get-FileHash $i).Hash)" | Out-File "$lauf\Packs.cs" -Encoding utf8
$w = 'ApplicationModel','Foundation','Globalization','Graphics','Media','Security','Storage' | % { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
# Der Name muss Snipshot.exe sein: darauf verweisen die DLLs
& $net\csc.exe /nologo /codepage:65001 /target:winexe /define:TEST /main:SetupTest "/win32icon:$s\Snipshot.ico" "/win32manifest:$s\app.manifest" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" $w "/out:$lauf\Snipshot.exe" "$s\Snipshot.cs" "$lauf\Packs.cs" "$t\SetupTest.cs"
if ($LASTEXITCODE) { exit 1 }
# Untergeschobene DLL neben der exe: darf nicht geladen werden
'static class X { }' | Out-File "$lauf\Falle.cs" -Encoding utf8; & $net\csc.exe /nologo /target:library "/out:$lauf\dwmapi.dll" "$lauf\Falle.cs"
& "$t\Buehne.exe" sta 120 "$lauf\Snipshot.exe" $lauf "$lauf\quelle" "$t\bekannt.txt"
Get-Content "$lauf\log.txt" -Encoding UTF8
