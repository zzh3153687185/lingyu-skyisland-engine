using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioSnapshotTests
{
    private string _parent = null!;
    private string Root => Path.Combine(_parent, ".dev-studio");
    private string Profile => Path.Combine(Root, "sessions", "a", "runtime", "Profiles");

    [TestInitialize]
    public void Setup()
    {
        _parent = Path.Combine(Path.GetTempPath(), "AuraStudio-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Profile, "Worlds", "test-world"));
        File.WriteAllBytes(Path.Combine(Profile, "Worlds", "test-world", "terrain.chk"), Enumerable.Range(0, 256).Select(i => (byte)i).ToArray());
        File.WriteAllText(Path.Combine(Profile, "player.json"), "{\"x\":12,\"y\":-4,\"inventory\":[17,3]}");
    }

    [TestCleanup]
    public void Cleanup()
    {
        // This absolute, GUID-owned directory is created by this test and contains no filesystem links.
        if (Directory.Exists(_parent)) Directory.Delete(_parent, true);
    }

    [TestMethod]
    public void SnapshotRestoresAllRealProfileBytesTwiceWithoutChangingSource()
    {
        var store = new SnapshotStore(Root);
        store.Capture("engine", "world_a", Profile, "commit-one");
        File.WriteAllText(Path.Combine(Profile, "player.json"), "changed");
        for (int i = 0; i < 2; i++)
        {
            string restored = Path.Combine(Root, "sessions", "restore" + i, "runtime", "Profiles");
            var metadata = store.Restore("engine", "world_a", restored);
            Assert.AreEqual("commit-one", metadata.Commit);
            Assert.AreEqual("{\"x\":12,\"y\":-4,\"inventory\":[17,3]}", File.ReadAllText(Path.Combine(restored, "player.json")));
            CollectionAssert.AreEqual(Enumerable.Range(0, 256).Select(x => (byte)x).ToArray(), File.ReadAllBytes(Path.Combine(restored, "Worlds", "test-world", "terrain.chk")));
        }
        Assert.AreEqual("changed", File.ReadAllText(Path.Combine(Profile, "player.json")));
    }

    [TestMethod]
    public void DuplicateCaptureAndExistingRestoreDestinationAreNeverOverwritten()
    {
        var store = new SnapshotStore(Root);
        store.Capture("engine", "keep", Profile, "first");
        File.WriteAllText(Path.Combine(Profile, "player.json"), "second");
        Assert.ThrowsException<IOException>(() => store.Capture("engine", "keep", Profile, "second"));
        Assert.ThrowsException<IOException>(() => store.Restore("engine", "keep", Profile));
        Assert.AreEqual("first", store.List("engine").Single().Commit);
        Assert.AreEqual("second", File.ReadAllText(Path.Combine(Profile, "player.json")));
    }

    [TestMethod]
    [DataRow("../ordinary-player")]
    [DataRow("..\\ordinary-player")]
    [DataRow("engine/../../escape")]
    [DataRow("CON")]
    [DataRow("COM9")]
    [DataRow("LPT9")]
    public void SnapshotNamesRejectTraversalAndReservedDevices(string name)
    {
        Assert.ThrowsException<ArgumentException>(() => new SnapshotStore(Root).Capture("engine", name, Profile, "x"));
    }

    [TestMethod]
    public void CaptureCannotReadOrdinaryProfilesOrOtherStudioData()
    {
        string ordinary = Path.Combine(_parent, "ordinary", "Profiles");
        Directory.CreateDirectory(ordinary);
        Assert.ThrowsException<IOException>(() => new SnapshotStore(Root).Capture("engine", "bad", ordinary, "x"));
        Assert.ThrowsException<IOException>(() => new SnapshotStore(Root).Capture("engine", "bad", Root, "x"));
    }

    [TestMethod]
    public void ChildPathsRejectRootItselfAndSimilarPrefixSibling()
    {
        Assert.ThrowsException<IOException>(() => StudioPaths.Child(Root, "."));
        Assert.ThrowsException<IOException>(() => StudioPaths.Child(Root, "..", ".dev-studio-foreign", "Profiles"));
    }

    [TestMethod]
    public void MetadataMismatchIsRejectedBeforeRestoreTouchesDestination()
    {
        var store = new SnapshotStore(Root);
        store.Capture("engine", "tampered", Profile, "x");
        File.WriteAllText(Path.Combine(Root, "snapshots", "engine", "tampered", "snapshot.json"), JsonSerializer.Serialize(new SnapshotInfo("tampered", "dawn", "x", DateTimeOffset.UtcNow), StudioManifest.JsonOptions));
        string destination = Path.Combine(Root, "sessions", "restore", "runtime", "Profiles");
        Assert.ThrowsException<InvalidDataException>(() => store.Restore("engine", "tampered", destination));
        Assert.IsFalse(Directory.Exists(destination));
    }

    [TestMethod]
    public void IncompleteStagingAndCorruptMetadataDoNotHideValidSnapshots()
    {
        var store = new SnapshotStore(Root);
        store.Capture("engine", "valid", Profile, "x");
        Directory.CreateDirectory(Path.Combine(Root, "snapshots", "engine", ".staging-failed"));
        string corrupt = Path.Combine(Root, "snapshots", "engine", "corrupt");
        Directory.CreateDirectory(corrupt);
        File.WriteAllText(Path.Combine(corrupt, "snapshot.json"), "broken");
        var warnings = new List<string>();
        CollectionAssert.AreEqual(new[] { "valid" }, store.List("engine", warnings.Add).Select(s => s.Name).ToArray());
        Assert.AreEqual(1, warnings.Count);
    }

    [TestMethod]
    public void VersionManifestRejectsDuplicateIdentity()
    {
        string path = Path.Combine(_parent, "manifest.json");
        File.WriteAllText(path, "{\"schemaVersion\":1,\"versions\":[{\"id\":\"engine\",\"title\":\"One\",\"sourceDirectory\":\".\"},{\"id\":\"engine\",\"title\":\"Two\",\"sourceDirectory\":\".\"}]}");
        Assert.ThrowsException<InvalidDataException>(() => StudioManifest.Read(path));
    }

    [TestMethod]
    public void BuildFingerprintTracksSourceContentButIgnoresRuntimeAndBuildOutput()
    {
        string root = Path.Combine(_parent, "repo");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Game.cs"), "first");
        string first = BuildProvenance.Fingerprint(root);
        Directory.CreateDirectory(Path.Combine(root, ".dev-studio"));
        File.WriteAllText(Path.Combine(root, ".dev-studio", "state.json"), "new runtime");
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        File.WriteAllText(Path.Combine(root, "bin", "generated.cs"), "new output");
        Assert.AreEqual(first, BuildProvenance.Fingerprint(root));
        File.WriteAllText(Path.Combine(root, "Game.cs"), "second");
        Assert.AreNotEqual(first, BuildProvenance.Fingerprint(root));
        string beforeScript = BuildProvenance.Fingerprint(root);
        File.WriteAllText(Path.Combine(root, "build.ps1"), "build tooling changed");
        Assert.AreNotEqual(beforeScript, BuildProvenance.Fingerprint(root));
    }

    [TestMethod]
    public void BuildInputStatusComparesCurrentInputsWithRecordedSessionBuild()
    {
        string root = Path.Combine(_parent, "source");
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "Game.cs");
        File.WriteAllText(path, "original");
        var build = new BuildProvenance("commit", BuildProvenance.Fingerprint(root), DateTimeOffset.UtcNow, false);
        Assert.AreEqual(BuildInputStatus.Matching, BuildProvenance.CompareInputs(build, BuildProvenance.Fingerprint(root)));
        File.WriteAllText(path, "edited");
        Assert.AreEqual(BuildInputStatus.Changed, BuildProvenance.CompareInputs(build, BuildProvenance.Fingerprint(root)));
        Assert.AreEqual(BuildInputStatus.Unknown, BuildProvenance.CompareInputs(null, "hash"));
        Assert.AreEqual(BuildInputStatus.Unknown, BuildProvenance.CompareInputs(build, null));
        Assert.AreEqual(BuildInputStatus.Unknown, BuildProvenance.CompareInputs(build with { SourceFingerprint = "" }, "hash"));
    }
}
