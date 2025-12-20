using System;

namespace AuraEngine.Framework.Physics;

public class DownwardMomentum : MomentumDistribution
{
    private float _intensity;
    public DownwardMomentum(vec2 centre, float intensity, float range)
    {
        this.Centre = centre;
        this.Range = range;
        this._intensity = intensity;
    }

    public override vec3 EstimateSample(rect area)
    {
        float distsq = (this.Centre - area.Centre).LengthSquared();
        float factor = 1.0f / MathF.Max(1f, distsq);
        return new vec3(0, -factor * _intensity * area.Width * area.Height, 0);
    }
}