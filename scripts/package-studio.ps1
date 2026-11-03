#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$')]
    [string]$Version = ('studio-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$packageRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts/studio'))
$output = [IO.Path]::GetFullPath((Join-Path $packageRoot ($Version + '-win-x64')))
if (-not $output.StartsWith($packageRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package path escaped the artifacts directory.' }
if (Test-Path -LiteralPath $output) { throw "Package directory already exists; choose a new Version: $output" }

Push-Location $repoRoot
try {
    $commit = (git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify the source commit.' }
    $sourceStatus = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify the source status.' }
    $dirty = -not [string]::IsNullOrWhiteSpace(($sourceStatus | Out-String))
    New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
    dotnet publish AuraEngine.DevStudio/AuraEngine.DevStudio.csproj -c Release -r win-x64 --self-contained true -o $output --nologo -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=portable
    if ($LASTEXITCODE -ne 0) { throw 'Studio publish failed. The incomplete output must not be distributed.' }

    foreach ($required in @('AuraEngine.DevStudio.exe', 'AuraEngine.DevStudio.Core.dll', 'hostfxr.dll', 'coreclr.dll', 'PresentationFramework.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $output $required) -PathType Leaf)) { throw "Self-contained Studio output is incomplete: $required" }
    }
    foreach ($privateDirectory in @('Profiles', '.dev-studio', '.git', 'Logs')) {
        if (Test-Path -LiteralPath (Join-Path $output $privateDirectory)) { throw "Unexpected local data in Studio output: $privateDirectory" }
    }

    @'
@echo off
setlocal
if "%~1"=="" (
  echo Drag the engine repository folder onto Start-DevStudio.cmd.
  echo Or run: Start-DevStudio.cmd "C:\dev\lingyu-skyisland-engine"
  echo Building the game still needs Git and the .NET 10 SDK.
  pause
  exit /b 2
)
set "studioRepo=%~f1"
if not exist "%studioRepo%\development\versions.json" (
  echo This folder has no development\versions.json: "%studioRepo%"
  pause
  exit /b 2
)
if not exist "%studioRepo%\.git" (
  echo Choose an engine Git checkout, not this extracted Studio package.
  pause
  exit /b 2
)
start "" /d "%studioRepo%" "%~dp0AuraEngine.DevStudio.exe" --repo "%studioRepo%"
exit /b %errorlevel%
'@ | Set-Content -LiteralPath (Join-Path $output 'Start-DevStudio.cmd') -Encoding ascii
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/development/STUDIO_PACKAGE_README.md') -Destination (Join-Path $output 'README.md')
    @{
        version = $Version; commit = $commit; dirtySource = $dirty
        packagedAtUtc = [DateTimeOffset]::UtcNow.ToString('o'); runtime = 'win-x64'; selfContained = $true
        acceptance = 'Publish and static file checks only. Opening the window and game operations need separate runtime QA.'
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'package-info.json') -Encoding utf8
    $hashes = Get-ChildItem -LiteralPath $output -Recurse -File | Sort-Object FullName | ForEach-Object {
        [pscustomobject]@{ path = [IO.Path]::GetRelativePath($output, $_.FullName).Replace('\', '/'); bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    }
    @($hashes) | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $output 'files.sha256.json') -Encoding utf8
    Write-Host "Studio package built: $output"
    Write-Host 'Run the launcher with a real engine checkout. The package contains the Windows desktop runtime, but not game source, player saves or an SDK.'
}
finally { Pop-Location }
