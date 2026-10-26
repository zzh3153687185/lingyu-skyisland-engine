using System.Text.Json;

namespace AuraEngine.DevStudio.Core;

public enum RuntimeSummaryAvailability
{
    NoSession, NoProtocol, WaitingForData, InvalidState, UnsupportedSchema, IdentityUnverified, IdentityMismatch, Available
}

/// <summary>Facts owned by the launcher, never inferred from a diagnostic PID or directory name.</summary>
public sealed record RuntimeControllerContext(string? SessionDirectory, int? ProcessId, bool IsRunning,
    int? ExitCode, bool? DevelopmentProtocol, string? VersionId);

/// <summary>A read-only projection. Null means not reported, not false or an empty inventory.</summary>
public sealed record RuntimeSummary
{
    public required RuntimeControllerContext Controller { get; init; }
    public RuntimeSummaryAvailability Availability { get; init; }
    public string? SessionId { get; init; }
    public int? ReportedProcessId { get; init; }
    public string? RuntimeStatus { get; init; }
    public DateTimeOffset? PublishedAtUtc { get; init; }
    public TimeSpan? Age { get; init; }
    public bool ClockAhead { get; init; }
    public bool HasFieldIssues { get; init; }
    public bool HasInspectorError { get; init; }
    public string? RunKind { get; init; }
    public bool? ObservationEnabled { get; init; }
    public bool? ObservationPaused { get; init; }
    public string? InputMode { get; init; }
    public string? Overlay { get; init; }
    public bool? HasFocus { get; init; }
    public bool? WorldTimeFlow { get; init; }
    public bool? AwaitingInputRelease { get; init; }
    public double? Fps { get; init; }
    public double? ManagedMemoryBytes { get; init; }
    public string? Scene { get; init; }
    // Neither inventory contents nor a saved SelectedSlot proves the live held instance.
    public string? HeldItemId => null;
    public bool IsLastSnapshot => !Controller.IsRunning || RuntimeStatus is "exited" or "terminated" or "crashed";
    public bool CanShowLiveMetrics => Availability == RuntimeSummaryAvailability.Available && !IsLastSnapshot
        && Age.HasValue && !ClockAhead;

    public static RuntimeSummary Project(JsonElement? state, RuntimeControllerContext context, DateTimeOffset nowUtc)
    {
        var result = new RuntimeSummary { Controller = context };
        if (context.SessionDirectory is null) return result with { Availability = RuntimeSummaryAvailability.NoSession };
        if (context.DevelopmentProtocol != true) return result with { Availability = RuntimeSummaryAvailability.NoProtocol };
        if (state is not JsonElement root) return result with { Availability = RuntimeSummaryAvailability.WaitingForData };
        if (root.ValueKind != JsonValueKind.Object) return result with { Availability = RuntimeSummaryAvailability.InvalidState };
        if (!root.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out int version) || version != 1)
            return result with { Availability = RuntimeSummaryAvailability.UnsupportedSchema };

        bool issues = false;
        var pidElement = Property(root, "processId");
        int? pid = pidElement.ValueKind == JsonValueKind.Number && pidElement.TryGetInt32(out int reported) && reported > 0 ? reported : null;
        string? reportedVersion = Text(root, "version", ref issues);
        result = result with { SessionId = Text(root, "sessionId", ref issues), ReportedProcessId = pid, RuntimeStatus = Text(root, "status", ref issues) };
        if (context.ProcessId is null || pid is null || string.IsNullOrWhiteSpace(result.SessionId)
            || string.IsNullOrWhiteSpace(reportedVersion))
            return result with { Availability = RuntimeSummaryAvailability.IdentityUnverified };
        if ((context.ProcessId is int expected && pid is int actual && expected != actual) ||
            (context.VersionId is string expectedVersion && reportedVersion is string actualVersion && expectedVersion != actualVersion))
            return result with { Availability = RuntimeSummaryAvailability.IdentityMismatch };

        DateTimeOffset? published = null;
        var timestamp = Property(root, "timestampUtc");
        if (timestamp.ValueKind == JsonValueKind.String && timestamp.TryGetDateTimeOffset(out var time)) published = time.ToUniversalTime();
        else issues = true;
        var inspectors = Object(root, "inspectors", ref issues);
        var dawn = Object(inspectors, "dawn", ref issues);
        bool inspectorError = Property(dawn, "error").ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);
        if (inspectorError) dawn = default;
        var ui = Object(dawn, "ui", ref issues);
        var observation = Object(ui, "qaObservation", ref issues);
        string? runKind = Text(dawn, "runKind", ref issues);
        if (runKind is not null and not "normal" and not "developer") { runKind = null; issues = true; }
        result = result with
        {
            Availability = RuntimeSummaryAvailability.Available, PublishedAtUtc = published,
            Age = published is DateTimeOffset at && at <= nowUtc ? nowUtc - at : null,
            ClockAhead = published is DateTimeOffset future && future > nowUtc, HasInspectorError = inspectorError,
            RunKind = runKind,
            ObservationEnabled = Boolean(observation, "enabled", ref issues),
            ObservationPaused = Boolean(observation, "paused", ref issues),
            InputMode = Text(dawn, "inputMode", ref issues), Overlay = Text(ui, "overlay", ref issues),
            HasFocus = Boolean(ui, "hasFocus", ref issues), WorldTimeFlow = Boolean(ui, "worldTimeFlow", ref issues),
            AwaitingInputRelease = Boolean(ui, "awaitingInputRelease", ref issues),
            Fps = NonnegativeNumber(root, "fps", ref issues),
            ManagedMemoryBytes = NonnegativeNumber(root, "managedMemoryBytes", ref issues),
            Scene = Text(root, "scene", ref issues)
        };
        return result with { HasFieldIssues = issues };
    }

    private static JsonElement Property(JsonElement parent, string name)
        => parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;
    private static JsonElement Object(JsonElement parent, string name, ref bool issues)
    {
        var value = Property(parent, name);
        if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Undefined or JsonValueKind.Null) return value;
        issues = true; return default;
    }
    private static string? Text(JsonElement parent, string name, ref bool issues)
    {
        var value = Property(parent, name);
        if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.String) return value.GetString();
        issues = true; return null;
    }
    private static bool? Boolean(JsonElement parent, string name, ref bool issues)
    {
        var value = Property(parent, name);
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
        if (value.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)) issues = true;
        return null;
    }
    private static double? NonnegativeNumber(JsonElement parent, string name, ref bool issues)
    {
        var value = Property(parent, name);
        if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number) && number >= 0) return number;
        issues = true; return null;
    }
}
