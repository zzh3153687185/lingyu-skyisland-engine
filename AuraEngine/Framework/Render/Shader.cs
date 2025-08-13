using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// The default implement of the IShader interface.
    /// </summary>
    public class Shader : IShader, IGameObject
    {
        public Shader(IShaderManager manager, Effect effect)
        {
            manager.AddInstance(this);
            this.InnerEffect = effect;
        }

        public Effect InnerEffect { get; private set; }

        public bool Disposed { get; private set; }

        public ISceneData SceneData { get; private set; } = null!;

        public bool IsDestroyed => this.Disposed;

        public virtual void ApplyParameters()
        {
            InnerEffect.Parameters["iTime"]?.SetValue(this.Time);
        }

        protected List<Texture2D> UniformSamplers { get; private set; } = [];

        public void ApplyTextures(int offset)
        {
            for (int i = 0; i < this.UniformSamplers.Count; i++)
            {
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

        public virtual void Update(IFrameEventArgs args)
        {
            this.Time += args.TimeElapsed * this.TickSpeed;
        }

        public void Extract(ICollection<IGameObject> target)
        {
            target.Add(this);
        }

        public void InstanceDestroy()
        {
            this.Disposed = true;
        }
    }
}
