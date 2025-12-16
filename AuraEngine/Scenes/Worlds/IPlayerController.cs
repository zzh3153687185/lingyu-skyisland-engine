using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IPlayerController : IWorldEntity, IController 
    {
    }
}
