using System;

namespace AuraEngine.Sandbox;

public sealed class WorldSettings
{
    public WorldSeed Seeds { get; init; } = new WorldSeed(); 
    public string DisplayName { get; init; } = string.Empty;
    public required string DirectoryName { get; init; } 
}

public struct WorldSeed
{
    public SeedType ChunkSeed { get; init; }

    public WorldSeed() { 
        ChunkSeed = (SeedType)Environment.TickCount;
    }
}