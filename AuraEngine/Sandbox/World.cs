using AuraEngine.Profile;

namespace AuraEngine.Sandbox;

public class World
{
    public FileBuffer Files { get; private init; } = new FileBuffer();

    public WorldSettings Settings { get; private init; }
    public IdTables WorldTable { get; private init; }
    public TickEventRegistery GameTicks { get; private init; }

    public WorldGlobalData GlobalData { get; private init; }
    public WorldBuffer GeneratingBuffers { get; private init; }

    /// <summary>
    /// Load a new world instance with the specified directory. This method blocks current thread in loading.
    /// </summary>
    /// <param name="directory"></param>
    public World(string directory)
    {
        this.GameTicks = new TickEventRegistery(this);
        this.Settings = WorldSettings.LoadFromFile(directory);
        this.GlobalData = WorldGlobalData.LoadFromFile(this);
        this.GeneratingBuffers = new WorldBuffer(this);
        this.WorldTable = new IdTables(this);
        this.WorldTable.Initialize();
        this.GameTicks.Start();
    }

    /// <summary>
    /// Create a new world instance with the specified settings. This method blocks current thread in saving.
    /// </summary>
    /// <param name="settings"></param>
    public World(WorldSettings settings)
    {
        this.GameTicks = new TickEventRegistery(this);
        this.Settings = settings;
        this.Settings.Save();
        GlobalProfile.Instance?.LastPlayedWorld = settings.DirectoryName;
        GlobalProfile.SaveInstance();
        this.GeneratingBuffers = new WorldBuffer(this);
        this.WorldTable = new IdTables(this);
        this.WorldTable.Initialize();
        this.GlobalData = new WorldGlobalData(this);
        this.GlobalData.Save();
        this.GameTicks.Start();
    }

    public bool Disposed { get; private set; } = false;

    public void Dispose()
    {
        this.Disposed = true;
        this.Settings.Save();
        this.GlobalData.Save();
        this.Files.SaveAll();
    }
}
