using System;

namespace AuraEngine.Framework.Objects;

/// <summary>
/// A duration event that executes an action repeatedly for a specified duration.
/// </summary>
/// <param name="delay"></param>
/// <param name="action"></param>
public class DurationEvent(float delay, Action<IFrameEventArgs> action) : GameObject<ISceneData>
{
    float _time = delay;

    public override void Update(IFrameEventArgs args)
    {
        _time -= args.TimeElapsed;
        action(args);
        if (_time <= 0)
        {
            this.InstanceDestroy(args); 
        }
    }
}
