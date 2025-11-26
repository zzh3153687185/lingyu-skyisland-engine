using AuraEngine.Framework.Objects;
using AuraEngine.Framework;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldStateManager : GameObject<WorldSceneData>, IWorldStateManager
    {
        private List<IGameObject> _extractedObjs = [];
        public IController EnabledController { get; private set; } = null!;
        private DebugKeyHandler _handler = null!;

        public override void Update(IFrameEventArgs args)
        {
            _extractedObjs.Clear();
            EnabledController.Extract(_extractedObjs);
            foreach(IGameObject obj in _extractedObjs)
            {
                obj.Update(args);
            } 
        }
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.EnabledController = SceneData.Player;
            this.AddInstance(this._handler = new DebugKeyHandler());
        }
    }
}
