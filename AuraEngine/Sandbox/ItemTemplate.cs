using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Slots;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class ItemTemplate() : ISandboxTemplate
{
    public ItemPropertyTag DefaultTag { get; protected init; } = ItemPropertyTag.None;

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName;
        protected set => field = value;
    }
    public ItemConfig ItemConfig { get; internal set; } = new();
    public HoldDisplayConfig HoldDisplayConfig { get; internal set; } = new();

    private IDType _id = IDType.MaxValue;
    public ushort GetId(IdTables table)
    {
        if (this._id != IDType.MaxValue) return this._id;
        return this._id = table.Register(this);
    }

    public virtual void Delete(ItemContainer itemContainer, IDeleteEventArgs args)
    {
    }

    public virtual InteractValidityState LeftInteractState(IIdTables tables, CellData data)
    {
        var overlayId = data.Overlay;
        var overlay = tables.GetBlock(overlayId); 

        if (overlayId == VoidOverlay.ID) 
            return InteractValidityState.NoEffect;

        var config = overlay.Config;
        if (config.BreakLevel > this.ItemConfig.BreakingLevel) 
            return InteractValidityState.Invalid;

        return InteractValidityState.Valid;
    }
    public virtual InteractValidityState RightInteractState(BlockTemplate? terrain, BlockTemplate? overlay, int metadata)
    {
        return InteractValidityState.Valid;
    }
}
