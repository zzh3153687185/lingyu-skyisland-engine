using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    private class WorldSurfaceManager : SurfaceManager
    {
        public WorldSurface World { get; private init; } = new WorldSurface();
        public UISurface UI { get; private init; } = new UISurface();
    }
}
