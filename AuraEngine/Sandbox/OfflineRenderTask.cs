using AuraEngine.Framework;
using System;

namespace AuraEngine.Sandbox;

public sealed class OfflineRenderTask(Action<IFrameEventArgs> action)
{
    public Action<IFrameEventArgs> Action { get; init; } = action;
    public OfflineRenderPriority Priority { get; init; } = OfflineRenderPriority.Low;
}