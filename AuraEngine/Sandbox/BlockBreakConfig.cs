using Microsoft.Xna.Framework.Audio;

namespace AuraEngine.Sandbox;

public readonly struct BlockBreakConfig
{
    public BlockBreakConfig() { }

    public SoundEffect? BreakSound { get; init; }
    public float BreakSoundPitchLow { get; init; } = 0;
    public float BreakSoundPitchHigh { get; init; } = 0;
}
