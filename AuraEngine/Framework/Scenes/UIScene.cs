using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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

            MouseState _last;
            bool _hover;
            col _curColor = col.White;

            public override void Update(IFrameEventArgs args)
            {
                Surface = this.SceneData.SurfaceManager.Default;

                var cur = Mouse.GetState();
                _hover = this._pos.Contains(cur.Position.ToVector2());
                if (_hover && _last.LeftButton == ButtonState.Pressed && cur.LeftButton == ButtonState.Released)
                {
                    _curColor = col.White;
                }
                _curColor = col.Lerp(_curColor, _hover ? col.Orange : col.Red, 0.1f);
                _last = cur;
            }

            public ISurface Surface { get; set; } = null!;
            public void Draw(IFrameEventArgs args)
            {
                // Draw the button using the sprite batch
                GameStates.Global.SpriteBatch.Draw(
                    Textures.PixUnit, _pos, _curColor);
            }
        }
        private sealed class UISceneData(UIScene scene) : SceneData<SurfaceManager, ComponentManager<UISceneData>>, IUISceneData
        {
            public override float SceneTime => scene.SceneTime;

            public Button Button1 { get; } = new Button(new rect(100, 100, 50, 30));
            public Button Button2 { get; } = new Button(new rect(300, 100, 50, 30));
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