using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class FiberItem : ItemTemplate
{
    public FiberItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.1f,
            Icon = Textures.ItemFiber,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
        };
    }
}
