using AuraEngine.Sandbox.Biomes;
using System;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Sandbox.Biomes;

public abstract class IslandBiome  
{
    public BiomeGeneratePreference GeneratePreference { get; protected init; } = BiomeGeneratePreference.None;

    public required vec2 IslandLocalUV { get; set; }
    public required SeedType Seed { get; set; }

    public abstract IDType GenerateGround(IdTables tables, int u, int v);
    public virtual void Initialize() { }
} 
