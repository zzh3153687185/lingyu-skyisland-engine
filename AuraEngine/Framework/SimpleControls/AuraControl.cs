using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.SimpleControls;

public class AuraControl<CData, SData> : TextEntity<SData>, IControlStyle, IStyledControl<IControlStyle>
    where CData : class, new() where SData : class, ISceneData
{
    public AuraControl() { }
    public AuraControl(string text) : base(text) { }

    col IControlStyle.TextColor => this.Color;
    col IControlStyle.ShadowColor => this.ShadowColor;
    vec2 IControlStyle.ShadowOffset => this.ShadowOffset;

    public bool InteractEnabled { protected get; set; } = true;
    public CData ControlData { get; private init; } = new();

    public void ApplyStyle(IControlStyle style)
    {
        this.ShadowColor = style.ShadowColor;
        this.ShadowOffset = style.ShadowOffset;
        this.Color = style.TextColor;
    }
}
