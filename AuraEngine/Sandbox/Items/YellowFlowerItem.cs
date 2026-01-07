using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class YellowFlowerItem : ItemTemplate
{
    public YellowFlowerItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.25f,
            Icon = Textures.ItemFlowerYellow,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place,
        };
    }
}
