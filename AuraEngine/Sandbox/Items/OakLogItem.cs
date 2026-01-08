namespace AuraEngine.Sandbox.Items;

public sealed class OakLogItem : ItemTemplate
{
    public OakLogItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 1.0f,
            Icon = Textures.ItemOakLog,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
            IsLightSource = false
        };
    }
}
