using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class WorldSceneData(World world) : SceneData<WorldSurfaceManager, WorldComponentManager>, IWorldSceneData
    {
        public World World { get; private init; } = world;
    }
}
