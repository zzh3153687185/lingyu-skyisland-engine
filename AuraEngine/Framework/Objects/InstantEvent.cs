using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects;

/// <summary>
/// An instant event that executes an action exactly once after a specified delay.
/// </summary>
/// <param name="delay"></param>
/// <param name="action"></param>
public class InstantEvent(float delay, Action action) : GameObject<ISceneData>
{
    float _time = delay;

    public override void Update(IFrameEventArgs args)
    {
        _time -= args.TimeElapsed;
        if(_time <= 0)
        {
            action();
            this.InstanceDestroy(args); // destroy the event after execution
        }
    }
}
