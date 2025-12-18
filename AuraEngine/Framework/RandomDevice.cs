using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace AuraEngine.Framework;

public class RandomDevice
{
    public SeedType A { get; set; }
    public SeedType B { get; set; }
    public SeedType C { get; set; }

    [Obsolete("For json deserialize only.")]
    public RandomDevice()
    {
    }

    public RandomDevice(SeedType seed)
    {
        InitializeFromSeed(seed);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void InitializeFromSeed(SeedType seed)
    {
        const SeedType GOLDEN_RATIO = 0x9E3779B97F4A7C15L;
        const SeedType SILVER_RATIO = 0x6A09E667F3BCC909L;
        const SeedType PLATINUM_RATIO = 0xBB67AE8584CAA73BL;

        A = seed ^ GOLDEN_RATIO;
        B = (seed << 21) ^ SILVER_RATIO;
        C = (seed >> 21) ^ PLATINUM_RATIO;

        if ((A | B | C) == 0)
        {
            A = 1;
        }

        for (int i = 0; i < 16; i++)
        {
            NextInternal();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SeedType NextInternal()
    {
        SeedType x = A;
        SeedType y = B;
        SeedType z = C;

        x ^= x << 23;
        x ^= x >> 17;
        x ^= y ^ z;

        A = y;
        B = z;
        C = x;

        return x;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SeedType Next()
    {
        return NextInternal();
    }
}