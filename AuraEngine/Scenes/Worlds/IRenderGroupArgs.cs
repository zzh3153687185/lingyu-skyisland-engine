using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public interface IRenderGroupArgs : IFrameEventArgs
{
    recti VisibleArea { get; }
    rect VisibleAreaF { get; }
}
