using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioStatusProjectionTests
{
    [TestMethod]
    public void IdleBeforeAnyLaunch()
    {
        Assert.AreEqual(new StudioStatus("Idle", StudioStatusTone.Idle), StudioStatusProjection.Resolve(false, null, false, null));
    }

    [TestMethod]
    public void BusyOperationHidesEveryOtherState()
    {
        var status = StudioStatusProjection.Resolve(true, "OperationFailed", true, 1, "running", true);
        Assert.AreEqual(new StudioStatus("Working", StudioStatusTone.Working), status);
    }

    [TestMethod]
    public void FailureStaysVisibleWhileTheGameKeepsRunning()
    {
        var status = StudioStatusProjection.Resolve(false, "CloudPreviewNotSent", true, null, "running", true);
        Assert.AreEqual(new StudioStatus("CloudPreviewNotSent", StudioStatusTone.Failure), status);
    }

    [TestMethod]
    public void RunningProcessWithoutLiveDiagnosticsUsesLauncherFact()
    {
        Assert.AreEqual(new StudioStatus("Running", StudioStatusTone.Running),
            StudioStatusProjection.Resolve(false, null, true, null));
        // A stale or unverified report must not relabel the launcher's own process state.
        Assert.AreEqual(new StudioStatus("Running", StudioStatusTone.Running),
            StudioStatusProjection.Resolve(false, null, true, null, "stopping", false));
    }

    [TestMethod]
    [DataRow("loading", StudioStatusTone.Working)]
    [DataRow("starting", StudioStatusTone.Working)]
    [DataRow("stopping", StudioStatusTone.Working)]
    [DataRow("running", StudioStatusTone.Running)]
    public void LiveDiagnosticStatusRefinesRunning(string runtimeStatus, StudioStatusTone tone)
    {
        var status = StudioStatusProjection.Resolve(false, null, true, null, runtimeStatus, true);
        Assert.AreEqual(new StudioStatus("Status_" + runtimeStatus, tone), status);
    }

    [TestMethod]
    [DataRow("crashed")]
    [DataRow("exited")]
    [DataRow("terminated")]
    [DataRow("made-up")]
    public void OtherDiagnosticStatusesDoNotReplaceLauncherState(string runtimeStatus)
    {
        Assert.AreEqual(new StudioStatus("Running", StudioStatusTone.Running),
            StudioStatusProjection.Resolve(false, null, true, null, runtimeStatus, true));
    }

    [TestMethod]
    public void CleanExitIsCalmAndAbnormalExitAsksForAttention()
    {
        Assert.AreEqual(new StudioStatus("Exited", StudioStatusTone.Idle, 0), StudioStatusProjection.Resolve(false, null, false, 0));
        Assert.AreEqual(new StudioStatus("Exited", StudioStatusTone.Attention, -1), StudioStatusProjection.Resolve(false, null, false, -1));
        Assert.AreEqual(new StudioStatus("Exited", StudioStatusTone.Attention, 137), StudioStatusProjection.Resolve(false, null, false, 137));
    }

    [TestMethod]
    public void SceneNameSplitsNamespaceFromShortName()
    {
        Assert.AreEqual(("WorldScene", "AuraEngine.Scenes.Worlds"), StudioSceneName.Split("AuraEngine.Scenes.Worlds.WorldScene"));
        Assert.AreEqual(("LoadingScene", (string?)null), StudioSceneName.Split("LoadingScene"));
        Assert.AreEqual(("Scene`1[[Game.Data, Game]]", "Engine.Objects"), StudioSceneName.Split("Engine.Objects.Scene`1[[Game.Data, Game]]"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ")]
    public void MissingSceneHasNoName(string? scene)
    {
        Assert.AreEqual(("", (string?)null), StudioSceneName.Split(scene));
    }

    [TestMethod]
    [DataRow("Trailing.")]
    [DataRow(".Leading")]
    [DataRow("`1[[A.B]]")]
    public void UnusualSceneTextIsShownUnchanged(string scene)
    {
        Assert.AreEqual((scene, (string?)null), StudioSceneName.Split(scene));
    }
}
