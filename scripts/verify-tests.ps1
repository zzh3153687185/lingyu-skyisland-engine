[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if ($repoRoot -match '[^\x00-\x7F]') {
    throw 'Build the repository from an ASCII-only path before running tests. See docs/BUILD.md.'
}

Push-Location $repoRoot
try {
    dotnet test AuraEngine.Test/AuraEngine.Test.csproj --configuration $Configuration --no-build --no-restore --filter 'TestCategory=CI' --logger 'console;verbosity=normal' -- RunConfiguration.TreatNoTestsAsError=true
    if ($LASTEXITCODE -ne 0) { throw "CI tests failed ($LASTEXITCODE)." }
}
finally {
    Pop-Location
}
