using AuraEngine.DevStudio.Core;
using AuraEngine.Development;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AuraEngine.DevStudio;

internal sealed class StudioController(string repositoryRoot)
{
    private sealed record SourcePlan(string Kind, string Directory, string? GitRef, string? Commit);
    private Process? _game;
    private BuildProvenance? _launchedBuild;
    private SessionOutputRecorder? _sessionOutput;
    public sealed record CommandLogIssue(string Path, string Message);
    private CommandLogIssue? _lastCommandLogIssue;
    private readonly StudioLocalSources _localSources = new(Path.Combine(repositoryRoot, ".dev-studio"));
    public string RepositoryRoot { get; } = repositoryRoot;
    public string DataRoot { get; } = Path.Combine(repositoryRoot, ".dev-studio");
    public string? SessionDirectory { get; private set; }
    public string? SourceDirectory { get; private set; }
    public StudioVersion? ActiveVersion { get; private set; }
    public string Commit { get; private set; } = "";
    public string BuildDescription { get; private set; } = "";
    public BuildInputStatus LastBuildInputStatus { get; private set; } = BuildInputStatus.Unknown;
    public DateTimeOffset LastBuildInputCheckedAt { get; private set; }
    public int? ExitCode { get; private set; }
    public SessionOutputRecorder.Failures? SessionLogFailures => _sessionOutput?.FailureState;
    public CommandLogIssue? LastCommandLogIssue => Volatile.Read(ref _lastCommandLogIssue);
    public int? ProcessId => _game?.Id;
    public bool IsRunning => _game is not null && !_game.HasExited;
    public event Action<string>? Output;
    public event Action<string>? SourceResolved;

    private void Report(string text) => Output?.Invoke(text);

    private async Task<string> ValidateGitWorktreeAsync(string directory)
    {
        try
        {
            var head = (await RunCommandAsync("git", directory, ["rev-parse", "--verify", "HEAD^{commit}"], false)).Trim();
            if (head.Length != 40 || !head.All(char.IsAsciiHexDigit)) throw new InvalidDataException("Git HEAD 无效。");
            return head;
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            throw new InvalidDataException($"指定的源码目录不是可读取的 Git 工作区，请重新选择或清除：{directory}", error);
        }
    }

    public async Task<(string Directory, string Branch, string Commit)> InspectLocalSourceAsync(string directory)
    {
        var full = StudioLocalSources.ValidateExplicitDirectory(directory);
        var commit = await ValidateGitWorktreeAsync(full);
        var branch = (await RunCommandAsync("git", full, ["rev-parse", "--abbrev-ref", "HEAD"], false)).Trim();
        return (full, branch == "HEAD" ? StudioText.Get("SourceDetachedHead") : branch, commit);
    }

    public async Task SetLocalSourceAsync(StudioVersion version, string directory)
    {
        var full = StudioLocalSources.ValidateExplicitDirectory(directory);
        await ValidateGitWorktreeAsync(full);
        _localSources.Set(version.Id, full);
    }

    public void ClearLocalSource(StudioVersion version) => _localSources.Clear(version.Id);

    private async Task<SourcePlan> PlanSourceAsync(StudioVersion version)
    {
        var choice = _localSources.Choose(RepositoryRoot, version);
        if (choice.Directory is string directory)
        {
            if (choice.Kind == "local") await ValidateGitWorktreeAsync(directory);
            return new(choice.Kind, directory, null, null);
        }
        var reference = choice.GitRef ?? throw new DirectoryNotFoundException(StudioText.Get("SourceMissing"));
        var commit = (await RunCommandAsync("git", RepositoryRoot, ["rev-parse", "--verify", reference + "^{commit}"], false)).Trim();
        if (commit.Length != 40 || !commit.All(char.IsAsciiHexDigit)) throw new InvalidDataException(StudioText.Get("InvalidCommit"));
        var checkout = StudioPaths.Child(DataRoot, "checkouts", version.Id + "-" + commit[..12]);
        return new("git", checkout, reference, commit);
    }

    public async Task<string> DescribeSourceAsync(StudioVersion version)
    {
        var plan = await PlanSourceAsync(version);
        var kind = StudioText.Get(plan.Kind switch { "local" => "SourceLocal", "manifest" => "SourceManifest", _ => "SourceGit" });
        return kind + "\n" + plan.Directory + (plan.GitRef is null ? "" : "\n" + plan.GitRef + " @ " + plan.Commit![..12]);
    }

    public async Task<string> ResolveSourceAsync(StudioVersion version)
    {
        var plan = await PlanSourceAsync(version);
        // This is the exact path subsequently passed to build and launch.
        var kind = StudioText.Get(plan.Kind switch { "local" => "SourceLocal", "manifest" => "SourceManifest", _ => "SourceGit" });
        var description = kind + "\n" + plan.Directory;
        SourceResolved?.Invoke(description);
        Report(StudioText.Get("ResolvedSource") + " " + description);
        if (plan.Kind == "git" && !Directory.Exists(plan.Directory))
            await RunCommandAsync("git", RepositoryRoot, ["worktree", "add", "--detach", plan.Directory, plan.Commit!]);
        if (plan.Kind == "git")
            await StudioGitCheckout.ValidateAsync(RepositoryRoot, plan.Directory, plan.Commit!,
                StudioGitCommand.RunAsync);
        return plan.Directory;
    }

    public async Task FetchAsync()
    {
        await RunCommandAsync("git", RepositoryRoot, ["fetch", "origin"]);
        Report(StudioText.Get("Fetched"));
    }

    public async Task BuildAsync(StudioVersion version)
    {
        if (IsRunning) throw new InvalidOperationException(StudioText.Get("StopBeforeBuild"));
        var source = await ResolveSourceAsync(version);
        await BuildSourceAsync(source);
    }

    // Compare with the stamp captured for the active session, not a later build's stamp.
    public async Task<BuildInputStatus> CheckLaunchedInputsAsync()
    {
        var source = SourceDirectory;
        if (source is null || _launchedBuild is null)
        {
            LastBuildInputCheckedAt = DateTimeOffset.Now;
            return LastBuildInputStatus = BuildInputStatus.Unknown;
        }
        try
        {
            var fingerprint = await Task.Run(() => BuildProvenance.Fingerprint(source));
            LastBuildInputCheckedAt = DateTimeOffset.Now;
            return LastBuildInputStatus = BuildProvenance.CompareInputs(_launchedBuild, fingerprint);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Report(StudioText.Get("BuildInputsCheckFailed") + " " + error.Message);
            LastBuildInputCheckedAt = DateTimeOffset.Now;
            return LastBuildInputStatus = BuildInputStatus.Unknown;
        }
    }

    private async Task BuildSourceAsync(string source)
    {
        var fingerprintBefore = BuildProvenance.Fingerprint(source);
        var gameScript = Path.Combine(source, "scripts", "verify-game.ps1");
        var script = File.Exists(gameScript) ? gameScript : Path.Combine(source, "scripts", "verify-build.ps1");
        if (File.Exists(script))
            await RunCommandAsync(PowerShellPath(), source, ["-NoProfile", "-NonInteractive", "-File", script, "-Configuration", "Debug"]);
        else
        {
            // Older main revisions have no team build script. Resolve their pinned tool explicitly.
            var manifest = Path.Combine(source, "AuraEngine", ".config", "dotnet-tools.json");
            await RunCommandAsync("dotnet", source, ["tool", "restore", "--tool-manifest", manifest]);
            var mgcb = FindCompiler(source, "mgcb.dll");
            await RunCommandAsync("dotnet", source, ["build", "AuraEngine.DesktopGL/AuraEngine.DesktopGL.csproj", "-c", "Debug", "--nologo", "-p:AutoRestoreMGCBTool=false", "-p:MGCBCommand=" + mgcb]);
        }
        var fingerprintAfter = BuildProvenance.Fingerprint(source);
        if (fingerprintBefore != fingerprintAfter) throw new IOException(StudioText.Get("SourceChangedDuringBuild"));
        var commit = (await RunCommandAsync("git", source, ["rev-parse", "HEAD"], false)).Trim();
        var dirty = !string.IsNullOrWhiteSpace(await RunCommandAsync("git", source, ["status", "--porcelain"], false));
        var stamp = new BuildProvenance(commit, fingerprintAfter, DateTimeOffset.UtcNow, dirty);
        var target = Path.Combine(source, "AuraEngine.DesktopGL", "bin", "Debug", "net10.0", "studio-build.json");
        await File.WriteAllTextAsync(target + ".tmp", JsonSerializer.Serialize(stamp, StudioManifest.JsonOptions));
        File.Move(target + ".tmp", target, true);
    }

    public async Task LaunchAsync(StudioVersion version, StudioNode node, bool build, string? snapshot)
    {
        if (IsRunning) throw new InvalidOperationException(StudioText.Get("AlreadyRunning"));
        var source = await ResolveSourceAsync(version);
        if (build) await BuildSourceAsync(source);
        var output = Path.Combine(source, "AuraEngine.DesktopGL", "bin", "Debug", "net10.0");
        var executable = Path.Combine(output, "AuraEngine.DesktopGL.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException(StudioText.Get("BuildFirst"), executable);
        var sourceCommit = (await RunCommandAsync("git", source, ["rev-parse", "HEAD"], false)).Trim();
        BuildProvenance? provenance = null;
        var stampPath = Path.Combine(output, "studio-build.json");
        if (File.Exists(stampPath)) provenance = JsonSerializer.Deserialize<BuildProvenance>(await File.ReadAllTextAsync(stampPath), StudioManifest.JsonOptions);
        Commit = provenance?.Commit ?? "unknown-build";
        BuildDescription = provenance is null ? StudioText.Get("UnknownBuild") : provenance.Commit[..Math.Min(12, provenance.Commit.Length)] + (provenance.DirtySource ? StudioText.Get("DirtyBuild") : "");
        var currentFingerprint = provenance is null
            ? null : await Task.Run(() => BuildProvenance.Fingerprint(source));
        var checkedAt = DateTimeOffset.Now;
        var inputStatus = BuildProvenance.CompareInputs(provenance, currentFingerprint);
        if (inputStatus != BuildInputStatus.Matching)
            Report(StudioText.Get("StaleBuildWarning"));
        var session = StudioPaths.Child(DataRoot, "sessions", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        var runtime = StudioPaths.Child(session, "runtime");
        Directory.CreateDirectory(runtime);
        StudioPaths.CopyTree(Path.Combine(output, "Content"), Path.Combine(runtime, "Content"));
        var profile = Path.Combine(runtime, "Profiles");
        if (snapshot is not null)
        {
            var info = new SnapshotStore(DataRoot).Restore(version.Id, snapshot, profile);
            // Dawn distinguishes a complete restored save from a newly selected checkpoint fixture.
            if (version.Id == "dawn") await File.WriteAllTextAsync(Path.Combine(profile, "dawn-resume.flag"), "snapshot-resume-v1");
            if (info.Commit != Commit) Report(StudioText.Get("SnapshotVersionWarning") + " " + info.Commit);
        }
        else
        {
            Directory.CreateDirectory(profile);
            var tables = Path.Combine(output, "Profiles", "ConfigurationTables");
            if (Directory.Exists(tables)) StudioPaths.CopyTree(tables, Path.Combine(profile, "ConfigurationTables"));
        }
        var launchInfo = new { version = version.Id, node = node.Id, commit = Commit, sourceCommit, build = provenance, sourceDirectory = source, snapshot, createdAtUtc = DateTimeOffset.UtcNow };
        File.WriteAllText(Path.Combine(session, "launch.json"), JsonSerializer.Serialize(launchInfo, StudioManifest.JsonOptions));
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = runtime,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        start.Environment["AURA_MGFXC_DLL"] = FindCompiler(source, "mgfxc.dll");
        foreach (var argument in version.Arguments) start.ArgumentList.Add(argument);
        if (version.DevelopmentProtocol)
        {
            foreach (var argument in new[] { "--development", "--dev-session", session, "--dev-version", version.Id, "--dev-node", node.Id })
                start.ArgumentList.Add(argument);
        }
        var recorder = new SessionOutputRecorder(session, Report,
            (path, error) => Report(StudioText.Get("SessionLogWriteFailed") + " " + path + " — " + error.Message));
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) recorder.Record("stdout.log", e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) recorder.Record("stderr.log", e.Data); };
        if (!process.Start()) throw new IOException(StudioText.Get("LaunchFailed"));
        _game?.Dispose();
        _game = process;
        _sessionOutput = recorder;
        ActiveVersion = version;
        SessionDirectory = session;
        SourceDirectory = source;
        _launchedBuild = provenance;
        LastBuildInputStatus = inputStatus;
        LastBuildInputCheckedAt = checkedAt;
        ExitCode = null;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        Report(StudioText.Get("SessionStarted") + " " + process.Id + " | " + session);
    }

    public Task<string> SendCommandAsync(string type, string? node = null)
        => SendCommandCoreAsync(type, node, Guid.NewGuid().ToString("N"), null);

    public async Task<string> PreviewCloudAsync()
    {
        if (!IsRunning || ActiveVersion?.Id != "dawn" || ActiveVersion.DevelopmentProtocol != true ||
            SessionDirectory is null || SourceDirectory is null)
            throw new InvalidOperationException("云海预览需要正在运行的晨岛开发会话。");
        var session = SessionDirectory;
        var source = SourceDirectory;
        var processId = ProcessId;
        var id = Guid.NewGuid().ToString("N");
        var hash = await Task.Run(() => CloudPreviewPreparation.Stage(source, session, id));
        if (!IsRunning || ProcessId != processId || SessionDirectory != session || SourceDirectory != source)
            throw new InvalidOperationException("会话已改变，未发送云海预览。");
        return await SendCommandCoreAsync("preview-cloud", null, id, hash);
    }

    private async Task<string> SendCommandCoreAsync(string type, string? node, string id, string? cloudSha256)
    {
        if (!IsRunning || SessionDirectory is null) throw new InvalidOperationException(StudioText.Get("NotRunning"));
        var metadata = ReadSharedJson(Path.Combine(SessionDirectory, "session.json"))
            ?? throw new InvalidOperationException(StudioText.Get("ProtocolNotReady"));
        // Older versions of the existing protocol did not promise this field.
        // Do not change navigate/inspect/exit compatibility for the new preview.
        if (cloudSha256 is not null) CloudPreviewFile.ValidateProcess(metadata, ProcessId);
        object payload = cloudSha256 is null ? new { nodeId = node } : new { nodeId = node, cloudSha256 };
        var command = new
        {
            sessionId = metadata.GetProperty("sessionId").GetString(),
            token = metadata.GetProperty("token").GetString(),
            id,
            type,
            payload
        };
        var directory = Path.Combine(SessionDirectory, "commands");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, id + ".tmp");
        var target = Path.Combine(directory, id + ".json");
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(command, StudioManifest.JsonOptions));
        File.Move(temporary, target);
        Report(StudioText.Get("CommandSent") + " " + type + " " + id);
        return id;
    }

    public async Task<bool> StopAsync(bool force = false)
    {
        if (_game is null || _game.HasExited) { UpdateExitCode(); return true; }
        if (force)
        {
            _game.Kill(entireProcessTree: true);
            await _game.WaitForExitAsync();
            UpdateExitCode();
            Report(StudioText.Get("ForceStopped"));
            return true;
        }
        if (ActiveVersion?.DevelopmentProtocol == true && File.Exists(Path.Combine(SessionDirectory!, "session.json")))
            await SendCommandAsync("exit");
        else _game.CloseMainWindow();
        var exited = await Task.WhenAny(_game.WaitForExitAsync(), Task.Delay(TimeSpan.FromSeconds(15)));
        if (!_game.HasExited) { Report(StudioText.Get("StopTimedOut")); return false; }
        await exited;
        UpdateExitCode();
        return true;
    }

    public void UpdateExitCode()
    {
        if (_game is not null && _game.HasExited && ExitCode is null)
        {
            _game.WaitForExit(); // Finish asynchronous stdout/stderr delivery.
            ExitCode = _game.ExitCode;
            Report(StudioText.Get("ProcessExited") + " " + ExitCode);
        }
    }

    public SnapshotInfo Capture(string name)
    {
        if (IsRunning) throw new InvalidOperationException(StudioText.Get("StopBeforeSnapshot"));
        UpdateExitCode();
        if (ExitCode != 0) throw new InvalidOperationException(StudioText.Get("NormalExitRequired"));
        if (SessionDirectory is null || ActiveVersion is null) throw new InvalidOperationException(StudioText.Get("NoSession"));
        return new SnapshotStore(DataRoot).Capture(ActiveVersion.Id, name, Path.Combine(SessionDirectory, "runtime", "Profiles"), Commit);
    }

    public static JsonElement? ReadSharedJson(string path)
        => SharedDiagnosticJson.Read(path);

    // The worker includes initial log creation and synchronous file appends; none may run on the UI thread.
    private Task<string> RunCommandAsync(string file, string directory, string[] arguments, bool report = true)
        => Task.Run(() => RunCommandWorkerAsync(file, directory, arguments, report));

    private async Task<string> RunCommandWorkerAsync(string file, string directory, string[] arguments, bool report)
    {
        var start = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (report) Report("> " + file + " " + string.Join(" ", arguments));
        string? commandLog = null;
        if (report)
        {
            try
            {
                var logDirectory = StudioPaths.Child(DataRoot, "logs");
                Directory.CreateDirectory(logDirectory);
                commandLog = Path.Combine(logDirectory, "command-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".log");
                File.WriteAllText(commandLog, file + " " + string.Join(" ", arguments) + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new IOException(StudioText.Get("CommandLogInitFailed") + " " + error.Message, error);
            }
            Report(commandLog);
        }
        using var process = new Process { StartInfo = start };
        process.Start();
        var output = new StudioCommandOutput(commandLog, line => { if (report) Report(line); }, (path, message) =>
        {
            Volatile.Write(ref _lastCommandLogIssue, new(path, message));
            Report(StudioText.Get("CommandLogIncomplete") + " " + path + " — " + message);
        });
        int exitCode = await output.ReadToCompletionAsync(process).ConfigureAwait(false);
        var result = output.Result;
        var failure = output.DescribeNonzeroExit(exitCode, StudioText.Get("CommandFailed"),
            StudioText.Get("CommandOutputTruncatedLog"), StudioText.Get("CommandOutputTruncatedNoLog"));
        if (failure is not null) throw new InvalidOperationException(failure);
        if (!report && output.ResultTruncated) throw new InvalidDataException("命令查询输出被截断，无法确认结果。");
        return result;
    }

    private static string FindCompiler(string source, string file)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(source, "AuraEngine", ".config", "dotnet-tools.json")));
        var version = manifest.RootElement.GetProperty("tools").GetProperty("dotnet-mgcb").GetProperty("version").GetString()!;
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        var path = Directory.EnumerateFiles(Path.Combine(packages, "dotnet-mgcb", version, "tools"), file, SearchOption.AllDirectories).FirstOrDefault();
        return path ?? throw new FileNotFoundException(StudioText.Get("CompilerMissing"), file);
    }

    private static string PowerShellPath()
    {
        foreach (var segment in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var candidate = Path.Combine(segment, "pwsh.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
    }
}
