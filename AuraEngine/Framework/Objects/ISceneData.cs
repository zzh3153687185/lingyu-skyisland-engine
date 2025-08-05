using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for scene data in the Aura Engine framework. This provide resources from scene.
    /// </summary>
    public interface ISceneData
    {
        float SceneTime { get; }
        IShaderManager ShaderManager { get; }
        ISurfaceManager SurfaceManager { get; }
        IComponentManager ComponentManager { get; }
    }
}
