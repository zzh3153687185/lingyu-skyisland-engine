using AuraEngine.Sandbox.Biomes;
using System;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Sandbox.Biomes;

public abstract class IslandBiome  
{
    public BiomeGeneratePreference GeneratePreference { get; protected init; } = BiomeGeneratePreference.None;

    public required vec2 IslandLocalUV { get; set; }
    public required SeedType Seed { get; set; }

    public virtual void Initialize() { }

    /// <summary>
    /// Generates terrain data for the specified grid coordinates using the provided identifier tables.
    /// </summary>
    /// <param name="tables">The IdTables used to resolve block configs and features during generation. Cannot be null.</param>
    /// <param name="u">The local horizontal grid coordinate for which to generate terrain data. Ranged in [0, 128) and guaranteed to be in this biome.</param>
    /// <param name="v">The local vertical grid coordinate for which to generate terrain data. Ranged in [0, 128) and guaranteed to be in this biome.</param>
    /// <returns>A CellData object representing the generated terrain at the specified coordinates.</returns>
    public abstract CellData GenerateTerrain(IdTables tables, int u, int v);

    /// <summary>
    /// Gives the whole map to prepare for terrain generating. <br/>
    /// Gets the metadata at (x, y) by access index x + y * BlockChunk.CHUNK_SIZE <br/>
    /// Guaranteed that every metadata in cell of this biome is already initialized and is same,<br/>
    /// And metadata is different to any each other cell of other biome.
    /// </summary>
    /// <param name="map"></param>
    /// <exception cref="NotImplementedException"></exception>
    public virtual void Prepare(ReadOnlySpan<CellData> map)
    { 
    }
} 
