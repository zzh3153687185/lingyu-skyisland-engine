using AuraEngine.Framework.Objects;
using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldStateController : GameObject<WorldSceneData>
    {
        private DebugKeyHandler _handler = null!;
        public override void Update(IFrameEventArgs args)
        {
        }
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.AddInstance(this._handler = new DebugKeyHandler());
        }
    }
}
