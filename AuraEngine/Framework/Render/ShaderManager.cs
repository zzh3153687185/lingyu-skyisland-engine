using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Render
{
    /// <summary>
    /// Default implementation of IShaderManager <br/>
    /// Manages a collection of shader objects and provides functionality for creating, adding, and managing shader
    /// instances within a scene.
    /// </summary>
    /// <remarks>ShaderManager serves as a central point for handling shaders in a scene, allowing for the
    /// creation and organization of shader instances. It implements both IShaderManager and IGameObject interfaces,
    /// enabling integration with scene data and game object lifecycle management. The class supports adding only
    /// objects that implement the IShader interface, and maintains their association with the current scene data. Once
    /// destroyed via InstanceDestroy which may happen when exiting current scene, the manager should not be used for further shader management.</remarks>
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

        public MGShader Create(Effect effect)
        {
            MGShader shader = new(effect);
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
