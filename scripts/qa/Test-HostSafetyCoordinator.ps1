$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'HostSafetyCoordinator.psm1') -Force
$root=Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) ('.dev-studio/host-safety/coordinator-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force | Out-Null
$shell=Join-Path $PSHOME 'pwsh.exe'; $owned=[Collections.Generic.List[Diagnostics.Process]]::new(); $passed=0
function Check([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;"PASS $Name"}
function Start-Owned([string[]]$Arguments){
    $start=[Diagnostics.ProcessStartInfo]::new($shell);$start.UseShellExecute=$false;$start.CreateNoWindow=$true
    foreach($argument in $Arguments){$start.ArgumentList.Add($argument)}
    $process=[Diagnostics.Process]::Start($start);if(!$process){throw 'Failed to start isolated helper'}
    $owned.Add($process);return $process
}
$scripts=Split-Path -Parent $PSScriptRoot
$source=Get-Content -LiteralPath (Join-Path $scripts 'HostSafety.psm1') -Raw
$tokens=$null;$errors=$null;$ast=[Management.Automation.Language.Parser]::ParseInput($source,[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'Production module cannot be parsed'}
$probe=$ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq 'Get-HostSafetySample'},$false)
if(!$probe){throw 'Sample function not found'}
$hot=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='hot-only';Gpu=@{Known=$true;Id='GPU-00000000-0000-0000-0000-000000000001';SampledAtUtc=[DateTimeOffset]::UtcNow;Mode='absolute';Current=95;Stop=90;Shutdown=110};System=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=4GB;FreeDiskBytes=20GB}}
}
'@
Copy-Item -LiteralPath (Join-Path $scripts 'Invoke-HostSafety.ps1') -Destination (Join-Path $root 'Invoke-HostSafety.ps1')
Set-Content -LiteralPath (Join-Path $root 'HostSafety.psm1') -Value ($source.Substring(0,$probe.Extent.StartOffset)+$hot+$source.Substring($probe.Extent.EndOffset)) -Encoding utf8
try {
    $helper=Start-Owned @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120')
    $timer=[Diagnostics.Stopwatch]::StartNew();$module=$null
    do {$helper.Refresh();$module=$helper.MainModule;if($null-ne$module -and $module.FileName){break};Start-Sleep -Milliseconds 25} while($timer.Elapsed.TotalSeconds-lt3 -and !$helper.HasExited)
    if(!$module -or !$module.FileName){throw 'Test helper identity unavailable'}
    $registrations=Join-Path $root 'owned.json'
    ConvertTo-Json -InputObject @(@{Pid=$helper.Id;ExecutablePath=$module.FileName;StartTimeUtc=$helper.StartTime.ToUniversalTime().ToString('o')}) | Set-Content -LiteralPath $registrations -Encoding utf8
    $logDir=Join-Path $root 'journal'
    $watch=Start-Owned @('-NoProfile','-NonInteractive','-File',(Join-Path $root 'Invoke-HostSafety.ps1'),'-Mode','Watch','-ProcessesFile',$registrations,'-LogDirectory',$logDir,'-DurationSeconds','25','-IntervalSeconds','5')
    $short=Wait-HostSafetyWatch -Watch $watch -TimeoutSeconds 1
    Check 'timeout leaves the watcher alive and reports observation pending' ($short.State -ceq 'ObservationPending' -and !$watch.HasExited -and $null-eq$short.ExitCode)
    $full=Wait-HostSafetyWatch -Watch $watch -TimeoutSeconds 40
    Check 'watch exits naturally after the observation period' ($full.State -ceq 'Exited' -and $full.ExitCode-eq0 -and $full.Seconds-ge20 -and $full.Seconds-lt40)
    Check 'safety stop terminated only the registered test helper' $helper.HasExited
    $logs=@(Get-ChildItem -LiteralPath $logDir -Filter '*.jsonl' -File);if($logs.Count-ne1){throw 'Expected one journal'}
    $journal=@(Get-Content -LiteralPath $logs[0].FullName | ForEach-Object {ConvertFrom-Json -AsHashtable $_})
    Check 'journal records safety stop followed by continued observation' (@($journal|Where-Object Kind -CEQ 'stop-task').Count-eq1 -and @($journal|Where-Object {$_.Kind-ceq'sample' -and $_.Data.Sample.TestIsolation-ceq'hot-only'}).Count-ge4 -and $journal[-1].Kind-ceq'guard-ended')
    Check 'observation does not request shutdown or early target exit' (@($journal|Where-Object {$_.Kind-in@('shutdown-request','targets-exited')}).Count-eq0)
} finally {
    # Only test-owned handles, never an arbitrary user process.
    foreach($process in $owned){if(!$process.HasExited){$process.Kill();$null=$process.WaitForExit(3000)};$process.Dispose()}
}
"HostSafety coordinator: $passed assertions passed. Isolated logs: $root"
