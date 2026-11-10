using AuraEngine.Sandbox;
using AuraEngine.Scenes;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class EngineMenuWorldGuardTests
{
    [TestMethod]
    [DataRow("continue")]
    [DataRow("select")]
    public void DawnEntryIsRejectedBeforeOpeningOrChangingState(string entry)
    {
        var saved = new byte[] { 3, 1, 4, 1, 5 };
        var original = saved.ToArray();
        int openCount = 0, noticeCount = 0;
        string? notice = null;
        bool accepted = EngineMenuWorldGuard.TryOpen(
            () => new WorldSettings(entry) { DemoId = "dawn" },
            () => { openCount++; saved[0] = 0; },
            message => { noticeCount++; notice = message; });
        Assert.IsFalse(accepted);
        Assert.AreEqual(0, openCount);
        Assert.AreEqual(1, noticeCount);
        StringAssert.Contains(notice!, "Start-Dawn.cmd");
        StringAssert.Contains(notice!, "--content-mode dawn");
        CollectionAssert.AreEqual(original, saved);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("other")]
    public void OrdinaryWorldContinuesThroughOriginalOpenCallback(string? demoId)
    {
        int opened = 0, notified = 0;
        bool accepted = EngineMenuWorldGuard.TryOpen(
            () => new WorldSettings("normal") { DemoId = demoId },
            () => opened++, _ => notified++);
        Assert.IsTrue(accepted);
        Assert.AreEqual(1, opened);
        Assert.AreEqual(0, notified);
    }

    [TestMethod]
    public void ReadFailureDoesNotOpenOrChooseAnotherWorld()
    {
        int opened = 0, notified = 0;
        string? notice = null;
        bool accepted = EngineMenuWorldGuard.TryOpen(
            () => throw new FileNotFoundException(),
            () => opened++, message => { notified++; notice = message; });
        Assert.IsFalse(accepted);
        Assert.AreEqual(0, opened);
        Assert.AreEqual(1, notified);
        Assert.IsFalse(notice!.Contains("未改动"));
        Assert.IsFalse(notice.Contains("not changed", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void SelectionRechecksCurrentSettingsAndDoesNotTrustOldListEntry()
    {
        var stale = new WorldSettings("same-directory");
        var current = new WorldSettings(stale.DirectoryName) { DemoId = "dawn" };
        int opened = 0, reads = 0;
        bool accepted = EngineMenuWorldGuard.TryOpen(
            () => { reads++; return current; },
            () => opened++, _ => { });
        Assert.IsFalse(accepted);
        Assert.AreEqual(1, reads);
        Assert.AreEqual(0, opened);
    }

    [TestMethod]
    public void ErrorsFromTheExistingOpenOperationAreNotMisreportedAsMetadataErrors()
    {
        int notices = 0;
        Assert.ThrowsException<InvalidOperationException>(() => EngineMenuWorldGuard.TryOpen(
            () => new WorldSettings("normal"),
            () => throw new InvalidOperationException("open failed"),
            _ => notices++));
        Assert.AreEqual(0, notices);
    }
    [TestMethod]
    [DataRow(0, 1, 1)]
    [DataRow(1, 1, 0)]
    [DataRow(1, 0, 1)]
    public void SelectionChangeClearsNoticeOnlyWhenSelectionChanges(int previous, int next, int expectedClears)
    {
        int cleared = 0;
        EngineMenuWorldGuard.ClearNoticeOnSelectionChange(previous, next, () => cleared++);
        Assert.AreEqual(expectedClears, cleared);
    }

}
