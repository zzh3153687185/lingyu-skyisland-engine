using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class BlockAtlasSurface : Surface, IBlockAtlasSurface
    {
        // 100 MB GPU Memory
        public const int BLOCK_CAPACITY = 4096;
        public static readonly int LINE_CAPACITY = 4096 / BlockTemplate.CELL_PIXEL_SIZE;

        public BlockAtlasSurface()
        {
            this.Name = "BLOCK";
            this.Size = SurfaceSize.Const(
                LINE_CAPACITY * BlockTemplate.CELL_PIXEL_SIZE,
                ((BLOCK_CAPACITY + LINE_CAPACITY - 1) / LINE_CAPACITY) * BlockTemplate.CELL_PIXEL_SIZE
            );
            DefaultTransformShader copyEffect = DefaultTransformShader.NewVPT();
            copyEffect.Projection = Matrix.CreateOrthographicOffCenter(
                0, this.Size.Width, this.Size.Height, 0, 0, 1);
            this._effect = copyEffect;
        }
        private readonly DefaultTransformShader _effect;

        protected RenderTarget2D GenerateTarget(int width, int height)
        {
            return new RenderTarget2D(
                GameStates.Global.Device, width, height,
                true, SurfaceFormat.Color, DepthFormat.None)
            { Name = this.Name + "_FIRST" };
        }

        private readonly struct WriteArgs
        {
            public readonly Texture2D Texture;
            public readonly VertexPositionTexture[] Vertices;

            public WriteArgs(Texture2D texture, VertexPositionTexture[] vertices)
            {
                this.Texture = texture;
                this.Vertices = vertices;
            }
        }
        private readonly List<WriteArgs> _writeList = new(8);

        public void Write(Texture2D texture, rect source, int index)
        {
            if (index >= BLOCK_CAPACITY || index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index to write the texture");

            if (source.Size.ToPoint() != new vec2i(BlockTemplate.CELL_PIXEL_SIZE, BlockTemplate.CELL_PIXEL_SIZE))
                throw new ArgumentException(nameof(source), "Source area must be match the block size");

            int s = index % LINE_CAPACITY, t = index / LINE_CAPACITY;

            VertexPositionTexture[] vertices = new VertexPositionTexture[4];
            float left = s * BlockTemplate.CELL_PIXEL_SIZE;
            float right = left + BlockTemplate.CELL_PIXEL_SIZE;
            float top = t * BlockTemplate.CELL_PIXEL_SIZE;
            float bottom = top + BlockTemplate.CELL_PIXEL_SIZE;

            vec2 textureSize = texture.Size;

            vertices[0] = new VertexPositionTexture(new Vector3(left, top, 0), source.TopLeft / textureSize);
            vertices[1] = new VertexPositionTexture(new Vector3(right, top, 0), source.TopRight / textureSize);
            vertices[2] = new VertexPositionTexture(new Vector3(right, bottom, 0), source.BottomRight / textureSize);
            vertices[3] = new VertexPositionTexture(new Vector3(left, bottom, 0), source.BottomLeft / textureSize);

            this._writeList.Add(new(texture, vertices));
        }

        public rect Read(int index)
        {
            int s = index % LINE_CAPACITY, t = index / LINE_CAPACITY;
            float facW = this._buf1!.Width, facH = this._buf1.Height;
            float stepW = 0.05f / facW, stepH = 0.05f / facH;
            return new(
                s * BlockTemplate.CELL_PIXEL_SIZE / facW + stepW, t * BlockTemplate.CELL_PIXEL_SIZE / facH + stepH,
                BlockTemplate.CELL_PIXEL_SIZE / facW - 2 * stepW, BlockTemplate.CELL_PIXEL_SIZE / facH - 2 * stepH
            );
        }

        private RenderTarget2D? _buf1, _buf2;
        [MemberNotNull(nameof(_buf1), nameof(_buf2))]
        private void EnsureTargetExist()
        {
            this._buf1 ??= this.GenerateTarget(this.Size.Width, this.Size.Height);
            this._buf2 ??= this.GenerateTarget(this.Size.Width, this.Size.Height);
        }

        public override void BeginDraw(IFrameEventArgs args)
        {
            // this surface does not call sprite batch so it does not use base.BeginDraw
        }

        public override void EndDraw()
        {
            this.EnsureTargetExist();
            // this surface does not call sprite batch so it does not use base.EndDraw
            this.RenderTarget = this._buf1;
            if (this._writeList.Count == 0) return;

            (this._buf1, this._buf2) = (this._buf2, this._buf1);
            this._buf1.UseRenderTarget();
            DrawingUtil.ClearAndFillWith(this._buf2);

            var gd = GameStates.Global.Device;
            gd.SamplerStates[0] = SamplerState.PointClamp;
            gd.BlendState = BlendState.Opaque;
            foreach (var data in this._writeList)
            {
                var texture = data.Texture;
                var vertices = data.Vertices;

                this._effect.Texture = texture;
                this._effect.ApplyParameters();
                // this.InnerEffect.Parameters["WorldViewProjection"].SetValue(World * View * Projection);
                // this.InnerEffect.Parameters["SpriteTexture"].SetValue(Texture);
                this._effect.ApplyDefaultPass();
                // InnerEffect.CurrentTechnique.Passes[0].Apply();
                gd.Textures[0] = texture;
                gd.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    vertices, 0, 4, [0, 1, 2, 0, 2, 3], 0, 2);
            }
            this.RenderTarget = this._buf1;
            this._writeList.Clear();
        }
    }
}
