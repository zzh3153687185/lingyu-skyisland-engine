namespace AuraEngine.Framework.SimpleControls;

public interface IVertexButtonStyle : IControlStyle
{
    col DefaultBoundColor { get; }
    col MouseOnBoundColor { get; }
    col ClickedBoundColor { get; }
    col BackgroundColor { get; } 
}
