namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public interface IForceLoadMarker
    {
        public vec2i ChunkCoord { get; }

        public void MoveTo(vec2i TargetChunk);

        public void Dispose();
    }
}