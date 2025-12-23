using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Utilities;

public static class EventUtil
{
    /// <summary>
    /// Runs an action after a specified delay as sub-object on the given game object. Return a sub-object which count for this delay.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="delay"></param>
    /// <param name="action"></param>
    public static IGameObject RunAfter(this IGameObject obj, float delay, Action action)
    {
        IGameObject ret = new InstantEvent(delay, action);
        obj.AddInstance(ret);
        return ret;
    }
    /// <summary>
    /// Runs an action for a specified time as sub-object on the given game object. Return a sub-object which trigger this action for given time.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="time"></param>
    /// <param name="action"></param>
    /// <returns></returns>
    public static IGameObject RunFor(this IGameObject obj, float time, Action<IFrameEventArgs> action)
    {
        IGameObject ret = new DurationEvent(time, action);
        obj.AddInstance(ret);
        return ret;
    }
    /// <summary>
    /// Runs an action when a specified condition is met as sub-object on the given game object. Return a sub-object which check for this condition.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="predicate"></param>
    /// <param name="action"></param>
    public static IGameObject RunWhen(this IGameObject obj, Predicate<IGameEventArgs> predicate, Action action)
    {
        IGameObject ret = new PredicationEvent(predicate, action);
        obj.AddInstance(ret);
        return ret;
    }

    private record DestroyEventArgs(float SceneTime, float TimeElapsed) : IDestroyEventArgs;

    public static IGameObject RunAfterDestroyed(this IGameObject obj, GameEventHandler<IDestroyEventArgs> action)
    {
        if (obj.IsDestroyed)
        {
            action?.Invoke(obj, new DestroyEventArgs(0f, 0.0f));
            return obj;
        }
        EmptyObject ret = new();
        ret.Destroy += action;
        obj.AddInstance(ret);
        return ret;
    }
}
