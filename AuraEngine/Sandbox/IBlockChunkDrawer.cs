
namespace AuraEngine.Sandbox;

public interface IBlockGroupDrawer
{
    bool Disposed { get; }

    public void OnBlockChanged(vec2i loc, BlockTemplate newBlock);
    public void Draw();
    public void Dispose(); 
}
