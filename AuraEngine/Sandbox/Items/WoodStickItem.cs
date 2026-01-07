using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class WoodStickItem : ItemTemplate
{
    public WoodStickItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.2f,
            Icon = Textures.ItemWoodStick,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
        };
    }
}
