using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using static AuraEngine.Scenes.Worlds.WorldScene;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldSceneData : ISceneData
{
    World World { get; }
    WorldScene.IPlayerController PlayerController { get; }
    WorldScene.Camera Camera { get; }
    IWorldStateManager WorldState { get; }
    IEscapeMenuController EscapeMenuController { get; }
    ISurfaceMixer SurfaceMixer { get; }
}
