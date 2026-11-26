using AuraEngine.Development;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using System.Reflection;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI"), DoNotParallelize]
public sealed class DevelopmentLogRotationTests
{
    private const long RotationBytes = 8 * 1024 * 1024;

    private sealed class BrokenErrorWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public override void WriteLine(string? value) => throw new ObjectDisposedException("closed stderr");
        public override void Flush() => throw new ObjectDisposedException("closed stderr");
    }

    private sealed class FailingDisposeWriter() : StreamWriter(new MemoryStream())
    {
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) throw new IOException("controlled close failure");
        }
    }

    private sealed class BlockingWriteLineWriter(ManualResetEventSlim entered, ManualResetEventSlim release) : StreamWriter(new MemoryStream())
    {
        public override void WriteLine(string? value)
        {
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Test did not release the writer.");
            base.WriteLine(value);
        }
    }

    [TestMethod]
    public void InitialFileOpenFailureLeavesOriginalConsoleWritersInstalled()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-rotation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var blockedPath = Path.Combine(root, "logs.jsonl");
        Directory.CreateDirectory(blockedPath);
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        try
        {
            Exception? error = null;
            try { using var log = new DevelopmentLog(root, "test"); }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException) { error = failure; }
            Assert.IsNotNull(error);
            Assert.AreSame(previousOutput, Console.Out);
            Assert.AreSame(previousError, Console.Error);
        }
        finally
        {
            Directory.Delete(blockedPath);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void RotationFileConflictDisablesFileSinkAndLaterWritesStillWork()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-rotation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        var blockedPath = logPath + ".1";
        var previousError = Console.Error;
        var previousOutput = Console.Out;
        using var errorText = new StringWriter();
        using var outputText = new StringWriter();
        Console.SetError(errorText);
        Console.SetOut(outputText);
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                using (var file = new FileStream(logPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    file.SetLength(RotationBytes);
                Directory.CreateDirectory(blockedPath);

                // The directory is a real filesystem conflict with the rotation destination.
                log.Write("information", "test.first", "forces rotation failure");
                var failure = log.FileStorageFailure;
                Assert.IsNotNull(failure);
                Directory.Delete(blockedPath);
                log.Write("error", "test.second", "must not touch the disposed writer");
                Console.WriteLine("console remains usable");

                Assert.AreSame(failure, log.FileStorageFailure);
                Assert.IsNotNull(log.LastError);
                Assert.IsFalse(File.Exists(blockedPath), "The failed sink must not resume silently.");
                Assert.AreEqual(RotationBytes, new FileInfo(logPath).Length);
            }
            StringAssert.Contains(errorText.ToString(), "further file logging is disabled");
            StringAssert.Contains(outputText.ToString(), "console remains usable");
        }
        finally
        {
            Console.SetError(previousError);
            Console.SetOut(previousOutput);
            if (Directory.Exists(blockedPath)) Directory.Delete(blockedPath);
            if (File.Exists(logPath)) File.Delete(logPath);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void BrokenOriginalStderrDoesNotRecurseOrHidePreviousApplicationError()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-rotation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        var blockedPath = logPath + ".1";
        var previousError = Console.Error;
        Console.SetError(new BrokenErrorWriter());
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                log.Write("error", "game.failure", "retain this application error");
                var applicationError = log.LastError;
                Assert.IsNotNull(applicationError);
                using (var file = new FileStream(logPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    file.SetLength(RotationBytes);
                Directory.CreateDirectory(blockedPath);
                log.Write("information", "test.rotation", "sink failure");
                Assert.IsNotNull(log.FileStorageFailure);
                Assert.AreSame(applicationError, log.LastError);
                Directory.Delete(blockedPath);
                log.Write("information", "test.after", "must not retry the sink");
            }
        }
        finally
        {
            Console.SetError(previousError);
            if (Directory.Exists(blockedPath)) Directory.Delete(blockedPath);
            if (File.Exists(logPath)) File.Delete(logPath);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void SuccessfulRotationStillRecordsFollowingEntry()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-rotation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                using (var file = new FileStream(logPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    file.SetLength(RotationBytes);
                log.Write("information", "test.rotation", "after rotation");
                Assert.IsNull(log.FileStorageFailure);
            }
            Assert.AreEqual(RotationBytes, new FileInfo(logPath + ".1").Length);
            StringAssert.Contains(File.ReadAllText(logPath), "after rotation");
        }
        finally
        {
            if (File.Exists(logPath)) File.Delete(logPath);
            if (File.Exists(logPath + ".1")) File.Delete(logPath + ".1");
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void ExitWriteFailureIsPublishedToFinalStateWithoutReplacingGameError()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-exit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        var blockedPath = logPath + ".1";
        var statePath = Path.Combine(root, "state.json");
        var previousError = Console.Error;
        using var errorText = new StringWriter();
        Console.SetError(errorText);
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                log.Write("error", "game.failure", "retain this error");
                var gameError = log.LastError;
                using (var file = new FileStream(logPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    file.SetLength(RotationBytes);
                Directory.CreateDirectory(blockedPath);
                var state = new Dictionary<string, object?> { ["lastError"] = gameError };
                var observations = new List<object?>();
                DevelopmentLogShutdown.WriteExitAndPublish(log, "dawn", failure =>
                {
                    observations.Add(failure);
                    state["logFileFailure"] = failure;
                    File.WriteAllText(statePath, JsonSerializer.Serialize(state));
                });
                Assert.AreEqual(2, observations.Count);
                Assert.IsNull(observations[0]);
                Assert.IsNotNull(observations[1]);
                Assert.AreSame(gameError, log.LastError);
                using var written = JsonDocument.Parse(File.ReadAllText(statePath));
                Assert.AreEqual("game.failure", written.RootElement.GetProperty("lastError").GetProperty("category").GetString());
                Assert.AreEqual(JsonValueKind.Object, written.RootElement.GetProperty("logFileFailure").ValueKind);
            }
        }
        finally
        {
            Console.SetError(previousError);
            if (Directory.Exists(blockedPath)) Directory.Delete(blockedPath);
            if (File.Exists(logPath)) File.Delete(logPath);
            if (File.Exists(statePath)) File.Delete(statePath);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void ExitedStateIsVisibleBeforeAStalledExitLogWrite()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-exit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        var statePath = Path.Combine(root, "state.json");
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        Thread? thread = null;
        Exception? threadFailure = null;
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                var field = typeof(DevelopmentLog).GetField("_writer", BindingFlags.Instance | BindingFlags.NonPublic)!;
                ((StreamWriter)field.GetValue(log)!).Dispose();
                field.SetValue(log, new BlockingWriteLineWriter(entered, release));
                thread = new Thread(() =>
                {
                    try
                    {
                        DevelopmentLogShutdown.WriteExitAndPublish(log, "dawn", failure =>
                            File.WriteAllText(statePath, JsonSerializer.Serialize(new { status = "exited", logFileFailure = failure })));
                    }
                    catch (Exception error) { threadFailure = error; }
                }) { IsBackground = true };
                thread.Start();
                try
                {
                    Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5)));
                    using var written = JsonDocument.Parse(File.ReadAllText(statePath));
                    Assert.AreEqual("exited", written.RootElement.GetProperty("status").GetString());
                    Assert.AreEqual(JsonValueKind.Null, written.RootElement.GetProperty("logFileFailure").ValueKind);
                }
                finally
                {
                    release.Set();
                    Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(5)));
                }
                Assert.IsNull(threadFailure);
            }
        }
        finally
        {
            release.Set();
            if (thread is { IsAlive: true }) thread.Join(TimeSpan.FromSeconds(5));
            if (File.Exists(logPath)) File.Delete(logPath);
            if (File.Exists(statePath)) File.Delete(statePath);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void LoggerDisposeFailureIsPublishedAfterClose()
    {
        var root = Path.Combine(Path.GetTempPath(), "dawn-log-exit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logPath = Path.Combine(root, "logs.jsonl");
        var statePath = Path.Combine(root, "state.json");
        var previousError = Console.Error;
        using var errorText = new StringWriter();
        Console.SetError(errorText);
        try
        {
            using (var log = new DevelopmentLog(root, "test"))
            {
                var writerField = typeof(DevelopmentLog).GetField("_writer", BindingFlags.Instance | BindingFlags.NonPublic)!;
                ((StreamWriter)writerField.GetValue(log)!).Dispose();
                // Controlled close failure; not a claim about actual disk-removal behavior.
                writerField.SetValue(log, new FailingDisposeWriter());
                DevelopmentLogShutdown.DisposeAndPublishFailure(log, failure =>
                    File.WriteAllText(statePath, JsonSerializer.Serialize(new { logFileFailure = failure })));
                using var written = JsonDocument.Parse(File.ReadAllText(statePath));
                Assert.AreEqual("controlled close failure", written.RootElement.GetProperty("logFileFailure").GetProperty("error").GetString());
            }
        }
        finally
        {
            Console.SetError(previousError);
            if (File.Exists(logPath)) File.Delete(logPath);
            if (File.Exists(statePath)) File.Delete(statePath);
            Directory.Delete(root);
        }
    }
}
