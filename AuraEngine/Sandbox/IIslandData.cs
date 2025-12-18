using AuraEngine.Sandbox.Islands;
using System.Collections.Generic;
using AuraEngine.Sandbox.Biomes;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public interface IIslandData
{
    [JsonIgnore]
    public IReadOnlyList<IslandBiome> Biomes { get; }
    SeedType Seed { get; }
    IDType TemplateId { get; }
}