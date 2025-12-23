using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;
using AuraEngine.Framework;
using AuraEngine.Sandbox;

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
            this.Centre = this.SceneData.PlayerController.Entity.Data.Location;
        }

        private CameraState _state;
        public void ChangeState(CameraState state)
        {
            this._state = state;
        }
         
        public vec2 Centre { get; private set; } = vec2.Zero;
        public float Rotation { get; private set; } = 0.0f;
        public float Scale { get; private set; } = 64.0f;

        public Matrix ViewTransform
        {
            get
            {
                // var surf = SceneData.TerrainDrawer.Surface as WorldSurface;
                // if (surf == null) return Matrix.Identity;
                return
                    Matrix.CreateTranslation(-this.Centre.X, -this.Centre.Y, 0.0f) *
                    Matrix.CreateRotationZ(-this.Rotation) *
                    Matrix.CreateScale(this.Scale, this.Scale, -1.0f); 
                //     Matrix.CreateTranslation(surf.Size.Width * 0.5f, surf.Size.Height * 0.5f, 0.0f);
            }
        }

        float _mouseWheelChanged = 0.0f;
        private void FollowPlayer(IFrameEventArgs args)
        {
            var player = this.SceneData.PlayerController;
            this.Centre = vec2.Lerp(this.Centre, player.Entity.Data.Location, 0.1f * args.TimeElapsed);
            float mouseWheel = MouseSystem.MouseWheelDelta;
            _mouseWheelChanged += mouseWheel;
            if (MathF.Abs(_mouseWheelChanged) > 1e-2f)
            {
                float cost = _mouseWheelChanged * args.TimeElapsed * 0.15f;
                this.Scale *= MathF.Pow(1.003f, cost);
                this._mouseWheelChanged -= cost;
            }
        }

        private const float MIN_SCALE = 10f;
        private const float MAX_SCALE = 512f;

        public override void Update(IFrameEventArgs args)
        {
            if (_state == CameraState.Follower) this.FollowPlayer(args);
            else this.FollowPlayer(args);

            this.Scale = MathUtil.Clamp(MIN_SCALE, this.Scale, MAX_SCALE);
        }
    }
}
