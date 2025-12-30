using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IWorldSurfaceManager : ISurfaceManager
    {
        IBlockAtlasSurface BlockAtlas { get; }
        Surface WorldUI { get; }
        Surface EscapeUI { get; }
        IWorldSurface World { get; }
    }
}