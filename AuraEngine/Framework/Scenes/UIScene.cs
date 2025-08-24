using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace AuraEngine.Framework.Scenes
{
    public sealed class UIScene : Scene<IUISceneData>
    {
        private class UISurfaceManager : SurfaceManager
        {
            public UISurfaceManager()
            {
                Default.Size = SurfaceSize.AspectRatio(800, 480);
            }
        }

        private class AlphaControl : GameObject<UISceneData>
        {
            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                alp = MathF.Min(1.0f, alp + args.TimeElapsed / 20f);
                GameStates.Global.GameSettings.MasterAlpha = alp;
            }
        }

        private class Button : ImageEntity<UISceneData>
        {

        } 
        private sealed class UISceneData(UIScene scene) : SceneData<UISurfaceManager, ComponentManager<UISceneData>>, IUISceneData
        {
            public override float SceneTime => scene.SceneTime;

            public AlphaControl AlphaModule { get; private init; } = new();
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