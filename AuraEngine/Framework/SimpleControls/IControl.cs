namespace AuraEngine.Framework.SimpleControls;

public interface IControl
{
    public bool MouseHover { get; }
    IControl? Father { get; set; }
}