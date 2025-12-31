using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Physics;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private partial class RenderGroupManager(WorldBlockDrawer wbd) : GameObject<IWorldSceneData>, IRenderGroupManager
        {
            private readonly WorldBlockDrawer _wbd = wbd;

            private GroupRenderStepManager[] _renderStepManagers = null!;
            private readonly Dictionary<Type, GroupRenderStepManager> _managerComponents = [];

            public int StepCount => _renderStepManagers.Length;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.Destroy += this.RenderGroupManager_Destroy;
                // find all types that implement IRenderGroupStep and has attribute RenderGroupStepAttribute
                List<Type>[] stepsInLayer = new List<Type>[32];
                for (int i = 0; i < stepsInLayer.Length; i++) stepsInLayer[i] = [];
                int totalCount = 0;

                foreach (var type in AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes()))
                {
                    bool flag1 = false, flag2 = false;
                    RenderGroupStepAttribute? stepAttribute = null;
                    flag1 = (typeof(IRenderGroupStep).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract);
                    flag2 = (stepAttribute = type.GetCustomAttribute<RenderGroupStepAttribute>()) != null;
                    if (flag1 ^ flag2)
                    {
                        throw new InvalidImplementationException(
                            $"Your render step {type.FullName} must both implement IRenderGroupStep and has attribute RenderGroupStepAttribute");
                    }
                    if (!flag2) continue;
                    for (int k = 0; k < stepsInLayer.Length; k++)
                    {
                        if (!stepAttribute!.Layer.QHasFlag32((GroupRenderStepLayer)(1 << k)))
                            continue;
                        stepsInLayer[k + 1].Add(type);
                        totalCount++;
                    }
                    if(stepAttribute!.Layer == GroupRenderStepLayer.Preprocess)
                    {
                        stepsInLayer[0].Add(type);
                        totalCount++;
                    }
                }
                this._renderStepManagers = new GroupRenderStepManager[totalCount];
                totalCount = 0;
                foreach (var steps in stepsInLayer)
                {
                    steps.Sort((x, y) =>
                    {
                        var xAttribute = x.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        var yAttribute = y.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        return xAttribute.Priority.CompareTo(yAttribute.Priority);
                    });
                    foreach (var step in steps)
                    {
                        var stepAttribute = step.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        if (stepAttribute.ManagerType is null)
                            this._renderStepManagers[totalCount] = new GroupRenderStepManager(step);
                        else if (stepAttribute.ManagerType.IsAssignableTo(typeof(GroupRenderStepManager)))
                        {
                            if (!stepAttribute.ManagerType.HasParameterlessConstructor())
                                throw new InvalidImplementationException($"Manager Type {stepAttribute.ManagerType} must has parameterless constructor.");
                            this._renderStepManagers[totalCount] = (GroupRenderStepManager)Activator.CreateInstance(stepAttribute.ManagerType)!;
                            this._renderStepManagers[totalCount].StepType = step;
                            this._managerComponents.Add(step, this._renderStepManagers[totalCount]);
                        }
                        else
                            throw new InvalidImplementationException("Manager Type must be null or inherited from GroupRenderStepManager");
                        this._renderStepManagers[totalCount].Initialize(this.SceneData);
                        totalCount++;
                    }
                }
            }

            private void RenderGroupManager_Destroy(IGameObject obj, IDestroyEventArgs args)
            {
                this._drawerMap.Foreach(s => s.Value.Dispose());
            }

            private class BlockGroupDrawer : IBlockGroupDrawer
            {
                private readonly bool[] _activated;
                private readonly GroupRenderStepManager[] _renderStepManagers;
                private readonly int _stepCount; 
                private readonly IReadonlyBlockChunk[] _chk3x3Grid;
                private readonly vec2i _groupLocalCoord; 
                private recti _groupArea;

                public BlockGroupDrawer(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord, GroupRenderStepManager[] renderStepManagers)
                {
                    var chk = chk3x3Grid[4];
                    this._chk3x3Grid = chk3x3Grid;
                    this._groupLocalCoord = groupLocalCoord; 
                    int groupSize = (1 << BlockChunk.CHUNK_SIZE_BIT) >> BlockChunk.RENDER_SPLIT_SIZE_BIT;
                    this._renderStepManagers = renderStepManagers;
                    this._groupArea = new(
                        chk.ChunkCoord * BlockChunk.CHUNK_SIZE + groupLocalCoord * groupSize,
                        new(groupSize - 1, groupSize - 1)
                    );
                    this._renderSteps = new IRenderGroupStep[this._stepCount = renderStepManagers.Length];
                    this._activated = new bool[this._stepCount];
                }

                private readonly IRenderGroupStep?[] _renderSteps;

                public bool Disposed { get; private set; }

                public void Dispose()
                {
                    if (this.Disposed) return;
                    GC.SuppressFinalize(this);
                    foreach (var step in this._renderSteps)
                    {
                        step?.Dispose();
                    }
                    this.Disposed = true;
                } 

                public void Update(IRenderGroupArgs args)
                {
                    bool flag = false;
                    rect visibleArea = args.VisibleAreaF;
                    bool willDraw = visibleArea.Intersects(new(
                        this._groupArea.TopLeft,
                        this._groupArea.Size + vec2.One
                    ));

                    for (int i = 0; i < this._stepCount; i++)
                    {
                        bool sizeEligible = MathF.Min(visibleArea.Width * visibleArea.Height, 1e9f) <= this._renderStepManagers[i].StepAttribute.MaximumBlockCapacity;
                        this._activated[i] = sizeEligible;
                        if (this._renderSteps[i] is null)
                        {
                            // try create new step
                            if (willDraw && sizeEligible)
                            {
                                flag = true;
                                this._renderSteps[i] = this._renderStepManagers[i].Create(this._chk3x3Grid, this._groupLocalCoord);
                            }
                        }
                        else
                        {
                            if (this._renderSteps[i]!.Disposed) this._renderSteps[i] = null;
                            else
                            {
                                if (sizeEligible)
                                {
                                    this._renderStepManagers[i].Heartbeat(this._renderSteps[i]!);
                                    this._renderSteps[i]!.Update(args);
                                }
                                flag = true;
                            }
                        }
                    }
                    if (!flag) this.Dispose();
                }

                public void OnBlockChanged(vec2i chunkLocal, BlockTemplate newBlock)
                {
                    for (int i = 0; i < this._stepCount; i++)
                    {
                        this._renderSteps[i]?.BlockChange(chunkLocal, newBlock);
                    }
                }

                public void AcceptMomentum(MomentumDistribution momentum)
                {
                    foreach (var step in this._renderSteps)
                    {
                        if (step is null || step.Disposed) continue;
                        step.AcceptMomentum(momentum);
                    }
                }

                public void ExtractStep(IGroupStepCollector collector)
                {
                    for (int i = 0; i < this._stepCount; i++)
                    {
                        if (this._renderSteps[i] is null || !this._activated[i])
                            continue;
                        if (this._renderSteps[i]!.Disposed) this._renderSteps[i] = null;
                        else collector.Collect(i, this._renderSteps[i]!);
                    }
                }
            }

            private readonly Dictionary<vec2i, BlockGroupDrawer> _drawerMap = new(64);

            private class RenderGroupArgs() : IRenderGroupArgs
            {
                public float SceneTime { get; set; }
                public float TimeElapsed { get; set; }
                public recti VisibleArea { get; set; } = recti.Infinity;
                public rect VisibleAreaF { get; set; } = rect.Infinity;
            }

            private readonly RenderGroupArgs _updateArg = new(), _initArg = new(), _drawArg = new();

            public IBlockGroupDrawer Create(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord)
            {
                var chk = chk3x3Grid[4];
                BlockGroupDrawer drawer = new(chk3x3Grid, groupLocalCoord, this._renderStepManagers);
                vec2i groupWorldCoord = groupLocalCoord + chk.ChunkCoord * BlockChunk.RENDER_SPLIT_SIZE;
                this._drawerMap[groupWorldCoord] = drawer;
                drawer.Update(this._initArg);
                return drawer;
            }

            private readonly List<vec2i> _toRemove = [];
            public override void Update(IFrameEventArgs args)
            {
                foreach (var step in this._renderStepManagers)
                {
                    step.Update(args);
                }

                recti area = this._wbd.VisibleArea();
                rect areaF = this._wbd.VisibleAreaF();
                this._updateArg.SceneTime = args.SceneTime;
                this._updateArg.TimeElapsed = args.TimeElapsed;
                this._updateArg.VisibleArea = area;
                this._updateArg.VisibleAreaF = areaF;

                this._toRemove.Clear();

                foreach (var pair in this._drawerMap)
                {
                    var (loc, drawer) = pair;
                    drawer.Update(this._updateArg);
                    if (drawer.Disposed) this._toRemove.Add(loc);
                }
                foreach (var loc in this._toRemove)
                {
                    this._drawerMap.Remove(loc);
                }
            }

            public GroupRenderStepManager GetStepManager<TStep>()
            {
                return this._managerComponents[typeof(TStep)];
            }

            public bool BeginStep(IFrameEventArgs args, int stepId)
            {
                _drawArg.SceneTime = args.SceneTime;
                _drawArg.TimeElapsed = args.TimeElapsed;
                _drawArg.VisibleArea = _updateArg.VisibleArea;
                _drawArg.VisibleAreaF = _updateArg.VisibleAreaF;
                return this._renderStepManagers[stepId].BeginDraw(_drawArg);
            }
            public void EndStep(int stepId)
            {
                this._renderStepManagers[stepId].EndDraw();
            }
            public void AcceptMomentum(MomentumDistribution momentum)
            {
                float groupSize = (1 << BlockChunk.CHUNK_SIZE_BIT) >> BlockChunk.RENDER_SPLIT_SIZE_BIT;
                vec2i groupLoc = (vec2i)(momentum.Centre / groupSize);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (this._drawerMap.TryGetValue(groupLoc + new vec2i(dx, dy), out var group))
                            group.AcceptMomentum(momentum);
                    }
            }
        }
    }
}
