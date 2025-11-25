using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldSceneData : ISceneData
{
    World World { get; }
    WorldScene.IPlayer Player { get; }
    WorldScene.Camera Camera { get; } 
}
