using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The effect load from mgfxc.
    /// </summary>
    public class MGShader : IShader, IGameObject
    {
        public MGShader(Effect effect)
        {
            this.InnerEffect = effect;
        }

        public Effect InnerEffect { get; private set; }

        public bool Disposed { get; private set; }

        public ISceneData SceneData { get; private set; } = null!;

        public bool IsDestroyed => this.Disposed;

        public virtual void ApplyParameters()
        {
            this.InnerEffect.Parameters["iTime"]?.SetValue(this.Time);
        }

        protected List<Texture2D> UniformSamplers { get; private set; } = [];

        public void ApplyTextures(int offset)
        {
            for (int i = 0; i < this.UniformSamplers.Count; i++)
            {
                if (this.UniformSamplers[i] != null)
                    GameStates.Global.Device.Textures[i + offset] = this.UniformSamplers[i];
            }
        }

        public void Initialize(ISceneData data)
        {
            this.SceneData = data;
        }

        public void AddInstance(IGameObject subObject)
        {
            throw new NotSupportedException("Shader does not support sub-objects. ");
        }

        /// <summary>
        /// The speed of the shader tick, default is 1.0f.
        /// </summary>
        public float TickSpeed { get; set; } = 1.0f;
        public float Time { get; set; } = 0.0f;

        public EffectParameter? this[string name]
        {
            get
            {
                return this.InnerEffect.Parameters[name];
            }
        }
        
        public virtual void Update(IFrameEventArgs args)
        {
            this.Time += args.TimeElapsed * this.TickSpeed;
        }

        public void Extract(ICollection<IGameObject> target)
        {
            target.Add(this);
        }

        public void InstanceDestroy(IFrameEventArgs args)
        {
            this.Disposed = true;
        }

        public void ApplyEffect()
        {
            this.InnerEffect.CurrentTechnique.Passes[0].Apply();
        }
    }
}
