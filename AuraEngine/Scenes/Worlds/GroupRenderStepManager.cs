using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.VisualBasic;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Scenes.Worlds;
 
public class GroupRenderStepManager : GameObject<IWorldSceneData>, IComparable<GroupRenderStepManager>
{
    private Type _stepType;
    private RenderGroupStepAttribute _stepAttribute;

    public GroupRenderStepManager(Type stepType)
    {
        this._stepType = stepType;
        this._stepAttribute = stepType.GetCustomAttribute<RenderGroupStepAttribute>()!;
    }
    public GroupRenderStepManager() {
        _stepType = null!; _stepAttribute = null!;
    }
    internal Type StepType
    {
        get => _stepType;
        set
        {
            _stepType = value;
            _stepAttribute = value.GetCustomAttribute<RenderGroupStepAttribute>()!;
        }
    }

    public RenderGroupStepAttribute StepAttribute => this._stepAttribute;

    public int CompareTo(GroupRenderStepManager? other)
    {
        if (other is null) return -1;
        return this._stepAttribute.Priority.CompareTo(other._stepAttribute.Priority);
    }

    Dictionary<IRenderGroupStep, float> _unuseTimes = [];
    List<IRenderGroupStep> _toEvicts = new(4);

    public IRenderGroupStep Create(IReadonlyBlockChunk[] chunk3x3Grid, vec2i groupLocalCoord)
    {
        IRenderGroupStep step = (IRenderGroupStep)Activator.CreateInstance(this._stepType)!;
        step.Initialize(this.SceneData, chunk3x3Grid, groupLocalCoord);
        _unuseTimes.Add(step, 0.0f);
        return step;
    }

    public virtual bool BeginDraw(IRenderGroupArgs args)
    {
        if (_stepAttribute.Layer != GroupRenderStepLayer.Preprocess) {
            var target = this.SceneData.SurfaceManager.World.ColorTarget;
            if (target is null) return false;
            target.UseRenderTarget();
            return true;
        }
        return false;
    }

    public virtual void EndDraw()
    {

    }

    public override void Update(IFrameEventArgs args)
    {
        float allocated = _unuseTimes.Count;
        float capacity = _stepAttribute.MaxConcurrentGroupCount;
        float rate = allocated / capacity;
        if (rate <= 0.3334f)
        {
            // no need for eviction. Memory is sufficient
            return;
        }
        float threshold = _stepAttribute.MaximumUnuseTimeFr;
        threshold *= ((1.0f - 0.3333f) / (rate - 0.3333f));
        _toEvicts.Clear();
        foreach (var kvp in _unuseTimes)
        {
            if(kvp.Key.Disposed || kvp.Value >= threshold)
            {
                _toEvicts.Add(kvp.Key);
            }
            else
            {
                _unuseTimes[kvp.Key] = kvp.Value + args.TimeElapsed;
            }
        }
        foreach(var step in _toEvicts)
        {
            if (!step.Disposed)
                step.Dispose();
            _unuseTimes.Remove(step);
        }
    }

    internal void Heartbeat(IRenderGroupStep activatedStep)
    {
        _unuseTimes[activatedStep] = 0.0f;
    }
}