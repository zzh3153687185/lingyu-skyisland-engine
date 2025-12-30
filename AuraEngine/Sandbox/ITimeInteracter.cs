

namespace AuraEngine.Sandbox;

public interface ITimeInteracter
{
    public bool TimeFlow { get; }
    double StandardTimeTicks { get; }

    double NormalizedTimeInDay();
    vec4 ParallelShadowColor();
    vec3 ParallelLightDirection();
}