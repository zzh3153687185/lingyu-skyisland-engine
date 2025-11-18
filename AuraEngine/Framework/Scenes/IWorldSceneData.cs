using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Framework.Scenes;

public interface IWorldSceneData : ISceneData
{
    World World { get; }
    WorldScene.IPlayer Player { get; }
    WorldScene.Camera Camera { get; }
    WorldScene.WorldTerrainDrawer TerrainDrawer { get; }
}
