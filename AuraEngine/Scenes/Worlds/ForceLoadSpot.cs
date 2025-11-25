using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox; 
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class ForceLoadSpot(IWorldEntity target) : GameObject<IWorldSceneData>
    {
        public float ViewRange
        {
            get => field;
            init
            {
                if (value > BlockChunk.CHUNK_SIZE)
                    throw new ArgumentException("ViewRange must be less than BlockChunk.CHUNK_SIZE");
                field = value;
            }
        } = BlockChunk.CHUNK_SIZE * 0.5f;

        private readonly IWorldEntity _target = target;

        private readonly WorldBuffer.IForceLoadMarker?[,] _markers = new WorldBuffer.IForceLoadMarker?[3, 3];

        public override void Update(IFrameEventArgs args)
        {
            var chunkManager = this.SceneData.World.GeneratingBuffers.Chunk;
            vec2i locst = (this._target.Location / BlockChunk.CHUNK_SIZE).ToPoint();
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    vec2 checkLoc = this._target.Location;
                    if (i != 0) checkLoc.X = (i * 0.5f + locst.X + 0.5f) * BlockChunk.CHUNK_SIZE;
                    if (j != 0) checkLoc.Y = (j * 0.5f + locst.Y + 0.5f) * BlockChunk.CHUNK_SIZE;
                    bool isIn = (checkLoc - this._target.Location).LengthSquared() <= this.ViewRange * this.ViewRange;
                    if (isIn && this._markers[i + 1, j + 1] == null)
                    {
                        if(!chunkManager.IsForceLoad(locst + new vec2i(i, j)))
                            this._markers[i + 1, j + 1] = chunkManager.MarkForceLoad(locst + new vec2i(i, j));
                    }
                    else if (this._markers[i + 1, j + 1] != null)
                    {
                        if (!isIn)
                        {
                            this._markers[i + 1, j + 1]?.Dispose();
                            this._markers[i + 1, j + 1] = null;
                        }
                        else
                        {
                            if (!chunkManager.IsForceLoad(locst + new vec2i(i, j)))
                                this._markers[i + 1, j + 1]?.MoveTo(locst + new vec2i(i, j));
                        }
                    }
                }
            }
        }
    }
}
