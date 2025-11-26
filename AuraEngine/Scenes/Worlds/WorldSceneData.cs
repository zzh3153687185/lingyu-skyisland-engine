using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox; 

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldSceneData : SceneData<WorldSurfaceManager, WorldComponentManager>, IWorldSceneData
    {
        public World World { get; private init; }

        public WorldStateManager WorldState { get; private init; } = new();
        IWorldStateManager IWorldSceneData.WorldState => WorldState;

        public PlayerController Player { get; private init; }
        IPlayer IWorldSceneData.Player => this.Player;

        public Camera Camera { get; private init; } = new();
        public SurfaceMixer SurfaceMixer { get; private init; }
        public WorldTerrainDrawer TerrainDrawer { get; private init; }

        public WorldSceneData(World world)
        {
            this.World = world;
            this.SurfaceManager.Initialize(this);
            this.Player = new() { Surface = SurfaceManager.World };
            TerrainDrawer = new() { Surface = SurfaceManager.World };
            SurfaceMixer = new() { Surface = SurfaceManager.Default };
        }
    }
}
