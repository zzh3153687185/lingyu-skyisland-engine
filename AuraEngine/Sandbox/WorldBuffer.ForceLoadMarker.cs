
namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{
    public partial class ChunkBuffer
    {
        private class ForceLoadMarker(ChunkBuffer cbuf, vec2i st) : IForceLoadMarker
        {
            private ChunkBuffer _cbuf = cbuf;

            public vec2i ChunkCoord { get; internal set; } = st;

            public bool ForceLoad { get; private set; } = true;

            public void Dispose()
            {
                ForceLoad = false;
            }

            public void MoveTo(vec2i TargetChunk)
            {
                if (!ForceLoad) return;
                _cbuf.MoveForceLoadMarker(this, TargetChunk);
            }
        }
    }
}