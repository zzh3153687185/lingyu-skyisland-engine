namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for component managers in the Aura Engine framework.
    /// A component manager is responsible for managing all game objects in the scene.
    /// </summary>
    public interface IComponentManager : IGameObject
    {
        void InitializeScene(ISceneData data);
    }
}