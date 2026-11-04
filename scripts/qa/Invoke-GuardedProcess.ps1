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
foreach($path in @($Executable,$WorkingDirectory,$OutputDirectory)){
    if(![IO.Path]::IsPathFullyQualified($path)){throw 'All paths must be absolute.'}
}
if(!(Test-Path -LiteralPath $Executable -PathType Leaf)){throw 'Executable not found.'}
if(!(Test-Path -LiteralPath $WorkingDirectory -PathType Container)){throw 'Working directory not found.'}
if(!(Test-Path -LiteralPath $OutputDirectory -PathType Container) -or @(Get-ChildItem -LiteralPath $OutputDirectory -Force).Count){throw 'Output directory must exist and be empty.'}
$scripts=Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $PSScriptRoot 'HostSafetyCoordinator.psm1') -Force
$shell=Join-Path $PSHOME 'pwsh.exe';$guardScript=Join-Path $scripts 'Invoke-HostSafety.ps1'
$child=$null;$watch=$null;$started=$false;$watchStarted=$false;$forced=$false;$exitCode=$null;$errorText=$null;$observation=$null
$out=$null;$err=$null;$clock=[Diagnostics.Stopwatch]::StartNew()
try {
    $start=[Diagnostics.ProcessStartInfo]::new($Executable)
    $start.WorkingDirectory=$WorkingDirectory;$start.UseShellExecute=$false;$start.CreateNoWindow=$true
    $start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    foreach($key in @($start.Environment.Keys|Where-Object {$_ -like 'AURA_*'})){$null=$start.Environment.Remove($key)}
    foreach($argument in $ProcessArguments){$start.ArgumentList.Add($argument)}
    $child=[Diagnostics.Process]::new();$child.StartInfo=$start
    if(!$child.Start()){throw 'Unable to start owned process.'};$started=$true;$null=$child.Handle
    $out=$child.StandardOutput.ReadToEndAsync();$err=$child.StandardError.ReadToEndAsync()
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
    if($AllowEmergencyShutdown){$guardArguments+='-AllowEmergencyShutdown'}
    foreach($argument in $guardArguments){$guardStart.ArgumentList.Add($argument)}
    $watch=[Diagnostics.Process]::new();$watch.StartInfo=$guardStart
    if(!$watch.Start()){throw 'Unable to start watch.'};$watchStarted=$true;$null=$watch.Handle
    $guardOut=$watch.StandardOutput.ReadToEndAsync();$guardErr=$watch.StandardError.ReadToEndAsync()
    while(!$child.WaitForExit(500)){
        if($watch.HasExited){throw 'Watch exited while the registered process was still running.'}
        if($clock.Elapsed.TotalSeconds -gt ($DurationSeconds+30)){throw 'Owned process exceeded supervisor deadline.'}
    }
    $exitCode=$child.ExitCode
    if($exitCode-ne0){throw "Owned process exited with code $exitCode."}
} catch {$errorText=$_.Exception.Message} finally {
    if($started -and !$child.HasExited){$forced=$true;$child.Kill();$null=$child.WaitForExit(5000)}
    if($started -and $child.HasExited){$exitCode=$child.ExitCode}
    if($null-ne$out -and [Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($out,$err)).Wait(5000)){
        [IO.File]::WriteAllText((Join-Path $OutputDirectory 'process.stdout.log'),$out.GetAwaiter().GetResult())
        [IO.File]::WriteAllText((Join-Path $OutputDirectory 'process.stderr.log'),$err.GetAwaiter().GetResult())
    } else {if($started){$errorText='Owned process output did not close; '+$errorText}}
    if($watchStarted){
        # A timeout never kills Watch: a stopped load can require the full cooling window.
        $observation=Wait-HostSafetyWatch -Watch $watch -TimeoutSeconds ([Math]::Min(3660,$DurationSeconds+60))
        if($observation.State-ceq'Exited'){
            if([Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]@($guardOut,$guardErr)).Wait(5000)){
                [IO.File]::WriteAllText((Join-Path $OutputDirectory 'watch.stdout.log'),$guardOut.GetAwaiter().GetResult())
                [IO.File]::WriteAllText((Join-Path $OutputDirectory 'watch.stderr.log'),$guardErr.GetAwaiter().GetResult())
            }
            if($observation.ExitCode-ne0){$errorText='Watch exited unsuccessfully; '+$errorText}
        } else {$errorText='Safety observation still pending; do not start new load; '+$errorText}
    }
    @{AtUtc=[DateTimeOffset]::UtcNow;Executable=$Executable;WorkingDirectory=$WorkingDirectory;Arguments=$ProcessArguments;GuardScript=$guardScript;GuardDurationSeconds=$DurationSeconds;GuardIntervalSeconds=$IntervalSeconds;AllowEmergencyShutdown=[bool]$AllowEmergencyShutdown;ChildStarted=$started;ChildExitCode=$exitCode;ForcedBySupervisor=$forced;ElapsedSeconds=$clock.Elapsed.TotalSeconds;Observation=$observation;Error=$errorText}|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $OutputDirectory 'result.json') -Encoding utf8
    if($null-ne$watch){$watch.Dispose()};if($null-ne$child){$child.Dispose()}
}
Get-Content -LiteralPath (Join-Path $OutputDirectory 'result.json')
if($errorText){exit 1}
