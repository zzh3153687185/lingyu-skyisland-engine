using System.Diagnostics;
using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioCommandOutputTests
{
    private const string TempPrefix = "studio-command-output-";

    // Refuse cleanup if the temporary root, generated directory, or fixed file was replaced by a link.
    private static void CleanupOwnedFiles(string directory)
    {
        var temp = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var name = Path.GetFileName(full);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetDirectoryName(full), temp, comparison) || !name.StartsWith(TempPrefix, StringComparison.Ordinal) ||
            name.Length != TempPrefix.Length + 32 || !Guid.TryParseExact(name[TempPrefix.Length..], "N", out _)) return;

        try
        {
            // Check the volume root and all existing ancestors as well as the intended test directory.
            for (DirectoryInfo? ancestor = new DirectoryInfo(temp); ancestor is not null; ancestor = ancestor.Parent)
                if ((ancestor.Attributes & FileAttributes.ReparsePoint) != 0) return;
            var directoryAttributes = File.GetAttributes(full);
            if ((directoryAttributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory) return;
            var log = Path.Combine(full, "command.log");
            try
            {
                var logAttributes = File.GetAttributes(log);
                if ((logAttributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) return;
                File.Delete(log);
            }
            catch (FileNotFoundException) { }
            Directory.Delete(full); // Nonrecursive: retain any unexpected files rather than deleting them.
        }
        catch (DirectoryNotFoundException) { }
    }

    private static Process Child(string script)
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var process = new Process { StartInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        } };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command", script }) process.StartInfo.ArgumentList.Add(arg);
        return process;
    }

    [TestMethod]
    public async Task RealFileWriteFailureDoesNotStopEitherChildPipe()
    {
        if (!OperatingSystem.IsWindows()) Assert.Inconclusive("This test uses the Windows PowerShell executable.");
        var root = Path.Combine(Path.GetTempPath(), TempPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var log = Path.Combine(root, "command.log");
        File.WriteAllText(log, "header\n");
        var warnings = new List<string>();
        var received = 0;
        var output = new StudioCommandOutput(log, _ => Interlocked.Increment(ref received), (path, _) => warnings.Add(path));
        try
        {
            // The initial log exists, but subsequent appends fail with a real Windows sharing violation.
            using (var held = new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (var child = Child("$s='x'*256; for($i=0;$i -lt 4096;$i++){[Console]::Out.WriteLine($s);[Console]::Error.WriteLine($s)}; exit 7"))
            {
                child.Start();
                try
                {
                    var exitCode = await Task.Run(() => output.ReadToCompletionAsync(child)).WaitAsync(TimeSpan.FromSeconds(30));
                    Assert.AreEqual(7, exitCode);
                    Assert.AreEqual(8192, received);
                    Assert.AreEqual(1, warnings.Count);
                    Assert.AreEqual(log, warnings[0]);
                    Assert.IsNotNull(output.FileIssue);
                    var failure = output.DescribeNonzeroExit(exitCode, "exit", "see log", "log incomplete");
                    StringAssert.Contains(failure!, "exit 7");
                    StringAssert.Contains(failure!, "log incomplete");
                }
                finally
                {
                    if (!child.HasExited)
                    {
                        child.Kill(entireProcessTree: true);
                        await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    }
                }
            }
            Assert.AreEqual("header\n", File.ReadAllText(log));
        }
        finally
        {
            CleanupOwnedFiles(root);
        }
    }

    [TestMethod]
    public async Task ChildExitCodeIsKeptSeparateFromTheLogOutcome()
    {
        if (!OperatingSystem.IsWindows()) Assert.Inconclusive("This test uses the Windows PowerShell executable.");
        var output = new StudioCommandOutput(null, _ => { }, (_, _) => Assert.Fail("No file log was requested."));
        using var child = Child("[Console]::Out.WriteLine('output'); [Console]::Error.WriteLine('error'); exit 7");
        child.Start();
        try
        {
            var exitCode = await Task.Run(() => output.ReadToCompletionAsync(child)).WaitAsync(TimeSpan.FromSeconds(15));
            Assert.AreEqual(7, exitCode);
            StringAssert.Contains(output.Result, "output");
            StringAssert.Contains(output.Result, "error");
            Assert.IsNull(output.FileIssue);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
                await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

    [TestMethod]
    public async Task OversizedSingleLineIsBoundedAndExplicitlyMarked()
    {
        var display = new List<string>();
        var output = new StudioCommandOutput(null, display.Add, (_, _) => Assert.Fail("No file log was requested."));
        await output.DrainAsync(new StringReader(new string('x', 200_000)));
        Assert.IsTrue(output.ResultTruncated);
        Assert.AreEqual(1, display.Count);
        Assert.IsTrue(display[0].Length < 17_000);
        StringAssert.Contains(display[0], "[line truncated]");
        var failureWithoutLog = output.DescribeNonzeroExit(7, "exit", "see log", "truncated and log incomplete");
        StringAssert.Contains(failureWithoutLog!, "exit 7");
        StringAssert.Contains(failureWithoutLog!, "truncated and log incomplete");
        Assert.IsNull(output.DescribeNonzeroExit(0, "exit", "see log", "truncated"));
    }

    [TestMethod]
    public async Task TruncatedResultWithCompleteLogReportsItsPath()
    {
        var root = Path.Combine(Path.GetTempPath(), TempPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var log = Path.Combine(root, "command.log");
        File.WriteAllText(log, "header\n");
        try
        {
            var output = new StudioCommandOutput(log, _ => { }, (_, _) => Assert.Fail("File log should remain complete."));
            var line = new string('x', 16000) + "\n";
            await output.DrainAsync(new StringReader(string.Concat(Enumerable.Repeat(line, 66))));
            Assert.IsTrue(output.ResultTruncated);
            Assert.IsNull(output.FileIssue);
            var failure = output.DescribeNonzeroExit(7, "exit", "see log", "log incomplete");
            StringAssert.Contains(failure!, "exit 7");
            StringAssert.Contains(failure!, "see log");
            StringAssert.Contains(failure!, log);
        }
        finally { CleanupOwnedFiles(root); }
    }
}
