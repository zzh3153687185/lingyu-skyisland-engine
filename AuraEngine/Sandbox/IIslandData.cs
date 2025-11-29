using AuraEngine.Sandbox.Islands;
using System.Collections.Generic;
using AuraEngine.Sandbox.Biomes;

namespace AuraEngine.Sandbox;

public interface IIslandData
{
    public IReadOnlyList<IslandBiome> Biomes { get; }
    SeedType Seed { get; }
}