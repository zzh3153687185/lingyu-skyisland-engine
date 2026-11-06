param([string[]]$OnlyCases=@())
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
$scripts=Split-Path -Parent $PSScriptRoot
$root=Join-Path (Split-Path -Parent $scripts) ('.dev-studio/host-safety/guarded-caller-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force|Out-Null
$shell=Join-Path $PSHOME 'pwsh.exe';$passed=0
function Check([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;"PASS $Name"}
function Hold-ExactTestProcess($Identity,[string]$ExpectedPath){
    $process=$null
    try {
        $process=[Diagnostics.Process]::GetProcessById([int]$Identity.Pid);$null=$process.Handle
        $actualStart=$process.StartTime.ToUniversalTime().Ticks
        $expectedStart=([DateTimeOffset]$Identity.StartTimeUtc).UtcTicks
        $actualPath=[IO.Path]::GetFullPath($process.MainModule.FileName)
        if($actualStart-ne$expectedStart -or !$actualPath.Equals([IO.Path]::GetFullPath($ExpectedPath),[StringComparison]::OrdinalIgnoreCase)){throw 'Owned test process identity does not match.'}
        return $process
    } catch {if($null-ne$process){$process.Dispose()};throw}
}
$identityControl=Start-Process -FilePath $shell -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -PassThru
try {
    $null=$identityControl.Handle
    $wrong=@{Pid=$identityControl.Id;StartTimeUtc=$identityControl.StartTime.ToUniversalTime().AddSeconds(1).ToString('o')}
    $rejected=$false
    try {$wrongHeld=Hold-ExactTestProcess $wrong $shell;if($null-ne$wrongHeld){$wrongHeld.Dispose()}} catch {$rejected=$true}
    Check 'reused or mismatched PID is not held or killed' ($rejected -and !$identityControl.HasExited)
} finally {if(!$identityControl.HasExited){$identityControl.Kill();$null=$identityControl.WaitForExit(3000)};$identityControl.Dispose()}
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
$delayedHot=@'
$script:TestSamples=0
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    $script:TestSamples++
    $current=if($script:TestSamples-eq1){60}else{95}
    return @{TestIsolation='delayed-hot';Gpu=@{Known=$true;Id='GPU-00000000-0000-0000-0000-000000000001';SampledAtUtc=[DateTimeOffset]::UtcNow;Mode='absolute';Current=$current;Stop=90;Shutdown=110};System=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=4GB;FreeDiskBytes=20GB}}
}
'@
$low=@'
function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    return @{TestIsolation='low-only';Gpu=@{Known=$false;Id=$null;SampledAtUtc=$null};System=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=4GB;FreeDiskBytes=512MB}}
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
$rejectionRoot=Join-Path $root 'emergency-rejected';New-Item -ItemType Directory -Path $rejectionRoot -Force|Out-Null
$rejected=$false
try {& (Join-Path $PSScriptRoot 'Invoke-GuardedProcess.ps1') -Executable $shell -WorkingDirectory $rejectionRoot -OutputDirectory $rejectionRoot -ProcessArguments @('-NoProfile','-Command','Start-Sleep -Seconds 10') -AllowEmergencyShutdown} catch {$rejected=$_.Exception.Message-match'cannot independently verify'}
Check 'automatic shutdown is rejected before starting any workload or guard' ($rejected -and @(Get-ChildItem -LiteralPath $rejectionRoot -Force).Count-eq0)
$cases=@('normal','arguments','lingering','hot','exception','watch-failure','assign-failure','hot-at-start','low-at-start','no-sample','invalid-sample','stale-sample','startup-malformed-spam','cooldown-malformed-spam','final-missing-end','final-wrong-runid','query-failure','terminate-failure','watch-stop-failure','output-flood','error-flood','watch-output-flood','watch-journal-flood','watch-previous-stop','watch-previous-error','watch-previous-ended','watch-previous-targets','watch-previous-shutdown','watch-running-output','watch-running-journal','runtime-stale','runtime-future','runtime-invalid','runtime-backwards','runtime-missing-decision','runtime-missing-time','target-corrupt')
if($OnlyCases.Count){
    foreach($requested in $OnlyCases){if($requested -cnotin $cases){throw "Unknown isolated test case: $requested"}}
    # The separate supervisor-crash test reuses the clean normal harness.
    $cases=@($cases|Where-Object {$_ -ceq 'normal' -or $_ -cin $OnlyCases})
}
foreach($case in $cases){
    $caseRoot=Join-Path $root $case;$caseScripts=Join-Path $caseRoot 'scripts';$caseQa=Join-Path $caseScripts 'qa';$outputDir=Join-Path $caseRoot 'output'
    New-Item -ItemType Directory -Path $caseQa,$outputDir -Force|Out-Null
    Copy-Item -LiteralPath (Join-Path $scripts 'Invoke-HostSafety.ps1') -Destination (Join-Path $caseScripts 'Invoke-HostSafety.ps1')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'HostSafetyCoordinator.psm1') -Destination $caseQa
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GuardedJob.cs') -Destination $caseQa
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Invoke-JobBootstrap.ps1') -Destination $caseQa
    $replacement=if($case-in@('hot','watch-stop-failure')){$delayedHot}elseif($case-ceq'hot-at-start'){$hot}elseif($case-ceq'low-at-start'){$low}elseif($case-ceq'watch-failure'){$failure}else{$unknown}
    Set-Content -LiteralPath (Join-Path $caseScripts 'HostSafety.psm1') -Encoding utf8 -Value ($source.Substring(0,$probe.Extent.StartOffset)+$replacement+$source.Substring($probe.Extent.EndOffset))
    if($case-in@('no-sample','invalid-sample')){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1'
        $guardCode=Get-Content -LiteralPath $guardPath -Raw
        $sampleLine="Write-Record 'sample' @{Sample=`$sample;Decision=`$decision}"
        if(!$guardCode.Contains($sampleLine)){throw 'Watch sample injection site missing in isolated copy'}
        $replacementLine=if($case-ceq'no-sample'){'# isolated no sample'}else{"Write-Record 'sample' @{Sample=`$sample;Decision=@{StopTask='unknown'}}"}
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($sampleLine,$replacementLine))
    }
    if($case-ceq'startup-malformed-spam'){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1';$guardCode=Get-Content -LiteralPath $guardPath -Raw
        $sampleLine="Write-Record 'sample' @{Sample=`$sample;Decision=`$decision}"
        if(!$guardCode.Contains($sampleLine)){throw 'Malformed startup injection site missing'}
        $injection='while($true){Add-Content -LiteralPath $log -Value "not-json" -Encoding utf8;Start-Sleep -Milliseconds 100}'
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($sampleLine,$injection))
    }
    if($case-ceq'cooldown-malformed-spam'){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1';$guardCode=Get-Content -LiteralPath $guardPath -Raw
        $endedLine="Write-Record 'targets-exited' @{ElapsedSeconds=`$clock.Elapsed.TotalSeconds}"
        if(!$guardCode.Contains($endedLine)){throw 'Cooldown injection site missing'}
        $injection='while($true){Add-Content -LiteralPath $log -Value "not-json" -Encoding utf8;Start-Sleep -Milliseconds 100}'
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($endedLine,$injection))
    }
    if($case-in@('final-missing-end','final-wrong-runid')){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1';$guardCode=Get-Content -LiteralPath $guardPath -Raw
        $endedLine="Write-Record 'guard-ended' @{Results=`$results;ElapsedSeconds=`$clock.Elapsed.TotalSeconds}"
        if(!$guardCode.Contains($endedLine)){throw 'Final Watch record injection site missing'}
        $injection=if($case-ceq'final-missing-end'){'$null=0'}else{'$runId=[guid]::NewGuid().ToString("N");'+$endedLine}
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($endedLine,$injection))
    }
    if($case-in@('watch-output-flood','watch-journal-flood')){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1'
        $guardCode=Get-Content -LiteralPath $guardPath -Raw
        $sampleLine="Write-Record 'sample' @{Sample=`$sample;Decision=`$decision}"
        if(!$guardCode.Contains($sampleLine)){throw 'Watch flood injection site missing in isolated copy'}
        $injection=if($case-ceq'watch-output-flood'){'[Console]::Out.Write(("x" * 150000))'}else{'Add-Content -LiteralPath $log -Value ("x" * 263000) -Encoding utf8'}
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($sampleLine,$sampleLine+"`n"+$injection))
    }
    if($case -like 'watch-previous-*'){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1'
        $guardCode=Get-Content -LiteralPath $guardPath -Raw
        $sampleLine="Write-Record 'sample' @{Sample=`$sample;Decision=`$decision}"
        if(!$guardCode.Contains($sampleLine)){throw 'Watch record injection site missing in isolated copy'}
        $kind=switch($case){
            'watch-previous-stop'{'stop-task'}
            'watch-previous-error'{'guard-error'}
            'watch-previous-ended'{'guard-ended'}
            'watch-previous-targets'{'targets-exited'}
            'watch-previous-shutdown'{'shutdown-request'}
        }
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($sampleLine,$sampleLine+"`nWrite-Record '$kind' @{TestIsolation=`$true}"))
    }
    if($case-in@('watch-running-output','watch-running-journal','runtime-stale','runtime-future','runtime-invalid','runtime-backwards','runtime-missing-decision','runtime-missing-time')){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1';$guardCode=Get-Content -LiteralPath $guardPath -Raw
        $sampleLine="Write-Record 'sample' @{Sample=`$sample;Decision=`$decision}"
        if(!$guardCode.Contains($sampleLine)){throw 'Running Watch injection site missing'}
        $injection=switch($case){
            'watch-running-output'{'[Console]::Out.Write(("x" * 150000))'}
            'watch-running-journal'{'Add-Content -LiteralPath $log -Value ("x" * 263000) -Encoding utf8'}
            'runtime-stale'{'$bad=[DateTimeOffset]::UtcNow.AddMinutes(-1).ToString("o")'}
            'runtime-future'{'$bad=[DateTimeOffset]::UtcNow.AddMinutes(2).ToString("o")'}
            'runtime-invalid'{'$bad="not-a-time"'}
            'runtime-backwards'{'$bad=[DateTimeOffset]::UtcNow.AddSeconds(-6).ToString("o")'}
            'runtime-missing-decision'{'@{AtUtc=[DateTimeOffset]::UtcNow.ToString("o");RunId=$runId;Kind="sample";Data=@{}}|ConvertTo-Json -Depth 12 -Compress|Add-Content -LiteralPath $log -Encoding utf8'}
            'runtime-missing-time'{'@{RunId=$runId;Kind="sample";Data=@{Sample=$sample;Decision=$decision}}|ConvertTo-Json -Depth 12 -Compress|Add-Content -LiteralPath $log -Encoding utf8'}
        }
        if($case-in@('runtime-stale','runtime-future','runtime-invalid','runtime-backwards')){$injection+=';@{AtUtc=$bad;RunId=$runId;Kind="sample";Data=@{Sample=$sample;Decision=$decision}}|ConvertTo-Json -Depth 12 -Compress|Add-Content -LiteralPath $log -Encoding utf8'}
        $replacement=$sampleLine+"`n"+'if(!(Get-Variable -Name TestRunningSamples -Scope Script -ErrorAction SilentlyContinue)){$script:TestRunningSamples=0};$script:TestRunningSamples++; if($script:TestRunningSamples -eq 2){'+$injection+'}'
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($sampleLine,$replacement))
    }
    if($case-ceq'stale-sample'){
        $guardPath=Join-Path $caseScripts 'Invoke-HostSafety.ps1';$guardCode=Get-Content -LiteralPath $guardPath -Raw
        $needle='AtUtc=[DateTimeOffset]::UtcNow;RunId=$runId'
        if(!$guardCode.Contains($needle)){throw 'Watch timestamp injection site missing'}
        Set-Content -LiteralPath $guardPath -Encoding utf8 -Value ($guardCode.Replace($needle,'AtUtc=[DateTimeOffset]::UtcNow.AddMinutes(-1);RunId=$runId'))
    }
    if($case-ceq'watch-stop-failure'){
        $modulePath=Join-Path $caseScripts 'HostSafety.psm1'
        $moduleCode=Get-Content -LiteralPath $modulePath -Raw
        $moduleTokens=$null;$moduleErrors=$null;$moduleAst=[Management.Automation.Language.Parser]::ParseInput($moduleCode,[ref]$moduleTokens,[ref]$moduleErrors)
        $stopFn=$moduleAst.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name-ceq'Stop-HostSafetyProcess'},$false)
        if(!$stopFn){throw 'Stop function injection site missing'}
        $fake="function Stop-HostSafetyProcess { param(`$Registered,[switch]`$DryRun) return 'unverified' }"
        Set-Content -LiteralPath $modulePath -Encoding utf8 -Value ($moduleCode.Substring(0,$stopFn.Extent.StartOffset)+$fake+$moduleCode.Substring($stopFn.Extent.EndOffset))
    }
    $code=$launcherSource
    if($case -like 'watch-previous-*'){
        # Ensure both the harmless sample and injected event are present before
        # this isolated supervisor first observes its journal.
        $needle='$watchReady=$false;$readyClock=[Diagnostics.Stopwatch]::StartNew()'
        if(!$code.Contains($needle)){throw 'Watch readiness injection site missing'}
        $code=$code.Replace($needle,"Start-Sleep -Seconds 3`n    "+$needle)
    }
    if($case-ceq'exception'){
        $needle='    while(!$child.WaitForExit(500)){'
        if(!$code.Contains($needle)){throw 'Exception injection site missing in isolated copy'}
        $code=$code.Replace($needle,"    throw 'isolated supervisor error'`n"+$needle)
    }
    if($case-ceq'assign-failure'){
        $needle='$job.AssignAndVerify($child.Handle);$jobAssigned=$true'
        if(!$code.Contains($needle)){throw 'Job-assignment injection site missing in isolated copy'}
        $code=$code.Replace($needle,"throw 'isolated assignment failure'")
    }
    if($case-in@('query-failure','terminate-failure')){
        $needle='    while(!$child.WaitForExit(500)){'
        $injection=@'
    $marker=Join-Path (Split-Path -Parent $OutputDirectory) 'descendant.json'
    $markerClock=[Diagnostics.Stopwatch]::StartNew()
    while(!(Test-Path -LiteralPath $marker) -and $markerClock.Elapsed.TotalSeconds-lt8){Start-Sleep -Milliseconds 50}
    if(!(Test-Path -LiteralPath $marker)){throw 'Isolated descendant did not start'}
    throw 'isolated supervisor cleanup trigger'
'@
        if(!$code.Contains($needle)){throw 'Cleanup injection site missing'}
        $code=$code.Replace($needle,$injection+"`n"+$needle)
        if($case-ceq'query-failure'){
            $needle='$jobActive=$job.ActiveProcesses();$jobActiveBefore=$jobActive'
            if(!$code.Contains($needle)){throw 'Query injection site missing'}
            $code=$code.Replace($needle,"throw 'injected job query failure'")
        } else {
            $needle='$job.Terminate();$jobTerminated=$true'
            if(!$code.Contains($needle)){throw 'Terminate injection site missing'}
            $code=$code.Replace($needle,"throw 'injected job terminate failure'")
        }
    }
    $launcher=Join-Path $caseQa 'Invoke-GuardedProcess.ps1';Set-Content -LiteralPath $launcher -Value $code -Encoding utf8
    $duration=if($case-in@('hot','watch-stop-failure')){25}else{15};$sleep=if($case-in@('normal','cooldown-malformed-spam','final-missing-end','final-wrong-runid')){2}else{120}
    $sw=[Diagnostics.Stopwatch]::StartNew()
    $global:LASTEXITCODE=0
    $arguments=@('-NoProfile','-NonInteractive','-Command',"Start-Sleep -Seconds $sleep")
    $outside=$null;$outsideWasAlive=$false;$descendantFile=Join-Path $caseRoot 'descendant.json'
    if($case-in@('hot','query-failure','terminate-failure','watch-stop-failure','watch-running-output','watch-running-journal','runtime-stale','runtime-future','runtime-invalid','runtime-backwards','runtime-missing-decision','runtime-missing-time')){
        # A nested low-load process must die with the job; a separate owned
        # control started outside that private job must remain alive.
        $targetScript=Join-Path $caseRoot 'target-with-descendant.ps1'
        @'
param([string]$IdentityFile)
$ErrorActionPreference='Stop'
$child=Start-Process -FilePath (Join-Path $PSHOME 'pwsh.exe') -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -PassThru
$null=$child.Handle
@{Pid=$child.Id;StartTimeUtc=$child.StartTime.ToUniversalTime().ToString('o');ExecutablePath=$child.MainModule.FileName}|ConvertTo-Json|Set-Content -LiteralPath $IdentityFile -Encoding utf8
Start-Sleep -Seconds 120
'@ | Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript,$descendantFile)
        if($case-ceq'hot'){
            $outside=Start-Process -FilePath $shell -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -PassThru
            $null=$outside.Handle
        }
    }
    if($case-in@('assign-failure','hot-at-start','low-at-start','no-sample','invalid-sample','stale-sample','startup-malformed-spam') -or $case -like 'watch-previous-*'){
        $marker=Join-Path $caseRoot 'must-not-start.txt'
        $targetScript=Join-Path $caseRoot 'marker-target.ps1'
        'param([string]$Path) Set-Content -LiteralPath $Path -Value started'|Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript,$marker)
    }
    if($case-ceq'arguments'){
        $argumentFile=Join-Path $caseRoot 'arguments.json';$targetScript=Join-Path $caseRoot 'argument-target.ps1'
        @'
param([string]$Path,[string]$First,[string]$Second)
ConvertTo-Json -InputObject @($First,$Second) -Compress|Set-Content -LiteralPath $Path -Encoding utf8
[Console]::Out.Write('owned-stdout');[Console]::Error.Write('owned-stderr')
'@|Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript,$argumentFile,'空 格','a\path with space')
    }
    if($case-ceq'lingering'){
        $targetScript=Join-Path $caseRoot 'lingering-target.ps1'
        @'
param([string]$IdentityFile,[string]$OutputRoot)
$ErrorActionPreference='Stop'
$child=Start-Process -FilePath (Join-Path $PSHOME 'pwsh.exe') -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -RedirectStandardOutput (Join-Path $OutputRoot 'grandchild.out') -RedirectStandardError (Join-Path $OutputRoot 'grandchild.err') -PassThru
$null=$child.Handle
@{Pid=$child.Id;StartTimeUtc=$child.StartTime.ToUniversalTime().ToString('o');ExecutablePath=$child.MainModule.FileName}|ConvertTo-Json|Set-Content -LiteralPath $IdentityFile -Encoding utf8
'@|Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript,$descendantFile,$caseRoot)
    }
    if($case-in@('output-flood','error-flood')){
        $targetScript=Join-Path $caseRoot 'flood-target.ps1'
        $writer=if($case-ceq'output-flood'){'Out'}else{'Error'}
        @"
`$child=Start-Process -FilePath (Join-Path `$PSHOME 'pwsh.exe') -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -PassThru
`$null=`$child.Handle
@{Pid=`$child.Id;StartTimeUtc=`$child.StartTime.ToUniversalTime().ToString('o');ExecutablePath=`$child.MainModule.FileName}|ConvertTo-Json|Set-Content -LiteralPath '$descendantFile' -Encoding utf8
[Console]::$writer.Write(('x' * 150000));Start-Sleep -Seconds 120
"@|Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript)
    }
    if($case-ceq'target-corrupt'){
        $targetScript=Join-Path $caseRoot 'corrupt-target.ps1'
        @'
param([string]$TargetPath)
Set-Content -LiteralPath $TargetPath -Value '{' -Encoding utf8
Start-Sleep -Seconds 1
'@|Set-Content -LiteralPath $targetScript -Encoding utf8
        $arguments=@('-NoProfile','-NonInteractive','-File',$targetScript,(Join-Path $outputDir 'target.json'))
    }
    $callParams=@{Executable=$shell;WorkingDirectory=$caseRoot;OutputDirectory=$outputDir;ProcessArguments=$arguments;DurationSeconds=$duration;IntervalSeconds=5}
    try {$null=& $launcher @callParams} finally {
        if($null-ne$outside){$outsideWasAlive=!$outside.HasExited;if(!$outside.HasExited){$outside.Kill();$null=$outside.WaitForExit(3000)};$outside.Dispose()}
    }
    $callExit=$LASTEXITCODE;$result=Get-Content -LiteralPath (Join-Path $outputDir 'result.json') -Raw|ConvertFrom-Json
    if($case-in@('assign-failure','hot-at-start','low-at-start','no-sample','invalid-sample','stale-sample','startup-malformed-spam') -or $case -like 'watch-previous-*'){
        Check "$case does not release or start the workload" ($callExit-ne0 -and !$result.WorkloadReleased -and !(Test-Path -LiteralPath $marker) -and $null-eq$result.TargetIdentity -and $result.JobClosedBeforeWatchWait)
        if($case -like 'watch-previous-*'){Check "$case reports an already unsafe watch record" ($result.Error-match'Watch already reported')}
        if($case-ceq'startup-malformed-spam'){
            $files=@(Get-ChildItem -LiteralPath (Join-Path $outputDir 'watch') -Filter '*.jsonl' -File)
            $length=if($files.Count-eq1){$files[0].Length}else{-1};Start-Sleep -Milliseconds 500
            $current=if($files.Count-eq1){(Get-Item -LiteralPath $files[0].FullName).Length}else{-2}
            Check 'unverifiable startup Watch is stopped only after the owned Job is empty; log stops growing' ($result.JobActiveProcessesAtCleanup-eq0 -and $result.Observation.State-ceq'TerminatedUnreliable' -and $length-eq$current -and $length-gt0)
        }
        if($case-ceq'assign-failure'){Check 'failed assignment leaves no watch' (!(Test-Path -LiteralPath (Join-Path $outputDir 'watch')) -and !$result.JobAssigned)}
        continue
    }
    $logs=@(Get-ChildItem -LiteralPath (Join-Path $outputDir 'watch') -Filter '*.jsonl' -File);if($logs.Count-ne1){throw "$case has no unique watch log"}
    $journal=if($case-in@('watch-journal-flood','watch-running-journal','cooldown-malformed-spam')){@()}else{@(Get-Content -LiteralPath $logs[0].FullName|ForEach-Object {ConvertFrom-Json -AsHashtable $_})}
    if($case-ceq'normal'){
        Check 'normal owned process and Watch exit naturally with complete journal' ($callExit-eq0 -and $result.ChildExitCode-eq0 -and !$result.ForcedBySupervisor -and $result.Observation.State-ceq'Exited' -and $result.WatchJournalComplete -and @($journal|Where-Object Kind -CEQ 'targets-exited').Count-eq1)
    }elseif($case-in@('final-missing-end','final-wrong-runid')){
        Check "$case reports an incomplete observation despite Watch exit 0" ($callExit-ne0 -and $result.Observation.State-ceq'Exited' -and $result.Observation.ExitCode-eq0 -and !$result.WatchJournalComplete -and $result.Error-match'observation could not be verified')
    }elseif($case-ceq'arguments'){
        $actual=@(Get-Content -LiteralPath $argumentFile -Raw|ConvertFrom-Json)
        Check 'argument boundaries and Unicode are preserved' ($callExit-eq0 -and $actual.Count-eq2 -and $actual[0]-ceq'空 格' -and $actual[1]-ceq'a\path with space')
        Check 'owned target identity and redirected outputs are preserved' ($result.TargetIdentity.ActualPathVerified -and (Get-Content -LiteralPath (Join-Path $outputDir 'process.stdout.log') -Raw)-ceq'owned-stdout' -and (Get-Content -LiteralPath (Join-Path $outputDir 'process.stderr.log') -Raw)-ceq'owned-stderr')
    }elseif($case-ceq'cooldown-malformed-spam'){
        Check 'unverifiable cooldown Watch ends after owned Job is empty' ($callExit-ne0 -and $result.WorkloadReleased -and $result.JobActiveProcessesAtCleanup-eq0 -and $result.Observation.State-ceq'TerminatedUnreliable' -and $result.Error-match'cooling observation incomplete')
    }elseif($case-ceq'target-corrupt'){
        Check 'corrupt target identity is reported without suppressing result' ($callExit-ne0 -and $null-eq$result.TargetIdentity -and $result.Error-match'Target identity could not be parsed' -and $result.JobClosedBeforeWatchWait)
    }elseif($case-in@('watch-running-output','watch-running-journal','runtime-stale','runtime-future','runtime-invalid','runtime-backwards','runtime-missing-decision','runtime-missing-time')){
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $reason=if($case-ceq'runtime-missing-decision'){'decision'}elseif($case -like 'runtime-*'){'timestamp'}else{'Watch (output|log)'}
        Check "$case stops the already running job and descendant" ($callExit-ne0 -and $result.WorkloadReleased -and $result.Error-match$reason -and $result.JobClosedBeforeWatchWait -and $null-eq(Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue))
        if($case -like 'watch-running-*'){Check "$case stops an unreliable Watch only after owned job is empty" ($result.JobActiveProcessesAtCleanup-eq0 -and $result.Observation.State-ceq'TerminatedUnreliable')}
        if($case -like 'runtime-*'){Check "$case does not keep an invalid Watch waiting" ($result.JobActiveProcessesAtCleanup-eq0 -and $result.Observation.State -in @('TerminatedUnreliable','Exited'))}
    }elseif($case-in@('watch-output-flood','watch-journal-flood')){
        Check "$case is rejected and the job is closed" ($callExit-ne0 -and $result.JobClosedBeforeWatchWait -and ($result.Error-match'limit|sample could not be verified|log could not be verified|Watch output'))
        Check "$case bounded redirected Watch output" ((Get-Item -LiteralPath (Join-Path $outputDir 'watch.stdout.log')).Length-le 524288)
    }elseif($case-in@('output-flood','error-flood')){
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $stderr=Get-Content -LiteralPath (Join-Path $outputDir 'process.stderr.log') -Raw
        Check "$case stops the overflowing job and its descendant" ($callExit-ne0 -and $stderr-match'capture limit' -and $result.JobClosedBeforeWatchWait -and $null-eq(Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue))
        Check "$case output remains bounded" ((Get-Item -LiteralPath (Join-Path $outputDir 'process.stdout.log')).Length-le 524288 -and (Get-Item -LiteralPath (Join-Path $outputDir 'process.stderr.log')).Length-le 524288)
    }elseif($case-ceq'lingering'){
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $stderr=Get-Content -LiteralPath (Join-Path $outputDir 'process.stderr.log') -Raw
        $reason=($result.ChildExitCode-eq0 -and $result.Error-match'left owned job members') -or ($result.ChildExitCode-eq1 -and $stderr-match'Workload output is still held open')
        Check 'a root leaving a live descendant is reported as incomplete and cleaned' ($callExit-ne0 -and $reason -and $result.JobTerminated -and $result.JobActiveProcessesBeforeCleanup-gt0 -and $result.JobActiveProcessesAtCleanup-eq0 -and $null-eq(Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue))
    }elseif($case-ceq'hot'){
        Check 'safety stop keeps the caller waiting beyond 20 seconds' ($callExit-ne0 -and $sw.Elapsed.TotalSeconds-ge24 -and $result.Observation.State-ceq'Exited')
        Check 'safety stop is recorded and Watch completes observation' (@($journal|Where-Object Kind -CEQ 'stop-task').Count-eq1 -and @($journal|Where-Object Kind -CEQ 'sample').Count-ge4 -and $journal[-1].Kind-ceq'guard-ended')
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $remaining=Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue
        Check 'owned nested descendant terminates with its safety-stopped job' ($null-eq$remaining -and $result.JobAssigned -and $result.JobTerminated -and $result.JobActiveProcessesAtCleanup-eq0)
        Check 'an unrelated outside control survives the owned job stop' $outsideWasAlive
    }elseif($case-ceq'exception'){
        Check 'supervisor exception terminates its own child and waits for Watch' ($callExit-ne0 -and $result.ForcedBySupervisor -and $result.Error-match'isolated supervisor error' -and $result.Observation.State-ceq'Exited' -and $journal[-1].Kind-ceq'guard-ended')
        Check 'automatic shutdown remains disabled and unknown readings do not request it' (!$result.AllowEmergencyShutdown -and !$journal[0].Data.AllowEmergencyShutdown -and @($journal|Where-Object Kind -CEQ 'shutdown-request').Count-eq0)
    }elseif($case-in@('query-failure','terminate-failure')){
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $expected=if($case-ceq'query-failure'){'injected job query failure'}else{'injected job terminate failure'}
        Check "$case closes the owned job before awaiting Watch" ($callExit-ne0 -and $result.JobClosedBeforeWatchWait -and $result.Error-match$expected -and $null-eq(Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue))
        Check "$case never requests shutdown" (@($journal|Where-Object Kind -CEQ 'shutdown-request').Count-eq0)
    }elseif($case-ceq'watch-stop-failure'){
        $descendant=Get-Content -LiteralPath $descendantFile -Raw|ConvertFrom-Json
        $stop=@($journal|Where-Object Kind -CEQ 'stop-task')
        Check 'supervisor stops job when Watch cannot stop the bootstrap' ($callExit-ne0 -and $result.JobClosedBeforeWatchWait -and $result.JobTerminated -and $stop.Count-eq1 -and @($stop[0].Data.Results|Where-Object {$_-eq'unverified'}).Count-eq1 -and $null-eq(Get-Process -Id $descendant.Pid -ErrorAction SilentlyContinue))
    }else{
        Check 'watch failure is surfaced and its registered child is stopped' ($callExit-ne0 -and $result.Observation.State-ceq'Exited' -and $result.Observation.ExitCode-ne0 -and $result.Error-match'Watch exited unsuccessfully' -and @($journal|Where-Object Kind -CEQ 'guard-error').Count-eq1 -and $journal[-1].Kind-ceq'guard-ended')
    }
    $registration=Get-Content -LiteralPath (Join-Path $outputDir 'registered.json') -Raw|ConvertFrom-Json
    Check "$case leaves no owned test child" ($null-eq(Get-Process -Id $registration.Pid -ErrorAction SilentlyContinue))
}
$crashRoot=Join-Path $root 'supervisor-crash'
$crashOut=Join-Path $crashRoot 'output'
New-Item -ItemType Directory -Path $crashOut -Force|Out-Null
$crashTarget=Join-Path $crashRoot 'target.ps1';$crashDescendant=Join-Path $crashRoot 'descendant.json'
@'
param([string]$IdentityFile)
$ErrorActionPreference='Stop'
$child=Start-Process -FilePath (Join-Path $PSHOME 'pwsh.exe') -ArgumentList @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 120') -WindowStyle Hidden -PassThru
$null=$child.Handle
@{Pid=$child.Id;StartTimeUtc=$child.StartTime.ToUniversalTime().ToString('o');ExecutablePath=$child.MainModule.FileName}|ConvertTo-Json|Set-Content -LiteralPath $IdentityFile -Encoding utf8
Start-Sleep -Seconds 120
'@|Set-Content -LiteralPath $crashTarget -Encoding utf8
$crashLauncher=Join-Path $root 'normal\scripts\qa\Invoke-GuardedProcess.ps1'
# The supervisor is a separate, explicitly owned process; terminating its held
# handle simulates a crash without touching the real Codex or user processes.
# PowerShell -File cannot reliably bind arrays whose values start with dashes.
# Use an isolated wrapper with a JSON spec instead, avoiding shell interpolation.
$crashWrapper=Join-Path $crashRoot 'supervisor.ps1'
@'
param([string]$Launcher,[string]$Shell,[string]$Root,[string]$Output,[string]$Target,[string]$Descendant)
& $Launcher -Executable $Shell -WorkingDirectory $Root -OutputDirectory $Output -ProcessArguments @('-NoProfile','-NonInteractive','-File',$Target,$Descendant) -DurationSeconds 60 -IntervalSeconds 5
'@|Set-Content -LiteralPath $crashWrapper -Encoding utf8
$info=[Diagnostics.ProcessStartInfo]::new($shell);$info.UseShellExecute=$false;$info.CreateNoWindow=$true
foreach($arg in @('-NoProfile','-NonInteractive','-File',$crashWrapper,$crashLauncher,$shell,$crashRoot,$crashOut,$crashTarget,$crashDescendant)){$info.ArgumentList.Add($arg)}
$leader=[Diagnostics.Process]::Start($info);if(!$leader){throw 'Could not start crash-test supervisor'}
$bootstrap=$null;$target=$null;$descendantProcess=$null
try{
    $readyClock=[Diagnostics.Stopwatch]::StartNew()
    do {if($leader.HasExited){throw 'Crash-test supervisor exited before launch'};if((Test-Path -LiteralPath $crashDescendant)-and(Test-Path -LiteralPath (Join-Path $crashOut 'registered.json'))-and(Test-Path -LiteralPath (Join-Path $crashOut 'target.json'))){break};Start-Sleep -Milliseconds 100} while($readyClock.Elapsed.TotalSeconds-lt25)
    if(!(Test-Path -LiteralPath $crashDescendant)){throw 'Crash-test descendant did not start'}
    $registration=Get-Content -LiteralPath (Join-Path $crashOut 'registered.json') -Raw|ConvertFrom-Json
    $targetIdentity=Get-Content -LiteralPath (Join-Path $crashOut 'target.json') -Raw|ConvertFrom-Json
    $nested=Get-Content -LiteralPath $crashDescendant -Raw|ConvertFrom-Json
    $bootstrap=Hold-ExactTestProcess $registration $shell
    $target=Hold-ExactTestProcess $targetIdentity $shell
    $descendantProcess=Hold-ExactTestProcess $nested $shell
    $leader.Kill();$null=$leader.WaitForExit(5000)
    Check 'supervisor crash closes private job and stops all owned process levels' ($bootstrap.WaitForExit(10000) -and $target.WaitForExit(10000) -and $descendantProcess.WaitForExit(10000))
    $watchDir=Join-Path $crashOut 'watch';$guardClock=[Diagnostics.Stopwatch]::StartNew();$finished=$false
    do {$logs=@(Get-ChildItem -LiteralPath $watchDir -Filter '*.jsonl' -File -ErrorAction SilentlyContinue);if($logs.Count-eq1){try{$entries=@(Get-Content -LiteralPath $logs[0].FullName|ForEach-Object {ConvertFrom-Json -AsHashtable $_});if($entries.Count-and$entries[-1].Kind-ceq'guard-ended'){$finished=$true;break}}catch{}};Start-Sleep -Milliseconds 250} while($guardClock.Elapsed.TotalSeconds-lt25)
    Check 'orphaned Watch completes naturally after supervisor crash' $finished
} finally {
    if(!$leader.HasExited){$leader.Kill();$null=$leader.WaitForExit(5000)}
    foreach($p in @($bootstrap,$target,$descendantProcess)){if($null-ne$p){if(!$p.HasExited){$p.Kill();$null=$p.WaitForExit(3000)};$p.Dispose()}}
    $leader.Dispose()
}
"Guarded QA caller: $passed assertions passed. Isolated logs: $root"
