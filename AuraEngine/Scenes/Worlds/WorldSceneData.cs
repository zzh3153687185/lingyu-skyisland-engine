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
        public EscapeMenuController EscapeMenuController { get; private init; }

        IPlayerController IWorldSceneData.PlayerController => this.PlayerController;
        IEscapeMenuController IWorldSceneData.EscapeMenuController => this.EscapeMenuController;
        #endregion

        public Camera Camera { get; private init; } = new();
        public SurfaceMixer SurfaceMixer { get; private init; }
        public WorldTerrainDrawer TerrainDrawer { get; private init; }

        ISurfaceMixer IWorldSceneData.SurfaceMixer => this.SurfaceMixer;

        public WorldSceneData(World world)
        {
            this.World = world;
            this.SurfaceManager.Initialize(this);
            TerrainDrawer = new() { Surface = SurfaceManager.World };
            SurfaceMixer = new() { Surface = SurfaceManager.Default };
            this.PlayerController = new() { Surface = SurfaceManager.World };
            this.EscapeMenuController = new() { Surface = SurfaceManager.UI };
        }
    }
}
