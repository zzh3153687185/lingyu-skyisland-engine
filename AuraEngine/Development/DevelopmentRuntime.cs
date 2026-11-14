using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.AssetLoading;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes;
using AuraEngine.Scenes.Worlds;
using AuraEngine.Demo.Dawn.Runtime;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AuraEngine.Development;

/// <summary>Opt-in local diagnostics. Scene changes execute on the game thread; world snapshots on its tick thread.</summary>
public sealed class DevelopmentRuntime : IDisposable
{
    private sealed record Node(Action Enter, Func<bool> IsReady, Action? Leave);
    private sealed class Navigation(string id, string nodeId)
    {
        public string Id { get; } = id;
        public string NodeId { get; } = nodeId;
        public string Phase { get; set; } = "queued";
        public DateTimeOffset StartedUtc { get; } = DateTimeOffset.UtcNow;
    }
    private sealed record Command(string SessionId, string Token, string Id, string Type, CommandPayload? Payload);
    private sealed record CommandPayload(string? NodeId, string? CloudSha256);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, MaxDepth = 32 };
    private static readonly Dictionary<string, Node> Nodes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Action> ContentModes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Func<object?>> Inspectors = new(StringComparer.Ordinal);
    private static readonly List<Action> ShutdownHandlers = new();
    private static DevelopmentRuntime? _current;
    private static bool _started;
    private readonly DevelopmentOptions _options;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly FileStream? _sessionLock;
    private readonly DevelopmentLog? _log;
    private readonly string _originalDirectory;
    private readonly string? _sessionDirectory;
    private readonly string _sessionId = Guid.NewGuid().ToString("N");
    private readonly string _token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly HashSet<string> _inspectorErrors = new(StringComparer.Ordinal);
    private readonly object _stateGate = new();
    private Navigation? _navigation;
    private object? _lastNavigation;
    private object? _worldSnapshot;
    private World? _sampledWorld;
    private Exception? _reportedTickFailure;
    private Dictionary<string, object?> _latestState = new();
    private string _status = "starting";
    private string _nodeId = "main-menu";
    private long _frameCount;
    private long _lastDrawCount;
    private long _drawCount;
    private double _fps;
    private double _lastSampleSeconds;
    private bool _bootRequested;
    private bool _disposed;
    private bool _crashed;
    private bool _stateWriteFailed;
    private bool _shutdownPrepared;

    public static bool IsEnabled => _current?._options.Enabled ?? false;
    public static string? SessionDirectory => _current?._sessionDirectory;
    public static DevelopmentOptions? Options => _current?._options;

    static DevelopmentRuntime()
    {
        RegisterNode("main-menu", EnterMainMenu, () => GameStates.CurrentScene is UIScene);
        RegisterNode("engine-world", EnterEngineWorld, () => GameStates.CurrentScene is WorldScene scene && scene.Data.PlayerController.Entity is not null);
    }

    /// <summary>Register before Start. IsReady and Leave execute on the game update thread.</summary>
    public static void RegisterNode(string id, Action enter, Func<bool> isReady, Action? leave = null)
    {
        if (_started) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryClosed"));
        DevelopmentOptions.ValidateNodeIdentifier(id);
        if (!Nodes.TryAdd(id, new(enter, isReady, leave))) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryDuplicate"));
    }

    /// <summary>Normal player entry, e.g. --content-mode dawn; no developer session or IPC is created.</summary>
    public static void RegisterContentMode(string id, Action enter)
    {
        if (_started) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryClosed"));
        DevelopmentOptions.ValidateIdentifier(id);
        if (!ContentModes.TryAdd(id, enter)) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryDuplicate"));
    }

    /// <summary>Callbacks execute on the game thread and must return bounded, serializable snapshots.</summary>
    public static void RegisterInspector(string id, Func<object?> snapshot)
    {
        if (_started) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryClosed"));
        DevelopmentOptions.ValidateIdentifier(id);
        if (!Inspectors.TryAdd(id, snapshot)) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryDuplicate"));
    }

    /// <summary>Save content-module state on normal exit, including player mode and window close.</summary>
    public static void RegisterShutdownHandler(Action save)
    {
        if (_started) throw new InvalidOperationException(DevelopmentLocalization.Get("RegistryClosed"));
        ShutdownHandlers.Add(save);
    }

    public static DevelopmentRuntime Start(string[] arguments)
    {
        if (_started) throw new InvalidOperationException(DevelopmentLocalization.Get("RuntimeAlreadyStarted"));
        DevelopmentOptions options = DevelopmentOptions.Parse(arguments);
        if (options.Enabled && !Nodes.ContainsKey(options.NodeId)) throw new ArgumentException(string.Format(DevelopmentLocalization.Get("UnknownNode"), options.NodeId));
        if (options.ContentMode is not null && !ContentModes.ContainsKey(options.ContentMode)) throw new ArgumentException(string.Format(DevelopmentLocalization.Get("UnknownContentMode"), options.ContentMode));
        DevelopmentRuntime runtime = new(options);
        _current = runtime;
        _started = true;
        return runtime;
    }

    private DevelopmentRuntime(DevelopmentOptions options)
    {
        _options = options;
        _originalDirectory = Environment.CurrentDirectory;
        if (options.Enabled)
        {
            _sessionDirectory = options.SessionDirectory!;
            Directory.CreateDirectory(_sessionDirectory);
            if (File.Exists(Path.Combine(_sessionDirectory, "session.json"))) throw new InvalidOperationException(DevelopmentLocalization.Get("SessionAlreadyUsed"));
            string runtimeDirectory = Path.Combine(_sessionDirectory, "runtime");
            if (!Directory.Exists(Path.Combine(runtimeDirectory, "Content"))) throw new DirectoryNotFoundException(DevelopmentLocalization.Get("ContentMissing"));
            _sessionLock = new FileStream(Path.Combine(_sessionDirectory, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            try
            {
                Directory.CreateDirectory(Path.Combine(_sessionDirectory, "commands"));
                Directory.CreateDirectory(Path.Combine(_sessionDirectory, "responses"));
                Environment.CurrentDirectory = runtimeDirectory;
                _log = new DevelopmentLog(_sessionDirectory, _sessionId);
                WriteAtomic(Path.Combine(_sessionDirectory, "session.json"), new
                {
                    schemaVersion = 1, sessionId = _sessionId, token = _token, processId = Environment.ProcessId,
                    timestampUtc = DateTimeOffset.UtcNow, version = options.VersionId, initialNodeId = options.NodeId,
                    runtimeDirectory, nodes = Nodes.Keys.OrderBy(id => id).ToArray(), contentMode = options.ContentMode
                });
                _log.Write("information", "session.started", options.VersionId);
                _latestState = new()
                {
                    ["schemaVersion"] = 1, ["sessionId"] = _sessionId, ["timestampUtc"] = DateTimeOffset.UtcNow,
                    ["processId"] = Environment.ProcessId, ["status"] = _status, ["version"] = options.VersionId,
                    ["nodeId"] = _nodeId, ["scene"] = null, ["fps"] = 0, ["managedMemoryBytes"] = GC.GetTotalMemory(false),
                    ["inspectors"] = new { }, ["nodes"] = Nodes.Keys.OrderBy(id => id).ToArray()
                };
                PersistState();
            }
            catch
            {
                _log?.Dispose();
                _sessionLock.Dispose();
                Environment.CurrentDirectory = _originalDirectory;
                throw;
            }
        }
        if (options.Enabled || options.ContentMode is not null)
        {
            GameStates.AfterUpdate += OnAfterUpdate;
            GameStates.BeforeDraw += OnBeforeDraw;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }
    }

    public static void ReportException(Exception exception, string category = "application")
    {
        if (_current?._log is DevelopmentLog log) log.Write("error", category, exception.Message, exception);
        else Console.Error.WriteLine(exception.ToString());
    }
    public static void Log(string category, string message) => _current?._log?.Write("information", category, message);
    private void OnBeforeDraw(GameTime time) => _drawCount++;

    private void OnAfterUpdate(GameTime time)
    {
        _frameCount++;
        if (GameStates.CurrentScene is LoadingScene loading && loading.LoadingFailure is Exception loadingFailure)
            throw loadingFailure;
        if (GameStates.CurrentScene is UIScene && !_bootRequested)
        {
            _bootRequested = true;
            if (_options.Enabled) _navigation ??= new("startup", _options.NodeId);
            else if (_options.ContentMode is string mode) ContentModes[mode]();
        }
        if (!_options.Enabled) return;
        if (_status is not ("stopping" or "crashed")) _status = _bootRequested ? "running" : "loading";
        AdvanceNavigation();
        PollCommands();
        double now = _clock.Elapsed.TotalSeconds;
        if (now - _lastSampleSeconds >= 0.5)
        {
            _fps = (_drawCount - _lastDrawCount) / (now - _lastSampleSeconds);
            _lastDrawCount = _drawCount;
            _lastSampleSeconds = now;
            QueueWorldSnapshot();
            PublishState();
        }
    }

    private void AdvanceNavigation()
    {
        Navigation? navigation = _navigation;
        if (navigation is null) return;
        try
        {
            if (DateTimeOffset.UtcNow - navigation.StartedUtc > TimeSpan.FromSeconds(60)) throw new TimeoutException(DevelopmentLocalization.Get("NavigationTimeout"));
            if (!_bootRequested) return;
            if (navigation.Phase == "queued")
            {
                if (GameStates.CurrentScene is not UIScene)
                {
                    if (Nodes.TryGetValue(_nodeId, out Node? current)) current.Leave?.Invoke();
                    if (GameStates.CurrentScene.Data is IWorldSceneData world) GameStates.ChangeScene(new SavingScene(world.World));
                    else EnterMainMenu();
                    navigation.Phase = "returning-to-menu";
                    return;
                }
                navigation.Phase = "entering";
            }
            if (navigation.Phase == "returning-to-menu")
            {
                if (GameStates.CurrentScene is not UIScene) return;
                navigation.Phase = "entering";
            }
            if (navigation.Phase == "entering")
            {
                Nodes[navigation.NodeId].Enter();
                navigation.Phase = "waiting-for-node";
                return;
            }
            if (navigation.Phase == "waiting-for-node" && Nodes[navigation.NodeId].IsReady())
            {
                _nodeId = navigation.NodeId;
                FinishNavigation(navigation, "complete", null);
            }
        }
        catch (Exception exception)
        {
            ReportException(exception, "navigation");
            FinishNavigation(navigation, "error", exception.Message);
        }
    }

    private void FinishNavigation(Navigation navigation, string status, string? error)
    {
        _lastNavigation = new { id = navigation.Id, nodeId = navigation.NodeId, status, error, timestampUtc = DateTimeOffset.UtcNow };
        WriteResponse(navigation.Id, status, error);
        _log?.Write(status == "error" ? "error" : "information", "navigation." + status, navigation.NodeId);
        _navigation = null;
    }

    private void PollCommands()
    {
        try
        {
            foreach (string path in Directory.EnumerateFiles(Path.Combine(_sessionDirectory!, "commands"), "*.json").OrderBy(path => path, StringComparer.Ordinal).Take(8))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                try
                {
                    DevelopmentOptions.ValidateIdentifier(id);
                    FileInfo file = new(path);
                    if (file.Length > 16 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException(DevelopmentLocalization.Get("CommandInvalid"));
                    Command command = JsonSerializer.Deserialize<Command>(File.ReadAllText(path), JsonOptions) ?? throw new InvalidDataException(DevelopmentLocalization.Get("CommandInvalid"));
                    if (command.SessionId != _sessionId || command.Id != id || command.Token != _token) throw new InvalidDataException(DevelopmentLocalization.Get("CommandInvalid"));
                    if (File.Exists(Path.Combine(_sessionDirectory!, "responses", id + ".json")))
                    {
                        _log?.Write("error", "command.duplicate", id);
                        continue; // Preserve the existing receipt and never repeat side effects.
                    }
                    switch (command.Type)
                    {
                        case "navigate":
                            if (_navigation is not null) throw new InvalidOperationException(DevelopmentLocalization.Get("NavigationPending"));
                            string nodeId = command.Payload?.NodeId ?? string.Empty;
                            if (!Nodes.ContainsKey(nodeId)) throw new ArgumentException(string.Format(DevelopmentLocalization.Get("UnknownNode"), nodeId));
                            _navigation = new(command.Id, nodeId);
                            WriteResponse(command.Id, "queued", null);
                            break;
                        case "inspect":
                            PublishState();
                            WriteResponse(command.Id, "complete", null);
                            break;
                        case "preview-cloud":
                            var dawn = DawnModule.Current;
                            var scene = GameStates.CurrentScene?.Data as IWorldSceneData;
                            CloudPreviewFile.EnsureReady(_options.Enabled, _options.VersionId, _status, _navigation is not null,
                                GameStates.IsSceneChangePending, dawn is { Initialized: true } && scene is not null &&
                                ReferenceEquals(dawn.SceneData, scene) && !scene.World.Disposed);
                            var preview = CloudPreviewFile.ReadStaged(_sessionDirectory!, command.Id, command.Payload?.CloudSha256 ?? "");
                            CloudPreviewFile.ApplyAndAcknowledge(() => dawn!.PreviewCloud(preview), () =>
                            {
                                _log?.Write("information", "cloud-preview.applied", command.Id + " " + command.Payload!.CloudSha256);
                                WriteResponse(command.Id, "complete", null);
                            });
                            break;
                        case "exit":
                            _status = "stopping";
                            PrepareExit();
                            PublishState();
                            WriteResponse(command.Id, "complete", null);
                            GameStates.ExitGame();
                            return;
                        default: throw new InvalidDataException(DevelopmentLocalization.Get("UnknownCommand"));
                    }
                }
                catch (Exception exception)
                {
                    ReportException(exception, "command");
                    try { DevelopmentOptions.ValidateIdentifier(id); WriteResponse(id, exception is CloudPreviewOutcomeUnknownException ? "outcome-unknown" : "error", exception.Message); }
                    catch (ArgumentException) { }
                }
                finally { File.Delete(path); }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { ReportException(exception, "command.io"); }
    }

    private void QueueWorldSnapshot()
    {
        if (GameStates.CurrentScene.Data is not IWorldSceneData scene)
        {
            _sampledWorld = null;
            Volatile.Write(ref _worldSnapshot, null);
            return;
        }
        World world = scene.World;
        _sampledWorld = world;
        if (world.GameTicks.Failure is Exception failure)
        {
            if (!ReferenceEquals(_reportedTickFailure, failure))
            {
                _reportedTickFailure = failure;
                ReportException(failure, "world.tick-stopped");
            }
            Volatile.Write(ref _worldSnapshot, new
            {
                sampledAtUtc = DateTimeOffset.UtcNow, directory = world.Settings.DirectoryName,
                tickStopped = true, error = failure.Message
            });
            return;
        }
        world.GameTicks.RegisterOnce(_ =>
        {
            try
            {
                if (world.Disposed || !ReferenceEquals(Volatile.Read(ref _sampledWorld), world)) return;
                var player = scene.PlayerController.Entity?.Data;
                object snapshot = new
                {
                    sampledAtUtc = DateTimeOffset.UtcNow, directory = world.Settings.DirectoryName,
                    displayName = world.Settings.DisplayName, difficulty = world.Settings.Difficulty.ToString(),
                    ticks = world.GlobalData.WorldStandardTimeTicks, timeFlow = world.GlobalData.TimeFlow,
                    player = player is null ? null : new
                    {
                        x = player.Location.X, y = player.Location.Y, hp = player.HP, maxHp = player.MaxHP,
                        status = player.Status.ToString(), direction = player.MoveDirection
                    }
                };
                if (ReferenceEquals(Volatile.Read(ref _sampledWorld), world)) Volatile.Write(ref _worldSnapshot, snapshot);
            }
            catch (Exception exception) { ReportException(exception, "inspector.world"); }
        });
    }

    private void PublishState()
    {
        Dictionary<string, object?> snapshots = new(StringComparer.Ordinal)
        {
            ["world"] = Volatile.Read(ref _worldSnapshot),
            ["loading"] = GameStates.CurrentScene is LoadingScene ? new
            {
                lightContentLoaded = AssetLoadingStates.LightContentLoaded,
                progress = AssetLoadingStates.HeavyLoadingProgress,
                executingMethod = GameStates.InitializeData.ExecutingMethod?.Name
            } : null
        };
        foreach (KeyValuePair<string, Func<object?>> inspector in Inspectors)
        {
            try
            {
                object? snapshot = inspector.Value();
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, JsonOptions);
                if (bytes.Length > 64 * 1024) throw new InvalidDataException(DevelopmentLocalization.Get("StateOversized"));
                snapshots[inspector.Key] = JsonSerializer.Deserialize<JsonElement>(bytes, JsonOptions);
                _inspectorErrors.Remove(inspector.Key);
            }
            catch (Exception exception)
            {
                snapshots[inspector.Key] = new { error = exception.Message };
                if (_inspectorErrors.Add(inspector.Key)) ReportException(exception, "inspector." + inspector.Key);
            }
        }
        lock (_stateGate)
        {
            _latestState = new()
            {
                ["schemaVersion"] = 1, ["sessionId"] = _sessionId, ["timestampUtc"] = DateTimeOffset.UtcNow,
                ["processId"] = Environment.ProcessId, ["status"] = _status, ["version"] = _options.VersionId,
                ["nodeId"] = _nodeId, ["scene"] = GameStates.CurrentScene?.GetType().FullName,
                ["fps"] = Math.Round(_fps, 1), ["managedMemoryBytes"] = GC.GetTotalMemory(false),
                ["uptimeSeconds"] = Math.Round(_clock.Elapsed.TotalSeconds, 2), ["updateCount"] = _frameCount,
                ["nodes"] = Nodes.Keys.OrderBy(id => id).ToArray(), ["inspectors"] = snapshots,
                ["navigation"] = _navigation is null ? _lastNavigation : new { id = _navigation.Id, nodeId = _navigation.NodeId, status = _navigation.Phase, startedUtc = _navigation.StartedUtc },
                ["lastError"] = _log?.LastError, ["logFileFailure"] = _log?.FileStorageFailure
            };
        }
        PersistState();
    }

    private void PersistState(bool loggerDisposed = false)
    {
        if (_sessionDirectory is null) return;
        lock (_stateGate)
        {
            try
            {
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(_latestState, JsonOptions);
                if (bytes.Length > 256 * 1024)
                {
                    _latestState["inspectors"] = new { error = DevelopmentLocalization.Get("StateOversized") };
                    bytes = JsonSerializer.SerializeToUtf8Bytes(_latestState, JsonOptions);
                }
                WriteAtomicBytes(Path.Combine(_sessionDirectory, "state.json"), bytes);
                _stateWriteFailed = false;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                if (!_stateWriteFailed)
                {
                    if (!loggerDisposed) ReportException(exception, "state.write");
                    else
                    {
                        // The log has already been closed; use only the original stderr.
                        try { Console.Error.WriteLine("Could not write final development state: " + exception.Message); }
                        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
                    }
                }
                _stateWriteFailed = true;
            }
        }
    }

    private void WriteResponse(string id, string status, string? error)
        => WriteAtomic(Path.Combine(_sessionDirectory!, "responses", id + ".json"), new { schemaVersion = 1, sessionId = _sessionId, id, status, error, timestampUtc = DateTimeOffset.UtcNow });
    internal static void WriteAtomic(string path, object value) => WriteAtomicBytes(path, JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions));
    private static void WriteAtomicBytes(string path, byte[] bytes)
        => DevelopmentAtomicFile.WriteAllBytes(path, bytes);

    private static void EnterEngineWorld()
    {
        string directory = "studio-engine-world";
        string settings = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directory, "world_settings.json");
        World world = File.Exists(settings) ? new World(directory) : new World(new WorldSettings(directory)
        {
            DisplayName = DevelopmentLocalization.Get("EngineWorldDisplayName"), Difficulty = WorldDifficulty.Balanced,
            Seeds = new WorldSeed { ChunkSeed = 7312026, EntitySeed = 7312026, LootSeed = 7312026 }
        });
        try { GameStates.ChangeScene(new WorldScene(world)); }
        catch { world.Dispose(); throw; }
    }

    private static void EnterMainMenu()
    {
        if (GameStates.CurrentScene is UIScene) return;
        if (GameStates.CurrentScene.Data is IWorldSceneData world) { GameStates.ChangeScene(new SavingScene(world.World)); return; }
        string path = Musics.MusicHeavenAwaits ?? Path.Combine("Content", "Musics", "heaven_awaits.ogg");
        DynamicSong music = new DynamicSongFactory(path).CreateInstance();
        try
        {
            music.Play();
            GameStates.ChangeScene(new UIScene(new MenuMusic(music)));
        }
        catch { music.Dispose(); throw; }
    }

    private sealed record MenuMusic(DynamicSong? BackgroundMusic) : IBackgroundMusicData;

    private void SaveCurrentWorld()
    {
        if (GameStates.CurrentScene?.Data is IWorldSceneData world) world.World.Dispose();
    }

    private void PrepareExit()
    {
        if (_shutdownPrepared) return;
        List<Exception> failures = new();
        foreach (Action save in ShutdownHandlers)
        {
            try { save(); }
            catch (Exception exception) { failures.Add(exception); }
        }
        try { SaveCurrentWorld(); }
        catch (Exception exception) { failures.Add(exception); }
        if (failures.Count > 0) throw new AggregateException(DevelopmentLocalization.Get("ShutdownFailed"), failures);
        _shutdownPrepared = true;
    }

    /// <summary>Call after Run returns and before Game.Dispose, including window-close exits.</summary>
    public void Complete()
    {
        if (_crashed) return;
        PrepareExit();
        _status = "exited";
        DevelopmentLogShutdown.WriteExitAndPublish(_log, _options.VersionId, failure =>
        {
            lock (_stateGate)
            {
                _latestState["status"] = _status;
                _latestState["timestampUtc"] = DateTimeOffset.UtcNow;
                _latestState["logFileFailure"] = failure;
            }
            PersistState();
        });
    }

    public void Fail(Exception exception)
    {
        _crashed = true;
        _status = "crashed";
        _log?.Write("fatal", "session.crashed", exception.Message, exception);
        lock (_stateGate)
        {
            _latestState["status"] = _status;
            _latestState["timestampUtc"] = DateTimeOffset.UtcNow;
            _latestState["lastError"] = _log?.LastError;
            _latestState["logFileFailure"] = _log?.FileStorageFailure;
        }
        PersistState();
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs args) => Fail(args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject?.ToString()));
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args) => ReportException(args.Exception, "task.unobserved");
    private void OnProcessExit(object? sender, EventArgs args)
    {
        // ProcessExit may run on another thread. Never read or mutate a world here.
        if (_status is not ("exited" or "crashed"))
        {
            lock (_stateGate)
            {
                _latestState["status"] = "terminated";
                _latestState["timestampUtc"] = DateTimeOffset.UtcNow;
            }
            PersistState();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        GameStates.AfterUpdate -= OnAfterUpdate;
        GameStates.BeforeDraw -= OnBeforeDraw;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        DevelopmentLogShutdown.DisposeAndPublishFailure(_log, failure =>
        {
            lock (_stateGate)
            {
                _latestState["logFileFailure"] = failure;
                _latestState["timestampUtc"] = DateTimeOffset.UtcNow;
            }
            PersistState(loggerDisposed: true);
        });
        _sessionLock?.Dispose();
        Environment.CurrentDirectory = _originalDirectory;
        _disposed = true;
        _current = null;
    }
}
