using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.SimpleControls;

public class AuraControl<CData, SData> : TextEntity<SData>, IControlStyle, IStyledControl<IControlStyle>
    where CData : class, new() where SData : class, ISceneData
{
    col IControlStyle.TextColor => this.Color;
    col IControlStyle.ShadowColor => this.ShadowColor;
    vec2 IControlStyle.ShadowOffset => this.ShadowOffset;

    public CData ControlData { get; private init; } = new();

    public void ApplyStyle(IControlStyle style)
    {
        this.ShadowColor = style.ShadowColor;
        this.ShadowOffset = style.ShadowOffset;
        this.Color = style.TextColor;
    }
}
