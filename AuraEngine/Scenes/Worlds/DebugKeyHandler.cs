using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Input;
using System.IO;
using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class WorldStateController
    {
        private class DebugKeyHandler : GameObject<WorldSceneData>
        {
            private void HandleDebugKeys()
            {
                if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.S))
                {
                    this.RegisterSaveEvent();
                }
                if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.R))
                {
                    this.RegisterReloadEvent();
                }
                if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.T))
                {
                    this.RegisterSaveTextureEvent();
                }
            }

            private void RegisterSaveEvent()
            {
                this.SceneData.World.GameTicks.RegisterOnce(_ =>
                {
                    this.SceneData.World.Files.SaveAll();
                });
            }
            private void RegisterSaveTextureEvent()
            {
                this.SceneData.World.GameTicks.RegisterOnce(_ =>
                {
                    var tar = this.SceneData.SurfaceManager.Block.RenderTarget;
                    tar?.SaveAsPng(new FileStream(tar.Name + ".png", FileMode.OpenOrCreate), tar.Width, tar.Height);
                });
            }
            private void RegisterReloadEvent()
            {
                this.SceneData.World.GameTicks.RegisterOnce(_ =>
                {
                    SharedAssets.ReloadTexture("Reloads");
                });
            }

            public override void Update(IFrameEventArgs args)
            {
                this.HandleDebugKeys();
            }
        }

    }
}
