using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private interface IRenderGroupManager
    {
        IBlockGroupDrawer Create(IReadonlyBlockChunk chk, vec2i groupLocalCoord);
    }
}
