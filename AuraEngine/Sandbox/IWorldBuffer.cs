namespace AuraEngine.Sandbox;

public interface IWorldBufferProvider
{
    IIdTable IdTable { get; }
    ITimeInteracter TimeInteracter { get; }
    IBlockChunkBuffer ChunkBuffer { get; }
    IContainerBuffer ContainerBuffer { get; }
    IEntityBuffer EntityBuffer { get; }
}