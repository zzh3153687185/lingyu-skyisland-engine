


namespace AuraEngine.Sandbox;

public interface ITimeInteracter
{
    public bool TimeFlow { get; }
    double StandardTimeTicks { get; }

    float NormalizedTimeInDay();
    vec4 ParallelShadowColor();
    vec3 ParallelLightDirection();
    vec4 LightmapBaseColor();
    float DayIntensityScale();
}