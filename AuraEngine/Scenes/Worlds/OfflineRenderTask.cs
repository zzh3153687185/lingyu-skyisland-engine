using AuraEngine.Framework;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class OfflineRenderTask(Action<IFrameEventArgs> action)
    {
        public Action<IFrameEventArgs> Action { get; init; } = action;
        public OfflineRenderPriority Priority { get; init; } = OfflineRenderPriority.Low; 
    }
}