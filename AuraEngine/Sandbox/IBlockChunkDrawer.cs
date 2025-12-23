
using System;

namespace AuraEngine.Sandbox;

public interface IBlockGroupDrawer : IDisposable
{
    bool Disposed { get; }

    public void OnBlockChanged(vec2i loc, BlockTemplate newBlock);
    public void Draw(); 
}
