# Film der Einrichtung fuer die README, unsichtbar aufgenommen: docs\setup.gif, setup.de.gif und setup.es.gif. Braucht ffmpeg.
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $t = $PSScriptRoot; $s = Split-Path $t; $lauf = "$t\lauf"
Remove-Item $lauf -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $lauf | Out-Null
$w = 'ApplicationModel','Foundation','Globalization','Graphics','Media','Security','Storage' | % { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
& $net\csc.exe /nologo /nowarn:649 /codepage:65001 /target:winexe /define:TEST /main:Film "/win32icon:$s\Snipshot.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" $w "/out:$lauf\Snipshot.exe" "$s\Snipshot.cs" "$s\Packs.cs" "$t\Film.cs"
if ($LASTEXITCODE) { exit 1 }
& "$t\Buehne.exe" sta 300 "$lauf\Snipshot.exe" $lauf
Get-Content "$lauf\film.txt" -Encoding UTF8
foreach ($l in 'en', 'de', 'es') {
    $out = if ($l -eq 'en') { 'setup.gif' } else { "setup.$l.gif" }
    & ffmpeg -v error -y -framerate 12.5 -i "$lauf\$l\%04d.png" -vf "scale=800:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=160:stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" "$s\docs\$out"
}
