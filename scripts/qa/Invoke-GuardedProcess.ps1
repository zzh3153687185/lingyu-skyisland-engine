#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][string]$WorkingDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string[]]$ProcessArguments=@(),
    [ValidateRange(15, 3600)][int]$DurationSeconds=300,
    [ValidateRange(5, 60)][int]$IntervalSeconds=15,
    [switch]$AllowEmergencyShutdown
)
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
if($AllowEmergencyShutdown){throw 'Automatic shutdown is unavailable in this job runner: Watch cannot independently verify that all job members have stopped.'}
foreach($path in @($Executable,$WorkingDirectory,$OutputDirectory)){
    if(![IO.Path]::IsPathFullyQualified($path)){throw 'All paths must be absolute.'}
}
if(!(Test-Path -LiteralPath $Executable -PathType Leaf)){throw 'Executable not found.'}
if(!(Test-Path -LiteralPath $WorkingDirectory -PathType Container)){throw 'Working directory not found.'}
if(!(Test-Path -LiteralPath $OutputDirectory -PathType Container) -or @(Get-ChildItem -LiteralPath $OutputDirectory -Force).Count){throw 'Output directory must exist and be empty.'}
$scripts=Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $PSScriptRoot 'HostSafetyCoordinator.psm1') -Force
if(!('AuraEngine.QaSafety.GuardedJob' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot 'GuardedJob.cs')}
function Read-BoundedWatchJournal([string]$Path) {
    # Snapshot at most limit+1 bytes, even if another process keeps appending.
    # A partial append is retried by the caller, never taken as an all-clear.
    $limit=262144
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
    try {
        if($stream.Length-gt$limit){throw 'Watch log exceeded its capture limit.'}
        $buffer=[byte[]]::new($limit+1);$used=0
        while($used-lt$buffer.Length){$count=$stream.Read($buffer,$used,$buffer.Length-$used);if(!$count){break};$used+=$count}
        if($used-gt$limit){throw 'Watch log exceeded its capture limit.'}
        $utf8=[Text.UTF8Encoding]::new($false,$true)
        $content=$utf8.GetString($buffer,0,$used).TrimStart([char]0xFEFF)
        return @($content -split "`r?`n"|Where-Object {$_}|ForEach-Object {ConvertFrom-Json -InputObject $_ -AsHashtable})
    } finally {$stream.Dispose()}
}
function Get-WatchDecision($Record) {
    if($Record -isnot [Collections.IDictionary] -or !$Record.Contains('Data') -or $Record.Data -isnot [Collections.IDictionary] -or !$Record.Data.Contains('Decision')){throw 'Watch sample lacks a decision object.'}
    $decision=$Record.Data.Decision
    if($decision -isnot [Collections.IDictionary] -or $decision.StopTask-isnot[bool] -or $decision.ThermalHot-isnot[bool] -or $decision.ResourceLow-isnot[bool] -or $decision.RequestShutdown-isnot[bool]){throw 'Watch sample has an invalid decision.'}
    return $decision
}
function Assert-WatchRecordSet([object[]]$Records,[string]$ExpectedRunId,[switch]$Final) {
    if(!$Records.Count){throw 'Watch log is empty.'}
    $first=$Records[0]
    if($first -isnot [Collections.IDictionary] -or !$first.Contains('Kind') -or $first.Kind -cne 'start' -or !$first.Contains('RunId') -or [string]$first.RunId -notmatch '^[a-f0-9]{32}$'){throw 'Watch start record is invalid.'}
    $runId=[string]$first.RunId
    if($ExpectedRunId -and $runId -cne $ExpectedRunId){throw 'Watch run identity changed.'}
    foreach($record in $Records){
        if($record -isnot [Collections.IDictionary] -or !$record.Contains('Kind') -or ![string]$record.Kind -or !$record.Contains('RunId') -or [string]$record.RunId -cne $runId){throw 'Watch record identity is invalid.'}
    }
    if($Final -and $Records[-1].Kind -cne 'guard-ended'){throw 'Watch final record is missing.'}
    return $runId
}
$shell=Join-Path $PSHOME 'pwsh.exe';$guardScript=Join-Path $scripts 'Invoke-HostSafety.ps1'
$bootstrap=Join-Path $PSScriptRoot 'Invoke-JobBootstrap.ps1'
$child=$null;$watch=$null;$job=$null;$started=$false;$jobAssigned=$false;$jobClosed=$false;$released=$false;$jobTerminated=$false;$jobActiveBefore=$null;$jobActive=$null;$watchStarted=$false;$forced=$false;$exitCode=$null;$errorText=$null;$observation=$null
$watchLog=$null;$watchRunId='';$watchUnreliable=$false;$watchStoppedForFailure=$false;$watchJournalComplete=$false
$out=$null;$err=$null;$clock=[Diagnostics.Stopwatch]::StartNew()
try {
    # Bootstrap waits on a private stdin challenge and cannot spawn the actual
    # workload until its own job membership and the watch startup are verified.
    $challenge=[guid]::NewGuid().ToString('N')
    $specPath=Join-Path $OutputDirectory 'launch.json'
    @{Executable=$Executable;WorkingDirectory=$WorkingDirectory;OutputDirectory=$OutputDirectory;Arguments=@($ProcessArguments);Challenge=$challenge}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $specPath -Encoding utf8
    $job=[AuraEngine.QaSafety.GuardedJob]::new()
    $start=[Diagnostics.ProcessStartInfo]::new($shell)
    $start.WorkingDirectory=$WorkingDirectory;$start.UseShellExecute=$false;$start.CreateNoWindow=$true
    $start.RedirectStandardInput=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    foreach($key in @($start.Environment.Keys|Where-Object {$_ -like 'AURA_*'})){$null=$start.Environment.Remove($key)}
    foreach($argument in @('-NoProfile','-NonInteractive','-File',$bootstrap,'-LaunchSpec',$specPath)){$start.ArgumentList.Add($argument)}
    $child=[Diagnostics.Process]::new();$child.StartInfo=$start
    if(!$child.Start()){throw 'Unable to start owned process.'};$started=$true;$null=$child.Handle
    $job.AssignAndVerify($child.Handle);$jobAssigned=$true
    $out=[AuraEngine.QaSafety.BoundedTextCapture]::new($child.StandardOutput,131072)
    $err=[AuraEngine.QaSafety.BoundedTextCapture]::new($child.StandardError,131072)
    $module=$null;$moduleClock=[Diagnostics.Stopwatch]::StartNew()
    do {
        $child.Refresh();$module=$child.MainModule
        if($null-ne$module -and $module.FileName){break}
        Start-Sleep -Milliseconds 25
    } while($moduleClock.Elapsed.TotalSeconds-lt3 -and !$child.HasExited)
    if($null-eq$module -or !$module.FileName){throw 'Owned process identity is unavailable.'}
    $registration=@{Pid=$child.Id;ExecutablePath=$module.FileName;StartTimeUtc=$child.StartTime.ToUniversalTime().ToString('o')}
    $registrationPath=Join-Path $OutputDirectory 'registered.json'
    ConvertTo-Json -InputObject @($registration) -Depth 5 | Set-Content -LiteralPath $registrationPath -Encoding utf8
    $guardStart=[Diagnostics.ProcessStartInfo]::new($shell)
    $guardStart.UseShellExecute=$false;$guardStart.CreateNoWindow=$true
    $guardStart.RedirectStandardOutput=$true;$guardStart.RedirectStandardError=$true
    $guardArguments=@('-NoProfile','-NonInteractive','-File',$guardScript,'-Mode','Watch','-ProcessesFile',$registrationPath,'-LogDirectory',(Join-Path $OutputDirectory 'watch'),'-DurationSeconds',[string]$DurationSeconds,'-IntervalSeconds',[string]$IntervalSeconds)
    foreach($argument in $guardArguments){$guardStart.ArgumentList.Add($argument)}
    $watch=[Diagnostics.Process]::new();$watch.StartInfo=$guardStart
    if(!$watch.Start()){throw 'Unable to start watch.'};$watchStarted=$true;$null=$watch.Handle
    $guardOut=[AuraEngine.QaSafety.BoundedTextCapture]::new($watch.StandardOutput,131072)
    $guardErr=[AuraEngine.QaSafety.BoundedTextCapture]::new($watch.StandardError,131072)
    $watchReady=$false;$readyClock=[Diagnostics.Stopwatch]::StartNew()
    do {
        if($watch.HasExited){throw 'Watch exited before workload release.'}
        if($guardOut.Overflow -or $guardErr.Overflow){$watchUnreliable=$true;throw 'Watch output exceeded its limit; workload remains blocked.'}
        if($guardOut.Completion.IsFaulted -or $guardErr.Completion.IsFaulted){$watchUnreliable=$true;throw 'Watch output capture failed; workload remains blocked.'}
        $logs=@(Get-ChildItem -LiteralPath (Join-Path $OutputDirectory 'watch') -Filter '*.jsonl' -File -ErrorAction SilentlyContinue)
        $sample=$null;$unsafeRecord=$false
        if($logs.Count-eq1){
            $watchLog=$logs[0].FullName
            try {
                $records=@(Read-BoundedWatchJournal $watchLog)
                $watchRunId=Assert-WatchRecordSet $records $watchRunId
                $unsafeRecord=@($records|Where-Object {$_.Kind -in @('stop-task','guard-error','guard-ended','targets-exited','shutdown-request')}).Count-gt0
                $samples=@($records|Where-Object {$_.Kind-ceq'sample'})
                if($samples.Count){$sample=$samples[-1]}
            } catch {if($_.Exception.Message-match'Watch log exceeded'){$watchUnreliable=$true};$sample=$null}
        }
        if($watchUnreliable){throw 'Watch log exceeded its capture limit; workload remains blocked.'}
        if($unsafeRecord){throw 'Watch already reported stop, termination or shutdown; workload remains blocked.'}
        if($null-ne$sample){
            try {$decision=Get-WatchDecision $sample} catch {$watchUnreliable=$true;throw 'Watch sample lacks an explicit safety decision; workload remains blocked.'}
            if($decision.StopTask -or $decision.ThermalHot -or $decision.ResourceLow -or $decision.RequestShutdown){throw 'Watch sample requested stopping or indicated heat/low resources; workload remains blocked.'}
            try {$sampleAt=[DateTimeOffset]$sample.AtUtc} catch {$watchUnreliable=$true;throw 'Watch sample timestamp is invalid; workload remains blocked.'}
            $sampleAge=([DateTimeOffset]::UtcNow-$sampleAt).TotalSeconds
            if($sampleAge-lt -5 -or $sampleAge-gt10){$watchUnreliable=$true;throw 'Watch sample is not fresh; workload remains blocked.'}
            $watchReady=$true;break
        }
        Start-Sleep -Milliseconds 100
    } while($readyClock.Elapsed.TotalSeconds-lt10)
    if(!$watchReady){$watchUnreliable=$true;throw 'Watch sample could not be verified; workload remains blocked.'}
    # This check narrows but cannot make the file read and stdin release atomic.
    if($watch.HasExited){throw 'Watch exited before workload release.'}
    $child.StandardInput.WriteLine($challenge);$child.StandardInput.Close();$released=$true
    $unreadableSince=$null;$lastSampleTime=[string]$sample.AtUtc;$lastSampleAt=[DateTimeOffset]$sample.AtUtc;$sampleClock=[Diagnostics.Stopwatch]::StartNew()
    $lastLogLength=-1;$lastLogWrite=[DateTime]::MinValue;$lastJournal=$null
    while(!$child.WaitForExit(500)){
        if($watch.HasExited){throw 'Watch exited while the registered process was still running.'}
        if($guardOut.Overflow -or $guardErr.Overflow){$watchUnreliable=$true;throw 'Watch output exceeded its limit; stopping owned job.'}
        if($guardOut.Completion.IsFaulted -or $guardErr.Completion.IsFaulted){$watchUnreliable=$true;throw 'Watch output capture failed; stopping owned job.'}
        if($out.Overflow -or $err.Overflow){throw 'A captured workload output stream exceeded its limit; stopping owned job.'}
        if($out.Completion.IsFaulted -or $err.Completion.IsFaulted){throw 'A captured workload output stream failed; stopping owned job.'}
        # Stop the owned job even if Watch could not terminate its bootstrap.
        # A briefly incomplete line can race an append; persistent unreadable or
        # missing logs are not treated as an all-clear.
        $journal=$null
        try {
            $file=Get-Item -LiteralPath $watchLog
            if($file.Length-gt262144){throw 'Watch log exceeded its capture limit.'}
            if($file.Length-ne$lastLogLength -or $file.LastWriteTimeUtc-ne$lastLogWrite -or $null-eq$lastJournal){
                $journal=@(Read-BoundedWatchJournal $watchLog)
                $null=Assert-WatchRecordSet $journal $watchRunId
                $lastJournal=$journal;$lastLogLength=$file.Length;$lastLogWrite=$file.LastWriteTimeUtc
            } else {$journal=$lastJournal}
            if(!$journal.Count -or @($journal|Where-Object {$_.Kind-ceq'sample'}).Count-eq0){throw 'Missing Watch sample'}
            $unreadableSince=$null
        } catch {
            $journal=$null
            if($null-eq$unreadableSince){$unreadableSince=[Diagnostics.Stopwatch]::StartNew()}
            if($unreadableSince.Elapsed.TotalSeconds-ge3){$watchUnreliable=$true;throw 'Watch log could not be verified while workload was running.'}
        }
        if($null-ne$journal){
            if(@($journal|Where-Object {$_.Kind-in@('stop-task','guard-error','guard-ended','targets-exited','shutdown-request')}).Count){throw 'Watch reported stop, termination or shutdown; stopping owned job.'}
            $lastSample=@($journal|Where-Object {$_.Kind-ceq'sample'})[-1]
            try {$currentDecision=Get-WatchDecision $lastSample} catch {$watchUnreliable=$true;throw 'Watch decision became unverifiable; stopping owned job.'}
            # ThermalHot/ResourceLow can be an early observation before the
            # Watch's configured consecutive-sample stop policy is satisfied.
            # Acting here would make Watch see the bootstrap exit before it
            # enters its cooling observation. Follow the explicit stop decision.
            if($currentDecision.StopTask -or $currentDecision.RequestShutdown){throw 'Watch requested stopping; stopping owned job.'}
            if(!$lastSample.Contains('AtUtc') -or ![string]$lastSample.AtUtc){$watchUnreliable=$true;throw 'Watch sample timestamp missing; stopping owned job.'}
            try {$runtimeSampleAt=[DateTimeOffset]$lastSample.AtUtc} catch {$watchUnreliable=$true;throw 'Watch sample timestamp invalid; stopping owned job.'}
            $runtimeAge=([DateTimeOffset]::UtcNow-$runtimeSampleAt).TotalSeconds
            if($runtimeAge-lt -5 -or $runtimeAge-gt($IntervalSeconds+20)){$watchUnreliable=$true;throw 'Watch sample timestamp outside its permitted age; stopping owned job.'}
            if([string]$lastSample.AtUtc-cne$lastSampleTime){
                if($runtimeSampleAt-le$lastSampleAt){$watchUnreliable=$true;throw 'Watch sample timestamp did not increase; stopping owned job.'}
                $lastSampleTime=[string]$lastSample.AtUtc;$lastSampleAt=$runtimeSampleAt;$sampleClock.Restart()
            }
        }
        if($sampleClock.Elapsed.TotalSeconds-gt($IntervalSeconds+20)){$watchUnreliable=$true;throw 'Watch stopped providing samples; stopping owned job.'}
        if($clock.Elapsed.TotalSeconds -gt ($DurationSeconds+30)){throw 'Owned process exceeded supervisor deadline.'}
    }
    $exitCode=$child.ExitCode
    if($exitCode-ne0){throw "Owned process exited with code $exitCode."}
} catch {$errorText=$_.Exception.Message} finally {
    # The job has only the held bootstrap and its normal CreateProcess descendants.
    # Terminate before waiting on redirected streams, which a grandchild may hold.
    if($jobAssigned){
        try {
            $jobActive=$job.ActiveProcesses();$jobActiveBefore=$jobActive
            if($jobActive-gt0){
                $forced=($started -and !$child.HasExited);$job.Terminate();$jobTerminated=$true
                if(!$forced -and $null-eq$errorText){$errorText='Workload left owned job members running after bootstrap exit; they were stopped.'}
            }
            $drain=[Diagnostics.Stopwatch]::StartNew()
            do {$jobActive=$job.ActiveProcesses();if($jobActive-eq0){break};Start-Sleep -Milliseconds 100} while($drain.Elapsed.TotalSeconds-lt10)
            if($jobActive-ne0){$errorText='Owned job still has active processes; '+$errorText}
        } catch {$errorText='Owned job cleanup failed or could not be verified: '+$_.Exception.Message+'; '+$errorText}
    } elseif($started){try{if(!$child.HasExited){$forced=$true;$child.Kill();$null=$child.WaitForExit(5000)}}catch{$errorText='Unassigned bootstrap cleanup failed: '+$_.Exception.Message+'; '+$errorText}}
    # Close the kill-on-close handle before any potentially long stream or
    # Watch wait, including when termination/query failed or timed out.
    if($null-ne$job){try{$job.Dispose();$jobClosed=$true;$job=$null}catch{$errorText='Could not close owned job: '+$_.Exception.Message+'; '+$errorText}}
    if($started -and !$child.HasExited){
        if(!$child.WaitForExit(5000)){
            $errorText='Owned bootstrap remained alive after job close; '+$errorText
            try{$forced=$true;$child.Kill();$null=$child.WaitForExit(3000)}catch{$errorText='Bootstrap cleanup failed: '+$_.Exception.Message+'; '+$errorText}
        }
    }
    if($started -and $child.HasExited){$exitCode=$child.ExitCode}
    try {
        if($null-ne$out -and [Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($out.Completion,$err.Completion)).Wait(5000)){
            [IO.File]::WriteAllText((Join-Path $OutputDirectory 'process.stdout.log'),$out.GetCompletedText())
            [IO.File]::WriteAllText((Join-Path $OutputDirectory 'process.stderr.log'),$err.GetCompletedText())
            if($out.Overflow -or $err.Overflow){$errorText='Owned process output exceeded capture limit; '+$errorText}
        } else {if($started){$errorText='Owned process output did not close; '+$errorText}}
    } catch {$errorText='Owned process output capture failed: '+$_.Exception.Message+'; '+$errorText}
    if($watchStarted){
        # While waiting, continue enforcing output/log bounds. An unreliable
        # Watch is stopped only if the private Job was verified empty first.
        # If Job cleanup could not be verified, never claim safe termination.
        $waitClock=[Diagnostics.Stopwatch]::StartNew();$waitLimit=[Math]::Min(3660,$DurationSeconds+60)
        $coolLength=-1;$coolWrite=[DateTime]::MinValue;$coolUnreadable=$null
        while(!$watch.HasExited -and !$watchUnreliable -and $waitClock.Elapsed.TotalSeconds-lt$waitLimit){
            if($guardOut.Overflow -or $guardErr.Overflow -or $guardOut.Completion.IsFaulted -or $guardErr.Completion.IsFaulted){$watchUnreliable=$true;break}
            if($null-ne$watchLog){
                try {
                    $coolFile=Get-Item -LiteralPath $watchLog
                    if($coolFile.Length-gt262144){$watchUnreliable=$true;break}
                    if($coolFile.Length-ne$coolLength -or $coolFile.LastWriteTimeUtc-ne$coolWrite -or $null-ne$coolUnreadable){
                        $coolRecords=@(Read-BoundedWatchJournal $watchLog)
                        $null=Assert-WatchRecordSet $coolRecords $watchRunId
                        $coolLength=$coolFile.Length;$coolWrite=$coolFile.LastWriteTimeUtc;$coolUnreadable=$null
                    }
                } catch {
                    if($null-eq$coolUnreadable){$coolUnreadable=[Diagnostics.Stopwatch]::StartNew()}
                    if($coolUnreadable.Elapsed.TotalSeconds-ge3){$watchUnreliable=$true;break}
                }
            }
            $null=$watch.WaitForExit(500)
        }
        if($watch.HasExited -and !$watchUnreliable -and $null-ne$watchLog){
            try {
                $finalRecords=@(Read-BoundedWatchJournal $watchLog)
                $null=Assert-WatchRecordSet $finalRecords $watchRunId -Final
                $watchJournalComplete=$true
            } catch {$watchUnreliable=$true}
        }
        if($watchUnreliable){$errorText='Watch observation could not be verified; '+$errorText}
        if($watchUnreliable -and !$watch.HasExited -and $jobAssigned -and $jobClosed -and $null-ne$jobActive -and $jobActive-eq0){
            try {
                $watch.Kill();$watchStoppedForFailure=$watch.WaitForExit(5000)
                if(!$watchStoppedForFailure){$errorText='Unreliable Watch did not stop after verified empty job; '+$errorText}
            } catch {$errorText='Unreliable Watch could not be stopped: '+$_.Exception.Message+'; '+$errorText}
        }
        if($watchStoppedForFailure){
            $observation=[pscustomobject]@{State='TerminatedUnreliable';ProcessId=$watch.Id;Seconds=$waitClock.Elapsed.TotalSeconds;ExitCode=$watch.ExitCode}
            $errorText='Unreliable Watch was stopped after verifying the owned job empty; cooling observation incomplete; '+$errorText
        } elseif($watch.HasExited){
            $observation=[pscustomobject]@{State='Exited';ProcessId=$watch.Id;Seconds=$waitClock.Elapsed.TotalSeconds;ExitCode=$watch.ExitCode}
        } else {
            $observation=[pscustomobject]@{State='ObservationPending';ProcessId=$watch.Id;Seconds=$waitClock.Elapsed.TotalSeconds;ExitCode=$null}
        }
        if($observation.State-in@('Exited','TerminatedUnreliable')){
            try {
                if([Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($guardOut.Completion,$guardErr.Completion)).Wait(5000)){
                    [IO.File]::WriteAllText((Join-Path $OutputDirectory 'watch.stdout.log'),$guardOut.GetCompletedText())
                    [IO.File]::WriteAllText((Join-Path $OutputDirectory 'watch.stderr.log'),$guardErr.GetCompletedText())
                    if($guardOut.Overflow -or $guardErr.Overflow){$errorText='Watch output exceeded capture limit; '+$errorText}
                } else {$errorText='Watch output did not close; '+$errorText}
            } catch {$errorText='Watch output capture failed: '+$_.Exception.Message+'; '+$errorText}
            if($observation.ExitCode-ne0){$errorText='Watch exited unsuccessfully; '+$errorText}
        } else {$errorText='Safety observation still pending; do not start new load; '+$errorText}
    }
    $targetPath=Join-Path $OutputDirectory 'target.json';$targetIdentity=$null
    if(Test-Path -LiteralPath $targetPath){
        try {
            $identityStream=[IO.File]::Open($targetPath,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
            try {
                $identityBytes=[byte[]]::new(16385);$identityUsed=0
                while($identityUsed-lt$identityBytes.Length){$n=$identityStream.Read($identityBytes,$identityUsed,$identityBytes.Length-$identityUsed);if(!$n){break};$identityUsed+=$n}
                if($identityUsed-gt16384){throw 'Target identity exceeds its size limit.'}
                $identityText=([Text.UTF8Encoding]::new($false,$true)).GetString($identityBytes,0,$identityUsed).TrimStart([char]0xFEFF)
            } finally {$identityStream.Dispose()}
            $parsedTarget=$identityText|ConvertFrom-Json
            if($null-eq$parsedTarget -or $null-eq$parsedTarget.PSObject.Properties['Pid'] -or ($parsedTarget.Pid -isnot [long] -and $parsedTarget.Pid -isnot [int]) -or $parsedTarget.Pid-le0){throw 'Missing target process identity.'}
            $targetIdentity=$parsedTarget
        } catch {$errorText='Target identity could not be parsed; '+$errorText}
    }
    try {
        @{AtUtc=[DateTimeOffset]::UtcNow;Executable=$Executable;WorkingDirectory=$WorkingDirectory;Arguments=$ProcessArguments;GuardScript=$guardScript;GuardDurationSeconds=$DurationSeconds;GuardIntervalSeconds=$IntervalSeconds;AllowEmergencyShutdown=[bool]$AllowEmergencyShutdown;ChildStarted=$started;WorkloadReleased=$released;TargetIdentity=$targetIdentity;JobAssigned=$jobAssigned;JobClosedBeforeWatchWait=$jobClosed;JobTerminated=$jobTerminated;JobActiveProcessesBeforeCleanup=$jobActiveBefore;JobActiveProcessesAtCleanup=$jobActive;ChildExitCode=$exitCode;ForcedBySupervisor=$forced;ElapsedSeconds=$clock.Elapsed.TotalSeconds;Observation=$observation;WatchJournalComplete=$watchJournalComplete;Error=$errorText}|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $OutputDirectory 'result.json') -Encoding utf8
    } finally {
        if($null-ne$watch){$watch.Dispose()};if($null-ne$child){$child.Dispose()}
    }
}
Get-Content -LiteralPath (Join-Path $OutputDirectory 'result.json')
if($errorText){exit 1}
