using AuraEngine.Sandbox.Biomes;
using AuraEngine.Sandbox.Blocks;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox.Islands;

public class SpawnIsland() : IslandTemplate(typeof(SpawnIslandData), 0)
{
    private class SpawnIslandData : IIslandData
    {
        public IDType TemplateId { get; set; }
        public SeedType Seed { get; set; } 
        private IslandBiome[]? _biomes;

        IReadOnlyList<IslandBiome> IIslandData.Biomes
        {
            get
            {
                if (this._biomes != null) return this._biomes;
                int radius = (int)TerrainUtil.Fluctuate(this.Seed, BlockChunk.CHUNK_SIZE * 2.2f    , 0.16f);
                this._biomes = TerrainUtil.RandBiomesInCircle(
                    radius, this.Seed, [
                        (typeof(GrasslandBiome), 3),
                        (typeof(ForestBiome), 2),
                        (typeof(LakeBiome), 1),
                        (typeof(DuneBiome), 2),
                    ],
                    new TerrainUtil.BiomesGenerateSettings(
                        includeAllBiomes: true,
                        minimumDistance: 42,
                        biomeCount: 48
                    )
                );
                return this._biomes;
            }
        }

        public SpawnIslandData(SeedType seed, IDType id)
        {
            this.Seed = seed;
            this.TemplateId = id;
        }
        [Obsolete("For json serialize only.")]
        public SpawnIslandData() { }
    }

    public override IIslandData CreateIslandData(World world, SeedType seed)
    {
        return new SpawnIslandData(seed, this.GetId(world.WorldTables));
    }

    public override CellData[] Generate(IdTables tables, IIslandData data, int s, int t)
    {
        SeedType seed = data.Seed;
        CellData[] map = new CellData[BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE];

        int centreX = BlockChunk.CHUNK_SIZE / 2, centreY = BlockChunk.CHUNK_SIZE / 2;
        int radius = (int)TerrainUtil.Fluctuate(seed, BlockChunk.CHUNK_SIZE * 2.2f, 0.16f);

        var biomes = data.Biomes;
        IDType shift = IDType.MaxValue >> 1;
        IDType air = new VoidTerrain().GetId(tables);

        Parallel.For(0, BlockChunk.CHUNK_SIZE, dy =>
        {
            for (int dx = 0; dx < BlockChunk.CHUNK_SIZE; dx++)
            {
                int x = s * BlockChunk.CHUNK_SIZE + dx - centreX, y = t * BlockChunk.CHUNK_SIZE + dy - centreY;
                (x, y) = TerrainUtil.Distort(
                    seed, new vec2i(x, y),
                    new TerrainUtil.DistortSettings(
                        frequency: 0.02f,
                        amplitude: 42f,
                        octaves: 4,
                        lacunarity: 2.0f,
                        persistence: 0.5f
                    )
                );
                if (x * x + y * y <= radius * radius)
                {
                    // find the nearest biome 
                    IslandBiome biome = biomes[0];
                    int idx = 0;
                    vec2 cur = new(x, y);
                    for (int i = 1; i < biomes.Count; i++)
                    {
                        if ((cur - biomes[i].IslandLocalUV).LengthSquared() < (cur - biome.IslandLocalUV).LengthSquared())
                        {
                            biome = biomes[i];
                            idx = i;
                        }
                    }

                    map[dx | (dy << BlockChunk.CHUNK_SIZE_BIT)] = new()
                    {
                        Terrain = (IDType)(x + shift),
                        Overlay = (IDType)(y + shift),
                        Metadata = idx
                    };
                }
                else
                {
                    map[dx | (dy << BlockChunk.CHUNK_SIZE_BIT)].Metadata = -1;
                }
            }
        });
        Parallel.ForEach(biomes, biome =>
        {
            biome.Prepare(tables, map.AsSpan());
        });

        Parallel.For(0, BlockChunk.CHUNK_SIZE, dy =>
        {
            for (int dx = 0; dx < BlockChunk.CHUNK_SIZE; dx++)
            {
                CellData cell = map[dx | (dy << BlockChunk.CHUNK_SIZE_BIT)];
                int biomeId = cell.Metadata;
                if (biomeId < 0 || biomeId >= biomes.Count)
                {
                    map[dx | (dy << BlockChunk.CHUNK_SIZE_BIT)] = CellData.Void;
                    continue;
                }
                int x = cell.Terrain - shift, y = cell.Overlay - shift;
                map[dx | (dy << BlockChunk.CHUNK_SIZE_BIT)] = biomes[biomeId].GenerateTerrain(
                    tables, 
                    new vec2i(x, y), 
                    new vec2i(dx + s * BlockChunk.CHUNK_SIZE, dy + t * BlockChunk.CHUNK_SIZE)
                );
            }
        });
        return map;
    }
}
