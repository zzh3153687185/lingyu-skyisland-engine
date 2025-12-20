using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.SimpleControls;

public abstract class AuraControl<CData, SData> : TextEntity<SData>, IControl, IControlStyle, IStyledControl<IControlStyle>
    where CData : class, new() where SData : class, ISceneData
{
    public AuraControl() { }
    public AuraControl(string text) : base(text) { }

    public override void AddInstance(IGameObject subObject)
    {
        base.AddInstance(subObject);
        if (subObject is IControl c) c.Father = this;
    }

    public IControl? Father { get; set; } = null;

    col IControlStyle.TextColor => this.Color;
    col IControlStyle.ShadowColor => this.ShadowColor;
    vec2 IControlStyle.ShadowOffset => this.ShadowOffset;

    public bool InteractEnabled { protected get; set; } = true;
    public CData ControlData { get; private init; } = new();

    public abstract bool MouseHover { get; }

    public void ApplyStyle(IControlStyle style)
    {
        this.ShadowColor = style.ShadowColor;
        this.ShadowOffset = style.ShadowOffset;
        this.Color = style.TextColor;
    }
}
