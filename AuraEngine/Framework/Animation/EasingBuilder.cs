using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AuraEngine.Framework.Animation;

public class EasingBuilder<T> where T : 
    IAdditionOperators<T, T, T>, 
    ISubtractionOperators<T, T, T>, 
    IMultiplyOperators<T, float, T>,
    IEqualityOperators<T, T, bool>
{
    public EasingManager Manager { get; }
    private EasingBuilder<T> _last, _start;
    EasingBuilder<T>? _next;
    EasingUnit<T> _unit;
    private T _endPosition;
    private float  _totalDuration;
    public float TotalDuration => _totalDuration;

    public EasingBuilder(EasingManager manager, EasingUnit<T> unit)
    {
        _totalDuration = unit.Duration;
        Manager = manager;
        _next = null;
        _last = _start = this;
        _unit = unit;
        _endPosition = unit.Easing(unit.Duration);
    }

    public EasingBuilder<T> To(float duration, T target, EasingType type)
    {
        EasingBuilder<T> next = new(this.Manager, 
            EasingUtil.DefaultEasings(duration, this._endPosition, target, type)
        );
        next._totalDuration = this._totalDuration + duration;
        this._next = next; 
        next._last = this; next._start = this._start;

        return next;
    }
    public EasingBuilder<T> Link(EasingUnit<T> easing)
    {
        EasingBuilder<T> next = new(this.Manager, easing);
        next._totalDuration = this._totalDuration + easing.Duration;
        this._next = next;
        next._last = this; next._start = this._start;
        return next;
    }
    public EasingBuilder<T> MergeAll()
    {
        List<EasingUnit<T>> units = this.GetAllUnits();
        return new EasingBuilder<T>(this.Manager, this.MergeUnits(units, this._endPosition));
    }

    private List<EasingUnit<T>> GetAllUnits()
    {
        if (_start == this) return [this._unit];
        List<EasingUnit<T>> units = [];
        EasingBuilder<T> current = this._start;
        while (current != null)
        {
            units.Add(current._unit);
            current = current._next!;
        }
        return units;
    }

    private EasingUnit<T> MergeUnits(List<EasingUnit<T>> units, T endPosition)
    {
        if(units.Count == 1) return units[0];
        return new EasingUnit<T>(this.TotalDuration, t =>
        {
            float time = t;
            foreach (EasingUnit<T> unit in units)
            {
                if (time <= unit.Duration)
                {
                    return unit.Easing(time);
                }
                time -= unit.Duration;
            }
            return endPosition;
        });
    }

    public EasingBuilder<T> JumpTo(T val)
    {
        if (this._endPosition == val) return this;
        return this.Link(new(0, (x) => val));
    }

    public IGameObject Run(Action<T> action)
    { 
        var mergedUnit = this.MergeUnits(this.GetAllUnits(), this._endPosition);
        float time = 0.0f;
        IGameObject ret = this.Manager.RunFor(this.TotalDuration, (t) => {
            time += t.TimeElapsed;
            T pos = mergedUnit.Easing.Invoke(time);
            action(pos);
        });
        if(this.Manager.SceneData != null)
            ret.Initialize(this.Manager.SceneData);
        return ret;
    }
}
