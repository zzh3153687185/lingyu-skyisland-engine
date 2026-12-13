using System;

namespace AuraEngine.Demo.Dawn.Runtime;

internal readonly record struct DawnAttackPose(
    int Direction, int BodyFrame, vec2 Shoulder, vec2 Elbow, vec2 Hand, vec2 WeaponTip, float TrailOpacity);

internal static class DawnAttackMotion
{
    public const float Duration = .30f;

    internal static int DirectionIndex(vec2 direction)
    {
        if (MathF.Abs(direction.X) > MathF.Abs(direction.Y)) return direction.X >= 0 ? 0 : 2;
        return direction.Y >= 0 ? 1 : 3;
    }

    internal static DawnAttackPose Sample(vec2 direction, float remaining, bool armed)
    {
        float t = Math.Clamp(1 - remaining / Duration, 0, 1);
        int facing = DirectionIndex(direction);
        float angle = MathF.Atan2(direction.Y, direction.X);
        float strike = Math.Clamp(t / .62f, 0, 1);
        float recover = Math.Clamp((t - .62f) / .38f, 0, 1);
        float sweep = -1.10f + 2.1f * Ease(strike) - .80f * Ease(recover);
        float extension = MathF.Sin(t * MathF.PI);
        float swingAngle = angle + sweep;
        var swing = new vec2(MathF.Cos(swingAngle), MathF.Sin(swingAngle));
        var shoulder = new vec2((facing == 2 ? -.22f : .22f), -.99f);
        var hand = shoulder + new vec2(swing.X, swing.Y * .65f) * (.31f + .34f * extension);
        var elbow = (shoulder + hand) * .5f + new vec2(-swing.Y, swing.X) * (.13f - .06f * extension);
        var tip = hand + new vec2(swing.X, swing.Y * .74f) * (armed ? .57f : .07f);
        int bodyFrame = t < .22f ? 1 : t < .66f ? 2 : t < .87f ? 4 : 0;
        return new DawnAttackPose(facing, bodyFrame, shoulder, elbow, hand, tip, Math.Clamp(1 - t / .72f, 0, 1));
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);
}
