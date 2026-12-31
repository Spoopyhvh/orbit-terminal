$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & .\build.ps1 -RebuildArt
    $name='Orbit-Terminal-windows-x64.zip'
    $zip=Join-Path "$pwd\out" $name
    Compress-Archive -LiteralPath .\out\codex-orbit.exe,.\README.md -DestinationPath $zip -Force
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$zip.sha256","$hash  $name"+[Environment]::NewLine,[Text.Encoding]::ASCII)
    Write-Host "$zip  $hash"
} finally {Pop-Location}
