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
        this.HoldDisplayConfig = new()
        {
            Offset = new(0.0f, -0.1f)
        };
    }
}
