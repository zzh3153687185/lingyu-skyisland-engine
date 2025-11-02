using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Represents a render production that applies a color split effect to an input image, blending distinct colors on
    /// the left and right sides with an adjustable offset.
    /// </summary>
    /// <remarks>Use this class to create visual effects where the source image is split into colored regions,
    /// typically for stylized rendering or highlighting. The effect is controlled by the ColorLeft and ColorRight
    /// properties, which determine the colors applied to each side, and the OffsetUV property, which adjusts the
    /// separation between the regions. This class is sealed and cannot be inherited.</remarks>
    public sealed class ColorSplitProduction : RenderProduction
    {
        public vec3 ColorLeft { get; set; } = new vec3(1.0f, 0.0f, 0.0f);
        public vec3 ColorRight { get; set; } = new vec3(0.0f, 0.0f, 1.0f);
        public vec2 OffsetUV { get; set; } = new vec2(0.004f, 0.0f);

        public override RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args)
        {
            // Create a new render target to hold the result.
            RenderTarget2D result = GetBuffer(source.Width, source.Height);
            // Draw the source render target with color split effect applied.
            this.UseRenderTarget(result);
            var spriteBatch = GameStates.Global.SpriteBatch;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null);
            rect mid = new(vec2.One, source.Size);
            rect left = mid - OffsetUV * result.Size;
            rect right = mid + OffsetUV * result.Size;
            vec3 colorMid = vec3.One - (ColorLeft + ColorRight);
            VertexPositionColorTexture[] vertexs = [
                new(new(left.TopLeft, 0.0f), ColorLeft.ToColor(), new vec2(0f, 0f)),
                new(new(left.BottomLeft, 0.0f), ColorLeft.ToColor(), new vec2(0f, 1f)),
                new(new(left.TopRight, 0.0f), ColorLeft.ToColor(), new vec2(1f, 0f)),
                new(new(left.BottomRight, 0.0f), ColorLeft.ToColor(), new vec2(1f, 1f)),

                new(new(mid.TopLeft, 0.0f), colorMid.ToColor(), new vec2(0f, 0f)),
                new(new(mid.BottomLeft, 0.0f), colorMid.ToColor(), new vec2(0f, 1f)),
                new(new(mid.TopRight, 0.0f), colorMid.ToColor(), new vec2(1f, 0f)),
                new(new(mid.BottomRight, 0.0f), colorMid.ToColor(), new vec2(1f, 1f)),

                new(new(right.TopLeft, 0.0f), ColorRight.ToColor(), new vec2(0f, 0f)),
                new(new(right.BottomLeft, 0.0f), ColorRight.ToColor(), new vec2(0f, 1f)),
                new(new(right.TopRight, 0.0f), ColorRight.ToColor(), new vec2(1f, 0f)),
                new(new(right.BottomRight, 0.0f), ColorRight.ToColor(), new vec2(1f, 1f))
            ];
            spriteBatch.DrawVertex(source, 0.0f, [0, 1, 2, 1, 2, 3, 4, 5, 6, 5, 6, 7, 8, 9, 10, 9, 10, 11], null, vertexs);
            spriteBatch.End();
            if (BufferInPool(source)) ReleaseBuffer(source);
            return result;
        }
    }
}
