$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
$scripts=Split-Path -Parent $PSScriptRoot
$root=Join-Path (Split-Path -Parent $scripts) ('.dev-studio/host-safety/guarded-caller-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force|Out-Null
$shell=Join-Path $PSHOME 'pwsh.exe';$passed=0
function Check([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;"PASS $Name"}
$source=Get-Content -LiteralPath (Join-Path $scripts 'HostSafety.psm1') -Raw
$tokens=$null;$errors=$null;$ast=[Management.Automation.Language.Parser]::ParseInput($source,[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'Cannot parse safety module'}
$probe=$ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name-ceq'Get-HostSafetySample'},$false)
if(!$probe){throw 'Sample function missing'}
$hot=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='hot-only';Gpu=@{Known=$true;Id='GPU-00000000-0000-0000-0000-000000000001';SampledAtUtc=[DateTimeOffset]::UtcNow;Mode='absolute';Current=95;Stop=90;Shutdown=110};System=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=4GB;FreeDiskBytes=20GB}}
}
'@
$unknown=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='unknown-only';Gpu=@{Known=$false;Id=$null;SampledAtUtc=$null};System=@{Known=$false;SampledAtUtc=$null;FreeMemoryBytes=$null;FreeDiskBytes=$null}}
}
'@
$failure=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    throw 'isolated watcher probe error'
}
'@
$launcherSource=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Invoke-GuardedProcess.ps1') -Raw
foreach($case in @('normal','hot','exception','watch-failure')){
    $caseRoot=Join-Path $root $case;$caseScripts=Join-Path $caseRoot 'scripts';$caseQa=Join-Path $caseScripts 'qa';$outputDir=Join-Path $caseRoot 'output'
    New-Item -ItemType Directory -Path $caseQa,$outputDir -Force|Out-Null
    Copy-Item -LiteralPath (Join-Path $scripts 'Invoke-HostSafety.ps1') -Destination (Join-Path $caseScripts 'Invoke-HostSafety.ps1')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'HostSafetyCoordinator.psm1') -Destination $caseQa
    $replacement=if($case-ceq'hot'){$hot}elseif($case-ceq'watch-failure'){$failure}else{$unknown}
    Set-Content -LiteralPath (Join-Path $caseScripts 'HostSafety.psm1') -Encoding utf8 -Value ($source.Substring(0,$probe.Extent.StartOffset)+$replacement+$source.Substring($probe.Extent.EndOffset))
    $code=$launcherSource
    if($case-ceq'exception'){
        $needle='    while(!$child.WaitForExit(500)){'
        if(!$code.Contains($needle)){throw 'Exception injection site missing in isolated copy'}
        $code=$code.Replace($needle,"    throw 'isolated supervisor error'`n"+$needle)
    }
    $launcher=Join-Path $caseQa 'Invoke-GuardedProcess.ps1';Set-Content -LiteralPath $launcher -Value $code -Encoding utf8
    $duration=if($case-ceq'hot'){25}else{15};$sleep=if($case-ceq'normal'){2}else{120}
    $sw=[Diagnostics.Stopwatch]::StartNew()
    $global:LASTEXITCODE=0
    $callParams=@{Executable=$shell;WorkingDirectory=$caseRoot;OutputDirectory=$outputDir;ProcessArguments=@('-NoProfile','-NonInteractive','-Command',"Start-Sleep -Seconds $sleep");DurationSeconds=$duration;IntervalSeconds=5}
    if($case-ceq'exception'){$callParams.AllowEmergencyShutdown=$true}
    $null=& $launcher @callParams
    $callExit=$LASTEXITCODE;$result=Get-Content -LiteralPath (Join-Path $outputDir 'result.json') -Raw|ConvertFrom-Json
    $logs=@(Get-ChildItem -LiteralPath (Join-Path $outputDir 'watch') -Filter '*.jsonl' -File);if($logs.Count-ne1){throw "$case has no unique watch log"}
    $journal=@(Get-Content -LiteralPath $logs[0].FullName|ForEach-Object {ConvertFrom-Json -AsHashtable $_})
    if($case-ceq'normal'){
        Check 'normal owned process and Watch exit naturally' ($callExit-eq0 -and $result.ChildExitCode-eq0 -and !$result.ForcedBySupervisor -and $result.Observation.State-ceq'Exited' -and @($journal|Where-Object Kind -CEQ 'targets-exited').Count-eq1)
    }elseif($case-ceq'hot'){
        Check 'safety stop keeps the caller waiting beyond 20 seconds' ($callExit-ne0 -and $sw.Elapsed.TotalSeconds-ge24 -and $result.Observation.State-ceq'Exited' -and !$result.ForcedBySupervisor)
        Check 'safety stop is recorded and Watch completes observation' (@($journal|Where-Object Kind -CEQ 'stop-task').Count-eq1 -and @($journal|Where-Object Kind -CEQ 'sample').Count-ge4 -and $journal[-1].Kind-ceq'guard-ended')
    }elseif($case-ceq'exception'){
        Check 'supervisor exception terminates its own child and waits for Watch' ($callExit-ne0 -and $result.ForcedBySupervisor -and $result.Error-match'isolated supervisor error' -and $result.Observation.State-ceq'Exited' -and $journal[-1].Kind-ceq'guard-ended')
        Check 'explicit shutdown authorization is forwarded but unknown readings never request shutdown' ($result.AllowEmergencyShutdown -and $journal[0].Data.AllowEmergencyShutdown -and @($journal|Where-Object Kind -CEQ 'shutdown-request').Count-eq0)
    }else{
        Check 'watch failure is surfaced and its registered child is stopped' ($callExit-ne0 -and $result.Observation.State-ceq'Exited' -and $result.Observation.ExitCode-ne0 -and $result.Error-match'Watch exited unsuccessfully' -and @($journal|Where-Object Kind -CEQ 'guard-error').Count-eq1 -and $journal[-1].Kind-ceq'guard-ended')
    }
    $registration=Get-Content -LiteralPath (Join-Path $outputDir 'registered.json') -Raw|ConvertFrom-Json
    Check "$case leaves no owned test child" ($null-eq(Get-Process -Id $registration.Pid -ErrorAction SilentlyContinue))
}
"Guarded QA caller: $passed assertions passed. Isolated logs: $root"
