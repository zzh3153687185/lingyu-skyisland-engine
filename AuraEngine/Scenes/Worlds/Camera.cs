using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public enum CameraState
    {
        Free = 0,
        Follower = 1,
    }
    public class Camera : GameObject<IWorldSceneData>
    {
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.FollowedCentre = this.SceneData.PlayerController.Entity.Data.Location;
        }

        private CameraState _state;
        public void ChangeState(CameraState state)
        {
            this._state = state;
        }

        public vec2 Centre => this.PresentationCentre ?? this.FollowedCentre;
        internal vec2 FollowedCentre { get; private set; } = vec2.Zero;
        internal vec2? PresentationCentre { get; set; }
        public float Rotation { get; private set; } = 0.0f;
        public float Scale { get; private set; } = 64.0f;

        public Matrix ViewTransform
        {
            get
            {
                // var surf = SceneData.TerrainDrawer.Surface as WorldSurface;
                // if (surf is null) return Matrix.Identity;
                return
                    Matrix.CreateTranslation(-this.Centre.X, -this.Centre.Y, 0.0f) *
                    Matrix.CreateRotationZ(-this.Rotation) *
                    Matrix.CreateScale(this.Scale, this.Scale, -1.0f);
                //     Matrix.CreateTranslation(surf.Size.Width * 0.5f, surf.Size.Height * 0.5f, 0.0f);
            }
        }

        private float _mouseWheelChanged = 0.0f;
        private void FollowPlayer(IFrameEventArgs args)
        {
            var player = this.SceneData.PlayerController;
            this.FollowedCentre = vec2.Lerp(this.FollowedCentre, player.Entity.Data.Location, 0.1f * args.TimeElapsed);

            if (this.SceneData.PlayerController.MouseHandler.MouseState != WorldMouseState.OnUI)
            {
                float mouseWheel = MouseSystem.MouseWheelDelta;
                this._mouseWheelChanged += mouseWheel;
            }
            if (MathF.Abs(this._mouseWheelChanged) > 1e-2f)
            {
                float cost = this._mouseWheelChanged * args.TimeElapsed * 0.15f;
                this.Scale *= MathF.Pow(1.003f, cost);
                this._mouseWheelChanged -= cost;
            }
        }

        private const float MIN_SCALE = 4f;
        private const float MAX_SCALE = 512f;

        public override void Update(IFrameEventArgs args)
        { 
            if (this.SceneData.PlayState.EnabledController != this.SceneData.PlayerController)
                return;

            this.Scale = MathUtil.Clamp(MIN_SCALE / 2, this.Scale, MAX_SCALE);

            if (this._state == CameraState.Follower) this.FollowPlayer(args);
            else this.FollowPlayer(args);
        }
    }
}
