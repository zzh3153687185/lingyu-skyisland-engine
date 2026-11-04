using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using static AuraEngine.Scenes.Worlds.WorldScene;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldSceneData : ISceneData
{
    World World { get; }
    IPlayerController PlayerController { get; }
    IEscapeMenuController EscapeMenuController { get; }
    
    Camera Camera { get; }
    IWorldBlockDrawer BlockDrawer { get; }
    IOfflineRenderQueue OfflineRenderQueue { get; }
    IPlayStateManager PlayState { get; }
    ISurfaceMixer SurfaceMixer { get; } 
    new IWorldSurfaceManager SurfaceManager { get; }
    ISyncInteractManager SyncInteractManager { get; } 
    IAnimation Animation { get; }
    AuraEngine.Demo.Dawn.Runtime.DawnSession? Dawn { get; }
}
