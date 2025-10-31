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
    /// Runs an action after a specified delay on the given game object.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="delay"></param>
    /// <param name="action"></param>
    public static void RunAfter(this IGameObject obj, float delay, Action action)
    {
        obj.AddInstance(new InstantEvent(delay, action));
    }
    public static void RunFor(this IGameObject obj, float delay, Action<IFrameEventArgs> action)
    {
        obj.AddInstance(new DurationEvent(delay, action));
    }
    /// <summary>
    /// Runs an action when a specified condition is met on the given game object.
    /// </summary>
    /// <param name="obj"></param>
    /// <param name="predicate"></param>
    /// <param name="action"></param>
    public static void RunWhen(this IGameObject obj, Predicate<IGameEventArgs> predicate, Action action)
    {
        obj.AddInstance(new PredicationEvent(predicate, action));
    }
}
