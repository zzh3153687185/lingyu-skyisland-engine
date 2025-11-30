using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IEscapeMenuController : IController
    {
        void IntoNextPage(EscapePage page, IFrameEventArgs args);
    }
}