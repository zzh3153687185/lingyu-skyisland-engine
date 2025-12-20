using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager : GameObject<IWorldSceneData>, ISyncInteractManager
    {
        private readonly World _world;
        private readonly BlockChunkInteracter _blockChunkInteracter;
        private readonly BlockTableInteracter _blockTableInteracter;
        private readonly InitiativeInteractManager _initiativeInteractManager;
        private readonly EntityInteracter _entityInteracter;
        private readonly ContainerInteracter _containerInteracter;

        public SinglePlayerInteractManager(World world)
        {
            this._world = world;
            this._containerInteracter = new ContainerInteracter(world);
            this._blockChunkInteracter = new BlockChunkInteracter(world);
            this._blockTableInteracter = new BlockTableInteracter(world);
            this._initiativeInteractManager = new InitiativeInteractManager(world);
            this._entityInteracter = new EntityInteracter(world);
        }

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            
            // only entity interacter will be updated by ui thread for entity movement
            this.AddInstance(_entityInteracter);
        }

        public bool TimeFlow => this._world.GlobalData.TimeFlow = false;

        public SyncServiceState ServiceState { get; set; }

        public IContainerInteracter ContainerBuffer => this._containerInteracter;
        public IBlockChunkInteracter ChunkBuffer => this._blockChunkInteracter;
        public IIdTableInteracter IdTable => this._blockTableInteracter;
        public IInitiativeInteractManager InitiativeInteracter => this._initiativeInteractManager;
        public IEntityInteracter EntityBuffer => this._entityInteracter;

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
