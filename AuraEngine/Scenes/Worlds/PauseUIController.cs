using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class PauseUIController : GameEntity<IWorldSceneData>, IController, IPauseUIController
    {
        private ISurfaceMixer _surfaceMixer;

        public PauseUIController(ISurfaceMixer surfaceMixer)
        {
            this._surfaceMixer = surfaceMixer;
        }

        public override void Draw(IFrameEventArgs args)
        {
        }

        bool _enabled = false;

        public event GameEventHandler<IFrameEventArgs>? Enabled;
        public event GameEventHandler<IFrameEventArgs>? Disabled;

        protected void OnEnabled(IFrameEventArgs args)
        {
            this._surfaceMixer.WorldAlpha = 0.5f;
            Enabled?.Invoke(this, args);
        }
        protected void OnDisabled(IFrameEventArgs args)
        {
            this._surfaceMixer.WorldAlpha = 1.0f;
            Disabled?.Invoke(this, args);
        }

        public IController? NextStateController(IFrameEventArgs args)
        {
            if (!_enabled)
            {
                _enabled = true;
                this.OnEnabled(args);
            }
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                _enabled = false;
                this.OnDisabled(args);
                return SceneData.PlayerController;
            }
            return null;
        }

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
