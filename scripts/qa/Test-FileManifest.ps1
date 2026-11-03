#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Root,
    [Parameter(Mandatory)][string]$ManifestPath,
    [Parameter(Mandatory)][ValidateRange(1,1000000)][int]$ExpectedFileCount
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
foreach($path in @($Root,$ManifestPath)){
    if(![IO.Path]::IsPathFullyQualified($path)){throw 'Root and ManifestPath must be absolute paths.'}
}
$directory=Get-Item -LiteralPath $Root
if(!$directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Root must be a real directory; use the canonical path instead of a junction.'}
$rootPath=[IO.Path]::GetFullPath($directory.FullName).TrimEnd([IO.Path]::DirectorySeparatorChar)
if($rootPath -eq [IO.Path]::GetPathRoot($directory.FullName).TrimEnd([IO.Path]::DirectorySeparatorChar)){throw 'A drive root is not an artifact directory.'}
$manifestFile=Get-Item -LiteralPath $ManifestPath
if($manifestFile.PSIsContainer -or $manifestFile.Length -gt 16MB){throw 'Manifest must be a file no larger than 16 MiB.'}
$raw=[IO.File]::ReadAllText($manifestFile.FullName)
if(!$raw.TrimStart().StartsWith('[')){throw 'Manifest must be a nonempty JSON array.'}
$rows=@(ConvertFrom-Json -InputObject $raw -AsHashtable)
if($rows.Count -ne $ExpectedFileCount){throw "Manifest count $($rows.Count) differs from expected $ExpectedFileCount."}
$expected=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach($row in $rows){
    if($row -isnot [Collections.IDictionary] -or !$row.Contains('Relative') -or !$row.Contains('SHA256') -or $row.Relative -isnot [string] -or $row.SHA256 -isnot [string]){throw 'Each manifest row requires string Relative and SHA256.'}
    $relative=$row.Relative
    if([string]::IsNullOrWhiteSpace($relative) -or [IO.Path]::IsPathRooted($relative) -or $relative.Contains(':') -or @($relative -split '[\\/]'|Where-Object {$_ -in @('','..','.')}).Count){throw 'Manifest paths must be canonical relative file paths without traversal.'}
    $target=[IO.Path]::GetFullPath((Join-Path $rootPath $relative))
    if(!$target.StartsWith($rootPath+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Manifest path escaped the artifact root.'}
    if($row.SHA256 -notmatch '^[0-9a-fA-F]{64}$'){throw 'Manifest SHA256 must contain exactly 64 hex digits.'}
    $normalized=$target.Substring($rootPath.Length+1)
    if(!$expected.TryAdd($normalized,$row.SHA256)){throw 'Manifest contains a duplicate relative path.'}
}
$all=@(Get-ChildItem -LiteralPath $rootPath -Recurse -Force)
if(@($all|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}).Count){throw 'Artifact descendants may not be reparse points.'}
$files=@($all|Where-Object {!$_.PSIsContainer})
$actual=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$differences=[Collections.Generic.List[object]]::new();$differenceCount=0
foreach($file in $files){
    $relative=$file.FullName.Substring($rootPath.Length+1);$null=$actual.Add($relative)
    $reason=if(!$expected.ContainsKey($relative)){'unexpected-file'}elseif((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ine $expected[$relative]){'hash-mismatch'}else{$null}
    if($reason){$differenceCount++;if($differences.Count -lt 32){$differences.Add(@{Relative=$relative;Reason=$reason})}}
}
foreach($relative in $expected.Keys){
    if(!$actual.Contains($relative)){$differenceCount++;if($differences.Count -lt 32){$differences.Add(@{Relative=$relative;Reason='missing-file'})}}
}
$passed=$differenceCount -eq 0 -and $files.Count -eq $ExpectedFileCount
@{SchemaVersion=1;CheckedAtUtc=[DateTimeOffset]::UtcNow;Passed=$passed;Root=$rootPath;ManifestPath=$manifestFile.FullName;ExpectedFileCount=$ExpectedFileCount;ManifestFileCount=$rows.Count;ActualFileCount=$files.Count;DifferenceCount=$differenceCount;Differences=$differences.ToArray();Truncated=($differenceCount -gt 32)}|ConvertTo-Json -Depth 5
if(!$passed){exit 1}
exit 0
