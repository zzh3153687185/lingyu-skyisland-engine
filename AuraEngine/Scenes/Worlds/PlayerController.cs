using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class PlayerController(string playerName) : GameEntity<IWorldSceneData>, IPlayerController, IController
    {
        private readonly string _playerName = playerName;
        public IWorldEntity<IPlayerEntityData> Entity { get; private set; } = null!;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.Entity = this.SceneData.SyncInteractManager.EntityBuffer.GetPlayer(new() { Name = GlobalProfile.Instance.PlayerName ?? string.Empty });
        }

        public override void Draw(IFrameEventArgs args)
        {
        }
        public override void Update(IFrameEventArgs args)
        {
            float speed = 1.0f;
            if (GameStates.KeyInput.Hold(Keys.Right))
            {
                this.Entity.Data.Location += vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Left))
            {
                this.Entity.Data.Location -= vec2.UnitX * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Down))
            {
                this.Entity.Data.Location += vec2.UnitY * speed * args.TimeElapsed;
            }
            if (GameStates.KeyInput.Hold(Keys.Up))
            {
                this.Entity.Data.Location -= vec2.UnitY * speed * args.TimeElapsed;
            }
        }

        public IController? NextStateController(IFrameEventArgs args)
        {
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                return this.SceneData.EscapeMenuController;
            }
            return null;
        }
    }
}
