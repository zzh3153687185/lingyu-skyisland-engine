namespace AuraEngine.Framework.SimpleControls;

public interface IControlEventArgs<CData> : IGameEventArgs where CData : IControlData
{
    public CData ControlData { get; }
}
