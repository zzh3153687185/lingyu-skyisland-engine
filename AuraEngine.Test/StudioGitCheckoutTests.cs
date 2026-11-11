using System.Diagnostics;
using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioGitCheckoutTests
{
    private string _root = null!;
    private string _repository = null!;
    private string _checkout = null!;
    private string _first = null!;
    private string _second = null!;

    [TestInitialize]
    public async Task Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "StudioGitCheckoutTests", Guid.NewGuid().ToString("N"));
        _repository = Path.Combine(_root, "repository");
        _checkout = Path.Combine(_root, "checkout with space");
        Directory.CreateDirectory(_repository);
        await Git(_repository, ["init", "--quiet"]);
        await Git(_repository, ["config", "user.name", "Studio Test"]);
        await Git(_repository, ["config", "user.email", "studio-test@example.invalid"]);
        File.WriteAllText(Path.Combine(_repository, "tracked.txt"), "first");
        await Git(_repository, ["add", "tracked.txt"]);
        await Git(_repository, ["commit", "--quiet", "-m", "first"]);
        _first = (await Git(_repository, ["rev-parse", "HEAD"])).Trim();
        File.WriteAllText(Path.Combine(_repository, "tracked.txt"), "second");
        await Git(_repository, ["commit", "--quiet", "-am", "second"]);
        _second = (await Git(_repository, ["rev-parse", "HEAD"])).Trim();
        await Git(_repository, ["worktree", "add", "--quiet", "--detach", _checkout, _first]);
    }

    [TestCleanup]
    public void Cleanup()
    {
        // Only a uniquely named test root can be cleaned. Never traverse links.
        var parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "StudioGitCheckoutTests"));
        var root = Path.GetFullPath(_root);
        if (!string.Equals(Path.GetDirectoryName(root), parent,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
            !Guid.TryParseExact(Path.GetFileName(root), "N", out _))
            throw new InvalidOperationException("Refusing to clean a directory outside the test fixture.");
        if (!Directory.Exists(root)) return;
        if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Refusing to clean a linked test root.");
        DeleteOwnedDirectory(root);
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
                continue;
            }
            if (isDirectory) { DeleteOwnedDirectory(entry); continue; }
            if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(entry, attributes & ~FileAttributes.ReadOnly);
            File.Delete(entry);
        }
        Directory.Delete(directory);
    }

    private static async Task<string> Git(string directory, string[] args)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo("git") {
            WorkingDirectory = directory, UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await stdout;
        if (process.ExitCode != 0) throw new InvalidOperationException(await stderr);
        return output;
    }

    private Task Validate(string checkout, string? commit = null) =>
        StudioGitCheckout.ValidateAsync(_repository, checkout, commit ?? _first, StudioGitCommand.RunAsync);

    [TestMethod]
    public async Task ProductionRunnerPreservesNulPathsAndDoesNotMixStderr()
    {
        var expected = await Git(_repository, ["worktree", "list", "--porcelain", "-z"]);
        Assert.IsTrue(expected.Contains('\0'));
        Assert.AreEqual(expected, await StudioGitCommand.RunAsync(_repository, ["worktree", "list", "--porcelain", "-z"]));
        // Git executes aliases beginning with ! using its bundled shell, on Windows too.
        var result = await StudioGitCommand.RunAsync(_repository,
            ["-c", "alias.studio-output-test=!printf 'warning\\n' >&2; printf 'value\\0end'", "studio-output-test"]);
        Assert.AreEqual("value\0end", result);
    }

    [TestMethod]
    public async Task RegisteredCleanWorktreeAtExpectedHeadIsAccepted()
    {
        await Validate(_checkout);
        Assert.AreEqual(_first, (await Git(_checkout, ["rev-parse", "HEAD"])).Trim());
    }

    [TestMethod]
    public async Task DirectoryLinkToRegisteredWorktreeResolvesToSameIdentityWhenSupported()
    {
        var link = Path.Combine(_root, "checkout-link");
        try { Directory.CreateSymbolicLink(link, _checkout); }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Inconclusive("This host cannot create a directory symbolic link: " + error.Message);
            return;
        }
        await Validate(link);
    }

    [TestMethod]
    public async Task ChangedHeadIsRejectedWithoutResettingIt()
    {
        await Git(_checkout, ["checkout", "--quiet", "--detach", _second]);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(_checkout));
        Assert.AreEqual(_second, (await Git(_checkout, ["rev-parse", "HEAD"])).Trim());
    }

    [TestMethod]
    public async Task TrackedAndUntrackedChangesAreRejectedWithoutRemovingEither()
    {
        var tracked = Path.Combine(_checkout, "tracked.txt");
        File.WriteAllText(tracked, "local edit");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(_checkout));
        Assert.AreEqual("local edit", File.ReadAllText(tracked));
        await Git(_checkout, ["restore", "tracked.txt"]);
        var extra = Path.Combine(_checkout, "new-source.cs");
        File.WriteAllText(extra, "local source");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(_checkout));
        Assert.AreEqual("local source", File.ReadAllText(extra));
    }

    [TestMethod]
    public async Task OtherRepoNonRepoAndNestedDirectoryAreRejected()
    {
        var other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        await Git(other, ["init", "--quiet"]);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(other));
        var nonRepo = Path.Combine(_root, "plain");
        Directory.CreateDirectory(nonRepo);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(nonRepo));
        var nested = Path.Combine(_checkout, "nested");
        Directory.CreateDirectory(nested);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(nested));
    }

    [TestMethod]
    public async Task HiddenIndexFlagsAreRejectedWithoutChangingThem()
    {
        await Git(_checkout, ["update-index", "--assume-unchanged", "tracked.txt"]);
        File.WriteAllText(Path.Combine(_checkout, "tracked.txt"), "hidden edit");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(_checkout));
        Assert.AreEqual("hidden edit", File.ReadAllText(Path.Combine(_checkout, "tracked.txt")));
        Assert.IsTrue((await Git(_checkout, ["ls-files", "-v"])).StartsWith("h ", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task SameRepoGitdirPointerWithoutRegistrationIsRejected()
    {
        var fake = Path.Combine(_root, "fake");
        Directory.CreateDirectory(fake);
        var common = (await Git(_repository, ["rev-parse", "--path-format=absolute", "--git-common-dir"])).Trim();
        File.WriteAllText(Path.Combine(fake, ".git"), "gitdir: " + common);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Validate(fake, _second));
    }
}
