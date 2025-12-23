using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GrassOverlayA : OverlayTemplate
{ 
    public GrassOverlayA() : base(
        Textures.OverlayGrass[0], 
        new(vec2.Zero, Textures.OverlayGrass[0].Size),
        new()
        {
            BreakLevel = 0,
            WorldOffsetRange = 0.1f
        }
    )
    {
    }
}
