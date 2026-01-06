using AuraEngine.Sandbox.Items;
using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Blocks;

public sealed class GravelOverlayB : OverlayTemplate
{ 
    public GravelOverlayB() : base(
        Textures.OverlayGravel,  
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f, 
            SpriteSetIndex = 1,
            ZMode = ZMode.None,
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 0.65f,
            BreakSoundPitchLow = 0.25f
        }
    )
    {
        LootGenerater = new UniformDistributionGenerater(new GravelItem(), 3, 5);
    }
}
