namespace AuraEngine.Sandbox.Blocks;

public sealed class LakeBlock : BlockTemplate
{ 
    public LakeBlock() : base(Textures.BlockWater, null, new() { IsFluid = true })
    { 
    }
} 
