using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldSurfaceManager : SurfaceManager, IWorldSurfaceManager
    {
        public WorldSurface World { get; private set; } = null!;
        public UISurface UI { get; private set; } = null!;
        public BlockAtlasSurface BlockAtlas { get; private set; } = null!;

        IBlockAtlasSurface IWorldSurfaceManager.BlockAtlas => this.BlockAtlas;
        Surface IWorldSurfaceManager.UI => this.UI;
        Surface IWorldSurfaceManager.World => this.World;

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
            this.UI = new()
            {
                Priority = -0.3f
            };
            this.BlockAtlas = new(new(32, 32))
            {
                Priority = -0.7f
            };
        }
    }
}
