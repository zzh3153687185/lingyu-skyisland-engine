using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace AuraEngine.Framework.Scenes
{
    public sealed class UIScene : Scene<IUISceneData>
    {
        private class Button : GameObject<IUISceneData>, IDrawableObject
        {
            rect _pos;
            public Button(rect r) : base()
            {
                _pos = r;
            }

            public override void Update(IFrameEventArgs args)
            {
                Surface = this.SceneData.SurfaceManager.Default;
            }
 
            public ISurface Surface { get; set; } = null!;
            public void Draw(IFrameEventArgs args)
            {
                // Draw the button using the sprite batch
                GameStates.Global.SpriteBatch.Draw(
                    Textures.PixUnit, _pos, Color.Red);
            }
        }
        private sealed class UISceneData(UIScene scene) : SceneData<SurfaceManager, ComponentManager<UISceneData>>, IUISceneData
        {
            public override float SceneTime => scene.SceneTime;

            public Button Button1 { get; } = new Button(new rect(100, 100, 10, 10));
        }

        public UIScene()
        {
            this.Data = new UISceneData(this);
        }

        public override void Update(GameTime args)
        {
            base.Update(args);
        }
    }
}