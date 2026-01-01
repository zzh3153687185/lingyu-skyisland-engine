using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{
    public static class ShaderProduction
    { 
        public static ShaderProduction<T> CreateManaged<T>(ISceneData sceneData) where T : IShader, IGameObject, new()
        {
            return new ShaderProduction<T>(sceneData.ShaderManager.Create<T>());
        }
    }

    /// <summary>
    /// Represents a render production that applies a specified shader to a render target during rendering operations.
    /// </summary>
    /// <typeparam name="TShader">The type of shader to apply. Must implement the <see cref="IShader"/> interface.</typeparam>
    /// <param name="shader">The shader instance to be used for rendering effects.</param>
    public sealed class ShaderProduction<TShader>(TShader shader) : RenderProduction where TShader : IShader
    {
        public TShader Shader => shader;

        public override RenderTarget2D Apply(RenderTarget2D source, IFrameEventArgs args)
        {
            // Apply the shader effect to the source render target.
            this.Shader["iResolution"]?.SetValue(source.Bounds.Size.ToVector2());

            // Create a new render target to hold the result.
            RenderTarget2D result = GetBuffer(source.Width, source.Height);
            
            // Draw the source render target with the shader applied.
            this.UseRenderTarget(result);
            var spriteBatch = GameStates.Global.SpriteBatch;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, this.Shader);
            spriteBatch.Draw(source, new rect(0, 0, source.Width, source.Height), col.White);
            spriteBatch.End();

            if (BufferInPool(source)) ReleaseBuffer(source);
            return result;
        }
    }
}
