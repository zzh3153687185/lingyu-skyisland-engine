namespace AuraEngine.Framework.Animation;

public readonly struct EasingUnit<T>(float duration, EasingFunc<T> easing)
{
    public readonly EasingFunc<T> Easing = easing;
    public readonly float Duration = duration;
}
