[CmdletBinding()]
param([switch]$RebuildArt)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if(!(Test-Path $csc)){throw 'Windows x64 with .NET Framework 4.8 is required.'}
    New-Item -ItemType Directory -Force out | Out-Null
    $flags=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/target:exe')
    if($RebuildArt -or !(Test-Path out\orbit.hd) -or !(Test-Path out\orbit.rgb) -or
        (Get-ChildItem art\*.cs | Where-Object LastWriteTimeUtc -gt (Get-Item out\orbit.hd).LastWriteTimeUtc)){
        Write-Host 'Rendering 800 frames locally...'
        & $csc @flags /out:out\sky.exe art\Sky.cs art\Pack.cs
        if($LASTEXITCODE){throw 'Renderer compilation failed'}
        & .\out\sky.exe out\new.rgb out\new.hd
        if($LASTEXITCODE){throw 'Frame rendering failed'}
        Move-Item -LiteralPath out\new.rgb -Destination out\orbit.rgb -Force
        Move-Item -LiteralPath out\new.hd -Destination out\orbit.hd -Force
    }
    $flags+=@('/resource:out\orbit.rgb,orbit.rgb','/resource:out\orbit.hd,orbit.hd',
        'src\OrbitConsole.cs','src\Preview.cs','src\Sixel.cs','src\DefaultCommand.cs')
    & $csc /main:Checks /out:out\checks.exe @flags tests\Checks.cs
    if($LASTEXITCODE){throw 'Test compilation failed'}
    & .\out\checks.exe
    if($LASTEXITCODE){throw 'Checks failed'}
    & $csc /out:out\codex-orbit.exe @flags
    if($LASTEXITCODE){throw 'Launcher compilation failed'}
    Write-Host 'Ready in out\codex-orbit.exe'
} finally { Pop-Location }
