namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface ISurfaceMixer
    {
        float WorldAlpha { get; set; }
        float WorldUIAlpha { get; set; }
        float EscapeUIAlpha { get; set; }
    }
}