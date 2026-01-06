using AuraEngine.Sandbox.Items;
using AuraEngine.Sandbox.Lootings;
using AuraEngine.Utilities;

namespace AuraEngine.Sandbox.Blocks;

public sealed class CharcoalShardOverlay : OverlayTemplate
{ 
    public CharcoalShardOverlay() : base(
        Textures.OverlayCharcoalShard,  
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f, 
            SpriteSetIndex = 0,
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
        LootGenerater = new UniformDistributionGenerater(new CharcoalShardItem(), 1, 3);
    }
}
