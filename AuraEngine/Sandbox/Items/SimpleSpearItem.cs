namespace AuraEngine.Sandbox.Items;

public sealed class SimpleSpearItem : ItemTemplate
{
    public SimpleSpearItem() : base()
    {
        this.ItemConfig = new ItemConfig()
        {
            Mass = 1.0f,
            Icon = Textures.ItemSimpleSpear,
            BlockLeftClick = BlockLeftClickBehave.Dig,
            BlockRightClick = BlockRightClickBehave.Inspect,
            IsLightSource = true,
        };
        this.DefaultTag = new()
        {
            Modifiers = new([
                new(){
                    Mode = AttributeModifierMode.Plus,
                    Stage = AttributeModifierStage.Stage0,
                    Target = AttributeModifierValues.Damage,
                    Value = 2
                }
            ])
        };
    }
}
