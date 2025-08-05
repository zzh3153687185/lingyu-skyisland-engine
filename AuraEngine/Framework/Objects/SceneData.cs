using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Objects
{
    /// <summary>
    /// The default implementation of the scene data interface.
    /// </summary>
    public abstract class SceneData<TSurf, TCom> : ISceneData
        where TSurf : class, ISurfaceManager, new()
        where TCom : class, IComponentManager, new()
    {
        public abstract float SceneTime { get; }

        public TSurf SurfaceManager { get; } = new();
        public TCom ComponentManager { get; } = new();
        public IShaderManager ShaderManager { get; } = new ShaderManager();

        ISurfaceManager ISceneData.SurfaceManager => this.SurfaceManager;
        IComponentManager ISceneData.ComponentManager => this.ComponentManager;
    }
}
