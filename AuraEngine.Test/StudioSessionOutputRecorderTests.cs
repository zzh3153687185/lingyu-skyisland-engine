using System.Diagnostics;
using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioSessionOutputRecorderTests
{
    [TestMethod]
    public void RealFileFailureWarnsOnceAndDisplayContinues()
    {
        var root = Path.Combine(Path.GetTempPath(), "studio-output-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var blocked = Path.Combine(root, "stdout.log");
        var moved = Path.Combine(root, "unblocked");
        var displayed = new List<string>();
        var warnings = new List<(string Path, Exception Error)>();
        try
        {
            // A directory at the file path causes a real, portable filesystem error.
            Directory.CreateDirectory(blocked);
            var recorder = new SessionOutputRecorder(root, displayed.Add, (path, error) => warnings.Add((path, error)));
            recorder.Record("stdout.log", "first");
            Directory.Move(blocked, moved);
            recorder.Record("stdout.log", "second");
            recorder.Record("stderr.log", "other stream");

            CollectionAssert.AreEqual(new[] { "first", "second", "other stream" }, displayed);
            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(blocked, warnings[0].Path);
            Assert.AreEqual(blocked, recorder.FailureState.StandardOutput?.Path);
            Assert.IsTrue(recorder.FailureState.StandardError is null);
            Assert.IsTrue(warnings[0].Error is IOException or UnauthorizedAccessException);
            Assert.IsFalse(File.Exists(blocked), "The failed sink must not silently resume after the error.");
            StringAssert.Contains(File.ReadAllText(Path.Combine(root, "stderr.log")), "other stream");
        }
        finally
        {
            if (File.Exists(Path.Combine(root, "stderr.log"))) File.Delete(Path.Combine(root, "stderr.log"));
            if (Directory.Exists(blocked)) Directory.Delete(blocked);
            if (Directory.Exists(moved)) Directory.Delete(moved);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public async Task RealChildOutputContinuesAfterFileFailure()
    {
        if (!OperatingSystem.IsWindows()) Assert.Inconclusive("This child-process integration test uses Windows cmd.");
        var root = Path.Combine(Path.GetTempPath(), "studio-child-" + Guid.NewGuid().ToString("N"));
        var files = Path.Combine(root, "input");
        var blocked = Path.Combine(root, "stdout.log");
        var moved = Path.Combine(root, "unblocked");
        Directory.CreateDirectory(files);
        Directory.CreateDirectory(blocked);
        File.WriteAllText(Path.Combine(files, "first.txt"), "");
        File.WriteAllText(Path.Combine(files, "second.txt"), "");
        var displayed = new List<string>();
        var warnings = new List<Exception>();
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var recorder = new SessionOutputRecorder(root, displayed.Add, (_, error) =>
            {
                warnings.Add(error);
                Directory.Move(blocked, moved);
            });
            using var child = new Process { StartInfo = new ProcessStartInfo("cmd.exe")
            {
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
            } };
            foreach (var arg in new[] { "/d", "/c", "dir", "/b", files }) child.StartInfo.ArgumentList.Add(arg);
            child.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null) ended.TrySetResult();
                else recorder.Record("stdout.log", e.Data);
            };
            child.Start();
            child.BeginOutputReadLine();
            try
            {
                await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                await ended.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
            finally
            {
                if (!child.HasExited) child.Kill(entireProcessTree: true);
            }
            Assert.AreEqual(0, child.ExitCode);
            CollectionAssert.AreEquivalent(new[] { "first.txt", "second.txt" }, displayed);
            Assert.AreEqual(1, warnings.Count);
            Assert.IsFalse(File.Exists(blocked));
        }
        finally
        {
            File.Delete(Path.Combine(files, "first.txt"));
            File.Delete(Path.Combine(files, "second.txt"));
            Directory.Delete(files);
            if (Directory.Exists(blocked)) Directory.Delete(blocked);
            if (Directory.Exists(moved)) Directory.Delete(moved);
            Directory.Delete(root);
        }
    }

    [TestMethod]
    public void ProgrammingErrorsAreNotSuppressed()
    {
        var recorder = new SessionOutputRecorder(Path.GetTempPath(), _ => { }, (_, _) => { },
            (_, _) => throw new InvalidOperationException("unexpected sink failure"));
        Assert.ThrowsException<InvalidOperationException>(() => recorder.Record("stdout.log", "line"));
    }

    [TestMethod]
    public void FailureStatusReadDoesNotWaitForBlockedDiskWrite()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var readCompleted = new ManualResetEventSlim();
        var warnings = new List<Exception>();
        var displayed = new List<string>();
        var recorder = new SessionOutputRecorder(Path.GetTempPath(), displayed.Add,
            (_, error) => warnings.Add(error), (_, _) =>
            {
                entered.Set();
                if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Test did not release the sink.");
                throw new IOException("controlled failed sink");
            });
        SessionOutputRecorder.Failures? observed = null;
        var writer = new Thread(() => recorder.Record("stdout.log", "line")) { IsBackground = true };
        Thread? reader = null;
        var readBeforeRelease = false;
        var writerEnded = false;
        var readerEnded = false;
        try
        {
            writer.Start();
            Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5)));
            reader = new Thread(() => { observed = recorder.FailureState; readCompleted.Set(); }) { IsBackground = true };
            reader.Start();
            readBeforeRelease = readCompleted.Wait(TimeSpan.FromSeconds(2));
        }
        finally
        {
            release.Set();
            writerEnded = writer.Join(TimeSpan.FromSeconds(5));
            readerEnded = reader is null || reader.Join(TimeSpan.FromSeconds(5));
        }
        Assert.IsTrue(writerEnded && readerEnded);
        Assert.IsTrue(readBeforeRelease);
        Assert.IsTrue(observed is not null && observed.StandardOutput is null && observed.StandardError is null);
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "stdout.log"), recorder.FailureState.StandardOutput?.Path);
        Assert.AreEqual(1, warnings.Count);
        CollectionAssert.AreEqual(new[] { "line" }, displayed);
    }

    [TestMethod]
    public void BothConcurrentFailuresRemainVisibleAfterDisplayOverflow()
    {
        var ui = new BoundedUiLog(capacity: 4, maxLineLength: 64);
        var warnings = new List<string>();
        var root = Path.GetTempPath();
        var recorder = new SessionOutputRecorder(root, ui.Enqueue, (path, _) => warnings.Add(path), (path, _) =>
        {
            if (path.EndsWith("stdout.log", StringComparison.Ordinal)) throw new IOException("stdout failed");
            throw new UnauthorizedAccessException("stderr denied");
        });
        var a = new Thread(() => recorder.Record("stdout.log", "out")) { IsBackground = true };
        var b = new Thread(() => recorder.Record("stderr.log", "err")) { IsBackground = true };
        a.Start(); b.Start();
        Assert.IsTrue(a.Join(TimeSpan.FromSeconds(5)) && b.Join(TimeSpan.FromSeconds(5)));
        for (var i = 0; i < 1000; i++) recorder.Record(i % 2 == 0 ? "stdout.log" : "stderr.log", "later");

        var state = recorder.FailureState;
        Assert.AreEqual(Path.Combine(root, "stdout.log"), state.StandardOutput?.Path);
        Assert.AreEqual("stdout failed", state.StandardOutput?.Message);
        Assert.AreEqual(Path.Combine(root, "stderr.log"), state.StandardError?.Path);
        Assert.AreEqual("stderr denied", state.StandardError?.Message);
        Assert.AreEqual(2, warnings.Count);
        Assert.IsTrue(ui.Drain(4).DroppedCount > 0);
    }
}
