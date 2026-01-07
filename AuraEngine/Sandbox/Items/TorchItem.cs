using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class TorchItem : ItemTemplate
{
    public TorchItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.25f,
            Icon = Textures.ItemTorch,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place,
            IsLightSource = true
        };
    }
}

public sealed class OakLogItem : ItemTemplate
{
    public OakLogItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 1.0f,
            Icon = Textures.ItemOakLog,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
            IsLightSource = true
        };
    }
}
