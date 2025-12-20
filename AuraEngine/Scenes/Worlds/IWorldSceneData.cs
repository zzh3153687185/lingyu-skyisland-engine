using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using static AuraEngine.Scenes.Worlds.WorldScene;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldSceneData : ISceneData
{ 
    WorldScene.IPlayerController PlayerController { get; }
    WorldScene.Camera Camera { get; }
    WorldScene.IWorldBlockDrawer BlockDrawer { get; }
    IOfflineRenderQueue OfflineRenderQueue { get; }
    IPlayStateManager PlayState { get; }
    IEscapeMenuController EscapeMenuController { get; }
    ISurfaceMixer SurfaceMixer { get; } 
    new IWorldSurfaceManager SurfaceManager { get; }
    ISyncInteractManager SyncInteractManager { get; } 
}
