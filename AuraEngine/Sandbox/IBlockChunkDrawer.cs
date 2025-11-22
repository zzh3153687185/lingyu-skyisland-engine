namespace AuraEngine.Sandbox;

public interface IBlockChunkDrawer
{
    bool Disposed { get; }

    public void OnBlockUpdate(int s, int t, IDType newBlock);
    public void Draw();
    public void Dispose();
}
