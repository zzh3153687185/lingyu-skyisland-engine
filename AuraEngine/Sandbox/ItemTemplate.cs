using AuraEngine.Sandbox.Blocks;
using AuraEngine.Sandbox.Slots;

namespace AuraEngine.Sandbox;

[WorldTemplate]
public abstract class ItemTemplate(ItemPropertyTag defaultTag) : ISandboxTemplate
{
    public ItemPropertyTag DefaultTag { get; private init; } = defaultTag;

    public string NamespaceIdentifier
    {
        get => field ??= this.GetType().SandboxName;
        protected set => field = value;
    }
    public ItemConfig ItemConfig { get; internal set; }

    private IDType _id = IDType.MaxValue;
    public ushort GetId(IdTables table)
    {
        if (this._id != IDType.MaxValue) return this._id;
        return this._id = table.Register(this);
    }

    public virtual void Delete(ItemContainer itemContainer, IDeleteEventArgs args)
    {
    }

    public virtual InteractValidityState LeftInteractState(IIdTable tables, CellData data)
    {
        var overlayId = data.Overlay;
        var overlay = tables.TryGetBlock(overlayId);

        if (overlay is null) 
            return InteractValidityState.Unknown;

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
