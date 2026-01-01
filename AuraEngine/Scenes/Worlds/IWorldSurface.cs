using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IWorldSurface : ISurface
    {
        public SurfaceSize Size { get; }
        RenderTarget2D? ColorTarget { get; }
        RenderTarget2D? ShadowMapTarget { get; }
        RenderTarget2D? LightMapTarget { get; }

        vec3 LightColorMap(vec3 xYZ);
        vec3 LightColorRemap(vec3 xyz);
    }
}