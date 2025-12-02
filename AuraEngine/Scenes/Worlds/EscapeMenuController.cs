using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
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
    public partial class EscapeMenuController : GameEntity<IWorldSceneData>, IController, IEscapeMenuController
    {
        private class EscapePageActivateArgs(IFrameEventArgs args, WorldScene.EscapePageActivateType activateType) : IFrameEventArgs, IEscapePageActivateArgs
        {
            private readonly IFrameEventArgs _args = args;
            public EscapePageActivateType ActivateType { get; private init; } = activateType;

            public float TimeElapsed => this._args.TimeElapsed;

            public float SceneTime => this._args.SceneTime;
        }

        public override void AddInstance(IGameObject subObject)
        {
            base.AddInstance(subObject);
        }

        public void IntoNextPage(EscapePage page, IFrameEventArgs args)
        {
            if (page is not IDrawableObject obj || obj.Surface != this.Surface)
            {
                throw new ArgumentException("Next page must be drawable and in ui surface.", nameof(page));
            }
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
        public event GameEventHandler<IFrameEventArgs>? Enabled;
        public event GameEventHandler<IFrameEventArgs>? Disabled;
        private IGameObject? _fadeEasing;

        private ISurfaceMixer SurfaceMixer => this.SceneData.SurfaceMixer;

        protected void OnEnabled(IFrameEventArgs args)
        {
            while (this._trace.Count > 0)
            {
                this._trace.Peek().InstanceDestroy(args);
                this._trace.Pop();
            }
            this.IntoNextPage(new MainMenuPage() { Surface = this.Surface }, args);

            this._fadeEasing?.InstanceDestroy(args);
            this._fadeEasing = this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldAlpha, 0.5f)
                .Run(t => this.SurfaceMixer.WorldAlpha = t);

            Enabled?.Invoke(this, args);
        }
        protected void OnDisabled(IFrameEventArgs args)
        {
            this._fadeEasing?.InstanceDestroy(args);
            this._fadeEasing = this.SceneData.EasingManager
                .Create(9f, this.SurfaceMixer.WorldAlpha, 1.0f)
                .Run(t => this.SurfaceMixer.WorldAlpha = t);
            Disabled?.Invoke(this, args);
        }

        private bool _resumeGame = false;

        public IController? NextStateController(IFrameEventArgs args)
        {
            if (!this._enabled)
            {
                this._enabled = true;
                this.OnEnabled(args);
            }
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

        private readonly bool _escaping = false;

        private void HandleEscapePressed(IFrameEventArgs args)
        {
            EscapePage peek = this._trace.Peek();
            peek.MoveBack(args);
        }

        public override void Update(IFrameEventArgs args)
        {
            this.HandleBack(args);

            if (GameStates.KeyInput.OnPress(Keys.Escape))
                this.HandleEscapePressed(args);

            this.RunPeekObjects(args);
        }

        private void RunPeekObjects(IFrameEventArgs args)
        {
            if (this._trace.Count == 0) return;
            this._tracePeekElements.Clear();
            this._trace.Peek().Extract(this._tracePeekElements);
            foreach (var s in this._tracePeekElements) s.Update(args);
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
