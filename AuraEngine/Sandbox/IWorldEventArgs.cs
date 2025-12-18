using AuraEngine.Framework;

namespace AuraEngine.Sandbox;

public interface IWorldEventArgs : IFrameEventArgs
{
    World World { get; init; }
    float RunBehindFrames { get; }
}
