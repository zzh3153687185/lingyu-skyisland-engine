using AuraEngine.Framework.Animation;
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
        public TSurf SurfaceManager { get; } = new();
        public TCom ComponentManager { get; } = new();
        public IShaderManager ShaderManager { get; } = new ShaderManager();
        public IEasingManager EasingManager { get; } = new EasingManager();

        ISurfaceManager ISceneData.SurfaceManager => this.SurfaceManager;
        IComponentManager ISceneData.ComponentManager => this.ComponentManager;
    }
}
