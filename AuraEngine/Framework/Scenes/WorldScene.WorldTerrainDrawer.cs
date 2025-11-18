using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Concurrent;
using System.Reflection.Metadata.Ecma335;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    public class WorldTerrainDrawer : GameEntity<IWorldSceneData>
    {
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
        }

        public override void Draw(IFrameEventArgs args)
        {
            var cam = this.SceneData.Camera;
            vec2 camLoc = cam.Centre;
            vec2[] vertexs = new vec2[4];
            vec2[] dirs = [new(-1, -1), new(1, -1), new(1, 1), new(1, -1)];
            vec2 reach = this.Surface.XY(0.5f, 0.5f);
            Matrix invTransform = Matrix.Invert(SceneData.Camera.WorldTransform);
            int top = int.MaxValue, bottom = int.MinValue, left = int.MaxValue, right = int.MinValue;
            for (int i = 0; i < 4; i++)
            {
                vertexs[i] = (dirs[i] * reach * invTransform).Translation.XY;
                top = Math.Min(top, (int)vertexs[i].Y - 1);
                bottom = Math.Max(bottom, (int)vertexs[i].Y + 2);
                left = Math.Min(left, (int)vertexs[i].X - 1);
                right = Math.Max(right, (int)vertexs[i].X + 2);
            }

            var idt = this.SceneData.World.WorldTable;
            var spb = GameStates.Global.SpriteBatch;
            var chks = this.SceneData.World.GeneratingBuffers.Chunk;
            BlockChunk? chk = null;
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    int s = x >> BlockChunk.CHUNK_SIZE_BIT, t = y >> BlockChunk.CHUNK_SIZE_BIT;
                    if (chk == null || chk.ChunkCoord != new vec2i(s, t))
                        chk = chks.GetChunkAt(new(s, t));
                    var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]);

                    // this is slow because different block use different texture now. 
                    // sprite batch won't optimize this situation.
                    // TO DO: use vertex buffer to optimize terrain rendering.
                    if (blk.Texture == null)
                        continue;
                    spb.Draw(
                        blk.Texture, new rect(x, y, 1f, 1f), blk.SourceRect,
                        col.White, 0.0f, vec2.Zero, vec2.One,
                        Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0.0f
                    );
                }
            }
        }

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
