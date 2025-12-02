using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayStateManager : IGameObject, IPlayStateManager
    {
        public IController EnabledController { get; private set; } = null!;
        private readonly List<IGameObject> _subObjects = [];
        private DebugKeyHandler _handler = null!;

        public void Update(IFrameEventArgs args)
        {
            this.HandleStateChange(args);
        }

        private void HandleStateChange(IFrameEventArgs args)
        {
            IController? next = this.EnabledController.NextStateController(args);
            if (next == null) return;
            this.SetController(next);
        }

        private void SetController(IController next)
        {
            if (!next.Initialized) next.Initialize(this._worldSceneData);
            this.EnabledController = next;
        }

        private IWorldSceneData _worldSceneData = null!;
        ISceneData IGameObject.SceneData => this._worldSceneData;
        public bool IsDestroyed { get; private set; } = false;

        void IGameObject.Extract(ICollection<IGameObject> target)
        {
            target.Add(this);
            foreach (var x in this._subObjects) x.Extract(target);
            target.Add(this.EnabledController);
        }

        public void InstanceDestroy(IFrameEventArgs args)
        {
            this.IsDestroyed = true;
        }

        public void Initialize(ISceneData data)
        {
            if (data is not IWorldSceneData worldSceneData) throw new InvalidOperationException();
            this._worldSceneData = worldSceneData;
            this.SetController(worldSceneData.PlayerController);
            this.AddInstance(this._handler = new DebugKeyHandler());
        }

        public void AddInstance(IGameObject obj)
        {
            this._subObjects.Add(obj);
            obj.Initialize(this._worldSceneData);
        }
    }
}
