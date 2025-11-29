using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldStateManager : IGameObject, IWorldStateManager
    { 
        public IController EnabledController { get; private set; } = null!;
        private List<IGameObject> _subObjects = [];
        private DebugKeyHandler _handler = null!;

        public void Update(IFrameEventArgs args)
        { 
            HandleStateChange(args); 
        }

        private void HandleStateChange(IFrameEventArgs args)
        {
            IController? next = EnabledController.NextStateController(args);
            if (next == null) return;
            this.SetController(next);
        }

        private void SetController(IController next)
        {
            if (!next.Initialized) next.Initialize(this._worldSceneData);
            EnabledController = next;
        }

        IWorldSceneData _worldSceneData = null!;
        ISceneData IGameObject.SceneData =>  _worldSceneData;
        public bool IsDestroyed { get; private set; } = false;

        void IGameObject.Extract(ICollection<IGameObject> target)
        {
            target.Add(this);
            this._subObjects.ForEach(x => x.Extract(target));
            target.Add(this.EnabledController);
        }

        public void InstanceDestroy(IFrameEventArgs args)
        {
            IsDestroyed = true;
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
            _subObjects.Add(obj);
            obj.Initialize(this._worldSceneData);
        }
    }
}
