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
    public string? SaveId { get; init; }
    public bool? IsFixture { get; init; }
    public string? BuildConfiguration { get; init; }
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
    // Only the live equipment report supplies these facts, never inventory contents or a saved SelectedSlot.
    public int? SelectedSlot { get; init; }
    public bool HeldItemKnown { get; init; }
    public string? HeldItemId { get; init; }
    public bool HeldInstanceKnown { get; init; }
    public string? HeldInstanceId { get; init; }
    public string? FlightGliderSelection { get; init; }
    public bool FlightGliderInstanceKnown { get; init; }
    public string? FlightGliderInstanceId { get; init; }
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
        var equipment = Object(dawn, "equipment", ref issues);
        string? runKind = Text(dawn, "runKind", ref issues);
        if (runKind is not null and not "normal" and not "developer") { runKind = null; issues = true; }
        string? configuration = NonblankText(dawn, "buildConfiguration", ref issues);
        if (configuration is not null and not "Debug" and not "Release") { configuration = null; issues = true; }
        var slot = Property(equipment, "selectedSlot");
        int? selectedSlot = slot.ValueKind == JsonValueKind.Number && slot.TryGetInt32(out int selected)
            && selected is >= 0 and < 8 ? selected : null;
        if (selectedSlot is null && slot.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)) issues = true;
        var (heldItemKnown, heldItemId) = NullableIdentifier(equipment, "heldItemId", ref issues);
        var (heldInstanceKnown, heldInstanceId) = NullableIdentifier(equipment, "heldInstanceId", ref issues);
        if (selectedSlot is null) { heldItemKnown = false; heldInstanceKnown = false; heldItemId = null; heldInstanceId = null; }
        if (!heldItemKnown) { heldInstanceKnown = false; heldInstanceId = null; }
        if (heldItemKnown && heldItemId is null && heldInstanceId is not null)
        {
            // An instance without an item contradicts an explicitly empty slot.
            issues = true; heldItemKnown = false; heldInstanceKnown = false; heldInstanceId = null;
        }
        string? gliderSelection = NonblankText(equipment, "flightGliderSelection", ref issues);
        if (gliderSelection is not null and not "first-inventory-instance") { gliderSelection = null; issues = true; }
        var (gliderInstanceKnown, gliderInstanceId) = NullableIdentifier(equipment, "flightGliderInstanceId", ref issues);
        if (gliderSelection is null) { gliderInstanceKnown = false; gliderInstanceId = null; }
        result = result with
        {
            Availability = RuntimeSummaryAvailability.Available, PublishedAtUtc = published,
            Age = published is DateTimeOffset at && at <= nowUtc ? nowUtc - at : null,
            ClockAhead = published is DateTimeOffset future && future > nowUtc, HasInspectorError = inspectorError,
            RunKind = runKind,
            SaveId = NonblankText(dawn, "saveId", ref issues), IsFixture = Boolean(dawn, "isFixture", ref issues),
            BuildConfiguration = configuration,
            SelectedSlot = selectedSlot, HeldItemKnown = heldItemKnown, HeldItemId = heldItemId,
            HeldInstanceKnown = heldInstanceKnown, HeldInstanceId = heldInstanceId,
            FlightGliderSelection = gliderSelection, FlightGliderInstanceKnown = gliderInstanceKnown,
            FlightGliderInstanceId = gliderInstanceId,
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
    private static string? NonblankText(JsonElement parent, string name, ref bool issues)
    {
        string? value = Text(parent, name, ref issues);
        if (value is not null && string.IsNullOrWhiteSpace(value)) { issues = true; return null; }
        return value;
    }
    private static (bool Known, string? Value) NullableIdentifier(JsonElement parent, string name, ref bool issues)
    {
        var value = Property(parent, name);
        if (value.ValueKind == JsonValueKind.Undefined) return (false, null);
        if (value.ValueKind == JsonValueKind.Null) return (true, null);
        if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())) return (true, value.GetString());
        issues = true; return (false, null);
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
