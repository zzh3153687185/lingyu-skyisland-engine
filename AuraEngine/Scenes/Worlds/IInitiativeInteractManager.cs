namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    /// <summary>
    /// This interface defines the interacter on player's willing. <br/> 
    /// Every player input will be processed by this manager.
    /// </summary>
    public interface IInitiativeInteractManager
    {
        /// <summary>
        /// If this scene is held by server, world data should be saved. <br/>
        /// For client which does not have world data, save cache or do nothing.
        /// </summary>
        void SaveWorld();
    }
}