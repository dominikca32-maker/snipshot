# Baut Snipshot.exe mit dem in Windows enthaltenen C#-Compiler (keine Installation noetig).
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
# Beschreibungen der Windows-Schnittstellen fuer Texterkennung und Teilen; liegen in jedem Windows 10 und 11
$winmd = 'ApplicationModel', 'Foundation', 'Globalization', 'Graphics', 'Media', 'Security', 'Storage' | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu "/out:$PSScriptRoot\Snipshot.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" $winmd "$PSScriptRoot\Snipshot.cs"
