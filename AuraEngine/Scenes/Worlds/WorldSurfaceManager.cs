using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldSurfaceManager : SurfaceManager, IWorldSurfaceManager
    {
        public WorldSurface World { get; private set; } = null!;
        public UISurface EscapeUI { get; private set; } = null!;
        public UISurface WorldUI { get; private set; } = null!;
        public BlockAtlasSurface BlockAtlas { get; private set; } = null!;

        IBlockAtlasSurface IWorldSurfaceManager.BlockAtlas => this.BlockAtlas;
        Surface IWorldSurfaceManager.WorldUI => this.WorldUI;
        Surface IWorldSurfaceManager.EscapeUI => this.EscapeUI;
        IWorldSurface IWorldSurfaceManager.World => this.World;

        public void Initialize(IWorldSceneData data)
        {
            this.Default.Blend = BlendState.AlphaBlend;
            this.World = new WorldSurface(data)
            {
                Priority = -0.5f,
                BackgroundColor = col.Gray * 0.2f,
                Blend = BlendState.AlphaBlend,
                Sampler = SamplerState.PointWrap
            };
            this.EscapeUI = new("EscapeUI")
            {
                Priority = -0.3f,
                Blend = BlendState.AlphaBlend,
              //  Size = SurfaceSize.AspectRatio(800, 480),
            };
            this.WorldUI = new("WorldUI")
            {
                Priority = -0.1f,
                Blend = BlendState.AlphaBlend,
            };
            this.BlockAtlas = new(new(32, 32))
            {
                Priority = -0.7f
            };
        }
    }
}
