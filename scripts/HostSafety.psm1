Set-StrictMode -Version Latest

function Invoke-HostSafetyProbe {
    param([string]$File,[string[]]$Arguments,[int]$TimeoutSeconds=5)
    $process=[Diagnostics.Process]::new()
    try {
        $start=[Diagnostics.ProcessStartInfo]::new($File)
        $start.UseShellExecute=$false; $start.CreateNoWindow=$true
        $start.RedirectStandardOutput=$true; $start.RedirectStandardError=$true
        foreach($argument in $Arguments){$start.ArgumentList.Add($argument)}
        $process.StartInfo=$start
        if(!$process.Start()){throw 'probe did not start'}
        $stdout=$process.StandardOutput.ReadToEndAsync(); $stderr=$process.StandardError.ReadToEndAsync()
        if(!$process.WaitForExit($TimeoutSeconds*1000)){
            # This handle belongs only to the probe we just started, never a game/user process.
            $process.Kill(); $process.WaitForExit(1000)|Out-Null
            return @{Known=$false;Output='';Error='probe timeout'}
        }
        if(![Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($stdout,$stderr)).Wait(1000)){return @{Known=$false;Output='';Error='probe output timeout'}}
        if($process.ExitCode -ne 0){return @{Known=$false;Output='';Error=$stderr.GetAwaiter().GetResult()}}
        return @{Known=$true;Output=$stdout.GetAwaiter().GetResult();Error=$null}
    } catch {return @{Known=$false;Output='';Error=$_.Exception.Message}}
    finally {$process.Dispose()}
}

function ConvertFrom-HostSafetyGpuXml {
    param([string]$Xml,[string]$ExpectedGpuId='')
    $result=@{Known=$false;Id=$null;Mode='unknown';Current=$null;AbsoluteC=$null;Stop=$null;Shutdown=$null;SampledAtUtc=$null;Reason='invalid XML or unsupported temperature format'}
    try {
        $settings=[Xml.XmlReaderSettings]::new(); $settings.DtdProcessing=[Xml.DtdProcessing]::Ignore; $settings.XmlResolver=$null
        $reader=[Xml.XmlReader]::Create([IO.StringReader]::new($Xml),$settings)
        try {$doc=[Xml.XmlDocument]::new();$doc.XmlResolver=$null;$doc.Load($reader)} finally {$reader.Dispose()}
        $gpus=@($doc.SelectNodes('/nvidia_smi_log/gpu'))
        if($ExpectedGpuId){$gpus=@($gpus|Where-Object {$_.SelectSingleNode('uuid').InnerText -ceq $ExpectedGpuId})}
        if($gpus.Count -ne 1){$result.Reason='missing, ambiguous or mismatched GPU identity';return $result}
        $gpu=$gpus[0]; $result.Id=$gpu.SelectSingleNode('uuid').InnerText
        if($result.Id -notmatch '^GPU-[a-fA-F0-9-]{16,}$'){return $result}
        $timestamp=$doc.SelectSingleNode('/nvidia_smi_log/timestamp').InnerText
        $date=[datetime]::MinValue
        if(![datetime]::TryParseExact($timestamp,[string[]]@('ddd MMM dd HH:mm:ss yyyy','ddd MMM d HH:mm:ss yyyy'),[Globalization.CultureInfo]::InvariantCulture,
            ([Globalization.DateTimeStyles]::AssumeLocal -bor [Globalization.DateTimeStyles]::AllowWhiteSpaces),[ref]$date)){return $result}
        $result.SampledAtUtc=[DateTimeOffset]$date.ToUniversalTime()
        function Read-Temperature([string]$Name){
            $node=$gpu.SelectSingleNode('temperature/'+$Name)
            if($null -eq $node -or $node.InnerText -notmatch '^\s*(-?\d+(?:\.\d+)?)\s*C\s*$'){return $null}
            return [double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture)
        }
        $absolute=Read-Temperature 'gpu_temp';$result.AbsoluteC=$absolute
        $margin=Read-Temperature 'gpu_temp_tlimit'
        $relativeShutdown=Read-Temperature 'gpu_temp_max_tlimit_threshold'
        $relativeSlow=Read-Temperature 'gpu_temp_slow_tlimit_threshold'
        $relativeOperating=Read-Temperature 'gpu_temp_max_gpu_tlimit_threshold'
        $legacyShutdown=Read-Temperature 'gpu_temp_max_threshold'
        $legacySlow=Read-Temperature 'gpu_temp_slow_threshold'
        $relativePresent=@($margin,$relativeShutdown,$relativeSlow,$relativeOperating|Where-Object {$null -ne $_}).Count -gt 0
        $legacyPresent=@($legacyShutdown,$legacySlow|Where-Object {$null -ne $_}).Count -gt 0
        if($relativePresent -and $legacyPresent){$result.Reason='mixed absolute and relative threshold modes';return $result}
        if($relativePresent){
            if($null -eq $margin -or $null -eq $relativeShutdown -or $null -eq $relativeSlow){return $result}
            if($margin -lt -100 -or $margin -gt 200 -or $relativeShutdown -lt -100 -or $relativeShutdown -ge 0 -or
                $relativeSlow -le $relativeShutdown -or $relativeSlow -gt 0){return $result}
            $stop=$relativeSlow
            if($null -ne $relativeOperating){
                if($relativeOperating -lt $relativeSlow -or $relativeOperating -gt 0){return $result}
                $stop=$relativeOperating
            }
            $result.Mode='relative';$result.Current=$margin;$result.Stop=$stop;$result.Shutdown=$relativeShutdown
        } elseif($legacyPresent){
            if($null -eq $absolute -or $null -eq $legacyShutdown -or $null -eq $legacySlow -or
                $absolute -lt 0 -or $absolute -gt 150 -or $legacySlow -lt 40 -or
                $legacyShutdown -le $legacySlow -or $legacyShutdown -gt 150){return $result}
            $result.Mode='absolute';$result.Current=$absolute;$result.Stop=$legacySlow;$result.Shutdown=$legacyShutdown
        } else {return $result}
        $result.Known=$true;$result.Reason=$null
    } catch {$result.Reason=$_.Exception.Message}
    return $result
}

function Get-HostSafetySample {
    param([string]$ExpectedGpuId='', [int]$ProbeTimeoutSeconds=5)
    $gpu=ConvertFrom-HostSafetyGpuXml '' $ExpectedGpuId
    $command=Get-Command nvidia-smi.exe -ErrorAction SilentlyContinue
    if($command){
        $probe=Invoke-HostSafetyProbe $command.Source @('-q','-x') $ProbeTimeoutSeconds
        if($probe.Known){$gpu=ConvertFrom-HostSafetyGpuXml $probe.Output $ExpectedGpuId}else{$gpu.Reason=$probe.Error}
    } else {$gpu.Reason='nvidia-smi not found'}
    $system=@{Known=$false;SampledAtUtc=$null;FreeMemoryBytes=$null;FreeDiskBytes=$null;AcOnline=$null;BatteryPercent=$null;Reason='system probe unavailable'}
    # A child process bounds CIM even when a provider ignores OperationTimeoutSec.
    $script=@'
$ErrorActionPreference='Stop'
$r=@{Known=$true;SampledAtUtc=[DateTimeOffset]::UtcNow;FreeMemoryBytes=$null;FreeDiskBytes=$null;AcOnline=$null;BatteryPercent=$null;Reason=$null}
try {$r.FreeMemoryBytes=[long](Get-CimInstance Win32_OperatingSystem -OperationTimeoutSec 2).FreePhysicalMemory*1KB} catch {$r.Known=$false;$r.Reason=$_.Exception.Message}
try {$r.FreeDiskBytes=[long](Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='C:'" -OperationTimeoutSec 2).FreeSpace} catch {$r.Known=$false;$r.Reason=$_.Exception.Message}
try {$r.AcOnline=[bool](@(Get-CimInstance -Namespace root/wmi -ClassName BatteryStatus -OperationTimeoutSec 2)[0].PowerOnline)} catch {}
try {$r.BatteryPercent=(Get-CimInstance Win32_Battery -OperationTimeoutSec 2|Select-Object -First 1).EstimatedChargeRemaining} catch {}
$r|ConvertTo-Json -Compress
'@
    $shell=Join-Path $PSHOME 'pwsh.exe'
    if(!(Test-Path -LiteralPath $shell)){$shell=Join-Path $PSHOME 'powershell.exe'}
    $probe=Invoke-HostSafetyProbe $shell @('-NoProfile','-NonInteractive','-EncodedCommand',[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))) $ProbeTimeoutSeconds
    if($probe.Known){try {$system=ConvertFrom-Json -AsHashtable $probe.Output}catch {$system.Reason='invalid system probe JSON'}}else{$system.Reason=$probe.Error}
    return @{CollectedAtUtc=[DateTimeOffset]::UtcNow;Gpu=$gpu;System=$system;CpuTemperature=@{Known=$false;Reason='no reliable supported CPU temperature probe'};IntegratedGpuTemperature=@{Known=$false;Reason='Intel integrated GPU may own rendering; NVIDIA metrics do not cover it'};SsdTemperature=@{Known=$false;Reason='reliability temperature not available in this guard'}}
}

function New-HostSafetyState {return @{Signature='';Hot=0;Low=0;CriticalAfterStop=0;LastGpuAt=[DateTimeOffset]::MinValue}}

function Get-HostSafetyDecision {
    param($Sample,[hashtable]$State,[string]$ExpectedGpuId,[DateTimeOffset]$Now=[DateTimeOffset]::UtcNow,
        [bool]$LoadsStopped=$false,[Nullable[DateTimeOffset]]$StoppedAtUtc=$null,[bool]$AllowEmergencyShutdown=$false,
        [long]$MinimumFreeMemoryBytes=1GB,[long]$MinimumFreeDiskBytes=5GB)
    $gpu=$Sample.Gpu;$system=$Sample.System
    $fresh=$gpu.Known -and $gpu.Id -ceq $ExpectedGpuId -and $null -ne $gpu.SampledAtUtc
    if($fresh){$age=($Now-[DateTimeOffset]$gpu.SampledAtUtc).TotalSeconds;$fresh=$age -ge 0 -and $age -le 45}
    if($fresh){
        $when=[DateTimeOffset]$gpu.SampledAtUtc
        if($when -le $State.LastGpuAt){$fresh=$false}else{$State.LastGpuAt=$when}
    }
    $signature=if($fresh){'{0}|{1}|{2}|{3}' -f $gpu.Id,$gpu.Mode,$gpu.Stop,$gpu.Shutdown}else{'unknown'}
    if($signature -cne $State.Signature){$State.Hot=0;$State.CriticalAfterStop=0;$State.Signature=$signature}
    $hot=$false;$critical=$false
    if($fresh -and $gpu.Mode -eq 'relative'){$hot=$gpu.Current -le $gpu.Stop;$critical=$gpu.Current -le $gpu.Shutdown}
    elseif($fresh -and $gpu.Mode -eq 'absolute'){$hot=$gpu.Current -ge $gpu.Stop;$critical=$gpu.Current -ge $gpu.Shutdown}
    else {$fresh=$false}
    $State.Hot=if($hot){$State.Hot+1}else{0}
    $systemFresh=$system.Known -and $null -ne $system.SampledAtUtc
    if($systemFresh){$age=($Now-[DateTimeOffset]$system.SampledAtUtc).TotalSeconds;$systemFresh=$age -ge 0 -and $age -le 45}
    $low=$systemFresh -and (($null -ne $system.FreeMemoryBytes -and $system.FreeMemoryBytes -lt $MinimumFreeMemoryBytes) -or
        ($null -ne $system.FreeDiskBytes -and $system.FreeDiskBytes -lt $MinimumFreeDiskBytes))
    $State.Low=if($low){$State.Low+1}else{0}
    $cooled=$LoadsStopped -and $null -ne $StoppedAtUtc -and ($Now-[DateTimeOffset]$StoppedAtUtc).TotalSeconds -ge 30
    $State.CriticalAfterStop=if($fresh -and $critical -and $cooled){$State.CriticalAfterStop+1}else{0}
    return @{Assessment=if(!$fresh -or !$systemFresh){'unknown'}elseif($hot -or $low){'attention'}else{'limited-coverage'};
        ThermalHot=$hot;ResourceLow=$low;StopTask=($State.Hot -ge 2 -or $State.Low -ge 2);
        RequestShutdown=($AllowEmergencyShutdown -and $State.CriticalAfterStop -ge 3);
        HotSamples=$State.Hot;CriticalAfterStopSamples=$State.CriticalAfterStop;GpuTelemetryFresh=$fresh}
}

function Test-HostSafetyProcessIdentity {
    param($Registered,$Actual)
    try {
        return ([int]$Registered.Pid -gt 0 -and [int]$Registered.Pid -eq [int]$Actual.Pid -and
            [IO.Path]::IsPathFullyQualified([string]$Registered.ExecutablePath) -and
            [IO.Path]::GetFullPath($Registered.ExecutablePath).Equals([IO.Path]::GetFullPath($Actual.ExecutablePath),[StringComparison]::OrdinalIgnoreCase) -and
            # ConvertFrom-Json may return DateTime; Parse(object) would stringify and lose subsecond precision.
            (([DateTimeOffset]$Registered.StartTimeUtc).UtcTicks -eq ([DateTimeOffset]$Actual.StartTimeUtc).UtcTicks))
    } catch {return $false}
}

function Stop-HostSafetyProcess {
    param($Registered,[switch]$DryRun)
    $process=$null
    try {
        if([int]$Registered.Pid -eq $PID){return 'unverified'}
        try {$process=[Diagnostics.Process]::GetProcessById([int]$Registered.Pid)} catch [ArgumentException] {return 'already-exited'}
        $null=$process.Handle # Hold the same OS process handle through verification and Kill; never re-open a PID.
        $actual=@{Pid=$process.Id;ExecutablePath=$process.MainModule.FileName;StartTimeUtc=$process.StartTime.ToUniversalTime().ToString('o')}
        if(!(Test-HostSafetyProcessIdentity $Registered $actual)){return 'identity-mismatch'}
        if($DryRun){return 'dry-run-confirmed'}
        # Kill only this explicitly registered process, never its unregistered descendants.
        $process.Kill();if(!$process.WaitForExit(3000)){return 'stop-timeout'}
        return 'stopped'
    } catch {return 'unverified'} finally {if($null -ne $process){$process.Dispose()}}
}

function Get-HostSafetyShutdownPlan {
    return @{File=(Join-Path $env:SystemRoot 'System32/shutdown.exe');Arguments=@('/s','/t','0')}
}

Export-ModuleMember -Function Invoke-HostSafetyProbe,ConvertFrom-HostSafetyGpuXml,Get-HostSafetySample,New-HostSafetyState,Get-HostSafetyDecision,Test-HostSafetyProcessIdentity,Stop-HostSafetyProcess,Get-HostSafetyShutdownPlan
