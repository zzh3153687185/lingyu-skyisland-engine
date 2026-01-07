using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class GravelItem : ItemTemplate
{
    public GravelItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.3f,
            Icon = Textures.ItemGravel,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
        };
    }
}
