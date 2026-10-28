$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
# Only ignored test copies have simulated probes; production has no injected-temperature input.
$testRoot=Join-Path (Split-Path -Parent $PSScriptRoot) ('.dev-studio/host-safety/lifecycle-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot -Force|Out-Null
$shell=Join-Path $PSHOME 'pwsh.exe';$owned=[Collections.Generic.List[Diagnostics.Process]]::new();$script:passed=0
function Assert-That([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;Write-Output "PASS $Name"}
function Start-Owned([string[]]$Arguments){
    $start=[Diagnostics.ProcessStartInfo]::new($shell);$start.UseShellExecute=$false;$start.CreateNoWindow=$true
    $start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    foreach($argument in $Arguments){$start.ArgumentList.Add($argument)}
    $process=[Diagnostics.Process]::new();$process.StartInfo=$start
    if(!$process.Start()){throw 'test process failed to start'}
    $owned.Add($process)
    return $process
}
function Start-Helper {Start-Owned @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120')}
function Register-Owned([Diagnostics.Process]$Process){
    # Windows can return before the child's main module becomes readable.
    $timer=[Diagnostics.Stopwatch]::StartNew();$module=$null
    do {
        $Process.Refresh();$module=$Process.MainModule
        if($null -ne $module -and $module.FileName){break}
        Start-Sleep -Milliseconds 25
    } while($timer.Elapsed.TotalSeconds -lt 3 -and !$Process.HasExited)
    if($null -eq $module -or !$module.FileName){throw 'owned test helper did not expose its executable within 3 seconds'}
    @{Pid=$Process.Id;ExecutablePath=$module.FileName;StartTimeUtc=$Process.StartTime.ToUniversalTime().ToString('o')}
}
function Write-Registrations([string]$Name,[object[]]$Entries){
    $path=Join-Path $testRoot ($Name+'.json')
    ConvertTo-Json -InputObject $Entries -Depth 5|Set-Content -LiteralPath $path -Encoding utf8
    return $path
}
function Start-Watch([string]$ScriptPath,[string]$Registrations,[string]$LogDirectory,[switch]$DryRun){
    $arguments=@('-NoProfile','-NonInteractive','-File',$ScriptPath,'-Mode','Watch','-ProcessesFile',$Registrations,'-LogDirectory',$LogDirectory,'-DurationSeconds','15','-IntervalSeconds','5')
    if($DryRun){$arguments+='-DryRun'}
    # This test never passes AllowEmergencyShutdown.
    $watch=Start-Owned $arguments
    $out=$watch.StandardOutput.ReadToEndAsync();$err=$watch.StandardError.ReadToEndAsync();$timer=[Diagnostics.Stopwatch]::StartNew()
    if(!$watch.WaitForExit(35000)){throw 'isolated watch exceeded 35 second test deadline'}
    if(![Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($out,$err)).Wait(1000)){throw 'isolated watch output did not close'}
    return @{ExitCode=$watch.ExitCode;Output=$out.GetAwaiter().GetResult();Error=$err.GetAwaiter().GetResult();Seconds=$timer.Elapsed.TotalSeconds}
}
function Read-Journal([string]$Directory){
    $logs=@(Get-ChildItem -LiteralPath $Directory -Filter '*.jsonl' -File)
    if($logs.Count -ne 1){throw 'each case must have exactly one journal'}
    return @(Get-Content -LiteralPath $logs[0].FullName|ForEach-Object {ConvertFrom-Json -AsHashtable $_})
}
$source=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'HostSafety.psm1') -Raw
$tokens=$null;$errors=$null;$ast=[Management.Automation.Language.Parser]::ParseInput($source,[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'production module cannot be parsed'}
$probe=$ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq 'Get-HostSafetySample'},$false)
if($null -eq $probe){throw 'cannot isolate sample function'}
$unknown=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='unknown-only';Gpu=@{Known=$false;Id=$null;SampledAtUtc=$null};System=@{Known=$false;SampledAtUtc=$null;FreeMemoryBytes=$null;FreeDiskBytes=$null}}
}
'@
$failing=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    throw 'isolated test probe failure'
}
'@
$hot=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='hot-only';Gpu=@{Known=$true;Id='GPU-00000000-0000-0000-0000-000000000001';SampledAtUtc=[DateTimeOffset]::UtcNow;Mode='absolute';Current=95;Stop=90;Shutdown=110};System=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=4GB;FreeDiskBytes=20GB}}
}
'@
$normalDir=Join-Path $testRoot 'unknown-copy';$failDir=Join-Path $testRoot 'failing-copy';$hotDir=Join-Path $testRoot 'hot-copy'
foreach($directory in @($normalDir,$failDir,$hotDir)){
    New-Item -ItemType Directory -Path $directory -Force|Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Invoke-HostSafety.ps1') -Destination (Join-Path $directory 'Invoke-HostSafety.ps1')
    $replacement=if($directory -ceq $normalDir){$unknown}elseif($directory -ceq $hotDir){$hot}else{$failing}
    $isolated=$source.Substring(0,$probe.Extent.StartOffset)+$replacement+$source.Substring($probe.Extent.EndOffset)
    Set-Content -LiteralPath (Join-Path $directory 'HostSafety.psm1') -Value $isolated -Encoding utf8
}
$normalScript=Join-Path $normalDir 'Invoke-HostSafety.ps1';$failingScript=Join-Path $failDir 'Invoke-HostSafety.ps1'
$hotScript=Join-Path $hotDir 'Invoke-HostSafety.ps1'
try {
    $hotHelper=Start-Helper
    $registrations=Write-Registrations 'safety-stop' @((Register-Owned $hotHelper))
    $hotLog=Join-Path $testRoot 'safety-stop-log';$result=Start-Watch $hotScript $registrations $hotLog
    Assert-That 'safety-triggered stop retains the monitoring window after the helper exits' ($result.ExitCode -eq 0 -and $result.Seconds -ge 15 -and $result.Seconds -lt 30 -and $hotHelper.HasExited)
    $journal=Read-Journal $hotLog
    Assert-That 'isolated hot stop is real for the owned helper and never early-exits or requests shutdown' (@($journal|Where-Object Kind -ceq 'stop-task').Count -eq 1 -and @($journal|Where-Object {$_.Kind -in @('targets-exited','shutdown-request')}).Count -eq 0 -and @($journal|Where-Object {$_.Kind -ceq 'sample' -and $_.Data.Sample.TestIsolation -ceq 'hot-only'}).Count -ge 3 -and ($journal[-1].Data.Results -join ',') -ceq 'already-exited')

    $short=Start-Owned @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 3; exit 7')
    $shortEntry=Register-Owned $short
    $registrations=Write-Registrations 'early-exit' @($shortEntry)
    $earlyLog=Join-Path $testRoot 'early-exit-log';$result=Start-Watch $normalScript $registrations $earlyLog
    $short.WaitForExit()
    Assert-That 'all targets exiting ends watch before its deadline without changing task exit code' ($result.ExitCode -eq 0 -and $result.Seconds -lt 15 -and $short.ExitCode -eq 7)
    $journal=Read-Journal $earlyLog
    Assert-That 'early exit journal records targets-exited and actual already-exited cleanup' (@($journal|Where-Object Kind -ceq 'targets-exited').Count -eq 1 -and $journal[-1].Kind -ceq 'guard-ended' -and ($journal[-1].Data.Results -join ',') -ceq 'already-exited')

    $mixedShort=Start-Owned @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 3')
    $mixedLive=Start-Helper
    $registrations=Write-Registrations 'mixed-exit' @((Register-Owned $mixedShort),(Register-Owned $mixedLive))
    $mixedLog=Join-Path $testRoot 'mixed-exit-log';$result=Start-Watch $normalScript $registrations $mixedLog
    Assert-That 'one exited target never ends protection for another live registered target' ($result.ExitCode -eq 0 -and $result.Seconds -ge 15 -and $result.Seconds -lt 30 -and $mixedLive.HasExited)
    $journal=Read-Journal $mixedLog
    Assert-That 'mixed lifecycle keeps expiry and per-target cleanup evidence' (@($journal|Where-Object Kind -ceq 'targets-exited').Count -eq 0 -and ($journal[-1].Data.Results -join ',') -ceq 'already-exited,stopped')

    $registrations=Write-Registrations 'already-exited' @($shortEntry)
    $pastLog=Join-Path $testRoot 'already-exited-log';$result=Start-Watch $normalScript $registrations $pastLog
    Assert-That 'already exited target at watch startup ends promptly' ($result.ExitCode -eq 0 -and $result.Seconds -lt 10)
    $journal=Read-Journal $pastLog
    Assert-That 'already exited startup does not probe hardware or report a task stop' (@($journal|Where-Object Kind -ceq 'sample').Count -eq 0 -and @($journal|Where-Object Kind -ceq 'targets-exited').Count -eq 1 -and ($journal[-1].Data.Results -join ',') -ceq 'already-exited')

    $exact=Start-Helper;$other=Start-Helper
    $exactEntry=Register-Owned $exact;$otherEntry=Register-Owned $other
    $wrongEntry=$otherEntry.Clone();$wrongEntry.StartTimeUtc=([DateTimeOffset]::Parse($wrongEntry.StartTimeUtc).AddSeconds(1)).ToString('o')
    $over=Write-Registrations 'nine-entries' (@(1..9|ForEach-Object {$exactEntry}))
    $result=Start-Watch $normalScript $over (Join-Path $testRoot 'over-limit')
    Assert-That 'nine registrations rejected before acquiring guard; owned helper remains alive' ($result.ExitCode -ne 0 -and $result.Error -match 'at most 8' -and !$exact.HasExited)

    $registrations=Write-Registrations 'normal' @($exactEntry,$wrongEntry)
    $normalLog=Join-Path $testRoot 'normal-log';$result=Start-Watch $normalScript $registrations $normalLog
    Assert-That 'normal watch completes its bounded 15 second lifecycle' ($result.ExitCode -eq 0 -and $result.Seconds -ge 15 -and $result.Seconds -lt 30)
    Assert-That 'normal expiry stops only exact registered helper' $exact.HasExited
    Assert-That 'incorrect StartTime cannot stop another owned helper' (!$other.HasExited)
    $journal=Read-Journal $normalLog;$samples=@($journal|Where-Object Kind -eq 'sample');$end=$journal[-1]
    Assert-That 'normal journal records start, isolated unknown samples and final real results' ($journal[0].Kind -ceq 'start' -and $samples.Count -ge 1 -and @($samples|Where-Object {$_.Data.Sample.TestIsolation -cne 'unknown-only' -or $_.Data.Sample.Gpu.Known}).Count -eq 0 -and $end.Kind -ceq 'guard-ended' -and ($end.Data.Results -join ',') -ceq 'stopped,identity-mismatch')

    $registrations=Write-Registrations 'dry-run' @($otherEntry)
    $dryLog=Join-Path $testRoot 'dry-run-log';$result=Start-Watch $normalScript $registrations $dryLog -DryRun
    Assert-That 'DryRun watch completes its bounded lifecycle without stopping helper' ($result.ExitCode -eq 0 -and $result.Seconds -ge 15 -and $result.Seconds -lt 30 -and !$other.HasExited)
    $journal=Read-Journal $dryLog
    Assert-That 'DryRun journal reports confirmed identity without a stop' ($journal[0].Data.DryRun -and $journal[-1].Kind -ceq 'guard-ended' -and ($journal[-1].Data.Results -join ',') -ceq 'dry-run-confirmed')

    $failureLog=Join-Path $testRoot 'failure-log';$result=Start-Watch $failingScript $registrations $failureLog
    Assert-That 'unexpected sampling exception exits unsuccessfully and cleans exact owned helper' ($result.ExitCode -ne 0 -and $other.HasExited)
    $journal=Read-Journal $failureLog
    Assert-That 'failure journal preserves the cause and successful final cleanup' (@($journal|Where-Object {$_.Kind -ceq 'guard-error' -and $_.Data.Message -match 'isolated test probe failure'}).Count -eq 1 -and $journal[-1].Kind -ceq 'guard-ended' -and ($journal[-1].Data.Results -join ',') -ceq 'stopped')

    $loggingHelper=Start-Helper;$loggingRegistration=Write-Registrations 'logging-failure' @((Register-Owned $loggingHelper))
    $blocked=Join-Path $testRoot 'not-a-directory';Set-Content -LiteralPath $blocked -Value 'isolated log failure' -Encoding utf8
    $result=Start-Watch $normalScript $loggingRegistration $blocked
    Assert-That 'log-directory startup failure still cleans the exact registered helper' ($result.ExitCode -ne 0 -and $loggingHelper.HasExited -and ($result.Output+$result.Error) -match 'Guard final log unavailable')
} finally {
    # These handles are exclusively children this script created; never search or kill by process name/PID.
    foreach($process in $owned){if(!$process.HasExited){$process.Kill();$null=$process.WaitForExit(3000)}}
}
Assert-That 'no test helper or watcher remains running' (@($owned|Where-Object {!$_.HasExited}).Count -eq 0)
foreach($process in $owned){$process.Dispose()}
Write-Output "HostSafety lifecycle: $script:passed assertions passed. Isolated logs: $testRoot"
Write-Output 'No hardware probes, game, compiler, user process or shutdown command was started.'
