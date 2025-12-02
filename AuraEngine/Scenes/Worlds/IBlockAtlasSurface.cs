

using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IBlockAtlasSurface : ISurface
    {
        rect Read(int index);
    }
}