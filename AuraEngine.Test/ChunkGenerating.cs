using AuraEngine.Sandbox;

namespace AuraEngine.Test;

[TestClass, DoNotParallelize]
public class ChunkGenerating : WorldTestFixture
{
    [TestMethod]
    public void WorldCreate()
    {
        IslandTemplate.Initialize();
        World world = CreateWorld(new WorldSettings("chunk-generation")
        {
            Seeds = new WorldSeed { ChunkSeed = 0x1234567890ABCDEFUL }
        });
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                CellData[] grid = world.DataBuffers.Island.Generate(world, x, y);
                Assert.AreEqual(BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE, grid.Length);
            }
        }
    }
}
