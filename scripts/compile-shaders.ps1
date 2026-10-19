#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ShaderDirectory,
    [Parameter(Mandatory)][string]$CompilerPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$shaderRoot = [IO.Path]::GetFullPath($ShaderDirectory)
$compiler = [IO.Path]::GetFullPath($CompilerPath)
$compilerVersion = [Reflection.AssemblyName]::GetAssemblyName($compiler).Version
if ($compilerVersion.Major -ne 3 -or $compilerVersion.Minor -ne 8 -or $compilerVersion.Build -ne 4) { throw 'Unexpected shader compiler assembly version; the reviewed version is 3.8.4.' }
$identity = 'MonoGame-mgfxc/3.8.4/OpenGL'
$extensions = @('.fx', '.fxh', '.hlsl', '.h', '.inc')
[string[]]$sources = @(Get-ChildItem -LiteralPath $shaderRoot -Recurse -File | Where-Object { $extensions -contains $_.Extension } | ForEach-Object { [IO.Path]::GetRelativePath($shaderRoot, $_.FullName).Replace('\', '/') })
[Array]::Sort($sources, [StringComparer]::Ordinal)
$hash = [Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
try {
    foreach ($source in $sources) {
        $hash.AppendData([Text.Encoding]::UTF8.GetBytes($source + [char]0))
        $hash.AppendData([Security.Cryptography.SHA256]::HashData([IO.File]::ReadAllBytes((Join-Path $shaderRoot $source))))
    }
    $sourceFingerprint = [Convert]::ToHexString($hash.GetHashAndReset())
}
finally { $hash.Dispose() }

$compiledDirectory = Join-Path $shaderRoot 'Compiled'
New-Item -ItemType Directory -Force -Path $compiledDirectory | Out-Null
$shaders = @(Get-ChildItem -LiteralPath $shaderRoot -Filter *.fx -File)
if ($shaders.Count -eq 0) { throw "Shader source assets are missing: $shaderRoot" }
$compiledCount = 0
foreach ($shader in $shaders) {
    $bytecode = Join-Path $compiledDirectory ($shader.BaseName + '.mgfxo')
    $metadata = $bytecode + '.json'
    $matches = $false
    if ((Test-Path -LiteralPath $bytecode) -and (Test-Path -LiteralPath $metadata)) {
        try {
            $previous = Get-Content -LiteralPath $metadata -Raw | ConvertFrom-Json
            $matches = $previous.schemaVersion -eq 1 -and $previous.compiler -ceq $identity -and $previous.sourceName -ceq $shader.Name -and $previous.sourceFingerprint -ceq $sourceFingerprint -and $previous.bytecodeSha256 -ceq (Get-FileHash -LiteralPath $bytecode -Algorithm SHA256).Hash
        }
        catch { $matches = $false }
    }
    if ($matches) { continue }
    $temporary = $bytecode + '.tmp-' + $PID
    dotnet $compiler $shader.FullName $temporary /Profile:OpenGL 2>&1 | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $temporary)) { throw "Pinned shader compilation failed: $($shader.FullName)" }
    [IO.File]::Move($temporary, $bytecode, $true)
    @{
        schemaVersion = 1; compiler = $identity; sourceName = $shader.Name
        sourceFingerprint = $sourceFingerprint
        bytecodeSha256 = (Get-FileHash -LiteralPath $bytecode -Algorithm SHA256).Hash
    } | ConvertTo-Json | Set-Content -LiteralPath ($metadata + '.tmp') -Encoding utf8
    [IO.File]::Move($metadata + '.tmp', $metadata, $true)
    $compiledCount++
}
Write-Host "Shader cache: $($shaders.Count) valid effects, $compiledCount compiled with pinned 3.8.4."
[pscustomobject]@{
    ShaderCount = $shaders.Count; CompiledCount = $compiledCount
    SourceFingerprint = $sourceFingerprint
    CompilerSha256 = (Get-FileHash -LiteralPath $compiler -Algorithm SHA256).Hash
}
