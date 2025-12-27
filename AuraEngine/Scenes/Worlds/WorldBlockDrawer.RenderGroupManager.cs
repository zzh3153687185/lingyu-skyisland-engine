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
            Dictionary<Type, GroupRenderStepManager> _managerComponents = [];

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
                        if (!stepAttribute!.Layer.QHasFlag32((GroupDrawStepLayer)(1 << k)))
                            continue;
                        stepsInLayer[k].Add(type);
                        totalCount++;
                    }
                }
                this._renderStepManagers = new GroupRenderStepManager[totalCount];
                totalCount = 0;
                foreach (var steps in stepsInLayer)
                {
                    steps.Sort((x, y) => { 
                        var xAttribute = x.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        var yAttribute = y.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        return xAttribute.Priority.CompareTo(yAttribute.Priority);
                    });
                    foreach (var step in steps)
                    {
                        var stepAttribute = step.GetCustomAttribute<RenderGroupStepAttribute>()!;
                        if (stepAttribute.ManagerType == null)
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
                IReadonlyBlockChunk _chk;
                IReadonlyBlockChunk[] _chk3x3Grid;
                vec2i _groupLocalCoord;
                vec2i _groupWorldCoord;
                recti _groupArea; 

                public BlockGroupDrawer(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord, GroupRenderStepManager[] renderStepManagers)
                {  
                    var chk = chk3x3Grid[4];
                    _chk3x3Grid = chk3x3Grid;
                    _groupLocalCoord = groupLocalCoord;
                    _groupWorldCoord = groupLocalCoord + chk.ChunkCoord * BlockChunk.RENDER_SPLIT_SIZE;
                    _chk = chk;
                    int groupSize = (1 << BlockChunk.CHUNK_SIZE_BIT) >> BlockChunk.RENDER_SPLIT_SIZE_BIT;
                    this._renderStepManagers = renderStepManagers;
                    _groupArea = new(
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

                public void Draw()
                { 
                    for(int i = 0; i < _stepCount; i++)
                    {
                        if (_renderSteps[i] == null || !_activated[i])
                            continue;
                        if (_renderSteps[i]!.Disposed) _renderSteps[i] = null;
                        else _renderSteps[i]!.Draw();
                    }
                }

                public void Update(IRenderGroupArgs args)
                { 
                    bool flag = false;
                    rect visibleArea = args.VisibleAreaF;
                    bool willDraw = visibleArea.Intersects(new(
                        this._groupArea.TopLeft,
                        this._groupArea.Size + vec2.One
                    ));
                     
                    for (int i = 0; i < _stepCount; i++)
                    {
                        bool sizeEligible = MathF.Min(visibleArea.Width * visibleArea.Height, 1e9f) <= _renderStepManagers[i].StepAttribute.MaximumBlockCapacity;
                        this._activated[i] = sizeEligible;
                        if (_renderSteps[i] == null)
                        {
                            // try create new step
                            if (willDraw && sizeEligible)
                            {
                                flag = true;
                                _renderSteps[i] = _renderStepManagers[i].Create(this._chk3x3Grid, this._groupLocalCoord);
                            }
                        }
                        else
                        {
                            if (_renderSteps[i]!.Disposed) _renderSteps[i] = null;
                            else
                            {
                                if (sizeEligible)
                                {
                                    _renderStepManagers[i].Heartbeat(_renderSteps[i]!);
                                    _renderSteps[i]!.Update(args);
                                }
                                flag = true;
                            }
                        }
                    }
                    if (!flag) this.Dispose();
                }

                public void OnBlockChanged(vec2i loc, BlockTemplate newBlock)
                { 
                    for(int i = 0; i < _stepCount; i++)
                    {
                        this._renderSteps[i]?.BlockChange(loc, newBlock);
                    }
                }

                public void AcceptMomentum(MomentumDistribution momentum)
                {
                    foreach (var step in this._renderSteps)
                    {
                        if (step == null || step.Disposed) continue;
                        step.AcceptMomentum(momentum);
                    }
                }
            }
             
            Dictionary<vec2i, BlockGroupDrawer> _drawerMap = new(64);
             
            class RenderGroupArgs() : IRenderGroupArgs
            {
                public float SceneTime { get; set; }
                public float TimeElapsed { get; set; }
                public recti VisibleArea { get; set; } = recti.Infinity;
                public rect VisibleAreaF { get; set; } = rect.Infinity;
            }
             
            RenderGroupArgs _updateArg = new(), _initArg = new();

            public IBlockGroupDrawer Create(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord)
            {
                var chk = chk3x3Grid[4];
                BlockGroupDrawer drawer = new(chk3x3Grid, groupLocalCoord, this._renderStepManagers);
                vec2i groupWorldCoord = groupLocalCoord + chk.ChunkCoord * BlockChunk.RENDER_SPLIT_SIZE;
                _drawerMap[groupWorldCoord] = drawer;
                drawer.Update(_initArg);
                return drawer;
            }

            List<vec2i> _toRemove = [];
            public override void Update(IFrameEventArgs args)
            {
                foreach (var step in this._renderStepManagers)
                {
                    step.Update(args);
                }
                
                recti area = this._wbd.VisibleArea();
                rect areaF = this._wbd.VisibleAreaF();
                _updateArg.SceneTime = args.SceneTime;
                _updateArg.TimeElapsed = args.TimeElapsed;
                _updateArg.VisibleArea = area;
                _updateArg.VisibleAreaF = areaF;

                _toRemove.Clear();

                foreach (var pair in _drawerMap)
                {
                    var (loc, drawer) = pair;
                    drawer.Update(_updateArg);
                    if (drawer.Disposed) _toRemove.Add(loc);
                }
                foreach (var loc in _toRemove)
                {
                    _drawerMap.Remove(loc);
                }
            }
            
            public GroupRenderStepManager GetStepManager<TStep>()
            { 
                return this._managerComponents[typeof(TStep)];
            }

            public void AcceptMomentum(MomentumDistribution momentum)
            { 
                float groupSize = (1 << BlockChunk.CHUNK_SIZE_BIT) >> BlockChunk.RENDER_SPLIT_SIZE_BIT;
                vec2i groupLoc = (vec2i)(momentum.Centre / groupSize);
                for(int dx = -1; dx <= 1; dx++)
                    for(int dy = -1; dy <= 1; dy++)
                    {
                        if (_drawerMap.TryGetValue(groupLoc + new vec2i(dx, dy), out var group))
                            group.AcceptMomentum(momentum);
                    }
            }
        }
    }
}
