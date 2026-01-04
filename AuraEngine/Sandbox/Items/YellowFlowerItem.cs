using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class YellowFlowerItem : ItemTemplate
{
    public YellowFlowerItem() : base(new())
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.5f,
            Icon = Textures.OverlayFlowerYellow.NeutralTile,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place,
        };
    }
}
