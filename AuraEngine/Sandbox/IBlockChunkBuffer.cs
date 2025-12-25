namespace AuraEngine.Sandbox;

public interface IBlockChunkBuffer
{
    IReadonlyBlockChunk? GetChunkAt(vec2i st);
}
