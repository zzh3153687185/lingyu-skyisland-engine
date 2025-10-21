using AuraEngine.Profile;
using System;
using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public class World
{
    public FileBuffer Files { get; private init; } = new FileBuffer();

    public WorldSettings Settings { get; private set; }
    public IdTables WorldTable { get; private set; }

    public WorldBuffer GeneratingBuffers { get; private set; } 

    [Obsolete("For serialization only. Use World(WorldSettings settings) instead.")]
    public World() {
        this.Settings = null!;
        this.WorldTable = null!;
        this.GeneratingBuffers = null!;
    }

    public World(WorldSettings settings)
    {
        this.Settings = settings;
        this.GeneratingBuffers = new WorldBuffer();
        this.WorldTable = new IdTables(this);
    }
}
