using System;

namespace AuraEngine.Sandbox;

public readonly struct WorldSeed
{
    public SeedType ChunkSeed { get; init; }
    public SeedType EntitySeed { get; init; }

    public WorldSeed()
    {
        this.ChunkSeed = (SeedType)Environment.TickCount;
        this.EntitySeed = (SeedType)Environment.TickCount;
    }
}