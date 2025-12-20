using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework.Physics;

public abstract class MomentumDistribution
{
    public vec2 Centre { get; protected init; }
    public float Range { get; protected init; }
    public abstract vec3 EstimateSample(rect area);
}
