using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{
    public sealed class ShaderProduction<TShader>(TShader shader) : RenderProduction where TShader : IShader
    {
        public TShader Shader => shader;

        public override RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args)
        {
            // Apply the shader effect to the source render target.
            this.Shader.InnerEffect.Parameters["iResolution"]?.SetValue(source.Bounds.Size.ToVector2());
            this.UseShader(this.Shader);

            // Create a new render target to hold the result.
            RenderTarget2D result = GetBuffer(source.Width, source.Height);
            
            // Draw the source render target with the shader applied.
            this.UseRenderTarget(result);
            this.DrawTexture(source);

            if(BufferInPool(source)) ReleaseBuffer(source);
            return result;
        }
    }
}
