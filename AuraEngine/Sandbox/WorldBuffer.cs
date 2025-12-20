namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{ 
    public IslandBuffer Island { get; private init; } 
    public ChunkBuffer Chunk { get; private init; } 
    public ContainerBuffer Container { get; private init; }
    public EntityBuffer Entities { get; private init; }

    public WorldBuffer(World world)
    {
        Island = new IslandBuffer(world);
        Chunk = new ChunkBuffer(world);
        Container = new ContainerBuffer(world);
        Entities = new EntityBuffer(world);
    }
}