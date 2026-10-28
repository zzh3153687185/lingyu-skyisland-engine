[CmdletBinding()]
param(
    [ValidateSet('Preflight','Watch')][string]$Mode='Preflight',
    [string]$GpuId='',
    [string]$ProcessesFile,
    [string]$LogDirectory=(Join-Path (Split-Path -Parent $PSScriptRoot) '.dev-studio/host-safety'),
    [ValidateRange(5,60)][int]$IntervalSeconds=15,
    [ValidateRange(15,3600)][int]$DurationSeconds=900,
    [switch]$AllowEmergencyShutdown,
    [switch]$DryRun
)
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'HostSafety.psm1') -Force
$registered=@()
if($ProcessesFile){
    if((Get-Item -LiteralPath $ProcessesFile).Length -gt 65536){throw 'Process registration file too large.'}
    $registered=@(Get-Content -LiteralPath $ProcessesFile -Raw|ConvertFrom-Json)
    if($registered.Count -gt 8){throw 'Register at most 8 task processes so final stop waits remain bounded.'}
    foreach($entry in $registered){
        if(![IO.Path]::IsPathFullyQualified($entry.ExecutablePath) -or [int]$entry.Pid -le 0){throw 'Register exact absolute executable path, positive PID and StartTimeUtc.'}
        $null=[DateTimeOffset]::Parse($entry.StartTimeUtc)
    }
}
if($Mode -eq 'Watch' -and $registered.Count -eq 0){throw 'Watch requires explicit process registrations; no broad process matching is supported.'}
$runId=[guid]::NewGuid().ToString('N');$log=Join-Path $LogDirectory ($runId+'.jsonl')
function Write-Record($Kind,$Data){@{AtUtc=[DateTimeOffset]::UtcNow;RunId=$runId;Kind=$Kind;Data=$Data}|ConvertTo-Json -Depth 12 -Compress|Add-Content -LiteralPath $log -Encoding utf8}
function Test-RegisteredTargetsExited {
    # Read-only and conservative: a reused PID or unreadable process keeps the guard
    # alive until its deadline. Only absence/actual exit counts as finished here.
    foreach($entry in $registered){
        $process=$null
        try {
            try {$process=[Diagnostics.Process]::GetProcessById([int]$entry.Pid)} catch [ArgumentException] {continue}
            if(!$process.HasExited){return $false}
        } catch {return $false} finally {if($null -ne $process){$process.Dispose()}}
    }
    return $true
}
$state=New-HostSafetyState;$clock=[Diagnostics.Stopwatch]::StartNew();$loadsStopped=$false;$stoppedAt=$null;$stopAttempted=$false;$finalLogError=$null
try {
    New-Item -ItemType Directory -Path $LogDirectory -Force|Out-Null
    Write-Record 'start' @{Mode=$Mode;DurationSeconds=$DurationSeconds;IntervalSeconds=$IntervalSeconds;DryRun=[bool]$DryRun;AllowEmergencyShutdown=[bool]$AllowEmergencyShutdown;Registered=$registered}
    do {
        # Keep observing after a safety-triggered stop: the existing cooling and
        # explicitly authorized escalation window must not be cut short by cleanup.
        if($Mode -eq 'Watch' -and !$stopAttempted -and (Test-RegisteredTargetsExited)){
            Write-Record 'targets-exited' @{ElapsedSeconds=$clock.Elapsed.TotalSeconds}
            break
        }
        $sample=Get-HostSafetySample -ExpectedGpuId $GpuId
        if(!$GpuId -and $sample.Gpu.Id){$GpuId=$sample.Gpu.Id}
        $decision=Get-HostSafetyDecision $sample $state $GpuId -LoadsStopped $loadsStopped -StoppedAtUtc $stoppedAt -AllowEmergencyShutdown ([bool]$AllowEmergencyShutdown)
        Write-Record 'sample' @{Sample=$sample;Decision=$decision}
        if($Mode -eq 'Preflight'){
            @{Log=$log;Sample=$sample;Decision=$decision;Note='Not a declaration of whole-machine safety; CPU/SSD and physical environment are not covered.'}|ConvertTo-Json -Depth 12
            if($decision.Assessment -eq 'unknown'){exit 10}
            if($decision.ThermalHot -or $decision.ResourceLow){exit 20}
            exit 0
        }
        if($decision.StopTask -and !$stopAttempted){
            $stopAttempted=$true;$results=@(foreach($entry in $registered){Stop-HostSafetyProcess $entry -DryRun:$DryRun})
            $loadsStopped=@($results|Where-Object {$_ -notin @('stopped','already-exited')}).Count -eq 0
            if($loadsStopped){$stoppedAt=[DateTimeOffset]::UtcNow}
            Write-Record 'stop-task' @{Results=$results;LoadsStopped=$loadsStopped}
        }
        if($decision.RequestShutdown){
            $plan=Get-HostSafetyShutdownPlan;Write-Record 'shutdown-request' @{Plan=$plan;DryRun=[bool]$DryRun}
            if(!$DryRun){$result=Invoke-HostSafetyProbe $plan.File $plan.Arguments 5;Write-Record 'shutdown-response' $result}
            break
        }
        $remaining=$DurationSeconds-$clock.Elapsed.TotalSeconds
        if($remaining -gt 0){Start-Sleep -Milliseconds ([int](1000*[Math]::Min($IntervalSeconds,$remaining)))}
    } while($clock.Elapsed.TotalSeconds -lt $DurationSeconds)
} catch {
    $failure=$_
    try {Write-Record 'guard-error' @{Message=$failure.Exception.Message;ElapsedSeconds=$clock.Elapsed.TotalSeconds}} catch {}
    throw $failure
} finally {
    if($Mode -eq 'Watch'){
        # Do not leave registered work running after its bounded guard has ended.
        $results=@(foreach($entry in $registered){Stop-HostSafetyProcess $entry -DryRun:$DryRun})
        try {Write-Record 'guard-ended' @{Results=$results;ElapsedSeconds=$clock.Elapsed.TotalSeconds}} catch {
            $finalLogError=$_.Exception.Message
            Write-Warning "Guard final log unavailable; registered-process cleanup was attempted: $finalLogError"
        }
    }
}
if($finalLogError){throw "Guard cleanup was attempted but its final log could not be written: $finalLogError"}
Write-Output "Host guard ended. Log: $log"
