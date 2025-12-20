using AuraEngine.Framework;
using AuraEngine.Framework.Objects;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    /// <summary>
    /// The controller serve for input interaction.<br/>  
    /// Every controller will be updated and drawn after it is registered to play state by calling NextStateController until it is destroyed.
    /// </summary>
    public interface IWorldController : IGameObject
    {
        bool Initialized { get; }
        UICollection ControlCollection { get; }

        /// <summary>
        /// If state should be changed, return the controller of next state. Otherwise return null or self.
        /// </summary>
        /// <returns></returns>
        IWorldController? NextStateController(IFrameEventArgs args);
    }
}
