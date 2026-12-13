using System;

namespace AuraEngine.Demo.Dawn.Runtime;

internal enum DawnAttackStyle { Unarmed, StoneBlade, CopperBlade }

internal static class DawnAttackMotion
{
    internal const float Duration = .32f;

    internal static int DirectionIndex(vec2 direction)
    {
        if (MathF.Abs(direction.X) > MathF.Abs(direction.Y)) return direction.X >= 0 ? 0 : 2;
        return direction.Y >= 0 ? 1 : 3;
    }

    internal static int SpriteIndex(vec2 direction, float remaining, DawnAttackStyle style)
    {
        if (remaining <= 0) return -1;

        int frame = (Duration - remaining) switch
        {
            < .045f => 0,
            < .125f => 1,
            < .225f => 2,
            _ => 3
        };
        return ((int)style * 4 + DirectionIndex(direction)) * 4 + frame;
    }
}
