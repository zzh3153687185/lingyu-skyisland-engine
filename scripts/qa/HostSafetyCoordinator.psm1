Set-StrictMode -Version Latest

function Wait-HostSafetyWatch {
    <#
    .SYNOPSIS
    Waits for a Watch process without terminating it on timeout.
    .DESCRIPTION
    Callers must keep the owned process handle until Watch exits. If the wait
    times out, report an unresolved safety observation and do not start more
    work; continue waiting or hand the live handle to a responsible supervisor.
    The watcher itself owns its bounded duration and registered-load cleanup.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][System.Diagnostics.Process]$Watch,
        [ValidateRange(1, 3660)][int]$TimeoutSeconds = 3660
    )
    $id = $Watch.Id
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $exited = $Watch.WaitForExit($TimeoutSeconds * 1000)
    if (!$exited) {
        return [pscustomobject]@{ State='ObservationPending'; ProcessId=$id; Seconds=$timer.Elapsed.TotalSeconds; ExitCode=$null }
    }
    return [pscustomobject]@{ State='Exited'; ProcessId=$id; Seconds=$timer.Elapsed.TotalSeconds; ExitCode=$Watch.ExitCode }
}

Export-ModuleMember -Function Wait-HostSafetyWatch
