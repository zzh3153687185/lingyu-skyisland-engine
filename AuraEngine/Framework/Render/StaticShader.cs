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

        public EffectParameter? this[string name]
        {
            get
            {
                return this.InnerEffect.Parameters[name];
            }
        }

        public void ApplyTextures(int offset)
        {
            for (int i = 0; i < this.UniformSamplers.Count; i++)
            {
                if (this.UniformSamplers[i] != null)
                    GameStates.Global.Device.Textures[i + offset] = this.UniformSamplers[i];
            }
        }

        public void ApplyEffect()
        {
            this.InnerEffect.CurrentTechnique.Passes[0].Apply();
        }
    }
}
