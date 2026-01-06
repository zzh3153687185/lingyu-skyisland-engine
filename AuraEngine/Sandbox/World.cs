using AuraEngine.Profile;

namespace AuraEngine.Sandbox;

public class World : IWorldBufferProvider
{
    public FileBuffer Files { get; private init; } = new FileBuffer();

    public WorldSettings Settings { get; private init; }
    public IdTables WorldTables { get; private init; }
    public TickEventRegistery GameTicks { get; private init; }

    public WorldGlobalData GlobalData { get; private init; }
    public WorldBuffer DataBuffers { get; private init; }

    /// <summary>
    /// Load a new world instance with the specified directory. This method blocks current thread in loading.
    /// </summary>
    /// <param name="directory"></param>
    public World(string directory)
    {
        this.GameTicks = new TickEventRegistery(this);
        this.Settings = WorldSettings.LoadFromFile(directory);
        this.GlobalData = WorldGlobalData.LoadFromFile(this);
        this.DataBuffers = new WorldBuffer(this);
        this.WorldTables = new IdTables(this);
        this.WorldTables.Initialize();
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
        this.DataBuffers = new WorldBuffer(this);
        this.WorldTables = new IdTables(this);
        this.WorldTables.Initialize();
        this.GlobalData = new WorldGlobalData(this);
        this.GlobalData.Save();
        this.GameTicks.Start();
    }

    public bool Disposed { get; private set; } = false;

    IIdTables IWorldBufferProvider.IdTable => this.WorldTables;
    ITimeInteracter IWorldBufferProvider.TimeInteracter => this.GlobalData.TimeManager;
    IBlockChunkBuffer IWorldBufferProvider.ChunkBuffer => this.DataBuffers.Chunk;
    IContainerBuffer IWorldBufferProvider.ContainerBuffer => this.DataBuffers.Container; 
    IEntityBuffer IWorldBufferProvider.EntityBuffer => this.DataBuffers.Entities;

    public void Dispose()
    {
        this.Disposed = true;
        this.Settings.Save();
        this.GlobalData.Save();
        this.Files.SaveAll();
    }
}
