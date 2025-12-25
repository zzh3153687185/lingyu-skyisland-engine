using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IBlockChunkInteracter
    {
        IReadonlyBlockChunk? GetChunkAt(vec2i st); 
    }
}