using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class WorldStateController : GameObject<IWorldSceneData>
    {
        public override void Update(IFrameEventArgs args)
        {
            if(GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.S))
            {
                RegisterSaveEvent();
            }
            if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.R))
            {
                RegisterReloadEvent();
            }
        }
        void RegisterSaveEvent()
        {
            this.SceneData.World.GameTicks.RegisterOnce(_ => {
                this.SceneData.World.Files.SaveAll();
            });
        }
        void RegisterReloadEvent()
        {
            this.SceneData.World.GameTicks.RegisterOnce(_ => {
                SharedAssets.ReloadTexture("Reloads");
            });
        }
    }
}
