using AuraEngine.Sandbox.Items;
using AuraEngine.Sandbox.Lootings;
using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GrassOverlayB : OverlayTemplate
{ 
    public GrassOverlayB() : base(
        Textures.OverlayGrass,
        new()
        {
            BreakLevel = 0, 
        },
        new()
        {
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.135f,
            SpriteSetIndex = 1
        }
    )
    {
        LootGenerater = new ProbableItemGenerater(new FiberItem(), 0.15f);
    }
}
