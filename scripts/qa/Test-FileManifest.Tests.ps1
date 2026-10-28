#requires -Version 7.2
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
$repo=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$testRoot=Join-Path $repo ('.dev-studio/qa/manifest-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $testRoot
$shell=Join-Path $PSHOME 'pwsh.exe';$script=Join-Path $PSScriptRoot 'Test-FileManifest.ps1'
$script:passed=0
function Assert-That([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;Write-Output "PASS $Name"}
function New-Case([string]$Name){
    $folder=Join-Path $testRoot $Name;$null=New-Item -ItemType Directory -Path "$folder/root/sub" -Force
    [IO.File]::WriteAllText("$folder/root/a.txt",'alpha');[IO.File]::WriteAllText("$folder/root/sub/b.txt",'beta')
    $rows=@(@{Relative='a.txt';SHA256=(Get-FileHash -LiteralPath "$folder/root/a.txt").Hash},@{Relative='sub/b.txt';SHA256=(Get-FileHash -LiteralPath "$folder/root/sub/b.txt").Hash})
    $rows|ConvertTo-Json|Set-Content -LiteralPath "$folder/manifest.json"
    return @{Root="$folder/root";Manifest="$folder/manifest.json";Rows=$rows}
}
function Invoke-Check($Case,[int]$Count=2){
    $start=[Diagnostics.ProcessStartInfo]::new($shell);$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    foreach($arg in @('-NoProfile','-NonInteractive','-File',$script,'-Root',$Case.Root,'-ManifestPath',$Case.Manifest,'-ExpectedFileCount',[string]$Count)){$start.ArgumentList.Add($arg)}
    $p=[Diagnostics.Process]::new();$p.StartInfo=$start
    try {
        if(!$p.Start()){throw 'test process did not start'}
        $out=$p.StandardOutput.ReadToEndAsync();$err=$p.StandardError.ReadToEndAsync()
        if(!$p.WaitForExit(10000)){$p.Kill();$null=$p.WaitForExit(3000);throw 'manifest test exceeded 10 seconds'}
        if(![Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($out,$err)).Wait(1000)){throw 'test streams did not close'}
        return @{ExitCode=$p.ExitCode;Output=$out.GetAwaiter().GetResult();Error=$err.GetAwaiter().GetResult()}
    } finally {$p.Dispose()}
}
$c=New-Case 'valid';$manifestHash=(Get-FileHash -LiteralPath $c.Manifest).Hash;$r=Invoke-Check $c;$j=$r.Output|ConvertFrom-Json
Assert-That 'actual two-file copy passes with explicit counts and hashes' ($r.ExitCode -eq 0 -and $j.Passed -and $j.ActualFileCount -eq 2 -and $j.DifferenceCount -eq 0)
Assert-That 'validation preserves file content and manifest bytes' ((Get-FileHash -LiteralPath "$($c.Root)/a.txt").Hash -eq $c.Rows[0].SHA256 -and (Get-FileHash -LiteralPath "$($c.Root)/sub/b.txt").Hash -eq $c.Rows[1].SHA256 -and (Get-FileHash -LiteralPath $c.Manifest).Hash -eq $manifestHash)
$c=New-Case 'changed';[IO.File]::WriteAllText("$($c.Root)/a.txt",'changed');$r=Invoke-Check $c;$j=$r.Output|ConvertFrom-Json
Assert-That 'changed bytes produce nonzero exit and explicit hash mismatch' ($r.ExitCode -ne 0 -and !$j.Passed -and $j.Differences[0].Reason -ceq 'hash-mismatch')
$c=New-Case 'missing';Remove-Item -LiteralPath "$($c.Root)/sub/b.txt";$r=Invoke-Check $c;$j=$r.Output|ConvertFrom-Json
Assert-That 'missing file is a failure rather than a zero-difference empty loop' ($r.ExitCode -ne 0 -and $j.ActualFileCount -eq 1 -and $j.Differences[0].Reason -ceq 'missing-file')
$c=New-Case 'extra';[IO.File]::WriteAllText("$($c.Root)/extra.txt",'extra');[IO.File]::SetAttributes("$($c.Root)/extra.txt",[IO.FileAttributes]::Hidden);$r=Invoke-Check $c;$j=$r.Output|ConvertFrom-Json
Assert-That 'unexpected hidden file fails the exact file set' ($r.ExitCode -ne 0 -and $j.ActualFileCount -eq 3 -and $j.Differences[0].Reason -ceq 'unexpected-file')
$c=New-Case 'empty';[IO.File]::WriteAllText($c.Manifest,'[]');$r=Invoke-Check $c
Assert-That 'empty manifest cannot claim unchanged source' ($r.ExitCode -ne 0 -and $r.Error -match 'count')
$c=New-Case 'duplicate';$c.Rows[1].Relative='A.TXT';$c.Rows|ConvertTo-Json|Set-Content -LiteralPath $c.Manifest;$r=Invoke-Check $c
Assert-That 'case-insensitive duplicate paths fail before comparing files' ($r.ExitCode -ne 0 -and $r.Error -match 'duplicate')
$c=New-Case 'traversal';$c.Rows[1].Relative='../outside.txt';$c.Rows|ConvertTo-Json|Set-Content -LiteralPath $c.Manifest;$r=Invoke-Check $c
Assert-That 'parent traversal is rejected' ($r.ExitCode -ne 0 -and $r.Error -match 'relative file paths')
$c=New-Case 'absolute-entry';$c.Rows[1].Relative=Join-Path $testRoot 'outside.txt';$c.Rows|ConvertTo-Json|Set-Content -LiteralPath $c.Manifest;$r=Invoke-Check $c
Assert-That 'absolute manifest entry is rejected' ($r.ExitCode -ne 0 -and $r.Error -match 'relative file paths')
$c=New-Case 'relative-root';$c.Root='relative-root';$r=Invoke-Check $c
Assert-That 'relative root cannot silently select another worktree' ($r.ExitCode -ne 0 -and $r.Error -match 'absolute paths')
$c=New-Case 'wrong-count';$r=Invoke-Check $c 3
Assert-That 'caller expected count is independently required' ($r.ExitCode -ne 0 -and $r.Error -match 'count')
$c=New-Case 'missing-root';$c.Root=Join-Path $testRoot 'never-created';$r=Invoke-Check $c
Assert-That 'nonexistent absolute root fails' ($r.ExitCode -ne 0)
$c=New-Case 'empty-actual';$c.Root=Join-Path $testRoot 'empty-directory';$null=New-Item -ItemType Directory -Path $c.Root;$r=Invoke-Check $c;$j=$r.Output|ConvertFrom-Json
Assert-That 'existing empty wrong directory reports failure with actual count zero' ($r.ExitCode -ne 0 -and !$j.Passed -and $j.ActualFileCount -eq 0 -and $j.DifferenceCount -eq 2)
$c=New-Case 'single';Remove-Item -LiteralPath "$($c.Root)/sub/b.txt";ConvertTo-Json -InputObject @($c.Rows[0])|Set-Content -LiteralPath $c.Manifest;$r=Invoke-Check $c 1;$j=$r.Output|ConvertFrom-Json
Assert-That 'legitimate one-file JSON array remains supported' ($r.ExitCode -eq 0 -and $j.Passed -and $j.ActualFileCount -eq 1)
$c=New-Case 'bad-sha';$c.Rows[0].SHA256='not-a-hash';$c.Rows|ConvertTo-Json|Set-Content -LiteralPath $c.Manifest;$r=Invoke-Check $c
Assert-That 'invalid SHA syntax fails before hashing the source' ($r.ExitCode -ne 0 -and $r.Error -match '64 hex digits')
$c=New-Case 'after-native-error'; & $shell -NoProfile -NonInteractive -Command 'exit 7'
if($LASTEXITCODE -ne 7){throw 'could not establish prior native failure'}
$result=& $script -Root $c.Root -ManifestPath $c.Manifest -ExpectedFileCount 2
Assert-That 'successful script invocation explicitly resets a prior native failure exit code' ($LASTEXITCODE -eq 0 -and ($result|ConvertFrom-Json).Passed)
Write-Output "Manifest: $script:passed assertions passed. Only isolated test-owned files were written. Evidence: $testRoot"
