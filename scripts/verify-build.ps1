[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$GameOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if ($repoRoot -match '[^\x00-\x7F]') {
    throw 'MonoGame font processing fails from this path. Clone the repository to an ASCII-only path (for example C:\dev\lingyu-skyisland-engine), or invoke this script through an ASCII-only junction.'
}

Push-Location $repoRoot
try {
    $buildTarget = if ($GameOnly) { 'AuraEngine.DesktopGL/AuraEngine.DesktopGL.csproj' } else { 'AuraEngine.sln' }
    dotnet restore $buildTarget
    if ($LASTEXITCODE -ne 0) { throw "Solution restore failed ($LASTEXITCODE)." }

    $manifestPath = Join-Path $repoRoot 'AuraEngine/.config/dotnet-tools.json'
    dotnet tool restore --tool-manifest $manifestPath
    if ($LASTEXITCODE -ne 0) { throw "MGCB tool restore failed ($LASTEXITCODE)." }

    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $mgcbVersion = $manifest.tools.'dotnet-mgcb'.version
    $packageRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
    $mgcbTools = Join-Path $packageRoot "dotnet-mgcb/$mgcbVersion/tools"
    $mgcbDll = Get-ChildItem -LiteralPath $mgcbTools -Filter mgcb.dll -File -Recurse -ErrorAction Stop | Select-Object -First 1 -ExpandProperty FullName
    if (-not $mgcbDll) { throw "MGCB $mgcbVersion was restored but mgcb.dll was not found." }

    dotnet build $buildTarget --configuration $Configuration --no-restore --nologo -p:AutoRestoreMGCBTool=false "-p:MGCBCommand=$mgcbDll"
    if ($LASTEXITCODE -ne 0) { throw "Solution build failed ($LASTEXITCODE)." }
    $mgfxcDll = Get-ChildItem -LiteralPath $mgcbTools -Filter mgfxc.dll -File -Recurse -ErrorAction Stop | Select-Object -First 1 -ExpandProperty FullName
    $shaderDirectory = Join-Path $repoRoot "AuraEngine.DesktopGL/bin/$Configuration/net10.0/Content/Shaders"
    $shaderSummary = & (Join-Path $PSScriptRoot 'compile-shaders.ps1') -ShaderDirectory $shaderDirectory -CompilerPath $mgfxcDll
    if ($shaderSummary.ShaderCount -lt 1) { throw 'No precompiled shader output was produced.' }
}
finally {
    Pop-Location
}
