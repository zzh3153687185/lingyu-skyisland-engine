

namespace AuraEngine.Sandbox;

public interface IReadonlyBlockChunk
{
    CellData this[vec2i loc] { get; }
    CellData this[int x, int y] { get; }

    vec2i ChunkCoord { get; } 
}