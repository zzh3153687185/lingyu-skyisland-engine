using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GrassOverlayB : OverlayTemplate
{ 
    public GrassOverlayB() : base(
        Textures.OverlayGrass[1], 
        new(vec2.Zero, Textures.OverlayGrass[1].Size),
        new()
        {
            BreakLevel = 0,
            WorldOffsetRange = 0.1f
        }
    )
    {
    }
}
