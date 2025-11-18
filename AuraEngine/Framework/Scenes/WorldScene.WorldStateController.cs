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
        }
        void RegisterSaveEvent()
        {
            this.SceneData.World.GameTicks.RegisterOnce(_ => {
                this.SceneData.World.Files.SaveAll();
            });
        }
    }
}
