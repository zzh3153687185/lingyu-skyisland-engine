[CmdletBinding()]
param([switch]$NoBuild)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ($repoRoot -match '[^\x00-\x7F]') { throw 'Clone to an ASCII-only directory, for example C:\dev\lingyu-skyisland-engine.' }
if (-not $NoBuild) {
    dotnet build (Join-Path $repoRoot 'AuraEngine.DevStudio/AuraEngine.DevStudio.csproj') -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Development studio build failed.' }
}
$studioExe = Join-Path $repoRoot 'AuraEngine.DevStudio/bin/Release/net10.0-windows/AuraEngine.DevStudio.exe'
if (-not (Test-Path -LiteralPath $studioExe)) { throw 'Development studio executable is missing.' }
Start-Process -FilePath $studioExe -ArgumentList @('--repo', ('"' + $repoRoot + '"')) -WorkingDirectory $repoRoot
