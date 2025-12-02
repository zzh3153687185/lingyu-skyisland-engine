using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface ISyncInteractManager
    {
        bool TimeFlow { get; }
        SyncServiceState ServiceState { get; }
        IBlockChunkInteracter ChunkBuffer { get; }
        IBlockTableInteracter BlockTable { get; }
    }
}