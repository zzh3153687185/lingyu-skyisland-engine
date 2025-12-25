using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface ISyncInteractManager : IGameObject
    {
        bool TimeFlow { get; }
        SyncServiceState ServiceState { get; }
        IBlockChunkInteracter ChunkBuffer { get; }
        IIdTable IdTable { get; }
        IClientInitiativeInteractManager InitiativeInteracter { get; }
        IEntityInteracter EntityBuffer { get; }
        IContainerInteracter ContainerBuffer { get; }
    }
}