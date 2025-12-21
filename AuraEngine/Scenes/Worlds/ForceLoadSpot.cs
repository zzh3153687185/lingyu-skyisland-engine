using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox; 
using System;
using System.Reflection.Metadata.Ecma335;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class LoadSpot(IWorldEntity target) : GameObject<IWorldSceneData>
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
         
        public override void Update(IFrameEventArgs args)
        {
            var chunkManager = this.SceneData.SyncInteractManager.ChunkBuffer;
            vec2i locst = (vec2i)(this._target.Data.Location / BlockChunk.CHUNK_SIZE);
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    vec2 checkLoc = this._target.Data.Location;
                    if (i != 0) checkLoc = new((i * 0.5f + locst.X + 0.5f) * BlockChunk.CHUNK_SIZE, checkLoc.Y);
                    if (j != 0) checkLoc = new(checkLoc.X, (j * 0.5f + locst.Y + 0.5f) * BlockChunk.CHUNK_SIZE);
                    bool isIn = (checkLoc - this._target.Data.Location).LengthSquared() <= this.ViewRange * this.ViewRange;
                    if (!isIn) continue;

                    chunkManager.GetChunkAt(locst + new vec2i(i, j));
                }
            }
        }
    }
}
