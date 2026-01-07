using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class PinkFlowerItem : ItemTemplate
{
    public PinkFlowerItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.25f,
            Icon = Textures.ItemFlowerPink,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Place, 
        };
    }
}
