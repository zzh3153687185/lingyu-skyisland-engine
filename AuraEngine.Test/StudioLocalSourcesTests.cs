using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioLocalSourcesTests
{
    private string _root = null!;
    private string Data => Path.Combine(_root, ".dev-studio");
    private StudioLocalSources Store => new(Data);
    private static StudioVersion Version(string id, string? source = null, string? gitRef = "origin/test") =>
        new() { Id = id, Title = id, SourceDirectory = source, GitRef = gitRef };

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "StudioLocalSourcesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        // Only this test's unique temporary directory is removed.
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private string Source(string name, bool gitFile = false)
    {
        var root = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(root, "AuraEngine.DesktopGL"));
        File.WriteAllText(Path.Combine(root, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj"), "test");
        if (gitFile) File.WriteAllText(Path.Combine(root, ".git"), "gitdir: test");
        else Directory.CreateDirectory(Path.Combine(root, ".git"));
        return root;
    }

    [TestMethod]
    public void PerVersionSelectionAndClearPreserveOtherVersions()
    {
        var one = Source("one");
        var two = Source("two", true);
        var manifest = Path.Combine(_root, "versions.json");
        File.WriteAllText(manifest, "original");
        Store.Set("one", one);
        Store.Set("two", two);
        Assert.AreEqual(one, Store.Choose(_root, Version("one")).Directory);
        Assert.AreEqual(two, Store.Choose(_root, Version("two")).Directory);
        Store.Clear("one");
        Assert.AreEqual("git", Store.Choose(_root, Version("one")).Kind);
        Assert.AreEqual(two, Store.Choose(_root, Version("two")).Directory);
        Assert.AreEqual("original", File.ReadAllText(manifest));
        Assert.IsTrue(File.Exists(Path.Combine(Data, "local-sources.json")));
    }

    [TestMethod]
    public void MissingExplicitSourceFailsClosedUntilCleared()
    {
        var selected = Source("selected");
        var manifest = Source("manifest");
        Store.Set("dawn", selected);
        File.Delete(Path.Combine(selected, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj"));
        var version = Version("dawn", manifest);
        Assert.ThrowsException<InvalidDataException>(() => Store.Choose(_root, version));
        Store.Clear("dawn");
        Assert.AreEqual("manifest", Store.Choose(_root, version).Kind);
        Assert.AreEqual(manifest, Store.Choose(_root, version).Directory);
    }

    [TestMethod]
    public void NoSelectionKeepsManifestThenGitFallbackWithoutCreatingCheckout()
    {
        var manifest = Source("manifest");
        Assert.AreEqual("manifest", Store.Choose(_root, Version("one", manifest)).Kind);
        var fallback = Store.Choose(_root, Version("two", "missing", "origin/dawn"));
        Assert.AreEqual("git", fallback.Kind);
        Assert.AreEqual("origin/dawn", fallback.GitRef);
        Assert.IsNull(fallback.Directory);
        Assert.IsFalse(Directory.Exists(Data));
        Assert.ThrowsException<DirectoryNotFoundException>(() => Store.Choose(_root, Version("three", "missing", null)));
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("{\"schemaVersion\":1,\"schemaVersion\":1,\"sources\":{}}")]
    [DataRow("{\"schemaVersion\":1,\"sources\":{\"dawn\":\"C:\\\\valid\",\"dawn\":\"C:\\\\valid\"}}")]
    public void DamagedSettingsAreNeverOverwrittenOrSilentlyIgnored(string json)
    {
        var selected = Source("selected");
        Directory.CreateDirectory(Data);
        File.WriteAllText(Store.SettingsPath, json);
        Assert.ThrowsException<InvalidDataException>(() => Store.Choose(_root, Version("dawn", selected)));
        Assert.ThrowsException<InvalidDataException>(() => Store.Set("dawn", selected));
        Assert.ThrowsException<InvalidDataException>(() => Store.Clear("dawn"));
        Assert.AreEqual(json, File.ReadAllText(Store.SettingsPath));
    }

    [TestMethod]
    public void ExplicitSourceRequiresAbsoluteEngineAndGitMarkers()
    {
        Assert.ThrowsException<InvalidDataException>(() => Store.Set("dawn", "relative"));
        var root = Path.Combine(_root, "invalid");
        Directory.CreateDirectory(Path.Combine(root, "AuraEngine.DesktopGL"));
        File.WriteAllText(Path.Combine(root, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj"), "test");
        Assert.ThrowsException<InvalidDataException>(() => Store.Set("dawn", root));
        Assert.IsFalse(File.Exists(Store.SettingsPath));
    }
}
