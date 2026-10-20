using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Blocks;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class VisibleChunkDrawer(IVisibleAreaProvider visibleAreaProvider, IRenderGroupManager renderGroupManager) : GameEntity<IWorldSceneData>
        {
            private class ChunkDrawer
            {
                private readonly IBlockGroupDrawer?[,] _drawers = new IBlockGroupDrawer[BlockChunk.RENDER_SPLIT_SIZE, BlockChunk.RENDER_SPLIT_SIZE];

                public void UpdateDrawer(vec2i chunkLocal, BlockTemplate block)
                {
                    int locS = chunkLocal.X >> BlockChunk.GROUP_SIZE_BIT,
                        locT = chunkLocal.Y >> BlockChunk.GROUP_SIZE_BIT;

                    var curDrawer = this._drawers[locS, locT];
                    if (curDrawer != null)
                    {
                        if (curDrawer.Disposed)
                        {
                            this._drawers[locS, locT] = null;
                        }
                        else
                        {
                            curDrawer.OnBlockChanged(chunkLocal, block);
                        }
                    }
                }
                public void AttachDrawer(int locS, int locT, IBlockGroupDrawer drawer)
                {
                    var old = this._drawers[locS, locT];
                    old?.Dispose();
                    this._drawers[locS, locT] = drawer;
                }
                public bool ExistDrawer(int locS, int locT)
                {
                    var cur = this._drawers[locS, locT];
                    if (cur is null) return false;
                    if (cur.Disposed)
                    {
                        this._drawers[locS, locT] = null;
                        return false;
                    }
                    return true;
                }

                public void ExtractInLocalArea(IGroupStepCollector collector, recti localUV)
                {
                    int renderBlockSize = BlockChunk.CHUNK_SIZE / BlockChunk.RENDER_SPLIT_SIZE;
                    int l = localUV.Left / renderBlockSize;
                    int r = (localUV.Right + renderBlockSize - 1) / renderBlockSize;
                    int t = localUV.Top / renderBlockSize;
                    int b = (localUV.Bottom + renderBlockSize - 1) / renderBlockSize;
                    for (int locS = l; locS < r; locS++)
                        for (int locT = t; locT < b; locT++)
                        {
                            if (this.ExistDrawer(locS, locT)) this._drawers[locS, locT]!.ExtractStep(collector);
                        }
                }
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.SceneData.SyncInteractManager.InitiativeInteracter.AfterOverlayBreak += this.InitiativeInteracter_AfterOverlayBreak;
                this._collector.Initialize(_renderGroupManager);
            }

            private BlockTemplate _voidOverlay = new VoidOverlay();

            private void InitiativeInteracter_AfterOverlayBreak(IBlockBreakArgs obj)
            {
                vec2i chk = vec2.Floor(obj.WorldCoord * 1.0f / BlockChunk.CHUNK_SIZE);
                vec2i local = obj.WorldCoord - chk * BlockChunk.CHUNK_SIZE;
                _drawers[chk].UpdateDrawer(local, _voidOverlay);
            }

            private class GroupStepCollector() : IGroupStepCollector
            {
                int _stepCount;
                IRenderGroupManager _mng = null!;
                public void Initialize(IRenderGroupManager mng)
                {
                    _mng = mng;
                    _stepCount = mng.StepCount;
                    _groupSteps = new List<IRenderGroupStep>[_stepCount];
                    for (int i = 0; i < _stepCount; i++)
                        _groupSteps[i] = new(32);
                }
                List<IRenderGroupStep>[] _groupSteps = null!;
                public void Begin()
                {
                    for (int i = 0; i < _stepCount; i++)
                        _groupSteps[i].Clear();
                }
                public void Collect(int orderBucket, IRenderGroupStep step)
                {
                    _groupSteps[orderBucket].Add(step);
                }
                public void EndAndDraw(IWorldSceneData worldSceneData, IFrameEventArgs args)
                {
                    var entityMng = worldSceneData.SyncInteractManager.EntityBuffer;
                    bool dawnGroundDrawn=false;

                    for (int i = 0; i < _stepCount; i++)
                    {
                        if (!_mng.BeginStep(args, i)) continue;
                        if(!dawnGroundDrawn && _groupSteps[i].Count>0 && _groupSteps[i][0] is GroupStepSolidShadowCast)
                        {
                            worldSceneData.Dawn?.DrawGround(args);
                            dawnGroundDrawn=true;
                        }
                        foreach (var step in _groupSteps[i])
                        {
                            step.DrawBlock();
                            step.DrawEntity(entityMng.GetIn(step.GroupWorldArea));
                        }
                        _mng.EndStep(i);
                    }
                }
            }

            private readonly Dictionary<vec2i, ChunkDrawer> _drawers = [];

            private readonly IVisibleAreaProvider _visibleAreaProvider = visibleAreaProvider;
            private readonly IRenderGroupManager _renderGroupManager = renderGroupManager;

            private readonly GroupStepCollector _collector = new();

            public override void Draw(IFrameEventArgs args)
            {
                var viewport = this._visibleAreaProvider.VisibleArea();
                int left = viewport.Left, right = viewport.Right, top = viewport.Top, bottom = viewport.Bottom;

                int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                    ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

                var chks = this.SceneData.SyncInteractManager.ChunkBuffer;
                _collector.Begin();

                for (int s = sleft; s <= sright; s++)
                    for (int t = ttop; t <= tbottom; t++)
                    {
                        var chk = chks.GetChunkAt(new(s, t));
                        if (chk is null) continue;
                        if (!this._drawers.TryGetValue(new(s, t), out var drawer)) continue;

                        recti local = viewport;
                        local -= new vec2i(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT);
                        int locLeft = local.Left, locRight = local.Right, locTop = local.Top, locBottom = local.Bottom;
                        if (locLeft < 0) locLeft = 0;
                        if (locTop < 0) locTop = 0;
                        if (locRight >= BlockChunk.CHUNK_SIZE) locRight = BlockChunk.CHUNK_SIZE - 1;
                        if (locBottom >= BlockChunk.CHUNK_SIZE) locBottom = BlockChunk.CHUNK_SIZE - 1;
                        local = new recti(locLeft, locTop, locRight - locLeft, locBottom - locTop);

                        drawer.ExtractInLocalArea(_collector, local);
                    }

                _collector.EndAndDraw(this.SceneData, args);
            }

            private float _time = 0.0f;
            private readonly IReadonlyBlockChunk[] _chunks3x3Grid = new IReadonlyBlockChunk[9];

            public override void Update(IFrameEventArgs args)
            {
                this._time += args.TimeElapsed;
                if (this._time < 1f) return;
                this._time -= 1f;

                recti viewport = this._visibleAreaProvider.VisibleArea();

                int left = viewport.Left, right = viewport.Right, top = viewport.Top, bottom = viewport.Bottom;

                int sleft = left >> BlockChunk.CHUNK_SIZE_BIT, sright = right >> BlockChunk.CHUNK_SIZE_BIT,
                    ttop = top >> BlockChunk.CHUNK_SIZE_BIT, tbottom = bottom >> BlockChunk.CHUNK_SIZE_BIT;

                var chks = this.SceneData.SyncInteractManager.ChunkBuffer;

                for (int s = sleft; s <= sright; s++)
                    for (int t = ttop; t <= tbottom; t++)
                    {
                        bool suc = true;
                        int idx = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                var cur = chks.GetChunkAt(new(s + dx, t + dy));
                                if (cur is null)
                                {
                                    suc = false;
                                    break;
                                }
                                this._chunks3x3Grid[idx] = cur;
                                idx++;
                            }
                            if (!suc) break;
                        }
                        if (!suc) continue;
                         
                        if (!this._drawers.TryGetValue(new(s, t), out var drawer))
                            this._drawers.Add(new(s, t), drawer = new());

                        for (int locS = 0; locS < BlockChunk.RENDER_SPLIT_SIZE; locS++)
                            for (int locT = 0; locT < BlockChunk.RENDER_SPLIT_SIZE; locT++)
                            {
                                if (drawer.ExistDrawer(locS, locT)) continue;
                                var renderGroup = this._renderGroupManager.Create([.. this._chunks3x3Grid], new(locS, locT));
                                drawer.AttachDrawer(locS, locT, renderGroup);
                            }
                    }
            }
        }
    }
}
