using System;

namespace AuraEngine.Sandbox;

public readonly struct WorldSeed
{
    public SeedType ChunkSeed { get; init; }
    public SeedType EntitySeed { get; init; }
    public SeedType LootSeed { get; init; }

    public WorldSeed()
    {
        this.ChunkSeed = (SeedType)Environment.TickCount;
        this.EntitySeed = (SeedType)Environment.TickCount ^ 0x192837465ABCDE0F;
        this.LootSeed = (SeedType)Environment.TickCount ^ 0xF9F8F7F6A5A4A3A2;
    }
}