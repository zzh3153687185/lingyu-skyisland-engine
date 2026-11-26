using AuraEngine.Framework;
using AuraEngine.Framework.Render;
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
        private readonly int _blockCapacity = 4096;
        private readonly int _lineCapacity;

        public int BlockCapacity => _blockCapacity;

        public vec2i BlockTextureSize { get; private init; }

        public BlockAtlasSurface(vec2i blockTextureSize)
        {
            this.BlockTextureSize = blockTextureSize;
            this._lineCapacity = 4096 / blockTextureSize.X;
            this.Name = "BLOCK";
            this.Size = SurfaceSize.Const(
                this._lineCapacity * blockTextureSize.X,
                ((this._blockCapacity + this._lineCapacity - 1) / this._lineCapacity) * blockTextureSize.Y
            );
            AtlasShader copyEffect = new AtlasShader();
            copyEffect.Projection = Matrix.CreateOrthographicOffCenter(
                0, this.Size.Width, this.Size.Height, 0, 0, 1);
            this._effect = copyEffect;
            this.BlockTextureSize = blockTextureSize;
        }
        private readonly AtlasShader _effect;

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
            public readonly Vp2t[] Vertices;

            public WriteArgs(Texture2D texture, Vp2t[] vertices)
            {
                this.Texture = texture;
                this.Vertices = vertices;
            }
        }
        private readonly List<WriteArgs> _writeList = new(8);

        public void Write(Texture2D texture, rect source, int index)
        {
            if (index >= this._blockCapacity || index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index to write the texture");

            if ((vec2i)source.Size != this.BlockTextureSize)
                throw new ArgumentException(nameof(source), "Source area must be match the block size");

            int s = index % this._lineCapacity, t = index / this._lineCapacity;

            Vp2t[] vertices = new Vp2t[4];
            float left = s * this.BlockTextureSize.X;
            float right = left + this.BlockTextureSize.X;
            float top = t * this.BlockTextureSize.Y;
            float bottom = top + this.BlockTextureSize.Y;

            vec2 textureSize = texture.Size;

            vertices[0] = new Vp2t(new(left, top), source.TopLeft / textureSize);
            vertices[1] = new Vp2t(new(right, top), source.TopRight / textureSize);
            vertices[2] = new Vp2t(new(right, bottom), source.BottomRight / textureSize);
            vertices[3] = new Vp2t(new(left, bottom), source.BottomLeft / textureSize);

            this._writeList.Add(new(texture, vertices));
        }

        public rect Read(int index)
        {
            int s = index % this._lineCapacity, t = index / this._lineCapacity;
            float facW = 1.0f / this._buf1!.Width, facH = 1.0f / this._buf1.Height;
            return new(
                s * this.BlockTextureSize.X * facW, t * this.BlockTextureSize.Y * facH,
                this.BlockTextureSize.X * facW, this.BlockTextureSize.Y * facH
            );
        }

        private RenderTarget2D? _buf1, _buf2;

        [MemberNotNull(nameof(_buf1), nameof(_buf2))]
        private void EnsureTargetExist()
        {
            this._buf1 ??= this.GenerateTarget(this.Size.Width, this.Size.Height);
            this._buf2 ??= this.GenerateTarget(this.Size.Width, this.Size.Height);
        }

        internal override void ReleaseOwnedTargets()
        {
            _buf1?.Dispose();
            _buf1 = null;
            _buf2?.Dispose();
            _buf2 = null;
            base.ReleaseOwnedTargets();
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

                this._effect.ApplyParameters();
                // this.InnerEffect.Parameters["WorldViewProjection"].SetValue(World * View * Projection);
                // this.InnerEffect.Parameters["SpriteTexture"].SetValue(Texture);
                this._effect.ApplyEffect();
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
