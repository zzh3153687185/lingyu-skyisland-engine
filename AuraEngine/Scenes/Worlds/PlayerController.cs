using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework.Input;
using AuraEngine.Framework; 

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class PlayerController : GameEntity<IWorldSceneData>, IWorldEntity, IPlayerController, IController
    {
        public vec2 Location { get; private set; }
        public float Rotation { get; private set; }

        ForceLoadSpot _forceLoader = null!;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.AddInstance(_forceLoader = new(this));
        }

        public override void Draw(IFrameEventArgs args)
        { 
        }
        public override void Update(IFrameEventArgs args)
        {
            float speed = 1.0f;
            if (GameStates.KeyInput.Hold(Keys.Right))
            {
                Location += vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Left))
            {
                Location -= vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Down))
            {
                Location += vec2.UnitY * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Up))
            {
                Location -= vec2.UnitY * speed * args.TimeElapsed;
            }
        }

        public IController? NextStateController(IFrameEventArgs args)
        {
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                return SceneData.EscapeMenuController;
            }
            return null;
        }
    }
}
