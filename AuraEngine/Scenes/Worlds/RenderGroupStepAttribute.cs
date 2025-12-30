using Microsoft.VisualBasic;
using System;

namespace AuraEngine.Scenes.Worlds;

[AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = true)]
public sealed class RenderGroupStepAttribute : Attribute
{
    /// <summary>
    /// Gets the drawing layer associated with this group draw step.
    /// </summary>
    public GroupRenderStepLayer Layer { get; init; }

    /// <summary>
    /// Gets the maximum block number in visible area. <br/>
    /// If visible area is greater than capacity, step will be skipped for performance.
    /// </summary>
    public int MaximumBlockCapacity { get; init; }

    /// <summary>
    /// Gets the priority value in the same layer. <br/>
    /// Higher priority values are drawn later in the same layer. <br/>
    /// </summary>
    public float Priority { get; init; }

    /// <summary>
    /// Gets the maximum number of frames a step may remain unused before becoming eligible for eviction. <br/>
    /// When steps consume excessive memory, a step that has not been used for longer than this value may be evicted to free resources. <br/>
    /// This is an eligibility threshold — actual eviction can be infinitely delayed when memory is sufficient. <br/>
    /// Unit: frames. Default: 100.
    /// </summary>
    public int MaximumUnuseTimeFr { get; init; } = 100;

    /// <summary>
    /// Gets the maximum number of groups using this step before becoming eligible for eviction. <br/>
    /// </summary>
    public int MaxConcurrentGroupCount { get; init; } = 10;

    /// <summary>
    /// Gets the Step Manager Type for this step, or default type to manage this step.
    /// </summary>
    public Type? ManagerType { get; init; }
}
