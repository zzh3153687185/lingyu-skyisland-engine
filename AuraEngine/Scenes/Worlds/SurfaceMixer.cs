using AuraEngine.Framework.Objects;
using AuraEngine.Framework;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class SurfaceMixer : GameEntity<WorldSceneData>, ISurfaceMixer
    {
        public float WorldAlpha { get; set; } = 1.0f;

        public override void Draw(IFrameEventArgs args)
        {
            var spb = GameStates.Global.SpriteBatch;
            var world = this.SceneData.SurfaceManager.World;
            var ui = this.SceneData.SurfaceManager.UI;
            var surf = this.SceneData.SurfaceManager.Default;
            if (world.RenderTarget != null)
                spb.Draw(
                    world.RenderTarget,
                    surf.XY(0.5f, 0.5f), null,
                    col.White * WorldAlpha, 0.0f, surf.XY(0.5f, 0.5f),
                    MathF.Min(surf.Size.Width / world.Size.Width, surf.Size.Height / world.Size.Height),
                    0.0f
                );
            if (ui.RenderTarget != null)
                spb.Draw(
                    ui.RenderTarget,
                    surf.XY(0.5f, 0.5f), null,
                    col.White, 0.0f, surf.XY(0.5f, 0.5f),
                    MathF.Min(surf.Size.Width / ui.Size.Width, surf.Size.Height / ui.Size.Height),
                    0.1f
                );
        }
        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
