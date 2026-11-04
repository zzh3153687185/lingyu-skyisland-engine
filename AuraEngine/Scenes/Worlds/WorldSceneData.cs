using AuraEngine.Framework.Objects;
using AuraEngine.Profile;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldSceneData : SceneData<WorldSurfaceManager, WorldComponentManager>, IWorldSceneData
    {
        public World World { get; private init; }
        World IWorldSceneData.World => this.World;

        public PlayStateManager PlayState { get; private init; } = new();
        IPlayStateManager IWorldSceneData.PlayState => PlayState;

        #region Controllers
        public PlayerController PlayerController { get; private init; }
        public EscapeMenuController EscapeMenuController { get; private init; }

        IPlayerController IWorldSceneData.PlayerController => this.PlayerController;
        IEscapeMenuController IWorldSceneData.EscapeMenuController => this.EscapeMenuController;
        #endregion

        public Animation Animation { get; private init; } = new();
        public AmbientMusicPlayer MusicPlayer { get; private init; } = new();
        public Camera Camera { get; private init; } = new();
        public SurfaceMixer SurfaceMixer { get; private init; }
        public WorldBlockDrawer BlockDrawer { get; private init; }
        public OfflineRenderQueue OfflineRenderQueue { get; private init; }
        public ISyncInteractManager SyncInteractManager { get; private init; }
        public AuraEngine.Demo.Dawn.Runtime.DawnSession? Dawn { get; }

        IAnimation IWorldSceneData.Animation => this.Animation;
        IWorldBlockDrawer IWorldSceneData.BlockDrawer => this.BlockDrawer;
        ISurfaceMixer IWorldSceneData.SurfaceMixer => this.SurfaceMixer;
        IWorldSurfaceManager IWorldSceneData.SurfaceManager => this.SurfaceManager;
        IOfflineRenderQueue IWorldSceneData.OfflineRenderQueue => this.OfflineRenderQueue;

        public WorldSceneData(World world)
        {
            this.World = world;
            this.SurfaceManager.Initialize(this);
            SyncInteractManager = new SinglePlayerInteractManager(world);
            this.OfflineRenderQueue = new OfflineRenderQueue();
            BlockDrawer = new() { Surface = SurfaceManager.World };
            SurfaceMixer = new() { Surface = SurfaceManager.Default };
            this.PlayerController = new(GlobalProfile.Instance.PlayerName!) { Surface = SurfaceManager.World };
            this.EscapeMenuController = new() { Surface = SurfaceManager.EscapeUI };
            if (world.Settings.DemoId == "dawn")
            {
                SurfaceManager.World.BackgroundColor=col.Transparent;
                SurfaceManager.Default.RenderOrder=Microsoft.Xna.Framework.Graphics.SpriteSortMode.Deferred;
                this.Dawn = new() { Surface = SurfaceManager.WorldUI };
            }
        }
    }
}
