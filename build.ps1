# Baut Snipshot.exe mit dem in Windows enthaltenen C#-Compiler (keine Installation noetig).
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu "/out:$PSScriptRoot\Snipshot.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\Snipshot.cs"
