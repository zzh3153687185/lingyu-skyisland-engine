using AuraEngine.Framework.Objects;
using AuraEngine.Framework;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class SurfaceMixer : GameEntity<WorldSceneData>, ISurfaceMixer
    {
        public float WorldAlpha { get; set; } = 1.0f;
        public float WorldUIAlpha { get; set; } = 1.0f;
        public float EscapeUIAlpha { get; set; } = 0.0f;

        public override void Draw(IFrameEventArgs args)
        {
            var spb = GameStates.Global.SpriteBatch;
            var world = this.SceneData.SurfaceManager.World;
            var uiWorld = this.SceneData.SurfaceManager.WorldUI;
            var uiEscape = this.SceneData.SurfaceManager.EscapeUI;
            var surf = this.SceneData.SurfaceManager.Default;
            this.SceneData.Dawn?.DrawSkyBackground(args.SceneTime);
            if (world.RenderTarget is not null)
                spb.Draw(
                    world.RenderTarget,
                    surf.XY(0.5f, 0.5f), null,
                    col.White * WorldAlpha, 0.0f, surf.XY(0.5f, 0.5f),
                    MathF.Min(surf.Size.Width / world.Size.Width, surf.Size.Height / world.Size.Height),
                    0.0f
                );
            if (uiWorld.RenderTarget is not null)
                spb.Draw(
                    uiWorld.RenderTarget,
                    surf.XY(0.5f, 0.5f), null,
                    new col(WorldUIAlpha, WorldUIAlpha, WorldUIAlpha, 1.0f), 0.0f, surf.XY(0.5f, 0.5f),
                    MathF.Min(surf.Size.Width / uiWorld.Size.Width, surf.Size.Height / uiWorld.Size.Height),
                    0.1f
                );
            if (uiEscape.RenderTarget is not null)
                spb.Draw(
                    uiEscape.RenderTarget,
                    surf.XY(0.5f, 0.5f), null,
                    col.White * EscapeUIAlpha, 0.0f, surf.XY(0.5f, 0.5f),
                    MathF.Min(surf.Size.Width / uiEscape.Size.Width, surf.Size.Height / uiEscape.Size.Height),
                    0.1f
                );
        }
        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
