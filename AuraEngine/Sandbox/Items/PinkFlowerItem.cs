using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class PinkFlowerItem : ItemTemplate
{
    public PinkFlowerItem() : base(new())
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.5f,
            Icon = Textures.OverlayFlowerPink.NeutralTile,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place, 
        };
    }
}
