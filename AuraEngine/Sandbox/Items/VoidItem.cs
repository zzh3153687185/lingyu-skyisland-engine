namespace AuraEngine.Sandbox.Items;

public sealed class VoidItem: ItemTemplate
{ 
    public VoidItem() : base()
    {
        this.ItemConfig = new ItemConfig() { Mass = 0.5f, BlockLeftClick = BlockLeftClickBehave.Dig };
    }

    public const IDType ID = 0;
}
