using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    public class ShaderManager : IShaderManager, IGameObject
    {
        public HashSet<IGameObject> Shaders { get; } = [];

        public ISceneData SceneData => this._data;

        public bool IsDestroyed { get; private set; } = false;

        public void AddInstance(IGameObject subObject)
        {
            if (subObject is IShader)
            {
                subObject.Initialize(this._data);
                this.Shaders.Add(subObject);
            }
            else
            {
                throw new InvalidOperationException("ShaderManager only supports IShader instances.");
            }
        }
        private ISceneData _data = null!;

        public void Initialize(ISceneData data)
        {
            this._data = data;
        }

        public virtual void Update(IFrameEventArgs args)
        {
            // do nothing.
        }

        public void Extract(ICollection<IGameObject> target)
        {
            this.Shaders.Foreach(target.Add);
        }

        public virtual void InstanceDestroy(IFrameEventArgs args)
        {
            this.IsDestroyed = true;
        }

        public Shader Create(Effect effect)
        {
            Shader shader = new(effect);
            this.AddInstance(shader);
            return shader;
        }
        public T Create<T>() where T : IShader, IGameObject, new()
        {
            T ret = new();
            this.AddInstance(ret);
            return ret;
        }
    }
}
