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

        #region Controllers
        public PlayerController PlayerController { get; private init; }
        public PauseUIController PauseUIController { get; private init; }

        IPlayerController IWorldSceneData.PlayerController => this.PlayerController;
        IPauseUIController IWorldSceneData.PauseController => this.PauseUIController;
        #endregion

        public Camera Camera { get; private init; } = new();
        public SurfaceMixer SurfaceMixer { get; private init; }
        public WorldTerrainDrawer TerrainDrawer { get; private init; }

        public WorldSceneData(World world)
        {
            this.World = world;
            this.SurfaceManager.Initialize(this);
            TerrainDrawer = new() { Surface = SurfaceManager.World };
            SurfaceMixer = new() { Surface = SurfaceManager.Default };
            this.PlayerController = new() { Surface = SurfaceManager.World };
            this.PauseUIController = new(this.SurfaceMixer) { Surface = SurfaceManager.UI };
        }
    }
}
