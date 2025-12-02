using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class ClientInteractManager : GameObject<IWorldSceneData>, ISyncInteractManager
    {
        private class BlockTableInteracter : IBlockTableInteracter
        {
            private readonly IdTables _idt;
            public BlockTableInteracter(World world)
            {
                this._idt = world.WorldTable;
            }

            public BlockTemplate? TryGetBlock(ushort id)
            {
                return _idt.TryGetBlock(id);
            }
        }
        private class BlockChunkInteracter(World world) : IBlockChunkInteracter
        {
            private readonly World _world = world;

            public BlockChunk? GetChunkAt(vec2i st)
            {
                return this._world.GeneratingBuffers.Chunk.GetChunkAt(st);
            }
        }
        private readonly World _world;
        private readonly BlockChunkInteracter _blockChunkInteracter;
        private readonly BlockTableInteracter _blockTableInteracter;

        public ClientInteractManager(World world)
        {
            this._world = world;
            this._blockChunkInteracter = new BlockChunkInteracter(world);
            this._blockTableInteracter = new BlockTableInteracter(world);
        }

        public bool TimeFlow { get; set; }

        public SyncServiceState ServiceState { get; set; }

        public IBlockChunkInteracter ChunkBuffer => this._blockChunkInteracter;
        public IBlockTableInteracter BlockTable => this._blockTableInteracter;

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
