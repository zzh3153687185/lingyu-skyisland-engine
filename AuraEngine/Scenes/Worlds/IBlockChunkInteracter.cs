using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IBlockChunkInteracter
    {
        BlockChunk? GetChunkAt(vec2i st); 
    }
    public interface IBlockTableInteracter
    {
        BlockTemplate? TryGetBlock(IDType id); 
    }
}