using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.SimpleControls;

public class Label<CData, SData> : AuraControl<CData, SData>
    where CData : class, IControlData, new() where SData : class, ISceneData
{
    public override bool MouseHover => false;
}
