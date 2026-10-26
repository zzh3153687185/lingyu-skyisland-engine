using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioRuntimeSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 1, 0, 0, TimeSpan.Zero);
    private static readonly RuntimeControllerContext Current = new(
        @"C:\studio\.dev-studio\sessions\directory-guid-is-not-runtime-id", 42, true, null, true, "dawn");
    private const string Sample = """
        {"schemaVersion":1,"sessionId":"runtime-id","processId":42,"version":"dawn",
         "timestampUtc":"2026-10-27T00:59:58Z","status":"running","fps":60,"managedMemoryBytes":1048576,
         "scene":"AuraEngine.Scenes.Worlds.WorldScene","inspectors":{"dawn":{"runKind":"normal","inputMode":"World",
          "inventory":{"slots":[{"itemId":"dawn.copper_blade","amount":1},{"itemId":"dawn.glider","amount":1}]},
          "ui":{"overlay":"","hasFocus":true,"worldTimeFlow":true,"awaitingInputRelease":false,
           "qaObservation":{"enabled":false,"paused":false}}}}}
        """;

    private static RuntimeSummary Project(JsonNode node, RuntimeControllerContext? context = null)
        => RuntimeSummary.Project(JsonSerializer.SerializeToElement(node), context ?? Current, Now);
    private static JsonNode Payload() => JsonNode.Parse(Sample)!;

    [TestMethod]
    public void ExitedFlightFrameIsLastSnapshotEvenWhenFlightFieldsRemainTrue()
    {
        var node = Payload(); node["status"] = "exited";
        node["inspectors"]!["dawn"]!["inputMode"] = "Flight";
        node["inspectors"]!["dawn"]!["flight"] = new JsonObject { ["flying"] = true };
        var result = Project(node, Current with { IsRunning = false, ExitCode = 0 });
        Assert.AreEqual(RuntimeSummaryAvailability.Available, result.Availability);
        Assert.IsTrue(result.IsLastSnapshot);
        Assert.IsFalse(result.CanShowLiveMetrics);
        Assert.AreEqual("Flight", result.InputMode);
        Assert.AreEqual("exited", result.RuntimeStatus);
    }

    [TestMethod]
    public void DiagnosticEndedAndProcessStillRunningRemainSeparateFacts()
    {
        var node = Payload(); node["status"] = "exited";
        var result = Project(node);
        Assert.IsTrue(result.Controller.IsRunning);
        Assert.AreEqual("exited", result.RuntimeStatus);
        Assert.IsTrue(result.IsLastSnapshot);
        Assert.IsFalse(result.CanShowLiveMetrics);
    }

    [TestMethod]
    public void DirectoryNameNeverHasToEqualRuntimeSessionId()
    {
        var result = Project(Payload());
        Assert.AreEqual(RuntimeSummaryAvailability.Available, result.Availability);
        Assert.AreEqual("runtime-id", result.SessionId);
        Assert.IsTrue(result.CanShowLiveMetrics);
    }

    [TestMethod]
    public void MissingStateInNewSessionCannotReuseAnyPreviousProjection()
    {
        var old = Project(Payload());
        var result = RuntimeSummary.Project(null, Current with { SessionDirectory = @"C:\studio\new", ProcessId = 43 }, Now);
        Assert.IsTrue(old.CanShowLiveMetrics);
        Assert.AreEqual(RuntimeSummaryAvailability.WaitingForData, result.Availability);
        Assert.IsNull(result.Fps); Assert.IsNull(result.Scene); Assert.IsNull(result.RunKind);
        Assert.IsNull(result.SessionId); Assert.IsFalse(result.CanShowLiveMetrics);
    }

    [TestMethod]
    public void OtherProcessOrVersionCannotSupplyCurrentMetricsOrGameMode()
    {
        foreach (var field in new[] { "processId", "version" })
        {
            var node = Payload();
            node[field] = field == "processId" ? JsonValue.Create(99) : JsonValue.Create("another-version");
            var result = Project(node);
            Assert.AreEqual(RuntimeSummaryAvailability.IdentityMismatch, result.Availability);
            Assert.IsFalse(result.CanShowLiveMetrics); Assert.IsNull(result.Fps); Assert.IsNull(result.RunKind);
        }
        var missingPid = Payload(); missingPid.AsObject().Remove("processId");
        Assert.AreEqual(RuntimeSummaryAvailability.IdentityUnverified, Project(missingPid).Availability);
    }

    [TestMethod]
    public void FixedClockUsesUtcAndNeverCallsFutureTimestampFresh()
    {
        var utc = Project(Payload());
        Assert.AreEqual(TimeSpan.FromSeconds(2), utc.Age);
        var offset = Payload(); offset["timestampUtc"] = "2026-10-27T08:59:58+08:00";
        Assert.AreEqual(utc.PublishedAtUtc, Project(offset).PublishedAtUtc);
        var future = Payload(); future["timestampUtc"] = "2026-10-27T01:00:01Z";
        var result = Project(future);
        Assert.IsTrue(result.ClockAhead); Assert.IsNull(result.Age);
        Assert.IsFalse(result.CanShowLiveMetrics);
    }

    [TestMethod]
    public void MissingMalformedOrWrongTypeTimeIsUnknownNotZeroAge()
    {
        foreach (var json in new[] { "null", "42", "\"not-a-time\"" })
        {
            var node = Payload(); node["timestampUtc"] = JsonNode.Parse(json);
            var result = Project(node);
            Assert.IsNull(result.PublishedAtUtc); Assert.IsNull(result.Age);
            Assert.IsFalse(result.ClockAhead); Assert.IsTrue(result.HasFieldIssues);
            Assert.IsFalse(result.CanShowLiveMetrics);
        }
    }

    [TestMethod]
    public void MissingVersionOrSessionIdentityCannotBePresentedAsLiveData()
    {
        foreach (string field in new[] { "version", "sessionId" })
        foreach (string? value in new string?[] { null, "", " " })
        {
            var node = Payload(); node[field] = value;
            var result = Project(node);
            Assert.AreEqual(RuntimeSummaryAvailability.IdentityUnverified, result.Availability);
            Assert.IsFalse(result.CanShowLiveMetrics); Assert.IsNull(result.RunKind);
        }
    }

    [TestMethod]
    public void NormalAndDeveloperDoNotDetermineObservationOrBuildConfiguration()
    {
        foreach (string kind in new[] { "normal", "developer" })
        foreach (bool enabled in new[] { false, true })
        {
            var node = Payload(); node["inspectors"]!["dawn"]!["runKind"] = kind;
            node["inspectors"]!["dawn"]!["ui"]!["qaObservation"]!["enabled"] = enabled;
            var result = Project(node);
            Assert.AreEqual(kind, result.RunKind);
            Assert.AreEqual((bool?)enabled, result.ObservationEnabled);
        }
    }

    [TestMethod]
    public void AbsentNullAndMalformedObservationAreNotReportedAsDisabled()
    {
        foreach (var mode in new[] { "missing-ui", "null-ui", "null-bool", "string-bool" })
        {
            var node = Payload(); var dawn = node["inspectors"]!["dawn"]!;
            if (mode == "missing-ui") dawn.AsObject().Remove("ui");
            else if (mode == "null-ui") dawn["ui"] = null;
            else dawn["ui"]!["qaObservation"]!["enabled"] = mode == "null-bool" ? null : JsonValue.Create("false");
            Assert.IsNull(Project(node).ObservationEnabled);
        }
    }

    [TestMethod]
    public void InvalidSchemaInspectorAndMetricTypesDoNotThrowOrInventModes()
    {
        var unsupported = Payload(); unsupported["schemaVersion"] = 99;
        Assert.AreEqual(RuntimeSummaryAvailability.UnsupportedSchema, Project(unsupported).Availability);
        var wrongRoot = RuntimeSummary.Project(JsonSerializer.SerializeToElement(42), Current, Now);
        Assert.AreEqual(RuntimeSummaryAvailability.InvalidState, wrongRoot.Availability);
        var error = Payload(); error["inspectors"]!["dawn"] = new JsonObject { ["error"] = "sample failed" };
        var result = Project(error);
        Assert.IsTrue(result.HasInspectorError); Assert.IsNull(result.RunKind); Assert.IsNull(result.InputMode);
        var malformed = Payload(); malformed["fps"] = "60"; malformed["managedMemoryBytes"] = -1;
        malformed["inspectors"]!["dawn"]!["ui"] = new JsonArray();
        result = Project(malformed);
        Assert.IsNull(result.Fps); Assert.IsNull(result.ManagedMemoryBytes); Assert.IsNull(result.HasFocus);
        Assert.IsTrue(result.HasFieldIssues);
    }

    [TestMethod]
    public void NoProtocolOrNoSessionNeverInventsDawnModeFromAnOldPayload()
    {
        foreach (bool? protocol in new bool?[] { false, null })
        {
            var result = Project(Payload(), Current with { DevelopmentProtocol = protocol });
            Assert.AreEqual(RuntimeSummaryAvailability.NoProtocol, result.Availability);
            Assert.IsNull(result.RunKind); Assert.IsNull(result.ObservationEnabled); Assert.IsNull(result.Fps);
        }
        Assert.AreEqual(RuntimeSummaryAvailability.NoSession,
            Project(Payload(), Current with { SessionDirectory = null }).Availability);
    }

    [TestMethod]
    public void CarryingWeaponsAndGliderDoesNotAssertHeldOrEquippedState()
    {
        var node = Payload();
        var before = node.ToJsonString();
        var result = Project(node);
        Assert.IsNull(result.HeldItemId);
        Assert.AreEqual(before, node.ToJsonString());
        Assert.AreEqual("normal", result.RunKind);
    }
}
