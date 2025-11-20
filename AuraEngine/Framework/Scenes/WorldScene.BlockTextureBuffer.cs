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

        public void Write(Texture2D texture, int index)
        {
            if (index >= BLOCK_CAPACITY || index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index to write the texture");

            _dirty = true;
            var gd = GameStates.Global.Device;
            int s = index % LINE_CAPACITY, t = index / LINE_CAPACITY;

            VertexPositionTexture[] vertices = new VertexPositionTexture[4];
            float left = s * BlockTemplate.CELL_PIXEL_SIZE;
            float right = left + texture.Width;
            float top = t * BlockTemplate.CELL_PIXEL_SIZE;
            float bottom = top + texture.Height;

            vertices[0] = new VertexPositionTexture(new Vector3(left, top, 0), new Vector2(0, 0));
            vertices[1] = new VertexPositionTexture(new Vector3(right, top, 0), new Vector2(1, 0));
            vertices[2] = new VertexPositionTexture(new Vector3(left, bottom, 0), new Vector2(0, 1));
            vertices[3] = new VertexPositionTexture(new Vector3(right, bottom, 0), new Vector2(1, 1));

            foreach (EffectPass pass in this._effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.Textures[0] = texture;
                gd.DrawUserPrimitives(
                    PrimitiveType.TriangleStrip,
                    vertices, 0, 2);
            } 
        }

        public rect Read(int index)
        {
            int s = index % LINE_CAPACITY, t = index / LINE_CAPACITY;
            return new(
                s * BlockTemplate.CELL_PIXEL_SIZE, t * BlockTemplate.CELL_PIXEL_SIZE,
                BlockTemplate.CELL_PIXEL_SIZE, BlockTemplate.CELL_PIXEL_SIZE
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
                this.RenderTarget!.GenerateMipmaps();
            }
        }
    }
}
