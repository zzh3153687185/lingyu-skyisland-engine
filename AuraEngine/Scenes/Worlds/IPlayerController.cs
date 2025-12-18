using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IPlayerController : IController
    {
        IWorldEntity<IPlayerEntityData> Entity { get; }
    }
}
