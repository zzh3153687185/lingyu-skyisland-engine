using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface ISyncInteractManager : IGameObject, IWorldBufferProvider
    {
        SyncServiceState ServiceState { get; }
        IClientInitiativeInteractManager InitiativeInteracter { get; }
        IEntityInteracter EntityBuffer { get; }
    }
}