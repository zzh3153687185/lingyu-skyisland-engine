namespace AuraEngine.Sandbox;

public interface IBlockChunkDrawer
{
    bool Disposed { get; }

    public void OnBlockUpdate(int s, int t, BlockTemplate newBlock);
    public void Draw();
    public void Dispose();
}
