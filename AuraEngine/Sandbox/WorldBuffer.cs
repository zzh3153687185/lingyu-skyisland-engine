namespace AuraEngine.Sandbox;

public partial class WorldBuffer
{ 
    public TerrainBuffer Terrain { get; private init; } 
    public ChunkBuffer Chunk { get; private init; } 
    public ContainerBuffer Container { get; private init; }
    public EntityBuffer Entities { get; private init; }

    public WorldBuffer(World world)
    {
        Terrain = new TerrainBuffer(world);
        Chunk = new ChunkBuffer(world);
        Container = new ContainerBuffer(world);
        Entities = new EntityBuffer(world);
    }
}