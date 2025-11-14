using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class WorldSceneData : SceneData<WorldSurfaceManager, WorldComponentManager>, IWorldSceneData
    {
        public World World { get; private init; }

        public WorldStateController WorldState { get; private init; } = new();
        public Camera Camera { get; private init; } = new();

        public WorldTerrainDrawer TerrainDrawer { get; private init; }

        public WorldSceneData(World world)
        {
            this.World = world;
            TerrainDrawer = new() { Surface = SurfaceManager.World };
        }
    }
}
