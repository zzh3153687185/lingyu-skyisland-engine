using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    [Flags]
    public enum EscapePageActivateType
    {
        NextPage = 1 << 0,
        Back = 1 << 1,
        Reused = 1 << 2,
        NewInstance = 1 << 3,
    }
    public interface IEscapePageActivateArgs : IFrameEventArgs
    {
        EscapePageActivateType ActivateType { get; }
    }
    public partial class EscapeMenuController : GameEntity<IWorldSceneData>, IWorldController, IEscapeMenuController
    {
        private class EscapePageActivateArgs(IFrameEventArgs args, EscapePageActivateType activateType) : IFrameEventArgs, IEscapePageActivateArgs
        {
            private readonly IFrameEventArgs _args = args;
            public EscapePageActivateType ActivateType { get; private init; } = activateType;

            public float TimeElapsed => this._args.TimeElapsed;

            public float SceneTime => this._args.SceneTime;
        }

        private Func<EscapePage>? _initialPageFactory = null;

        /// <summary>
        /// Sets a custom initial page to open instead of MainMenuPage.
        /// Call this before the controller is enabled.
        /// </summary>
        public void SetInitialPage<T>() where T : EscapePage, new()
        {
            this._initialPageFactory = () => new T();
        }

        /// <summary>
        /// Resets to default behavior (opens MainMenuPage).
        /// </summary>
        public void ResetInitialPage()
        {
            this._initialPageFactory = null;
        }

        public override void AddInstance(IGameObject subObject)
        {
            base.AddInstance(subObject);
        }

        public void IntoNextPage(EscapePage page, IFrameEventArgs args)
        { 
            EscapePageActivateType type = EscapePageActivateType.NextPage;
            if (page.IsDestroyed)
            {
                page.Reuse();
                type |= EscapePageActivateType.Reused;
            }
            if (!page.Initialized)
            {
                page.Initialize(this.SceneData);
                type |= EscapePageActivateType.NewInstance;
            }
            page.Activate(new EscapePageActivateArgs(args, type));
            this._trace.Push(page);
        }

        private bool _enabled = false;

        private readonly Stack<EscapePage> _trace = [];
        private vec2 _lastResolution = vec2.Zero;
        public event GameEventHandler<IFrameEventArgs>? Enabled;
        public event GameEventHandler<IFrameEventArgs>? Disabled;
        private List<IGameObject> _fadeEasing = [];

        private ISurfaceMixer SurfaceMixer => this.SceneData.SurfaceMixer;

        public UICollection ControlCollection => _trace.Count > 0 ? _trace.Peek() : _emptyUICollection;
        private static UICollection _emptyUICollection = new();

        protected void OnEnabled(IFrameEventArgs args)
        {
            _enabledTotalTime = 0.0f;
            while (this._trace.Count > 0)
            {
                this._trace.Peek().InstanceDestroy(args);
                this._trace.Pop();
            }

            // Use custom initial page if set, otherwise default to MainMenuPage
            EscapePage initialPage = this._initialPageFactory?.Invoke() ?? new MainMenuPage();
            this._initialPageFactory = null; // Reset after use
            this.IntoNextPage(initialPage, args);

            this._fadeEasing.ForEach(s => s.InstanceDestroy(args));
            this._fadeEasing.Clear();
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldAlpha, 0.5f)
                .Run(t => this.SurfaceMixer.WorldAlpha = t));
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldUIAlpha, 0.5f)
                .Run(t => this.SurfaceMixer.WorldUIAlpha = t));
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.EscapeUIAlpha, 1.0f)
                .Run(t => this.SurfaceMixer.EscapeUIAlpha = t));

            Enabled?.Invoke(this, args);
        }
        protected void OnDisabled(IFrameEventArgs args)
        {
            this._fadeEasing.ForEach(s => s.InstanceDestroy(args));
            this._fadeEasing.Clear();
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldAlpha, 1.0f)
                .Run(t => this.SurfaceMixer.WorldAlpha = t));
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldUIAlpha, 1.0f)
                .Run(t => this.SurfaceMixer.WorldUIAlpha = t));
            this._fadeEasing.Add(this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.EscapeUIAlpha, 0.0f)
                .Run(t => this.SurfaceMixer.EscapeUIAlpha = t));

            Disabled?.Invoke(this, args);
        }

        private bool _resumeGame = false;

        public IWorldController? NextStateController(IFrameEventArgs args)
        {
            if (this._resumeGame)
            {
                this._resumeGame = false;
                this._enabled = false;
                this.OnDisabled(args);
                return this.SceneData.PlayerController;
            }
            return null;
        }

        private readonly List<IGameObject> _tracePeekElements = new(4);

        private void HandleBack(IFrameEventArgs args)
        {
            bool flag = false;
            while (this._trace.Count > 0 && this._trace.Peek().IsDestroyed)
            {
                this._trace.Pop();
                flag = true;
            }
            if (flag)
            {
                if (this._trace.Count == 0)
                {
                    this._resumeGame = true;
                }
                else
                {
                    this._trace.Peek().Activate(
                        new EscapePageActivateArgs(args, EscapePageActivateType.Back)
                    );
                }
            }
        }

        private void HandleEscapePressed(IFrameEventArgs args)
        {
            EscapePage peek = this._trace.Peek();
            peek.MoveBack(args);
        }

        float _enabledTotalTime = 0.0f;

        public override void Update(IFrameEventArgs args)
        {
            if (this.SceneData.PlayState.EnabledController != this) return;

            if (!this._enabled)
            {
                this._enabled = true;
                this.OnEnabled(args);
            }

            this.RefreshResolution();
            this.HandleBack(args);

            if (GameStates.KeyInput.OnPress(Keys.Escape) && _enabledTotalTime >= 2.0f)
                this.HandleEscapePressed(args);

            this.RunPeekObjects(args);

            _enabledTotalTime += args.TimeElapsed;
        }

        private void RunPeekObjects(IFrameEventArgs args)
        {
            if (this._trace.Count == 0) return;
            this._tracePeekElements.Clear();
            this._trace.Peek().Extract(this._tracePeekElements);
            foreach (var s in this._tracePeekElements) s.Update(args);
        }

        private void RefreshResolution()
        {
            ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
            vec2 resolution = surf.XY(1f, 1f);
            if (resolution == this._lastResolution) return;

            this._lastResolution = resolution;
            foreach (EscapePage page in this._trace)
            {
                page.OnResolutionChange(resolution);
            }
        }

        public override void Draw(IFrameEventArgs args)
        {
            if (this._trace.Count == 0) return;
            this._tracePeekElements.Clear();
            EscapePage top = this._trace.Peek();
            foreach (EscapePage page in this._trace)
            {
                if (page.DrawWhenNotActive || page == top) page.Extract(this._tracePeekElements);
            }
            foreach (var s in this._tracePeekElements)
            {
                if (s is IDrawableObject obj) obj.Draw(args);
            }
        }
    }
}
