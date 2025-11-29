using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class EscapeMenuController : GameEntity<IWorldSceneData>, IController, IEscapeMenuController
    {
        private ISurfaceMixer _surfaceMixer;

        public EscapeMenuController(ISurfaceMixer surfaceMixer)
        {
            this._surfaceMixer = surfaceMixer;
        }

        public override void Draw(IFrameEventArgs args)
        {
        }

        bool _enabled = false;

        public event GameEventHandler<IFrameEventArgs>? Enabled;
        public event GameEventHandler<IFrameEventArgs>? Disabled;
        IGameObject? _fadeEasing;

        protected void OnEnabled(IFrameEventArgs args)
        {
            _fadeEasing?.InstanceDestroy(args);
            _fadeEasing = this.SceneData.EasingManager
                .Create(9f, this._surfaceMixer.WorldAlpha, 0.5f)
                .Run(t => this._surfaceMixer.WorldAlpha = t);
            Enabled?.Invoke(this, args);
        }
        protected void OnDisabled(IFrameEventArgs args)
        {
            _fadeEasing?.InstanceDestroy(args);
            _fadeEasing = this.SceneData.EasingManager
                .Create(9f, this._surfaceMixer.WorldAlpha, 1.0f)
                .Run(t => this._surfaceMixer.WorldAlpha = t);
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
