using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// Defines the interface for scene data in the Aura Engine framework. This provide resources from scene.
    /// </summary>
    public interface ISceneData
    {
        public float SceneTime { get; }
        public ISurfaceManager SurfaceManager { get; }
    }
}
