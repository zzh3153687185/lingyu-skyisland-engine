using AuraEngine.Utilities;
using System;
using System.Numerics;

namespace AuraEngine.Framework.Animation;

[Flags]
public enum EasingType
{
    Linear = 0,
    EaseIn = 1 << 1,
    EaseOut = 1 << 2,
    EaseInOut = (1 << 1) | (1 << 2),
    Sine = 1 << 3,
    Quad = 1 << 4,
    Cubic = 1 << 5,
    Quart = 1 << 6,
    Quint = 1 << 7,
    Expo = 1 << 8,
    Circ = 1 << 9,
    Back = 1 << 10,
    Elastic = 1 << 11,
    Bounce = 1 << 12,
    EaseInQuad = EaseIn | Quad,
    EaseOutQuad = EaseOut | Quad,
    EaseInOutQuad = EaseInOut | Quad,
    EaseInCubic = EaseIn | Cubic,
    EaseOutCubic = EaseOut | Cubic,
    EaseInOutCubic = EaseInOut | Cubic,
    EaseInQuart = EaseIn | Quart,
    EaseOutQuart = EaseOut | Quart,
    EaseInOutQuart = EaseInOut | Quart,
    EaseInQuint = EaseIn | Quint,
    EaseOutQuint = EaseOut | Quint,
    EaseInOutQuint = EaseInOut | Quint,
    EaseInSine = EaseIn | Sine,
    EaseOutSine = EaseOut | Sine,
    EaseInOutSine = EaseInOut | Sine,
    EaseInExpo = EaseIn | Expo,
    EaseOutExpo = EaseOut | Expo,
    EaseInOutExpo = EaseInOut | Expo,
    EaseInCirc = EaseIn | Circ,
    EaseOutCirc = EaseOut | Circ,
    EaseInOutCirc = EaseInOut | Circ,
    EaseInElastic = EaseIn | Elastic,
    EaseOutElastic = EaseOut | Elastic,
    EaseInOutElastic = EaseInOut | Elastic,
    EaseInBack = EaseIn | Back,
    EaseOutBack = EaseOut | Back,
    EaseInOutBack = EaseInOut | Back,
    EaseInBounce = EaseIn | Bounce,
    EaseOutBounce = EaseOut | Bounce,
    EaseInOutBounce = EaseInOut | Bounce,
}

public delegate T EasingFunc<out T>(float time);

public static class EasingUtil
{
    private static int Lowbit(int g)
    {
        return g & (-g);
    }


    /// <summary>
    /// we don't check easing type here. You must make sure type is easeout. Non-easeout types will be considered as easeout.
    /// </summary> 
    private static EasingFunc<T> EaseOutCases<T>(float duration, T start, T end, EasingType type)
        where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, float, T>
    {
        if (type.QHasFlag32(EasingType.Sine))
        {
            return (t) => start + (end - start) * (float)Math.Sin((t / duration) * (Math.PI / 2));
        }
        else if (type.QHasFlag32(EasingType.Quad))
        {
            return (t) =>
            {
                float g = 1f - t / duration; g *= g;
                return start + (end - start) * (1f - g);
            };
        }
        else if (type.QHasFlag32(EasingType.Cubic))
        {
            return (t) =>
            {
                float g = 1f - t / duration; g *= g * g;
                return start + (end - start) * (1f - g);
            };
        }
        else if (type.QHasFlag32(EasingType.Quart))
        {
            return (t) =>
            {
                float g = 1f - t / duration; g *= g; g *= g;
                return start + (end - start) * (1f - g);
            };
        }
        else if (type.QHasFlag32(EasingType.Quint))
        {
            return (t) =>
            {
                float g = 1f - t / duration;
                float h = g * g;
                g *= h * h;
                return start + (end - start) * (1f - g);
            };
        }
        else if (type.QHasFlag32(EasingType.Expo))
        {
            return (t) =>
            {
                if (t >= duration) return end;
                return start + (end - start) * (1f - (float)Math.Pow(2, -10 * t / duration));
            };
        }
        else if (type.QHasFlag32(EasingType.Circ))
        {
            return (t) =>
            {
                float g = 1f - t / duration;
                g = (float)Math.Sqrt(1f - g * g);
                return start + (end - start) * g;
            };
        }
        else if (type.QHasFlag32(EasingType.Back))
        {
            return (t) =>
            {
                float s = 1.70158f;
                float g = 1f - t / duration;
                return start + (end - start) * (1f - (g * g * ((s + 1f) * g - s)));
            };
        }
        else if (type.QHasFlag32(EasingType.Elastic))
        {
            return (t) =>
            {
                if (t == 0) return start;
                if (t >= duration) return end;
                float p = duration * 0.3f;
                float s = p / 4f;
                float g = (float)Math.Pow(2, -10 * t / duration) * (float)Math.Sin((t - s) * (2 * Math.PI) / p);
                return start + (end - start) * (1f + g);
            };
        }
        else if (type.QHasFlag32(EasingType.Bounce))
        {
            return (t) =>
            {
                float g = t / duration;
                if (g < (1f / 2.75f))
                {
                    g = 7.5625f * g * g;
                }
                else if (g < (2f / 2.75f))
                {
                    g -= (1.5f / 2.75f);
                    g = 7.5625f * g * g + 0.75f;
                }
                else if (g < (2.5f / 2.75f))
                {
                    g -= (2.25f / 2.75f);
                    g = 7.5625f * g * g + 0.9375f;
                }
                else
                {
                    g -= (2.625f / 2.75f);
                    g = 7.5625f * g * g + 0.984375f;
                }
                return start + (end - start) * g;
            };
        }
        else
        {
            throw new NotImplementedException($"Easing type {type} not implemented yet.");
        }
    }
    public static EasingUnit<T> DefaultEasings<T>(float duration, T start, T end, EasingType type)
        where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, float, T>
    {
        if (type == EasingType.Linear) return new(duration, (t) => start + (end - start) * (t / duration));
        // check invalid easing type
        if (!type.QExistFlag32(EasingType.EaseInOut | EasingType.EaseIn | EasingType.EaseOut))
        {
            throw new ArgumentException($"Invalid Easing Type: {type}. Non-linear easing type must be in or out or inout.");
        }
        int mode = (int)(type & (~EasingType.EaseInOut));
        if (mode != Lowbit(mode))
        {
            // more than one easing mode
            throw new ArgumentException($"Invalid Easing Type: {type}. Only one easing mode can be specified.");
        }

        if (type.QHasFlag32(EasingType.EaseInOut))
        {
            T mid = (start + end) * 0.5f;
            var easeOutFunc = EaseOutCases(duration / 2, mid, end, type);
            return new(duration, (t) =>
            {
                if (t > duration / 2)
                {
                    return easeOutFunc(t - duration / 2);
                }
                else
                {
                    return start + end - easeOutFunc(duration / 2 - t);
                }
            });
        }
        else if (type.QHasFlag32(EasingType.EaseIn))
        {
            var easeOutFunc = EaseOutCases(duration, start, end, type);
            return new(duration, (t) =>
            {
                return start + end - easeOutFunc(duration - t);
            });
        }
        return new(duration, EaseOutCases(duration, start, end, type));
    }
}
