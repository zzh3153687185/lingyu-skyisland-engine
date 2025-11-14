using AuraEngine.Profile;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace AuraEngine.Sandbox;

public class World
{
    public FileBuffer Files { get; private init; } = new FileBuffer();

    public WorldSettings Settings { get; private set; }
    public IdTables WorldTable { get; private set; }

    public WorldBuffer GeneratingBuffers { get; private set; }

    /// <summary>
    /// Load a new world instance with the specified directory. This method blocks current thread in loading.
    /// </summary>
    /// <param name="directory"></param>
    public World(string directory)
    {
        this.Settings = WorldSettings.LoadFromFile(directory);
        this.GeneratingBuffers = new WorldBuffer(this);
        this.WorldTable = new IdTables(this);
        this.WorldTable.Initialize();
    }

    /// <summary>
    /// Create a new world instance with the specified settings. This method blocks current thread in saving.
    /// </summary>
    /// <param name="settings"></param>
    public World(WorldSettings settings)
    {
        this.Settings = settings;
        this.Settings.Save();
        GlobalProfile.Instance.LastPlayedWorld = settings.DirectoryName;
        this.GeneratingBuffers = new WorldBuffer(this);
        this.WorldTable = new IdTables(this);
    }

    public bool Disposed { get; private set; } = false;

    public void Dispose()
    {
        Disposed = true;
        Files.SaveAll();
    }
}
