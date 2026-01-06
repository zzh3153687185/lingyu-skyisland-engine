using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IEscapeMenuController : IWorldController
    {
        void IntoNextPage(EscapePage page, IFrameEventArgs args);
        void SetInitialPage<T>() where T : EscapePage, new();
    }
}