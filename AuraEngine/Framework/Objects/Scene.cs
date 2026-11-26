using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Objects
{
    public abstract class Scene<T> : IScene where T : class, ISceneData
    {
        private T? _data;
        public T Data
        {
            get => this._data ?? throw new InvalidOperationException("You cannot get data before it is initialized.");
            init => this._data = value;
        }

        ISceneData IScene.Data => this.Data;

        private class SceneFrameArgs : IFrameEventArgs
        {
            public float TimeElapsed { get; set; }
            public float SceneTime { get; set; }
        }

        private float _time = 0.0f;
        protected float SceneTime => this._time;
        private readonly SceneFrameArgs _args = new();
        private bool _initialized = false;

        public event Action? Initialize;

        public virtual void Update(GameTime args)
        {
            if (!this._initialized)
            {
                this.Data.ComponentManager.InitializeScene(this.Data);
                this.Initialize?.Invoke();
                this._initialized = true;
            }
            this._time += (float)args.ElapsedGameTime.TotalMilliseconds / 16f;
            this._args.SceneTime = this._time;
            this._args.TimeElapsed = (float)args.ElapsedGameTime.TotalMilliseconds / 16f;

            this.Data.ComponentManager.Update(this._args);
        }
        public virtual RenderTarget2D Draw(GameTime args)
        {
            // Note that update call and draw call is not sync.
            // We only need update time elapsed in the arg to mark the time from last draw call.
            this._args.TimeElapsed = (float)args.ElapsedGameTime.TotalMilliseconds / 16f;
            this.Data.ComponentManager.RenderSurfaces(this._args);
            RenderTarget2D? ret = this.Data.SurfaceManager.Default.RenderTarget
                ?? throw new InvalidOperationException("Default surface render target is null. Make sure the logic of component manager and surface manager is correct.");
            return ret;
        }
        public virtual void Leave() {
            this.Data.ComponentManager.InstanceDestroy(_args);
            if (this.Data.SurfaceManager is Render.SurfaceManager surfaces)
            {
                GameStates.Global.Device.SetRenderTarget(null);
                surfaces.ReleaseOwnedTargets();
            }
        }
    }
}
