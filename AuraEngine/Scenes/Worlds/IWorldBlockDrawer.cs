namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IWorldBlockDrawer
    {
        IAtlasManager BlockAtlasManager { get; }
    }
}
