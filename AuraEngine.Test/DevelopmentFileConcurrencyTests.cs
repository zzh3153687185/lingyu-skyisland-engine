using AuraEngine.Development;
using AuraEngine.DevStudio.Core;
using System.Text;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DevelopmentFileConcurrencyTests
{
    private string _directory = null!;
    private string Target => Path.Combine(_directory, "state.json");

    [TestInitialize]
    public void Setup()
    {
        _directory = Path.Combine(Path.GetTempPath(), "AuraDevelopmentIO-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        string full = Path.GetFullPath(_directory);
        string expected = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar + "AuraDevelopmentIO-";
        if (!full.StartsWith(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Refusing to clean a non-test directory.");
        Directory.Delete(full, recursive: true);
    }

    private void Publish(int sequence)
        => DevelopmentAtomicFile.WriteAllBytes(Target, JsonSerializer.SerializeToUtf8Bytes(new
        {
            sequence, padding = new string((char)('a' + sequence % 26), 8192), tail = sequence
        }));

    [TestMethod]
    public void ActualStudioReaderAllowsReplacementWhileItsOldHandleRemainsOpen()
    {
        Publish(0);
        using var oldHandle = SharedDiagnosticJson.OpenRead(Target);
        Publish(1);
        using var previous = JsonDocument.Parse(oldHandle);
        Assert.AreEqual(0, previous.RootElement.GetProperty("sequence").GetInt32());
        Assert.AreEqual(1, SharedDiagnosticJson.Read(Target)!.Value.GetProperty("sequence").GetInt32());
        Assert.AreEqual(0, Directory.EnumerateFiles(_directory, "*.tmp-*").Count());
    }

    [TestMethod]
    public async Task ActualRuntimeWriterAndStudioReaderCompeteWithoutPartialOrStaleFinalJson()
    {
        Publish(0);
        using var start = new Barrier(4);
        int completed = 0;
        int concurrentReads = 0;
        Task writer = Task.Factory.StartNew(() =>
        {
            start.SignalAndWait();
            try { for (int sequence = 1; sequence <= 120; sequence++) Publish(sequence); }
            finally { Volatile.Write(ref completed, 1); }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Task[] readers = Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait();
            int reads = 0;
            do
            {
                var document = SharedDiagnosticJson.Read(Target);
                if (document is not JsonElement value) continue;
                int sequence = value.GetProperty("sequence").GetInt32();
                Assert.AreEqual(sequence, value.GetProperty("tail").GetInt32());
                string padding = value.GetProperty("padding").GetString()!;
                Assert.AreEqual(8192, padding.Length);
                Assert.IsTrue(padding.All(character => character == 'a' + sequence % 26));
                if (Volatile.Read(ref completed) == 0) Interlocked.Increment(ref concurrentReads);
                reads++;
            } while (Volatile.Read(ref completed) == 0);
            Assert.IsTrue(reads > 0);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        await Task.WhenAll(readers.Append(writer)).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.IsTrue(concurrentReads > 0, "No read overlapped the active writer.");
        Assert.AreEqual(120, SharedDiagnosticJson.Read(Target)!.Value.GetProperty("sequence").GetInt32());
        Assert.AreEqual(0, Directory.EnumerateFiles(_directory, "*.tmp-*").Count());
    }

    [TestMethod]
    public void IncompatibleExternalReaderDoesNotCorruptTargetOrLeaveTemporaryFiles()
    {
        if (!OperatingSystem.IsWindows()) Assert.Inconclusive("Windows sharing and replacement semantics are the subject of this regression.");
        Publish(0);
        using (var foreignReader = new FileStream(Target, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Exception? failure = null;
            try { Publish(1); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { failure = exception; }
            Assert.IsNotNull(failure, "A reader that denies delete sharing unexpectedly allowed replacement.");
            using var original = JsonDocument.Parse(foreignReader);
            Assert.AreEqual(0, original.RootElement.GetProperty("sequence").GetInt32());
            Assert.AreEqual(0, Directory.EnumerateFiles(_directory, "*.tmp-*").Count());
        }
        Publish(2);
        Assert.AreEqual(2, SharedDiagnosticJson.Read(Target)!.Value.GetProperty("sequence").GetInt32());
    }

    [TestMethod]
    public void MissingMalformedAndOversizedPayloadsHaveBoundedExplicitOutcomes()
    {
        Assert.IsNull(SharedDiagnosticJson.Read(Target));
        DevelopmentAtomicFile.WriteAllBytes(Target, Encoding.UTF8.GetBytes("{incomplete"));
        Assert.IsNull(SharedDiagnosticJson.Read(Target));
        DevelopmentAtomicFile.WriteAllBytes(Target, new byte[512 * 1024 + 1]);
        Assert.ThrowsException<InvalidDataException>(() => SharedDiagnosticJson.Read(Target));
    }
}
