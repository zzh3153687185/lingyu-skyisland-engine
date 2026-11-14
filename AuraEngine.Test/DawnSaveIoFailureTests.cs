using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Security.Cryptography;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnSaveIoFailureTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(
        Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    // Delete only fixed paths under a freshly generated test directory; never touch real profiles.
    private sealed class IsolatedSave : IDisposable
    {
        private const string Prefix = "DawnSaveIoTest-";
        private readonly string _id = Guid.NewGuid().ToString("N");
        public string DirectoryPath { get; }
        public string MainPath => Path.Combine(DirectoryPath, "journey.json");
        public IsolatedSave()
        {
            DirectoryPath = Path.Combine(Path.GetTempPath(), Prefix + _id);
            Directory.CreateDirectory(DirectoryPath);
        }

        private static void RejectReparsePoint(string path)
        {
            FileAttributes attributes;
            try { attributes = File.GetAttributes(path); }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Refusing to clean through a reparse point: " + path);
        }

        private string ValidateTargets()
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
            var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(DirectoryPath));
            var expectedName = Prefix + _id;
            if (!Guid.TryParseExact(_id, "N", out _) ||
                !string.Equals(Path.GetDirectoryName(directory), root, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetFileName(directory), expectedName, StringComparison.Ordinal))
                throw new InvalidOperationException("Refusing to clean a non-test directory.");
            var temporary = MainPath + ".tmp";
            // Check every fixed target before deleting anything; never follow linked test paths.
            foreach (var path in new[] { root, directory, temporary, MainPath + ".bak", MainPath })
                RejectReparsePoint(path);
            return temporary;
        }

        public void RemoveTemporaryDirectory() => Directory.Delete(ValidateTargets());

        public void Dispose()
        {
            var temporary = ValidateTargets();
            if (Directory.Exists(temporary)) Directory.Delete(temporary);
            if (File.Exists(temporary)) File.Delete(temporary);
            if (File.Exists(MainPath + ".bak")) File.Delete(MainPath + ".bak");
            if (File.Exists(MainPath)) File.Delete(MainPath);
            Directory.Delete(DirectoryPath);
        }
    }

    private static (DawnSaveStore Store, DawnPlaythroughState State, string MainHash, string BackupHash)
        SeedTwoValidSaves(string path, DawnCatalog catalog)
    {
        var store = new DawnSaveStore(path, catalog);
        var state = DawnCheckpoints.CreateNormal(catalog);
        store.Save(state); // Original is retained as backup after the next successful save.
        state.PlayerHP = 80; store.Save(state);
        return (store, state, Hash(store.MainPath), Hash(store.BackupPath));
    }

    private static void AssertPreviousSavesRemain(DawnSaveStore store, DawnCatalog catalog,
        string id, string mainHash, string backupHash)
    {
        Assert.AreEqual(mainHash, Hash(store.MainPath), "Previously committed main file changed after the failed save.");
        Assert.AreEqual(backupHash, Hash(store.BackupPath), "Previously committed backup changed after the failed save.");
        var reopened = new DawnSaveStore(store.MainPath, catalog);
        var main = reopened.Load(); var backup = reopened.LoadBackup();
        Assert.AreEqual(id, main.SaveId); Assert.AreEqual(80.0, main.PlayerHP);
        Assert.AreEqual(id, backup.SaveId); Assert.AreEqual(100.0, backup.PlayerHP);
    }

    private static void AssertRetrySucceeds(DawnSaveStore store, DawnCatalog catalog,
        DawnPlaythroughState state, string previousMainHash)
    {
        store.Save(state);
        var reopened = new DawnSaveStore(store.MainPath, catalog);
        var main = reopened.Load(); var backup = reopened.LoadBackup();
        Assert.AreEqual(state.SaveId, main.SaveId); Assert.AreEqual(70.0, main.PlayerHP);
        Assert.AreEqual(state.SaveId, backup.SaveId); Assert.AreEqual(80.0, backup.PlayerHP);
        Assert.AreEqual(previousMainHash, Hash(store.BackupPath));
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod]
    public void TemporaryPathDirectoryRejectsSaveWithoutOverwritingExistingMainOrBackup()
    {
        var catalog = Catalog(); using var temp = new IsolatedSave();
        var (store, state, mainHash, backupHash) = SeedTwoValidSaves(temp.MainPath, catalog);
        state.PlayerHP = 70;
        Directory.CreateDirectory(store.TempPath); // A real path conflict, not a full-disk simulation.
        Exception? failure = null;
        try { store.Save(state); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failure = error; }
        Assert.IsNotNull(failure, "A directory at the temporary file path must not be accepted as a successful save.");
        Assert.IsTrue(Directory.Exists(store.TempPath), "The conflicting directory must not be removed by Save.");
        AssertPreviousSavesRemain(store, catalog, state.SaveId, mainHash, backupHash);
        temp.RemoveTemporaryDirectory();
        AssertRetrySucceeds(store, catalog, state, mainHash);
    }

    [TestMethod]
    public void WindowsLockedBackupFailurePreservesCommittedFilesAndAllowsRetry()
    {
        if (!OperatingSystem.IsWindows()) Assert.Inconclusive("This test probes Windows sharing behavior only.");
        var catalog = Catalog(); using var temp = new IsolatedSave();
        var (store, state, mainHash, backupHash) = SeedTwoValidSaves(temp.MainPath, catalog);
        state.PlayerHP = 70;
        Exception? failure = null;
        using (var heldBackup = new FileStream(store.BackupPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Save validates the main file first. Verify that read is not the blocked operation.
            Assert.AreEqual(80.0, store.Load().PlayerHP);
            try { store.Save(state); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failure = error; }
        }
        if (failure is null)
            Assert.Inconclusive("This Windows filesystem allowed backup replacement while the handle was held; replacement failure was not exercised.");
        AssertPreviousSavesRemain(store, catalog, state.SaveId, mainHash, backupHash);
        AssertRetrySucceeds(store, catalog, state, mainHash);
    }
}
