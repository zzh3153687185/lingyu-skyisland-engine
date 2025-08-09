using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Scenes
{
    public sealed class UIScene : Scene<IUISceneData>
    {
        internal sealed class UISceneData(UIScene scene) : SceneData<SurfaceManager, ComponentManager<UISceneData>>, IUISceneData
        {
            public override float SceneTime => scene.SceneTime; 
        }

        public UIScene()
        {
            this.Data = new UISceneData(this); 
        }
    }
}