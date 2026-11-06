#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$LaunchSpec)
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
if(!('AuraEngine.QaSafety.BoundedTextCapture' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot 'GuardedJob.cs')}
if(![IO.Path]::IsPathFullyQualified($LaunchSpec)){throw 'Launch spec must be absolute.'}
$spec=Get-Content -LiteralPath $LaunchSpec -Raw|ConvertFrom-Json
# No workload is created until the supervisor has assigned this bootstrap to its
# private job and sends its per-run challenge through the redirected stdin pipe.
$signal=[Console]::In.ReadLine()
if($null-eq$signal -or $signal-cne[string]$spec.Challenge){throw 'Supervisor did not authorize job start.'}
$target=$null;$out=$null;$err=$null;$output=$spec.OutputDirectory
try {
    $start=[Diagnostics.ProcessStartInfo]::new([string]$spec.Executable)
    $start.WorkingDirectory=[string]$spec.WorkingDirectory
    $start.UseShellExecute=$false;$start.CreateNoWindow=$true
    $start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    foreach($key in @($start.Environment.Keys|Where-Object {$_ -like 'AURA_*'})){$null=$start.Environment.Remove($key)}
    foreach($argument in @($spec.Arguments)){$start.ArgumentList.Add([string]$argument)}
    $target=[Diagnostics.Process]::new();$target.StartInfo=$start
    if(!$target.Start()){throw 'Unable to start requested workload.'}
    $null=$target.Handle
    $out=[AuraEngine.QaSafety.BoundedTextCapture]::new($target.StandardOutput,131072)
    $err=[AuraEngine.QaSafety.BoundedTextCapture]::new($target.StandardError,131072)
    $actual=$null;try{$actual=$target.MainModule.FileName}catch{}
    @{Pid=$target.Id;StartTimeUtc=$target.StartTime.ToUniversalTime().ToString('o');RequestedExecutable=$spec.Executable;ActualExecutable=$actual;ActualPathVerified=($null-ne$actual -and [IO.Path]::GetFullPath($actual) -ieq [IO.Path]::GetFullPath([string]$spec.Executable))}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $output 'target.json') -Encoding utf8
    while(!$target.WaitForExit(100)){
        if($out.Overflow -or $err.Overflow){throw 'Workload output exceeded its capture limit.'}
        if($out.Completion.IsFaulted -or $err.Completion.IsFaulted){throw 'Workload output capture failed.'}
    }
    if(![Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($out.Completion,$err.Completion)).Wait(5000)){throw 'Workload output is still held open.'}
    if($out.Overflow -or $err.Overflow){throw 'Workload output exceeded its capture limit.'}
    [Console]::Out.Write($out.GetCompletedText())
    [Console]::Error.Write($err.GetCompletedText())
    exit $target.ExitCode
} catch { [Console]::Error.WriteLine($_.Exception.ToString());exit 1 }
finally {if($null-ne$target){$target.Dispose()}}
