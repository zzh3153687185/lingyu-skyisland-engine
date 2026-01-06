using AuraEngine.Sandbox.Lootings;

namespace AuraEngine.Sandbox.Items;

public sealed class CharcoalShardItem : ItemTemplate
{
    public CharcoalShardItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 0.1f,
            Icon = Textures.ItemCharcoalShard,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
        };
    }
}
