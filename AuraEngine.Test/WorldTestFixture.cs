using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using System.Reflection;

namespace AuraEngine.Test;

public abstract class WorldTestFixture
{
    private string _root = null!, _previousDirectory = null!;
    private GlobalProfile? _previousGlobal;
    private object? _previousAssemblies;
    private PropertyInfo _assembliesProperty = null!;
    private World? _world;

    [TestInitialize]
    public void Setup()
    {
        _previousDirectory = Environment.CurrentDirectory;
        _previousGlobal = GlobalProfile.Instance;
        _assembliesProperty = GameStates.InitializeData.GetType().GetProperty(nameof(GameStates.IInitializeData.LoadedAssemblies))!;
        _previousAssemblies = _assembliesProperty.GetValue(GameStates.InitializeData);
        _root = Path.Combine(Path.GetTempPath(), "AuraWorld-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Environment.CurrentDirectory = _root;
        GlobalProfile.Instance = new GlobalProfile();
        _assembliesProperty.SetValue(GameStates.InitializeData, new Assembly[] { typeof(World).Assembly });
    }

    [TestCleanup]
    public void Cleanup()
    {
        try { _world?.Dispose(); }
        finally
        {
            _assembliesProperty.SetValue(GameStates.InitializeData, _previousAssemblies);
            GlobalProfile.Instance = _previousGlobal!;
            Environment.CurrentDirectory = _previousDirectory;
            // Only this test's GUID directory is removed; no repository or user profile is touched.
            if (Directory.Exists(_root) && (_world is null || _world.GameTicks.Stop(TimeSpan.FromSeconds(2))))
                Directory.Delete(_root, true);
        }
    }

    protected World CreateWorld(WorldSettings settings) => _world = new World(settings);
}
