using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.SimpleControls;

public class AuraControl<CData, SData> : TextEntity<SData> where CData : class, new() where SData : class, ISceneData
{
    public CData ControlData { get; private init; } = new();
}
