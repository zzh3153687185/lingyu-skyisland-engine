using AuraEngine.Sandbox.Islands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Utilities;

public static class TerrainUtil
{
    public readonly struct BiomesGenerateSettings(
        bool includeAllBiomes = true, float minimumDistance = 42f, int biomeCount = 7
    )
    {
        /// <summary>
        /// If true, all biomes in the list will be included in the generation. If false, may only some of them will be chosen randomly from the list.
        /// </summary>
        public readonly bool IncludeAllBiomes = includeAllBiomes;

        /// <summary>
        /// Minimum distance between biomes. 
        /// </summary>
        public readonly float MinimumDistance = minimumDistance;

        public readonly int BiomeCount = biomeCount;
    }
    public readonly struct DistortSettings(
        float frequency = 0.01f, float amplitude = 5f, int octaves = 4, float lacunarity = 2f, float persistence = 0.5f
    )
    {
        /// <summary>
        /// Frequency controls the scale of the noise. Higher frequency means more rapid changes in the noise value.
        /// </summary>
        public readonly float Frequency = frequency;
        /// <summary>
        /// Amplitude controls the maximum displacement applied to the coordinates.
        /// </summary>
        public readonly float Amplitude = amplitude;
        /// <summary>
        /// Number of octaves to use. More octaves add more detail but increase computation time.
        /// </summary>
        public readonly int Octaves = octaves;
        /// <summary>
        /// Lacunarity controls the frequency of each octave. Each octave's frequency is equal to the previous octave's frequency multiplied by lacunarity.
        /// </summary>
        public readonly float Lacunarity = lacunarity;
        /// <summary>
        /// Persistence controls the amplitude of each octave. Each octave's amplitude is equal to the previous octave;s amplitude multiplied by amplitude.
        /// </summary>
        public readonly float Persistence = persistence;
    }
    public static vec2i Distort(SeedType chunkSeed, vec2i position, DistortSettings? settings = null)
    {
        if (!settings.HasValue) settings = new(0.01f);
        vec2 pos = position.ToVector2();
        // use distort transform in settings to relocate position
        float freq = settings.Value.Frequency;
        float amp = settings.Value.Amplitude;
        float lac = settings.Value.Lacunarity;
        float per = settings.Value.Persistence;
        float x = pos.X, y = pos.Y;
        float nx = x, ny = y;
        float a = amp, f = freq;
        for (int i = 0; i < settings.Value.Octaves; i++)
        {
            nx += a * (PerlinNoise2D(new vec2((x + chunkSeed.Bits(0, 12)) * f, (y + chunkSeed.Bits(12, 24)) * f)) - 0.5f);
            ny += a * (PerlinNoise2D(new vec2((x + 10000 + chunkSeed.Bits(24, 36)) * f, (y + 10000 + chunkSeed.Bits(36, 48)) * f)) - 0.5f);
            a *= per; f *= lac;
        }
        return new((int)MathF.Round(nx), (int)MathF.Round(ny));
    }
    public static float PerlinNoise2D(vec2 pos)
    {
        int x0 = (int)MathF.Floor(pos.X);
        int x1 = x0 + 1;
        int y0 = (int)MathF.Floor(pos.Y);
        int y1 = y0 + 1;
        float sx = pos.X - x0;
        float sy = pos.Y - y0;
        float n0, n1, ix0, ix1, value;
        n0 = Gradient(x0, y0, pos.X, pos.Y);
        n1 = Gradient(x1, y0, pos.X, pos.Y);
        ix0 = Lerp(n0, n1, Fade(sx));
        n0 = Gradient(x0, y1, pos.X, pos.Y);
        n1 = Gradient(x1, y1, pos.X, pos.Y);
        ix1 = Lerp(n0, n1, Fade(sx));
        value = Lerp(ix0, ix1, Fade(sy));
        return (value + 1) / 2; // Normalize to [0, 1]
    }

    private static int Hash(int x, int y)
    {
        unchecked
        {
            int hash = 998244353;
            hash = (hash ^ x) * 16777619;
            hash = (hash ^ y) * 16777619;
            hash ^= (hash >> 13);
            hash *= 0x5bd1e995;
            hash ^= (hash >> 15);
            return hash;
        }
    }

    private static float Gradient(int ix, int iy, float x, float y)
    {
        // Generate a pseudo-random gradient vector based on the grid coordinates
        int hash = Hash(ix, iy);
        // Use hash to pick an angle
        float angle = (hash & 0xFFFF) / (float)0xFFFF * MathF.PI * 2f;
        float gx = MathF.Cos(angle);
        float gy = MathF.Sin(angle);
        // Compute the distance vector
        float dx = x - ix;
        float dy = y - iy;
        // Return the dot product
        return gx * dx + gy * dy;
    }
    private static float Fade(float t)
    {
        // Perlin's improved fade function: 6t^5 - 15t^4 + 10t^3
        return t * t * t * (t * (t * 6 - 15) + 10);
    }

    /// <summary>
    /// Random generating value in [value * (1-scale), value * (1+scale)] based on seed.
    /// </summary>
    /// <param name="seed"></param>
    /// <param name="value"></param>
    /// <param name="scale"></param>
    /// <returns></returns>
    internal static float Fluctuate(long seed, float value, float scale)
    {
        return value * Lerp(1 - scale, 1 + scale, MathF.Sin(((seed & 0xFFFF) ^ 0x0822) * MathF.PI) * 0.5f + 0.5f);
    }

    /// <summary>
    /// Randomly generate biomes in a circle with given radius with given settings. <br/>
    /// Biomes are not initialized and you need to initialize them later.
    /// </summary>
    /// <param name="radius"></param>
    /// <param name="rng"></param>
    /// <param name="biomeTypes"></param>
    /// <param name="settings"></param>
    /// <returns></returns>
    internal static IslandBiome[] RandBiomesInCircle(int radius, SeedType rng, (Type type, int weight)[] biomeTypes, BiomesGenerateSettings settings)
    {
        IslandBiome[] result = new IslandBiome[settings.BiomeCount];
        vec2[] locations = new vec2[settings.BiomeCount];
        float mind = settings.MinimumDistance;
        int totalWeight = 0;
        for(int i = 0; i < biomeTypes.Length; i++) totalWeight += biomeTypes[i].weight;
        SeedType a = rng.Bits(0, 16), b = rng.Bits(16, 32), c = rng.Bits(32, 48);
        for (int i = 0; i < settings.BiomeCount; i++)
        {  
            vec2 candidate;
            bool valid;
            int attempts = 0;
            do
            {
                float angle = 2 * MathF.PI * ((a + i * 65521 + attempts * 1237) % 65536) / 65536f;
                float dist = radius * MathF.Sqrt(((b + i * 32749 + attempts * 4561) % 65536) / 65536f);
                candidate = new vec2(MathF.Cos(angle) * dist, MathF.Sin(angle) * dist);
                valid = true;
                for (int j = 0; j < i; j++)
                {
                    if ((candidate - locations[j]).Length() < mind)
                    {
                        valid = false;
                        break;
                    }
                }
                attempts++;
            } while (!valid && attempts < 16); 

            locations[i] = candidate;
            int biomeIdx, rand;
            if (settings.IncludeAllBiomes)
            {
                rand = (int)(i * totalWeight * 1.0f / settings.BiomeCount);
            }
            else
            { 
                rand = (int)(c % totalWeight);
            } 
            int sum = 0;
            biomeIdx = 0;
            for (int j = 0; j < biomeTypes.Length; j++)
            {
                sum += biomeTypes[j].weight;
                if (rand < sum)
                {
                    biomeIdx = j;
                    break;
                }
            }

            result[i] = (IslandBiome)Activator.CreateInstance(biomeTypes[biomeIdx].type)!;
            result[i].IslandUV = locations[i];
            a = (a * 1103515245 + 12345) & 0xFFFF;
            b = (b * 1103515245 + 12345) & 0xFFFF;
            c = (c * 1103515245 + 12345) & 0xFFFF;
        }
        return result;
    }
}
