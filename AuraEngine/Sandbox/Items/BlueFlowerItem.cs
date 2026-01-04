using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class BlueFlowerItem : ItemTemplate
{
    public BlueFlowerItem() : base(new())
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.5f,
            Icon = Textures.OverlayFlowerBlue.NeutralTile,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place,
        };
    }
}
