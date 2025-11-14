using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class WorldStateController : GameObject<IWorldSceneData>
    {
        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
