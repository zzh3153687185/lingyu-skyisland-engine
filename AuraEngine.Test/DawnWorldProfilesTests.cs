using AuraEngine.Demo.Dawn.Runtime.State;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnWorldProfilesTests
{
    private string _root = null!;
    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "DawnWorldProfiles-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }
    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true); // This test's GUID-owned files only.
    }

    [TestMethod]
    public void SameSaveIdIsStableAndNewJourneysAndModesHaveDifferentWorldDirectories()
    {
        string id = Guid.NewGuid().ToString("N");
        var player = new DawnPlaythroughState { SaveId = id, RunKind = "normal" };
        string first = DawnWorldProfiles.DirectoryFor(player, false);
        Assert.AreEqual("dawn-player-" + id, first);
        player.SaveId = id.ToUpperInvariant();
        Assert.AreEqual(first, DawnWorldProfiles.DirectoryFor(player, false));
        player.SaveId = Guid.NewGuid().ToString("N");
        Assert.AreNotEqual(first, DawnWorldProfiles.DirectoryFor(player, false));
        var developer = new DawnPlaythroughState { SaveId = id, RunKind = "developer", IsFixture = true };
        Assert.AreEqual("dawn-developer-" + id, DawnWorldProfiles.DirectoryFor(developer, true));
        Assert.AreNotEqual(first, DawnWorldProfiles.DirectoryFor(developer, true));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("../other-world")]
    [DataRow("..\\other-world")]
    [DataRow("01234567-89ab-cdef-0123-456789abcdef")]
    [DataRow(" 0123456789abcdef0123456789abcdef")]
    [DataRow("0123456789abcdef0123456789abcdef ")]
    [DataRow("0123456789abcdef0123456789abcdeg")]
    public void UnsafeOrNonCanonicalSaveIdIsRejected(string id)
    {
        var state = new DawnPlaythroughState { SaveId = id };
        Assert.ThrowsException<InvalidDataException>(() => DawnWorldProfiles.DirectoryFor(state, false));
    }

    [TestMethod]
    [DataRow("normal", true)]
    [DataRow("developer", false)]
    [DataRow("unknown", false)]
    public void ProfileModeCannotDisagreeWithRunKind(string kind, bool developer)
    {
        var state = new DawnPlaythroughState { RunKind = kind };
        Assert.ThrowsException<InvalidDataException>(() => DawnWorldProfiles.DirectoryFor(state, developer));
    }

    [TestMethod]
    public void MainAndBackupAreReallyArchivedTogetherWithoutTouchingOtherProfilesOrArchives()
    {
        string main = Path.Combine(_root, "journey.json");
        string backup = main + ".bak";
        string other = Path.Combine(_root, "other-profile.json");
        string oldArchive = main + ".previous-old";
        File.WriteAllText(main, "main bytes");
        File.WriteAllText(backup, "backup bytes");
        File.WriteAllText(other, "unrelated profile");
        File.WriteAllText(oldArchive, "older archive");
        var archives = DawnWorldProfiles.ArchivePrevious(main);
        Assert.AreEqual(2, archives.Count);
        Assert.IsFalse(File.Exists(main));
        Assert.IsFalse(File.Exists(backup));
        Assert.AreEqual("main bytes", File.ReadAllText(archives[0]));
        Assert.AreEqual("backup bytes", File.ReadAllText(archives[1]));
        string suffix = archives[0][main.Length..];
        StringAssert.StartsWith(suffix, ".previous-");
        Assert.AreEqual(suffix, archives[1][backup.Length..]);
        Assert.AreEqual("unrelated profile", File.ReadAllText(other));
        Assert.AreEqual("older archive", File.ReadAllText(oldArchive));
        File.WriteAllText(main, "next journey");
        File.WriteAllText(backup, "next backup");
        var next = DawnWorldProfiles.ArchivePrevious(main);
        Assert.AreEqual(2, next.Count);
        Assert.IsFalse(next.Intersect(archives).Any());
        Assert.AreEqual("main bytes", File.ReadAllText(archives[0]));
        Assert.AreEqual("next journey", File.ReadAllText(next[0]));
    }

    [TestMethod]
    public void OrphanBackupIsArchivedAndAbsentPairIsANoOp()
    {
        string main = Path.Combine(_root, "journey.json");
        Assert.AreEqual(0, DawnWorldProfiles.ArchivePrevious(main).Count);
        File.WriteAllText(main + ".bak", "orphan backup");
        var archives = DawnWorldProfiles.ArchivePrevious(main);
        Assert.AreEqual(1, archives.Count);
        Assert.IsFalse(File.Exists(main + ".bak"));
        Assert.AreEqual("orphan backup", File.ReadAllText(archives[0]));
        StringAssert.StartsWith(archives[0], main + ".bak.previous-");
    }
}
