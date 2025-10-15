using System;

namespace AuraEngine.Framework.Objects;

/// <summary>
/// An instant event that executes an action exactly once when a predicate evaluates to true.
/// </summary>
/// <param name="predicate"></param>
/// <param name="action"></param>
public class PredicationEvent(Predicate<IGameEventArgs> predicate, Action action) : GameObject<ISceneData>
{
    Predicate<IGameEventArgs> _predicate = predicate;

    public override void Update(IFrameEventArgs args)
    {
        if(_predicate.Invoke(args)) 
        {
            action();
            this.InstanceDestroy(args); // destroy the event after execution
        }
    }
}
