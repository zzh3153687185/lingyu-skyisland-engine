namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IPlayStateManager
    {
        IController EnabledController { get; }
    }
}