using System.Buffers.Binary;
using System.Text.Json;
using AuraEngine.Development;
using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class CloudPreviewFileTests
{
    private string _root = null!;
    private string _source = null!;
    private string _session = null!;
    private const string Id = "0123456789abcdef0123456789abcdef";

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "DawnCloudPreviewTests", Guid.NewGuid().ToString("N"));
        _source = Path.Combine(_root, "source");
        _session = Path.Combine(_root, "session");
        Directory.CreateDirectory(Path.Combine(_source, "AuraEngine", "Content", "Demo", "Dawn", "Art"));
        Directory.CreateDirectory(_session);
        File.WriteAllBytes(SourceFile, Header(1672, 941));
    }
    private string SourceFile => Path.Combine(_source, "AuraEngine", "Content", "Demo", "Dawn", "Art", "cloudsea-overhead-v2.png");
    private static byte[] Header(uint width, uint height)
    {
        byte[] bytes = new byte[33];
        new byte[] { 137,80,78,71,13,10,26,10 }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 13);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), height);
        return bytes; // Only a header fixture, intentionally not a decodable PNG.
    }
    [TestCleanup]
    public void Cleanup()
    {
        var parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "DawnCloudPreviewTests"));
        var root = Path.GetFullPath(_root);
        if (!string.Equals(Path.GetDirectoryName(root), parent, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
            !Guid.TryParseExact(Path.GetFileName(root), "N", out _) ||
            (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Unsafe test cleanup root.");
        if (Directory.Exists(root)) DeleteOwnedDirectory(root);
    }
    private static void DeleteOwnedDirectory(string directory)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            var attributes = File.GetAttributes(entry);
            var isDirectory = (attributes & FileAttributes.Directory) != 0;
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                if (isDirectory) Directory.Delete(entry); else File.Delete(entry);
            }
            else if (isDirectory) DeleteOwnedDirectory(entry);
            else File.Delete(entry);
        }
        Directory.Delete(directory);
    }

    [TestMethod]
    public void StageAndReadAreBoundToFixedAssetIdAndDigest()
    {
        var hash = CloudPreviewFile.Stage(_source, _session, Id);
        CollectionAssert.AreEqual(File.ReadAllBytes(SourceFile), CloudPreviewFile.ReadStaged(_session, Id, hash));
        var staged = Path.Combine(_session, "cloud-preview", Id + ".png");
        File.WriteAllBytes(staged, Header(20, 20));
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ReadStaged(_session, Id, hash));
        File.WriteAllBytes(staged, [137, 80, 78]);
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ReadStaged(_session, Id, hash));
        Assert.IsTrue(File.Exists(staged));
    }

    [TestMethod]
    public void InvalidHeadersAndIdsNeverStageAnything()
    {
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.Stage(_source, _session, "../escape"));
        File.WriteAllBytes(SourceFile, Header(4096, 4096));
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.Stage(_source, _session, Id));
        File.WriteAllBytes(SourceFile, [1, 2, 3]);
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.Stage(_source, _session, Id));
        Assert.IsFalse(Directory.Exists(Path.Combine(_session, "cloud-preview")));
    }

    [TestMethod]
    public void PreparationFailureGivesActionableMessageAndKeepsCause()
    {
        File.WriteAllBytes(SourceFile, [1, 2, 3]);
        var error = Assert.ThrowsException<CloudPreviewPreparationException>(
            () => CloudPreviewPreparation.Stage(_source, _session, Id));
        Assert.IsInstanceOfType<InvalidDataException>(error.InnerException);
        StringAssert.Contains(error.Message, "本次未发送预览");
        StringAssert.Contains(error.Message, "PNG");
        Assert.IsFalse(Directory.Exists(Path.Combine(_session, "cloud-preview")));
    }

    [TestMethod]
    public void PreparationPreservesUnderlyingMissingFileError()
    {
        File.Delete(SourceFile);
        var error = Assert.ThrowsException<CloudPreviewPreparationException>(
            () => CloudPreviewPreparation.Stage(_source, _session, Id));
        Assert.IsInstanceOfType<FileNotFoundException>(error.InnerException);
    }

    [TestMethod]
    public void ExistingStagingFilesAreNeverOverwrittenOrRemoved()
    {
        var dir = Path.Combine(_session, "cloud-preview");
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, Id + ".tmp");
        File.WriteAllText(tmp, "leave me");
        Assert.ThrowsException<IOException>(() => CloudPreviewFile.Stage(_source, _session, Id));
        Assert.AreEqual("leave me", File.ReadAllText(tmp));
        Assert.IsFalse(File.Exists(Path.Combine(dir, Id + ".png")));
    }

    [TestMethod]
    public void ExistingStagedTargetIsNotOverwritten()
    {
        var dir = Path.Combine(_session, "cloud-preview");
        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, Id + ".png");
        File.WriteAllText(target, "existing evidence");
        Assert.ThrowsException<IOException>(() => CloudPreviewFile.Stage(_source, _session, Id));
        Assert.AreEqual("existing evidence", File.ReadAllText(target));
        Assert.IsFalse(File.Exists(Path.Combine(dir, Id + ".tmp")));
    }

    [TestMethod]
    public void StagingCountLimitRejectsFurtherWrites()
    {
        var dir = Path.Combine(_session, "cloud-preview");
        Directory.CreateDirectory(dir);
        for (var i = 0; i < 32; i++) File.WriteAllText(Path.Combine(dir, i.ToString()), "evidence");
        Assert.ThrowsException<IOException>(() => CloudPreviewFile.Stage(_source, _session, Id));
        Assert.AreEqual(32, Directory.GetFiles(dir).Length);
    }

    [TestMethod]
    public void LinkedStagingDirectoryIsRejectedWhenSupported()
    {
        var link = Path.Combine(_session, "cloud-preview");
        var other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        try { Directory.CreateSymbolicLink(link, other); }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        { Assert.Inconclusive("Cannot create link on this host: " + error.Message); return; }
        try
        {
            Assert.ThrowsException<IOException>(() => CloudPreviewFile.Stage(_source, _session, Id));
            Assert.AreEqual(0, Directory.GetFiles(other).Length);
        }
        finally { Directory.Delete(link); }
    }

    [TestMethod]
    public void PreviewRequiresMetadataForTheSameRunningProcess()
    {
        using var valid = JsonDocument.Parse("{\"processId\":123}");
        using var missing = JsonDocument.Parse("{}");
        using var wrong = JsonDocument.Parse("{\"processId\":124}");
        using var invalid = JsonDocument.Parse("{\"processId\":\"123\"}");
        CloudPreviewFile.ValidateProcess(valid.RootElement, 123);
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ValidateProcess(missing.RootElement, 123));
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ValidateProcess(wrong.RootElement, 123));
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ValidateProcess(invalid.RootElement, 123));
        Assert.ThrowsException<InvalidDataException>(() => CloudPreviewFile.ValidateProcess(valid.RootElement, null));
    }

    [TestMethod]
    public void PreviewRejectsOrdinaryModeInactiveWorldAndSceneTransitions()
    {
        CloudPreviewFile.EnsureReady(true, "dawn", "running", false, false, true);
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(false, "dawn", "running", false, false, true));
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(true, "engine", "running", false, false, true));
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(true, "dawn", "stopping", false, false, true));
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(true, "dawn", "running", true, false, true));
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(true, "dawn", "running", false, true, true));
        Assert.ThrowsException<InvalidOperationException>(() => CloudPreviewFile.EnsureReady(true, "dawn", "running", false, false, false));
    }

    [TestMethod]
    public void ReceiptFailureAfterApplyIsUnknownAndDoesNotRetry()
    {
        var applications = 0;
        var acknowledgements = 0;
        var error = Assert.ThrowsException<CloudPreviewOutcomeUnknownException>(() => CloudPreviewFile.ApplyAndAcknowledge(
            () => applications++, () => { acknowledgements++; throw new IOException("receipt failed"); }));
        Assert.IsInstanceOfType<IOException>(error.InnerException);
        Assert.AreEqual(1, applications);
        Assert.AreEqual(1, acknowledgements);
    }
}
