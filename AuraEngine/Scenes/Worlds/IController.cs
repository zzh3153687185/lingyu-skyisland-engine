using AuraEngine.Framework;
using AuraEngine.Framework.Objects;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IController : IGameObject {
        bool Initialized { get; }

        /// <summary>
        /// If state should be changed, return the controller of next state. Otherwise return null or self.
        /// </summary>
        /// <returns></returns>
        IController? NextStateController(IFrameEventArgs args);
    }
}
