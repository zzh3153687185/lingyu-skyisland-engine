using System.Text.Json;

namespace AuraEngine.DevStudio.Core;

public enum GameLogFailureFreshness { Live, LastSnapshot, Unavailable }
public sealed record GameLogFailure(string Path, string Error, GameLogFailureFreshness Freshness);

/// <summary>Trust a reported game-log error only when both diagnostic files belong to the active launcher session.</summary>
public static class GameLogFailureProjection
{
    public static GameLogFailure? Project(JsonElement? state, JsonElement? metadata, RuntimeControllerContext context, DateTimeOffset nowUtc)
    {
        var summary = RuntimeSummary.Project(state, context, nowUtc);
        if (summary.Availability != RuntimeSummaryAvailability.Available || metadata is not JsonElement info ||
            info.ValueKind != JsonValueKind.Object || context.ProcessId is not int expectedPid || context.VersionId is null ||
            !info.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number ||
            !schema.TryGetInt32(out var schemaVersion) || schemaVersion != 1 ||
            !info.TryGetProperty("processId", out var pid) || pid.ValueKind != JsonValueKind.Number ||
            !pid.TryGetInt32(out var metadataPid) || metadataPid != expectedPid ||
            !info.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String ||
            version.GetString() != context.VersionId ||
            !info.TryGetProperty("sessionId", out var session) || session.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(session.GetString()) || session.GetString() != summary.SessionId ||
            state is not JsonElement root || !root.TryGetProperty("logFileFailure", out var failure) ||
            failure.ValueKind != JsonValueKind.Object ||
            !failure.TryGetProperty("path", out var path) || path.ValueKind != JsonValueKind.String ||
            !failure.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(path.GetString()) || string.IsNullOrWhiteSpace(error.GetString())) return null;

        // A matching but old/clock-skewed or ended snapshot is never presented as current.
        bool fresh = context.IsRunning && summary.RuntimeStatus is ("starting" or "loading" or "running" or "stopping")
            && summary.Age is TimeSpan age && age <= TimeSpan.FromSeconds(5) && !summary.ClockAhead;
        return new(path.GetString()!, error.GetString()!, fresh ? GameLogFailureFreshness.Live : GameLogFailureFreshness.LastSnapshot);
    }
}

/// <summary>Retains one verified failure only for the same launcher session when its files cannot be read.</summary>
public sealed class GameLogFailureMemory
{
    private sealed record SessionKey(string Directory, int ProcessId, string Version);
    private enum IdentityStatus { Match, Unreadable, Mismatch }
    private SessionKey? _key;
    private string? _runtimeSessionId;
    private GameLogFailure? _known;

    public void Clear() { _key = null; _runtimeSessionId = null; _known = null; }

    // Safe before any diagnostic reads: the launcher must still identify the same session.
    public GameLogFailure? BeforeRead(RuntimeControllerContext context)
    {
        if (context.SessionDirectory is null || context.ProcessId is not int pid ||
            context.VersionId is null || context.DevelopmentProtocol != true ||
            _key != new SessionKey(context.SessionDirectory, pid, context.VersionId))
        {
            Clear();
            return null;
        }
        return _known is null ? null : _known with { Freshness = GameLogFailureFreshness.Unavailable };
    }

    public GameLogFailure? Observe(JsonElement? state, JsonElement? metadata, RuntimeControllerContext context, DateTimeOffset nowUtc)
    {
        if (context.SessionDirectory is null || context.ProcessId is not int pid ||
            context.VersionId is null || context.DevelopmentProtocol != true)
        {
            Clear();
            return null;
        }
        var key = new SessionKey(context.SessionDirectory, pid, context.VersionId);
        if (_key != key) { Clear(); _key = key; }
        var stateIdentity = Inspect(state, key, _runtimeSessionId, out var stateId);
        var metadataIdentity = Inspect(metadata, key, _runtimeSessionId, out var metadataId);
        if (stateIdentity == IdentityStatus.Mismatch || metadataIdentity == IdentityStatus.Mismatch ||
            (stateId is not null && metadataId is not null && stateId != metadataId))
        {
            Clear();
            return null;
        }

        var result = GameLogFailureProjection.Project(state, metadata, context, nowUtc);
        if (result is not null)
        {
            _runtimeSessionId = stateId;
            _known = result;
            return result;
        }
        // The state can be absent, malformed, or no longer report a failure. None proves recovery.
        return _known is null ? null : _known with { Freshness = GameLogFailureFreshness.Unavailable };
    }

    private static IdentityStatus Inspect(JsonElement? document, SessionKey expected, string? knownId, out string? sessionId)
    {
        sessionId = null;
        if (document is not JsonElement root || root.ValueKind != JsonValueKind.Object) return IdentityStatus.Unreadable;
        bool missing = false;
        if (!root.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version)) missing = true;
        else if (version != 1) return IdentityStatus.Mismatch;
        if (!root.TryGetProperty("processId", out var pid) || pid.ValueKind != JsonValueKind.Number || !pid.TryGetInt32(out var actualPid) || actualPid <= 0) missing = true;
        else if (actualPid != expected.ProcessId) return IdentityStatus.Mismatch;
        if (!root.TryGetProperty("version", out var versionElement) || versionElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(versionElement.GetString())) missing = true;
        else if (versionElement.GetString() != expected.Version) return IdentityStatus.Mismatch;
        if (!root.TryGetProperty("sessionId", out var session) || session.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(session.GetString())) missing = true;
        else
        {
            sessionId = session.GetString();
            if (knownId is not null && sessionId != knownId) return IdentityStatus.Mismatch;
        }
        return missing ? IdentityStatus.Unreadable : IdentityStatus.Match;
    }
}
