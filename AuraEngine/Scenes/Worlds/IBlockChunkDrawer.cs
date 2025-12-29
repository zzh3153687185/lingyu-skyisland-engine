
using AuraEngine.Sandbox;
using System;

namespace AuraEngine.Scenes.Worlds;

public interface IBlockGroupDrawer : IDisposable
{
    bool Disposed { get; }

    public void OnBlockChanged(vec2i chunkLocal, BlockTemplate newBlock);
    public void ExtractStep(IGroupStepCollector collector); 
}
