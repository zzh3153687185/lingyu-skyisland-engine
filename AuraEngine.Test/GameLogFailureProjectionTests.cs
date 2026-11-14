using System.Text.Json;
using System.Text.Json.Nodes;
using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class GameLogFailureProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 14, 5, 0, 0, TimeSpan.Zero);
    private static readonly RuntimeControllerContext Current = new(@"C:\studio\session", 42, true, null, true, "dawn");
    private const string StateJson = """
        {"schemaVersion":1,"sessionId":"session-a","processId":42,"version":"dawn",
         "timestampUtc":"2026-11-14T04:59:59Z","status":"running",
         "logFileFailure":{"path":"C:/session/logs.jsonl","error":"disk unavailable"}}
        """;
    private const string MetadataJson = """
        {"schemaVersion":1,"sessionId":"session-a","processId":42,"version":"dawn"}
        """;
    private static JsonNode State() => JsonNode.Parse(StateJson)!;
    private static JsonNode Metadata() => JsonNode.Parse(MetadataJson)!;
    private static GameLogFailure? Project(JsonNode? state, JsonNode? metadata, RuntimeControllerContext? context = null)
        => GameLogFailureProjection.Project(state is null ? null : JsonSerializer.SerializeToElement(state),
            metadata is null ? null : JsonSerializer.SerializeToElement(metadata), context ?? Current, Now);
    private static GameLogFailure? Observe(GameLogFailureMemory memory, JsonNode? state, JsonNode? metadata, RuntimeControllerContext? context = null)
        => memory.Observe(state is null ? null : JsonSerializer.SerializeToElement(state),
            metadata is null ? null : JsonSerializer.SerializeToElement(metadata), context ?? Current, Now);

    [TestMethod]
    public void CurrentMatchingSessionShowsGameLogFailure()
    {
        var result = Project(State(), Metadata());
        Assert.IsNotNull(result);
        Assert.AreEqual(GameLogFailureFreshness.Live, result.Freshness);
        Assert.AreEqual("C:/session/logs.jsonl", result.Path);
        Assert.AreEqual("disk unavailable", result.Error);
    }

    [TestMethod]
    public void MismatchedOrUnverifiedIdentityNeverReportsAnotherSession()
    {
        foreach (var name in new[] { "sessionId", "processId", "version", "schemaVersion" })
        {
            var metadata = Metadata();
            metadata[name] = name switch { "processId" => JsonValue.Create(43), "schemaVersion" => JsonValue.Create(2), _ => JsonValue.Create("other") };
            Assert.IsNull(Project(State(), metadata));
            var state = State();
            state[name] = name switch { "processId" => JsonValue.Create(43), "schemaVersion" => JsonValue.Create(2), _ => JsonValue.Create("other") };
            Assert.IsNull(Project(state, Metadata()));
        }
        Assert.IsNull(Project(State(), null));
        Assert.IsNull(Project(null, Metadata()));
        Assert.IsNull(Project(State(), Metadata(), Current with { SessionDirectory = null }));
        Assert.IsNull(Project(State(), Metadata(), Current with { DevelopmentProtocol = false }));
    }

    [TestMethod]
    public void OldFutureMissingTimeAndExitedProcessAreLabeledSnapshot()
    {
        foreach (string? timestamp in new[] { "2026-11-14T04:59:00Z", "2026-11-14T05:00:01Z", null })
        {
            var state = State(); state["timestampUtc"] = timestamp;
            Assert.AreEqual(GameLogFailureFreshness.LastSnapshot, Project(state, Metadata())?.Freshness);
        }
        Assert.AreEqual(GameLogFailureFreshness.LastSnapshot,
            Project(State(), Metadata(), Current with { IsRunning = false, ExitCode = 0 })?.Freshness);
        var exited = State(); exited["status"] = "exited";
        Assert.AreEqual(GameLogFailureFreshness.LastSnapshot, Project(exited, Metadata())?.Freshness);
    }

    [TestMethod]
    public void MissingOrMalformedFailureNeverInventsAnError()
    {
        foreach (var value in new[] { "null", "42", "{}", "{\"path\":\"\",\"error\":\"x\"}", "{\"path\":\"x\",\"error\":1}" })
        {
            var state = State(); state["logFileFailure"] = JsonNode.Parse(value);
            Assert.IsNull(Project(state, Metadata()));
        }
        var absent = State(); absent.AsObject().Remove("logFileFailure");
        Assert.IsNull(Project(absent, Metadata()));
    }

    [TestMethod]
    public void SameSessionUnreadableOrMalformedFilesRetainWarningUntilValidDataReturns()
    {
        var memory = new GameLogFailureMemory();
        Assert.AreEqual(GameLogFailureFreshness.Live, Observe(memory, State(), Metadata())?.Freshness);
        Assert.AreEqual(GameLogFailureFreshness.Unavailable, Observe(memory, null, Metadata())?.Freshness);
        Assert.AreEqual(GameLogFailureFreshness.Unavailable, Observe(memory, State(), null)?.Freshness);
        Assert.AreEqual(GameLogFailureFreshness.Unavailable, Observe(memory, JsonNode.Parse("[]"), Metadata())?.Freshness);
        var malformed = State(); malformed["logFileFailure"] = "invalid";
        var retained = Observe(memory, malformed, Metadata());
        Assert.AreEqual(GameLogFailureFreshness.Unavailable, retained?.Freshness);
        Assert.AreEqual("C:/session/logs.jsonl", retained?.Path);
        Assert.AreEqual(GameLogFailureFreshness.Live, Observe(memory, State(), Metadata())?.Freshness);
    }

    [TestMethod]
    public void SessionSwitchIdentityMismatchAndUnsupportedProtocolClearMemory()
    {
        foreach (var reason in new[] { "directory", "pid", "version", "protocol", "state-id", "metadata-id", "state-schema", "metadata-pid" })
        {
            var memory = new GameLogFailureMemory();
            Assert.IsNotNull(Observe(memory, State(), Metadata()));
            var state = State(); var metadata = Metadata(); var context = Current;
            switch (reason)
            {
                case "directory": context = context with { SessionDirectory = @"C:\studio\other" }; break;
                case "pid": context = context with { ProcessId = 43 }; break;
                case "version": context = context with { VersionId = "other" }; break;
                case "protocol": context = context with { DevelopmentProtocol = false }; break;
                case "state-id": state["sessionId"] = "other"; break;
                case "metadata-id": metadata["sessionId"] = "other"; break;
                case "state-schema": state["schemaVersion"] = 2; break;
                case "metadata-pid": metadata["processId"] = 43; break;
            }
            // A changed context must not trust files from the old session either.
            if (reason == "directory") { state = null!; metadata = null!; }
            Assert.IsNull(Observe(memory, state, metadata, context), reason);
            Assert.IsNull(Observe(memory, null, null, context), reason);
        }
    }

    [TestMethod]
    public void PriorWarningIsUnavailableBeforeReadOnlyForSameIdentifiedSession()
    {
        var memory = new GameLogFailureMemory();
        Assert.IsNotNull(Observe(memory, State(), Metadata()));
        Assert.AreEqual(GameLogFailureFreshness.Unavailable, memory.BeforeRead(Current)?.Freshness);
        Assert.AreEqual(GameLogFailureFreshness.Live, Observe(memory, State(), Metadata())?.Freshness);
        foreach (var other in new[]
        {
            Current with { SessionDirectory = @"C:\studio\other" },
            Current with { ProcessId = 43 },
            Current with { ProcessId = null },
            Current with { VersionId = null },
            Current with { DevelopmentProtocol = false }
        })
        {
            Assert.IsNotNull(Observe(memory, State(), Metadata()));
            Assert.IsNull(memory.BeforeRead(other));
            Assert.IsNull(memory.BeforeRead(Current));
        }
    }
}
