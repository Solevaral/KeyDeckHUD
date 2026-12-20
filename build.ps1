$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /target:winexe /optimize+ /win32icon:deck.ico /out:KeyDeckHUD.exe /resource:hamster.png,hamster.png KeyDeckHUD.cs Voice.cs Hamster.cs KeyboardSettings.cs Drag.cs Silence.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
} finally { Pop-Location }
