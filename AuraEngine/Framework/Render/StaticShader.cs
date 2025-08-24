using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    public class StaticShader : IShader
    {
        public StaticShader(Effect effect)
        { 
            this.InnerEffect = effect;
        }

        public Effect InnerEffect { get; private set; }

        public bool Disposed => InnerEffect.IsDisposed;

        public ISceneData SceneData { get; private set; } = null!; 

        public virtual void ApplyParameters()
        { 
        }

        protected List<Texture2D> UniformSamplers { get; private set; } = [];

        public void ApplyTextures(int offset)
        {
            for (int i = 0; i < this.UniformSamplers.Count; i++)
            {
                GameStates.Global.Device.Textures[i + offset] = this.UniformSamplers[i];
            }
        } 
    }
}
