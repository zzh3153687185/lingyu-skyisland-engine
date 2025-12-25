

namespace AuraEngine.Sandbox;

public interface IReadonlyBlockChunk
{
    CellData this[vec2i loc] { get; }
    CellData this[int x, int y] { get; }

    vec2i ChunkCoord { get; }

    void AttachDrawer(int locS, int locT, IBlockGroupDrawer renderGroup);
    void DrawInLocalArea(recti local);
    bool ExistDrawer(int locS, int locT);
}