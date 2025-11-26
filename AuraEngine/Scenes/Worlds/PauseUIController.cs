using AuraEngine.Framework;
using AuraEngine.Framework.Objects;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class PauseUIController : GameObject<WorldSceneData>, IController
    {
        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
