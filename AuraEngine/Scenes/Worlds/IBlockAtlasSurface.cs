

using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IBlockAtlasSurface : ISurface
    {
        vec2i BlockTextureSize { get; }
        int BlockCapacity { get; }
        SurfaceSize Size { get; }

        rect Read(int index);
    }
}