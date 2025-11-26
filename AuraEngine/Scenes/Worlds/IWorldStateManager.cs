namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IWorldStateManager
    {
        IController EnabledController { get; }
    }
}