namespace AuraEngine.DevStudio.Core;

/// <summary>How urgently the header status should read; the window maps each tone to one colour.</summary>
public enum StudioStatusTone
{
    Idle, Working, Running, Attention, Failure
}

/// <summary>Header status as a resource key plus tone. <see cref="ExitCode"/> is set only for an exited process.</summary>
public readonly record struct StudioStatus(string ResourceKey, StudioStatusTone Tone, int? ExitCode = null);

public static class StudioStatusProjection
{
    /// <summary>
    /// Launcher facts win over anything the game reports: a busy or failed operation is shown first, and a
    /// diagnostic status only refines "running" while its data is live.
    /// </summary>
    public static StudioStatus Resolve(bool busy, string? failureResourceKey, bool running, int? exitCode,
        string? runtimeStatus = null, bool canShowLiveMetrics = false)
    {
        if (busy) return new("Working", StudioStatusTone.Working);
        if (failureResourceKey is not null) return new(failureResourceKey, StudioStatusTone.Failure);
        if (canShowLiveMetrics && runtimeStatus is "loading" or "starting" or "stopping")
            return new("Status_" + runtimeStatus, StudioStatusTone.Working);
        if (canShowLiveMetrics && runtimeStatus is "running") return new("Status_running", StudioStatusTone.Running);
        if (running) return new("Running", StudioStatusTone.Running);
        if (exitCode is int code) return new("Exited", code == 0 ? StudioStatusTone.Idle : StudioStatusTone.Attention, code);
        return new("Idle", StudioStatusTone.Idle);
    }
}

/// <summary>Splits a reported scene type so the metric card can show the short name without truncating it.</summary>
public static class StudioSceneName
{
    public static (string Name, string? Namespace) Split(string? scene)
    {
        if (string.IsNullOrWhiteSpace(scene)) return ("", null);
        // Generic arguments carry their own dots; only the outer type's namespace is split off.
        var generic = scene.IndexOf('`');
        var searchEnd = generic < 0 ? scene.Length : generic;
        if (searchEnd == 0) return (scene, null);
        var dot = scene.LastIndexOf('.', searchEnd - 1);
        return dot <= 0 || dot == scene.Length - 1 ? (scene, null) : (scene[(dot + 1)..], scene[..dot]);
    }
}
