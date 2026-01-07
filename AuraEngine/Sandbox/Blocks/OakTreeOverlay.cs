using AuraEngine.Sandbox.Items;
using AuraEngine.Sandbox.Lootings;
using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Blocks;

public sealed class OakTreeOverlay : OverlayTemplate
{ 
    public OakTreeOverlay() : base(
        Textures.OverlayOakTree,  
        new()
        {
            BreakLevel = 0,
            Hardness = 5
        },
        new()
        { 
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.255f, 
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 1.5f,
            BreakSoundPitchLow = 0.75f
        }
    )
    {
        LootGenerater = new UniformDistributionGenerater(new OakLogItem(), 4, 7);
    }
}
