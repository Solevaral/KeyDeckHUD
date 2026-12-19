$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /target:winexe /optimize+ /win32icon:deck.ico /out:KeyDeckHUD.exe KeyDeckHUD.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
} finally { Pop-Location }
