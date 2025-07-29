namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for component managers in the Aura Engine framework.
    /// A component manager is responsible for managing and rendering all game objects in the scene.
    /// </summary>
    public interface IComponentManager : IGameObject
    {
        /// <summary>
        /// Initialize all root game objects with the provided scene data.
        /// </summary>
        /// <param name="data"></param>
        void InitializeScene(ISceneData data);
        /// <summary>
        /// Render all surfaces in the scene by extracting all drawable objects and use Surface Manager
        /// </summary>
        void RenderSurfaces(IFrameEventArgs args);
    }
}