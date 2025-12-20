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
        return new vec3(0, -distsq * _intensity * area.Width * area.Height, 0);
    }
}