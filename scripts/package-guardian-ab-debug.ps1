#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$')]
    [string]$Version = ('dawn-' + (Get-Date -Format 'yyyyMMdd-HHmmss')),
    [Parameter(Mandatory)] [string]$SourceRoot,
    [Parameter(Mandatory)] [ValidatePattern('^[0-9a-f]{40}$')] [string]$ExpectedCommit
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath($SourceRoot)
if ($repoRoot -match '[^\x00-\x7F]') { throw 'Package from an ASCII-only checkout path; MonoGame font processing requires it.' }
$packageRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts/dawn'))
$output = [IO.Path]::GetFullPath((Join-Path $packageRoot ($Version + '-win-x64')))
if (-not $output.StartsWith($packageRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package path escaped the artifacts directory.' }
if (Test-Path -LiteralPath $output) { throw "Package directory already exists; choose a new Version: $output" }

Push-Location $repoRoot
try {
    $actualCommit = (git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $actualCommit -ne $ExpectedCommit) { throw 'Source commit did not match the requested A/B version.' }
    if (-not [string]::IsNullOrWhiteSpace((git status --porcelain | Out-String))) { throw 'Source checkout must be clean before publishing.' }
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
    dotnet publish AuraEngine.DesktopGL/AuraEngine.DesktopGL.csproj -c Debug -r win-x64 --self-contained true -o $output --nologo -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=portable -p:AutoRestoreMGCBTool=false "-p:MGCBCommand=$mgcb"
    if ($LASTEXITCODE -ne 0) { throw 'Self-contained Windows publish failed. The incomplete package must not be distributed.' }

    $shaderDirectory = Join-Path $output 'Content/Shaders'
    $shaderSummary = & (Join-Path $repoRoot 'scripts/compile-shaders.ps1') -ShaderDirectory $shaderDirectory -CompilerPath $compiler

    # Only tracked configuration tables belong in a new player package; never include a developer journey or profile.
    $profileDirectory = Join-Path $output 'Profiles'
    if (Test-Path -LiteralPath $profileDirectory) {
        $unexpected = @(Get-ChildItem -LiteralPath $profileDirectory -Recurse -File | Where-Object { -not $_.FullName.StartsWith((Join-Path $profileDirectory 'ConfigurationTables') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) })
        if ($unexpected.Count -gt 0) { throw 'The publish output unexpectedly includes player save data. Package rejected.' }
    }
    $commit = (git rev-parse HEAD).Trim()
    $dirty = -not [string]::IsNullOrWhiteSpace((git status --porcelain | Out-String))
    @{
        version = $Version; commit = $commit; expectedCommit = $ExpectedCommit; dirtySource = $dirty; buildConfiguration = 'Debug'; qaOnly = $true
        packagedAtUtc = [DateTimeOffset]::UtcNow.ToString('o'); runtime = 'win-x64'; selfContained = $true
        shaderCompiler = 'MonoGame-mgfxc/3.8.4/OpenGL'; shaderCompilerSha256 = (Get-FileHash -LiteralPath $compiler -Algorithm SHA256).Hash
        shaderSourceFingerprint = $shaderSummary.SourceFingerprint; shaderCount = $shaderSummary.ShaderCount
        acceptance = 'DEBUG QA ONLY. Explicit observation mode changes real-time pacing. Not for players or Release acceptance.'
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'package-info.json') -Encoding utf8
    'DEBUG QA ONLY: use the development workbench with a fresh isolated --development session and the dawn.guardian fixture. Extract each A/B package separately and never copy or point to ordinary Profiles. This package contains no workbench and no ordinary-player launcher. Observation pause is opt-in (AURA_QA_AUTOPAUSE=1) and changes pacing. Exact source commit and configuration are in package-info.json. Game, GUI, same-scene comparison and human approval require separate evidence.' | Set-Content -LiteralPath (Join-Path $output 'README.md') -Encoding utf8
    'DEBUG QA ONLY: observation mode may pause gameplay. Never treat this package as a player Release.' | Set-Content -LiteralPath (Join-Path $output 'QA_ONLY_WARNING.txt') -Encoding ascii
    Write-Host "Package built: $output"
    Write-Host "DEBUG QA ONLY - self-contained win-x64; $($shaderSummary.ShaderCount) pinned effects. Runtime QA remains unverified."
}
finally { Pop-Location }
