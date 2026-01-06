using AuraEngine.Sandbox.Items;
using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Blocks;

public sealed class BasicFlowerRed : OverlayTemplate
{ 
    public BasicFlowerRed() : base(
        Textures.OverlayFlowerRed,
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.05f
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 2.25f,
            BreakSoundPitchLow = 1.5f
        }
    )
    {
        this.LootGenerater = new SingleItemGenerater(new RedFlowerItem());
    }
}

public sealed class BasicFlowerBlue : OverlayTemplate
{ 
    public BasicFlowerBlue() : base(
        Textures.OverlayFlowerBlue,
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.05f
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 2.25f,
            BreakSoundPitchLow = 1.5f
        }
    )
    {
        this.LootGenerater = new SingleItemGenerater(new BlueFlowerItem());
    }
}

public sealed class BasicFlowerPink : OverlayTemplate
{ 
    public BasicFlowerPink() : base(
        Textures.OverlayFlowerPink,
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.05f
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 2.25f,
            BreakSoundPitchLow = 1.5f
        }
    )
    {
        this.LootGenerater = new SingleItemGenerater(new PinkFlowerItem());
    }
}

public sealed class BasicFlowerYellow : OverlayTemplate
{ 
    public BasicFlowerYellow() : base(
        Textures.OverlayFlowerYellow,
        new()
        {
            BreakLevel = 0,
        },
        new()
        { 
            WorldOffsetRange = 0.1f,
            ShadowOffset = -0.05f
        },
        new()
        {
            BreakSound = Sounds.BlockBreakLeaf,
            BreakSoundPitchHigh = 2.25f,
            BreakSoundPitchLow = 1.5f
        }
    )
    {
        this.LootGenerater = new SingleItemGenerater(new YellowFlowerItem());
    }
}
