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
        private readonly WorldTableInteracter _blockTableInteracter;
        private readonly InitiativeClientInteractManager _initiativeInteractManager;
        private readonly EntityInteracter _entityInteracter;
        private readonly ContainerInteracter _containerInteracter;
        private readonly WorldGlobalData.WorldTimeManager _worldTimeManager;

        public SinglePlayerInteractManager(World world)
        {
            this._world = world;
            this._worldTimeManager = world.GlobalData.TimeManager;
            this._containerInteracter = new ContainerInteracter(world);
            this._blockChunkInteracter = new BlockChunkInteracter(world);
            this._blockTableInteracter = new WorldTableInteracter(world);
            this._initiativeInteractManager = new InitiativeClientInteractManager(world);
            this._entityInteracter = new EntityInteracter(world);
        }

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            // only initiative interacter and entity interacter will be updated by ui thread for entity movement
            this.AddInstance(_initiativeInteractManager);
            this.AddInstance(_entityInteracter);
        }

        public bool TimeFlow => this._world.GlobalData.TimeFlow = false;

        public SyncServiceState ServiceState { get; set; }

        public IContainerBuffer ContainerBuffer => this._containerInteracter;
        public IBlockChunkBuffer ChunkBuffer => this._blockChunkInteracter;
        public IIdTables IdTable => this._blockTableInteracter;
        public IClientInitiativeInteractManager InitiativeInteracter => this._initiativeInteractManager;
        public IEntityBuffer EntityBuffer => this._entityInteracter;
        public ITimeInteracter TimeInteracter => this._worldTimeManager;

        public override void Update(IFrameEventArgs args)
        {
        }
    }
}
