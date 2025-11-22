using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class BlockTextureBuffer : Surface
    {
        // 100 MB GPU Memory
        public const int BLOCK_CAPACITY = 4096;
        public static readonly int LINE_CAPACITY = 4096 / BlockTemplate.CELL_PIXEL_SIZE;

        public BlockTextureBuffer()
        {
            this.Name = "BLOCK";
            this.Size = SurfaceSize.Const(
                LINE_CAPACITY * BlockTemplate.CELL_PIXEL_SIZE,
                ((BLOCK_CAPACITY + LINE_CAPACITY - 1) / LINE_CAPACITY) * BlockTemplate.CELL_PIXEL_SIZE
            ); 
            BasicEffect copyEffect = new BasicEffect(GameStates.Global.Device);
            copyEffect.TextureEnabled = true; 
            copyEffect.Projection = Matrix.CreateOrthographicOffCenter(
                0, Size.Width, Size.Height, 0, 0, 1);
            _effect = copyEffect;
        }
        BasicEffect _effect;

        private bool _dirty = false;

        protected override RenderTarget2D GenerateRawTarget(int width, int height)
        {
            return new RenderTarget2D(
                GameStates.Global.Device, width, height,
                true, SurfaceFormat.Color, DepthFormat.None)
            { Name = this.Name + "_FIRST" };
        }

        public void Write(Texture2D texture, rect source, int index)
        {
            if (index >= BLOCK_CAPACITY || index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index to write the texture");

            if (source.Size.ToPoint() != new vec2i(BlockTemplate.CELL_PIXEL_SIZE, BlockTemplate.CELL_PIXEL_SIZE))
                throw new ArgumentException(nameof(source), "Source area must be match the block size");

            _dirty = true;
            var gd = GameStates.Global.Device;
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

            this._effect.Texture = texture;

            foreach (EffectPass pass in this._effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.Textures[0] = texture;
                gd.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    vertices, 0, 4, [0, 1, 2, 0, 2, 3], 0, 2);
            } 
        }

        public rect Read(int index)
        { 
            int s = index % LINE_CAPACITY, t = index / LINE_CAPACITY;
            float facW = this.RawBuffer!.Width, facH = this.RawBuffer.Height;
            float stepW = 0.5f / facW, stepH = 0.5f / facH;
            return new(
                s * BlockTemplate.CELL_PIXEL_SIZE / facW + stepW, t * BlockTemplate.CELL_PIXEL_SIZE / facH + stepH,
                BlockTemplate.CELL_PIXEL_SIZE / facW - 2 * stepW, BlockTemplate.CELL_PIXEL_SIZE / facH - 2 * stepH
            );
        }

        public override void BeginDraw(IFrameEventArgs args)
        {
            this.ValidateBound();
            // this surface does not call sprite batch so it does not use base.BeginDraw
            this.RawBuffer.UseRenderTarget(); 
        }

        public override void EndDraw()
        {
            // this surface does not call sprite batch so it does not use base.EndDraw
            this.RenderTarget = this.RawBuffer;
            if (_dirty)
            {
                _dirty = false; 
            }
        }
    }
}
