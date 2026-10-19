#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$')]
    [string]$Version = ('dawn-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
if ($repoRoot -match '[^\x00-\x7F]') { throw 'Package from an ASCII-only checkout path; MonoGame font processing requires it.' }
$packageRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts/dawn'))
$output = [IO.Path]::GetFullPath((Join-Path $packageRoot ($Version + '-win-x64')))
if (-not $output.StartsWith($packageRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package path escaped the artifacts directory.' }
if (Test-Path -LiteralPath $output) { throw "Package directory already exists; choose a new Version: $output" }

Push-Location $repoRoot
try {
    $toolManifest = Join-Path $repoRoot 'AuraEngine/.config/dotnet-tools.json'
    $manifest = Get-Content -LiteralPath $toolManifest -Raw | ConvertFrom-Json
    $toolVersion = $manifest.tools.'dotnet-mgcb'.version
    if ($toolVersion -ne '3.8.4') { throw 'The shader cache contract requires the reviewed MonoGame 3.8.4 compiler.' }
    dotnet tool restore --tool-manifest $toolManifest
    if ($LASTEXITCODE -ne 0) { throw 'Pinned MonoGame build tool restore failed.' }
    $packageCache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
    $toolRoot = Join-Path $packageCache "dotnet-mgcb/$toolVersion/tools"
    $mgcb = Get-ChildItem -LiteralPath $toolRoot -Filter mgcb.dll -Recurse -File | Select-Object -First 1 -ExpandProperty FullName
    $compiler = Get-ChildItem -LiteralPath $toolRoot -Filter mgfxc.dll -Recurse -File | Select-Object -First 1 -ExpandProperty FullName
    $compilerVersion = [Reflection.AssemblyName]::GetAssemblyName($compiler).Version
    if ($compilerVersion.Major -ne 3 -or $compilerVersion.Minor -ne 8 -or $compilerVersion.Build -ne 4) { throw 'Unexpected shader compiler assembly version.' }
    New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
    dotnet publish AuraEngine.DesktopGL/AuraEngine.DesktopGL.csproj -c Release -r win-x64 --self-contained true -o $output --nologo -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=portable -p:AutoRestoreMGCBTool=false "-p:MGCBCommand=$mgcb"
    if ($LASTEXITCODE -ne 0) { throw 'Self-contained Windows publish failed. The incomplete package must not be distributed.' }

    $shaderDirectory = Join-Path $output 'Content/Shaders'
    $extensions = @('.fx', '.fxh', '.hlsl', '.h', '.inc')
    [string[]]$sources = @(Get-ChildItem -LiteralPath $shaderDirectory -Recurse -File | Where-Object { $extensions -contains $_.Extension } | ForEach-Object { [IO.Path]::GetRelativePath($shaderDirectory, $_.FullName).Replace('\', '/') })
    [Array]::Sort($sources, [StringComparer]::Ordinal)
    $hash = [Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
    try {
        foreach ($source in $sources) {
            $relative = $source + [char]0
            $hash.AppendData([Text.Encoding]::UTF8.GetBytes($relative))
            $hash.AppendData([Security.Cryptography.SHA256]::HashData([IO.File]::ReadAllBytes((Join-Path $shaderDirectory $source))))
        }
        $sourceFingerprint = [Convert]::ToHexString($hash.GetHashAndReset())
    }
    finally { $hash.Dispose() }

    $compiledDirectory = Join-Path $shaderDirectory 'Compiled'
    New-Item -ItemType Directory -Force -Path $compiledDirectory | Out-Null
    $shaders = @(Get-ChildItem -LiteralPath $shaderDirectory -Filter *.fx -File)
    if ($shaders.Count -eq 0) { throw 'Published shader source assets are missing.' }
    foreach ($shader in $shaders) {
        $bytecode = Join-Path $compiledDirectory ($shader.BaseName + '.mgfxo')
        $temporary = $bytecode + '.tmp'
        dotnet $compiler $shader.FullName $temporary /Profile:OpenGL
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $temporary)) { throw "Pinned shader compilation failed: $($shader.FullName)" }
        Move-Item -LiteralPath $temporary -Destination $bytecode -Force
        @{
            schemaVersion = 1
            compiler = 'MonoGame-mgfxc/3.8.4/OpenGL'
            sourceName = $shader.Name
            sourceFingerprint = $sourceFingerprint
            bytecodeSha256 = (Get-FileHash -LiteralPath $bytecode -Algorithm SHA256).Hash
        } | ConvertTo-Json | Set-Content -LiteralPath ($bytecode + '.json') -Encoding utf8
    }

    # Only tracked configuration tables belong in a new player package; never include a developer journey or profile.
    $profileDirectory = Join-Path $output 'Profiles'
    if (Test-Path -LiteralPath $profileDirectory) {
        $unexpected = @(Get-ChildItem -LiteralPath $profileDirectory -Recurse -File | Where-Object { -not $_.FullName.StartsWith((Join-Path $profileDirectory 'ConfigurationTables') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) })
        if ($unexpected.Count -gt 0) { throw 'The publish output unexpectedly includes player save data. Package rejected.' }
    }
    $commit = (git rev-parse HEAD).Trim()
    $dirty = -not [string]::IsNullOrWhiteSpace((git status --porcelain | Out-String))
    @{
        version = $Version; commit = $commit; dirtySource = $dirty
        packagedAtUtc = [DateTimeOffset]::UtcNow.ToString('o'); runtime = 'win-x64'; selfContained = $true
        shaderCompiler = 'MonoGame-mgfxc/3.8.4/OpenGL'; shaderCompilerSha256 = (Get-FileHash -LiteralPath $compiler -Algorithm SHA256).Hash
        shaderSourceFingerprint = $sourceFingerprint; shaderCount = $shaders.Count
        acceptance = 'Build and static package checks only. Runtime QA must be recorded separately.'
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'package-info.json') -Encoding utf8
    @'
@echo off
setlocal
cd /d "%~dp0"
set "AURA_MGFXC_DLL="
if not exist "Logs" mkdir "Logs"
"AuraEngine.DesktopGL.exe" --content-mode dawn 1>"Logs\latest.stdout.log" 2>"Logs\latest.stderr.log"
set "gameExit=%errorlevel%"
if not "%gameExit%"=="0" (
  echo Dawn could not finish normally. See Logs\latest.stderr.log
  type "Logs\latest.stderr.log"
  pause
)
exit /b %gameExit%
'@ | Set-Content -LiteralPath (Join-Path $output 'Start-Dawn.cmd') -Encoding ascii
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/development/DAWN_PACKAGE_README.md') -Destination (Join-Path $output 'README.md')
    Write-Host "Package built: $output"
    Write-Host "Self-contained win-x64; $($shaders.Count) pinned effects. Launch Start-Dawn.cmd from an extracted copy and complete runtime QA before distribution."
}
finally { Pop-Location }
