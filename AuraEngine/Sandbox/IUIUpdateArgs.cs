using AuraEngine.Framework;

namespace AuraEngine.Sandbox;

public interface IUIUpdateArgs : IFrameEventArgs
{
    IOfflineRenderQueue OfflineRenderQueue { get; } 
    IWorldBufferProvider WorldBufferProvider { get; }
}