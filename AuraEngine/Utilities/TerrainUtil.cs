using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Utilities;

public static class TerrainUtil
{
    public readonly struct DistortSettings
    {
        /// <summary>
        /// Frequency controls the scale of the noise. Higher frequency means more rapid changes in the noise value.
        /// </summary>
        public readonly float Frequency;
        /// <summary>
        /// Amplitude controls the maximum displacement applied to the coordinates.
        /// </summary>
        public readonly float Amplitude;
        /// <summary>
        /// Number of octaves to use. More octaves add more detail but increase computation time.
        /// </summary>
        public readonly int Octaves;
        /// <summary>
        /// Lacunarity controls the frequency of each octave. Each octave's frequency is equal to the previous octave's frequency multiplied by lacunarity.
        /// </summary>
        public readonly float Lacunarity;
        /// <summary>
        /// Persistence controls the amplitude of each octave. Each octave's amplitude is equal to the previous octave;s amplitude multiplied by amplitude.
        /// </summary>
        public readonly float Persistence;
        public DistortSettings(float frequency = 0.01f, float amplitude = 5f, int octaves = 4, float lacunarity = 2f, float persistence = 0.5f)
        {
            Frequency = frequency;
            Amplitude = amplitude;
            Octaves = octaves;
            Lacunarity = lacunarity;
            Persistence = persistence;
        }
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
            nx += a * (PerlinNoise2D(new vec2((x + chunkSeed) * f, (y + chunkSeed) * f)) - 0.5f);
            ny += a * (PerlinNoise2D(new vec2((x + 10000 + chunkSeed) * f, (y + 10000 + chunkSeed) * f)) - 0.5f);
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
}
