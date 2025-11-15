namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    private class ForceLoadMarker(vec2i st) : IForceLoadMarker
    {
        public vec2i ChunkCoord => st;

        public bool ForceLoad { get; private set; } = true;
        
        public void Dispose()
        {
            ForceLoad = false;
        }
    }
}