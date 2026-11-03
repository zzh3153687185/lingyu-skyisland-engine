$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'HostSafety.psm1') -Force
$script:passed=0
function Assert-That([string]$Name,[bool]$Condition){if(!$Condition){throw "FAILED: $Name"};$script:passed++;Write-Output "PASS $Name"}
$gpuId='GPU-11111111-2222-3333-4444-555555555555';$now=[DateTimeOffset]::UtcNow
function Gpu([string]$Margin='40 C',[string]$Extra='', [string]$Shutdown='-12 C'){
    $stamp=$now.LocalDateTime.ToString('ddd MMM dd HH:mm:ss yyyy',[Globalization.CultureInfo]::InvariantCulture)
    ConvertFrom-HostSafetyGpuXml "<nvidia_smi_log><timestamp>$stamp</timestamp><gpu><uuid>$gpuId</uuid><temperature><gpu_temp>47 C</gpu_temp><gpu_temp_tlimit>$Margin</gpu_temp_tlimit><gpu_temp_max_tlimit_threshold>$Shutdown</gpu_temp_max_tlimit_threshold><gpu_temp_slow_tlimit_threshold>-2 C</gpu_temp_slow_tlimit_threshold><gpu_temp_max_gpu_tlimit_threshold>0 C</gpu_temp_max_gpu_tlimit_threshold><gpu_target_temperature>87 C</gpu_target_temperature>$Extra</temperature></gpu></nvidia_smi_log>" $gpuId
}
function Sample($Gpu){@{Gpu=$Gpu;System=@{Known=$true;SampledAtUtc=$now;FreeMemoryBytes=3GB;FreeDiskBytes=15GB}}}
$script:probeSequence=0
function Decide($Sample,$State,[bool]$Stopped=$false,[bool]$Allow=$false,[switch]$PreserveTimestamp){
    $script:probeSequence++;$testNow=$now.AddSeconds($script:probeSequence)
    if(!$PreserveTimestamp){$Sample.Gpu.SampledAtUtc=$testNow}
    $Sample.System.SampledAtUtc=$testNow
    Get-HostSafetyDecision $Sample $State $gpuId -Now $testNow -LoadsStopped $Stopped -StoppedAtUtc ($testNow.AddSeconds(-60)) -AllowEmergencyShutdown $Allow
}
$current=Gpu;$state=New-HostSafetyState
Assert-That 'relative mode recognized; absolute47 is not compared with shutdown-12' ($current.Known -and $current.Mode -eq 'relative' -and $current.Current -eq 40 -and $current.Shutdown -eq -12)
1..4|ForEach-Object {$decision=Decide (Sample $current) $state}
Assert-That '47C / relative40 remains no-action' (!$decision.StopTask -and !$decision.RequestShutdown)
Assert-That 'negative relative margin is valid data' ((Gpu '-13 C').Known)
Assert-That 'N/A threshold is unknown' (!(Gpu -Shutdown 'N/A').Known)
Assert-That 'mixed threshold modes are unknown' (!(Gpu -Extra '<gpu_temp_max_threshold>100 C</gpu_temp_max_threshold><gpu_temp_slow_threshold>95 C</gpu_temp_slow_threshold>').Known)
Assert-That 'read/parse failure remains unknown' (!(ConvertFrom-HostSafetyGpuXml 'not xml').Known)
Assert-That 'identity mismatch remains unknown' (!(ConvertFrom-HostSafetyGpuXml '<nvidia_smi_log/>' $gpuId).Known)
$state=New-HostSafetyState;$hot=Sample (Gpu '-13 C')
$d=Decide $hot $state;Assert-That 'one hot sample neither stops nor shuts down' (!$d.StopTask -and !$d.RequestShutdown)
$d=Decide $hot $state;Assert-That 'persistent driver threshold stops only the task first' ($d.StopTask -and !$d.RequestShutdown)
$d=Decide (Sample (Gpu)) $state;Assert-That 'cooling resets consecutive samples' (!$d.StopTask -and $state.Hot -eq 0)
$state=New-HostSafetyState
1..4|ForEach-Object {$d=Decide $hot $state $true $false}
Assert-That 'no per-run shutdown authorization means no shutdown' (!$d.RequestShutdown)
$state=New-HostSafetyState
$d=Decide $hot $state $true $true;$d=Decide $hot $state $true $true
Assert-That 'post-stop critical requires multiple samples' (!$d.RequestShutdown)
$d=Decide $hot $state $true $true;Assert-That 'three persistent critical samples after cooldown can request authorized shutdown' $d.RequestShutdown
$state=New-HostSafetyState
1..5|ForEach-Object {$d=Decide $hot $state $false $true}
Assert-That 'unconfirmed load stop never authorizes shutdown' (!$d.RequestShutdown)
$state=New-HostSafetyState
$hot.Gpu.SampledAtUtc=$now;$hot.System.SampledAtUtc=$now
$d=Get-HostSafetyDecision $hot $state $gpuId -Now $now -LoadsStopped $true -StoppedAtUtc ($now.AddSeconds(-5)) -AllowEmergencyShutdown $true
Assert-That 'cooldown cannot be skipped' ($d.GpuTelemetryFresh -and !$d.RequestShutdown -and $state.CriticalAfterStop -eq 0)
$stale=Gpu '-13 C';$stale.SampledAtUtc=$now.AddSeconds(-50);$state=New-HostSafetyState
1..5|ForEach-Object {$d=Decide (Sample $stale) $state $true $true -PreserveTimestamp}
Assert-That 'stale temperature cannot trigger thermal actions' (!$d.StopTask -and !$d.RequestShutdown -and $d.Assessment -eq 'unknown')
$wrong=Gpu '-13 C';$wrong.Id='GPU-99999999-2222-3333-4444-555555555555';$state=New-HostSafetyState
1..5|ForEach-Object {$d=Decide (Sample $wrong) $state $true $true}
Assert-That 'changed GPU identity cannot trigger actions' (!$d.StopTask -and !$d.RequestShutdown)
$low=Sample (Gpu);$low.System.FreeMemoryBytes=100MB;$state=New-HostSafetyState
1..5|ForEach-Object {$d=Decide $low $state $true $true}
Assert-That 'resource shortage stops task without shutdown' ($d.StopTask -and !$d.RequestShutdown)
$stamp=$now.LocalDateTime.ToString('ddd MMM dd HH:mm:ss yyyy',[Globalization.CultureInfo]::InvariantCulture)
$legacy=ConvertFrom-HostSafetyGpuXml "<nvidia_smi_log><timestamp>$stamp</timestamp><gpu><uuid>$gpuId</uuid><temperature><gpu_temp>100 C</gpu_temp><gpu_temp_max_threshold>100 C</gpu_temp_max_threshold><gpu_temp_slow_threshold>95 C</gpu_temp_slow_threshold></temperature></gpu></nvidia_smi_log>" $gpuId
Assert-That 'legacy absolute shutdown threshold recognized' ($legacy.Known -and $legacy.Mode -eq 'absolute')
$state=New-HostSafetyState;1..3|ForEach-Object {$d=Decide (Sample $legacy) $state $true $true}
Assert-That 'legacy exact shutdown boundary is inclusive' $d.RequestShutdown
$state=New-HostSafetyState;$d=Decide $hot $state $true $true;$d=Decide $hot $state $true $true
$d=Decide (Sample (Gpu -Shutdown 'N/A')) $state $true $true
Assert-That 'missing sample breaks shutdown streak' (!$d.RequestShutdown -and $state.CriticalAfterStop -eq 0)
$same=Sample (Gpu '-13 C');$same.Gpu.SampledAtUtc=$now;$state=New-HostSafetyState
$d=Get-HostSafetyDecision $same $state $gpuId -Now $now -LoadsStopped $true -StoppedAtUtc ($now.AddSeconds(-60)) -AllowEmergencyShutdown $true
$d=Get-HostSafetyDecision $same $state $gpuId -Now ($now.AddSeconds(1)) -LoadsStopped $true -StoppedAtUtc ($now.AddSeconds(-60)) -AllowEmergencyShutdown $true
Assert-That 'replaying the same GPU timestamp cannot count as sustained heat' (!$d.RequestShutdown -and !$d.GpuTelemetryFresh -and $state.CriticalAfterStop -eq 0)
$registered=@{Pid=123;ExecutablePath='C:\Task\Game.exe';StartTimeUtc=$now.ToString('o')}
$actual=@{Pid=123;ExecutablePath='C:\Task\Game.exe';StartTimeUtc=$now.ToString('o')}
Assert-That 'exact registered process identity matches' (Test-HostSafetyProcessIdentity $registered $actual)
$roundTrip=$registered|ConvertTo-Json|ConvertFrom-Json
Assert-That 'JSON timestamp conversion preserves exact registered StartTime precision' (Test-HostSafetyProcessIdentity $roundTrip $actual)
$actual.StartTimeUtc=$now.AddSeconds(1).ToString('o');Assert-That 'PID reuse is not owned' (!(Test-HostSafetyProcessIdentity $registered $actual))
$actual.StartTimeUtc=$registered.StartTimeUtc;$actual.ExecutablePath='C:\Other\Game.exe';Assert-That 'same name different executable is not owned' (!(Test-HostSafetyProcessIdentity $registered $actual))
$plan=Get-HostSafetyShutdownPlan
Assert-That 'shutdown request is exactly /s /t 0 and never /f' (($plan.Arguments -join ' ') -ceq '/s /t 0')
# Bounded probe test only starts a harmless child that sleeps; it never registers or stops a user process.
$probe=Invoke-HostSafetyProbe (Join-Path $PSHOME 'pwsh.exe') @('-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 5') 1
Assert-That 'hung probe is bounded and reported unknown' (!$probe.Known -and $probe.Error -eq 'probe timeout')
Write-Output "HostSafety: $script:passed assertions passed. All decisions mocked; no task processes stopped and no shutdown requested."
