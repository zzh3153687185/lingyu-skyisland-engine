using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox; 
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class WorldSurfaceManager : SurfaceManager
    {
        public WorldSurface World { get; private set; } = null!;
        public UISurface UI { get; private set; } = null!;
        public BlockTextureBuffer Block { get; private set; } = null!;

        public void Initialize(IWorldSceneData data)
        {
            Default.Blend = BlendState.AlphaBlend;
            World = new WorldSurface(data) { 
                Priority = -0.5f,
                BackgroundColor = col.Gray * 0.2f,
                Blend = BlendState.AlphaBlend,
                Sampler = SamplerState.PointWrap
            };
            UI = new() { 
                Priority = -0.3f 
            };
            Block = new() { 
                Priority = -0.7f 
            };
        }
    }
}
