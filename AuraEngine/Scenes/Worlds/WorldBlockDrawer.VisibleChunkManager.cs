using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldBlockDrawer
    {
        private class VisibleChunkManager(IVisibleAreaProvider visibleAreaProvider, IRenderGroupManager renderGroupManager) : GameObject<IWorldSceneData>
        {
            private IRenderGroupManager _renderGroupManager = renderGroupManager;
            private readonly IVisibleAreaProvider _visibleAreaProvider = visibleAreaProvider; 
            
            private float _time = 0.0f;
            IReadonlyBlockChunk[] _chunks3x3Grid = new IReadonlyBlockChunk[9];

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
                                if(cur is null)
                                {
                                    suc = false;
                                    break;
                                }
                                _chunks3x3Grid[idx] = cur;
                                idx++;
                            }
                            if (!suc) break;
                        }
                        if (!suc) continue;

                        var chk = _chunks3x3Grid[4];

                        for (int locS = 0; locS < BlockChunk.RENDER_SPLIT_SIZE; locS++)
                            for (int locT = 0; locT < BlockChunk.RENDER_SPLIT_SIZE; locT++)
                            {
                                if (chk.ExistDrawer(locS, locT)) continue;
                                var renderGroup = this._renderGroupManager.Create([.._chunks3x3Grid], new(locS, locT));
                                chk.AttachDrawer(locS, locT, renderGroup);
                            }
                    }
            }
        }
    }
}
