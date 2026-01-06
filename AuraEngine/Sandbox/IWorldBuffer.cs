namespace AuraEngine.Sandbox;

public interface IWorldBufferProvider
{
    IIdTables IdTable { get; }
    ITimeInteracter TimeInteracter { get; }
    IBlockChunkBuffer ChunkBuffer { get; }
    IContainerBuffer ContainerBuffer { get; }
    IEntityBuffer EntityBuffer { get; }
}