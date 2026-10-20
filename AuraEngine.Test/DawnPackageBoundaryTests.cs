using System.Diagnostics;

namespace AuraEngine.Test;

/// <summary>Executes only pre-build rejection paths, with SDK tools absent from PATH.</summary>
[TestClass, TestCategory("CI")]
public sealed class DawnPackageBoundaryTests
{
    private string _root = null!;
    private string Script => Path.Combine(_root, "scripts", "package-dawn.ps1");
    private string ToolLog => Path.Combine(_root, "unexpected-tool-call.txt");

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "DawnPackageBoundary-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(Script)!);
        File.Copy(Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "scripts", "package-dawn.ps1"), Script);
    }

    [TestCleanup]
    public void Cleanup()
    {
        string prefix = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "DawnPackageBoundary-tests")) + Path.DirectorySeparatorChar;
        string absolute = Path.GetFullPath(_root);
        if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !Guid.TryParseExact(Path.GetFileName(absolute), "N", out _))
            throw new InvalidOperationException("Refusing to delete a directory not owned by this test.");
        if (Directory.Exists(absolute)) Directory.Delete(absolute, recursive: true);
    }

    private static string FindPowerShellHost()
    {
        // Resolve from the original inherited environment before RejectPackage removes SDK
        // locations from the child PATH. Portable/Codex hosts need not live in Program Files.
        var candidates = new List<string>();
        string? home = Environment.GetEnvironmentVariable("PSHOME");
        if (!string.IsNullOrWhiteSpace(home)) candidates.Add(Path.Combine(home, "pwsh.exe"));
        string? current = Environment.ProcessPath;
        if (current is not null && Path.GetFileName(current).Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase))
            candidates.Add(current);
        foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            string folder = directory.Trim().Trim('"');
            if (folder.Length > 0) candidates.Add(Path.Combine(folder, "pwsh.exe"));
        }
        // PowerShell inherits PSModulePath into dotnet/testhost even when PSHOME is a
        // PowerShell variable rather than an exported environment variable.
        foreach (string directory in (Environment.GetEnvironmentVariable("PSModulePath") ?? "").Split(Path.PathSeparator))
        {
            string modules = directory.Trim().Trim('"').TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Path.GetFileName(modules).Equals("Modules", StringComparison.OrdinalIgnoreCase)
                && Path.GetDirectoryName(modules) is { } parent)
                candidates.Add(Path.Combine(parent, "pwsh.exe"));
        }
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7", "pwsh.exe"));
        string[] attempted = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (string candidate in attempted)
            if (Path.IsPathFullyQualified(candidate) && File.Exists(candidate)) return Path.GetFullPath(candidate);
        throw new FileNotFoundException("PowerShell 7.2+ is required for the package boundary tests. No host was found in PSHOME, the current host, inherited PATH/PSModulePath or Program Files. Checked:" + Environment.NewLine + string.Join(Environment.NewLine, attempted));
    }

    private (int ExitCode, string Output) RejectPackage(string version)
    {
        string powershell = FindPowerShellHost();
        string wrapper = Path.Combine(_root, "reject-only.ps1");
        File.WriteAllText(wrapper, """
            param([string]$PackageScript, [string]$Version, [string]$ToolLog)
            $ErrorActionPreference = 'Stop'
            $global:DawnBoundaryToolLog = $ToolLog
            function global:dotnet {
                [IO.File]::AppendAllText($global:DawnBoundaryToolLog, 'Unexpected SDK invocation')
                throw 'The boundary test forbids all SDK/tool/build operations.'
            }
            try { & $PackageScript -Version $Version; exit 0 }
            catch {
                [Console]::Error.WriteLine($_.FullyQualifiedErrorId)
                [Console]::Error.WriteLine($_.Exception.Message)
                exit 17
            }
            """);
        var start = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = _root
        };
        start.Environment["PATH"] = Path.GetDirectoryName(powershell) + Path.PathSeparator + Environment.GetFolderPath(Environment.SpecialFolder.System);
        foreach (string argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-File", wrapper, "-PackageScript", Script, "-Version", version, "-ToolLog", ToolLog })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("PowerShell did not start.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Package boundary rejection did not complete.");
        }
        return (process.ExitCode, stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult());
    }

    [TestMethod]
    public void ExistingPackageIsNeverOverwrittenAndIsRejectedBeforeAnySdkWork()
    {
        string package = Path.Combine(_root, "artifacts", "dawn", "existing-win-x64");
        Directory.CreateDirectory(package);
        string sentinel = Path.Combine(package, "keep.bin");
        byte[] bytes = { 3, 1, 4, 1, 5, 9 };
        File.WriteAllBytes(sentinel, bytes);
        var result = RejectPackage("existing");
        Assert.AreNotEqual(0, result.ExitCode);
        StringAssert.Contains(result.Output, "Package directory already exists");
        Assert.IsFalse(File.Exists(ToolLog));
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(sentinel));
        Assert.AreEqual(1, Directory.GetFiles(package, "*", SearchOption.AllDirectories).Length);
    }

    [TestMethod]
    public void TraversalVersionIsRejectedBeforeDirectoriesOrSdkCallsCanBeCreated()
    {
        var result = RejectPackage("../escaped");
        Assert.AreNotEqual(0, result.ExitCode);
        StringAssert.Contains(result.Output, "ParameterArgumentValidationError");
        Assert.IsFalse(File.Exists(ToolLog));
        Assert.IsFalse(Directory.Exists(Path.Combine(_root, "artifacts")));
        Assert.IsFalse(Directory.Exists(Path.Combine(_root, "escaped-win-x64")));
    }
}
