using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface ISyncInteractManager : IGameObject
    {
        ITimeInteracter TimeInteracter { get; }
        SyncServiceState ServiceState { get; }
        IBlockChunkBuffer ChunkBuffer { get; }
        IIdTable IdTable { get; }
        IClientInitiativeInteractManager InitiativeInteracter { get; }
        IEntityInteracter EntityBuffer { get; }
        IContainerInteracter ContainerBuffer { get; }
    }
}