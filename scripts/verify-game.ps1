[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

# Keep the MGCB pinning and restore checks shared with CI, while avoiding rebuilding the running workbench.
& (Join-Path $PSScriptRoot 'verify-build.ps1') -Configuration $Configuration -GameOnly
if ($LASTEXITCODE -ne 0) { throw "Game build failed ($LASTEXITCODE)." }
