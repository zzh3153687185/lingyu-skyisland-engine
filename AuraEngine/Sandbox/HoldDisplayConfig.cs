namespace AuraEngine.Sandbox;

public readonly struct HoldDisplayConfig
{
    public float Scale { get; init; } = 1.0f;
    public float Rotation { get; init; } = 0.0f;
    public vec2 Offset { get; init; } = vec2.Zero;

    public HoldDisplayConfig() { }
}
