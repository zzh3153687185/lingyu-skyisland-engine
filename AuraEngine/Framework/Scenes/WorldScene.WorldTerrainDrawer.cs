using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Runtime.InteropServices.JavaScript;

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
            Matrix invTransform = Matrix.Invert(this.SceneData.Camera.WorldTransform);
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
            vec2i chkLoc = new(int.MaxValue);
            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    int s = x >> BlockChunk.CHUNK_SIZE_BIT, t = y >> BlockChunk.CHUNK_SIZE_BIT;
                    if (chk == null || chk.ChunkCoord != new vec2i(s, t))
                    {
                        chk = chks.GetChunkAt(new(s, t));
                        chkLoc = new(s, t);
                    }
                    if (chk == null) continue;

                    var blk = idt.GetBlock(chk[x & (BlockChunk.CHUNK_SIZE - 1), y & (BlockChunk.CHUNK_SIZE - 1)]);

                    // this is slow because different block use different texture now. 
                    // sprite batch won't optimize this situation.
                    // TO DO: use vertex buffer to optimize terrain rendering.
                    if (blk.Texture == null)
                        continue;
                    var area = new rect(x, y, 1f, 1f);
                    spb.Draw(
                        blk.Texture, area, blk.SourceRect,
                        col.White, 0.0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.01f
                    );
                }
            }
            left >>= BlockChunk.CHUNK_SIZE_BIT; right >>= BlockChunk.CHUNK_SIZE_BIT;
            top >>= BlockChunk.CHUNK_SIZE_BIT; bottom >>= BlockChunk.CHUNK_SIZE_BIT;
            if (this._drawChunkInfo)
                for (int s = left; s <= right; s++)
                {
                    for (int t = top; t <= bottom; t++)
                    {
                        rect area = new rect(s << BlockChunk.CHUNK_SIZE_BIT, t << BlockChunk.CHUNK_SIZE_BIT, BlockChunk.CHUNK_SIZE, BlockChunk.CHUNK_SIZE);
                        vec2[] ver = area.GetVertexs();
                        // spb.Draw(Textures.PixUnit, area, null, col.Silver * ((s + t & 1) * 0.25f + 0.25f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.0f);
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(ver[i], ver[(i + 1) & 3], 0.1f, col.Red, 0.5f, Textures.PixUnit);
                        }
                        var centre = area.Centre;
                        string text = $"({s}, {t})";
                        spb.DrawString(Fonts.Unifont, text, centre, col.Gold, 0.0f, Fonts.Unifont.MeasureString(text) * 0.5f, 0.25f, SpriteEffects.None, 0.1f, null);
                    }
                }
        }

        private bool _drawChunkInfo = false;

        public override void Update(IFrameEventArgs args)
        {
            if (GameStates.KeyInput.OnPress(Keys.B) && GameStates.KeyInput.Hold(Keys.LeftControl))
            {
                this._drawChunkInfo ^= true;
            }
        }
    }
}
