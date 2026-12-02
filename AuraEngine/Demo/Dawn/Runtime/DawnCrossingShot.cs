using System;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Visual mix after a committed crossing. No gameplay or save state is advanced here.</summary>
internal readonly record struct DawnCrossingShot(float Vista, float GateScale, float Talisman, bool Arrival)
{
    internal static DawnCrossingShot Sample(float progress, bool reducedMotion)
    {
        float t = Math.Clamp(progress, 0, 1);
        bool arrived = t >= .55f;
        if (reducedMotion) return new(arrived ? 1 : 0, 1, arrived ? 0 : 1, arrived);
        float fade = Math.Clamp((t - .35f) / .40f, 0, 1);
        fade = fade * fade * (3 - 2 * fade);
        return new(fade, 1 + .10f * t, 1 - Math.Clamp(t / .48f, 0, 1), arrived);
    }
}
