namespace AuraEngine.Framework.SimpleControls;

public interface IStyledControl<T> where T : IControlStyle
{
    void ApplyStyle(T style);
}
