using AuraEngine.Framework;
using AuraEngine.Sandbox;
using Microsoft.Xna.Framework;
using System.Reflection;

namespace AuraEngine.Test;

[TestClass]
public class ChunkGenerating
{

    /// <summary>
    /// This method must be called if you are testing logics about rendering. 
    /// </summary>
    private static void InitializeGraphics()
    {
        Game game = new AuraEngineGame();
        // use reflect to call game.DoInitialize() 
        MethodInfo? initMethod = game.GetType().GetMethod("DoInitialize", BindingFlags.NonPublic | BindingFlags.Instance);
        initMethod?.Invoke(game, null);
        GameStates.Initialize(game, new MonogameSettings());
        while(GameStates.InitializeData.InitializedMethodCount < GameStates.InitializeData.InitializeMethods!.Count)
        {
            Thread.Sleep(1);
        }
    }
    [TestMethod]
    public void WorldCreate()
    {
        InitializeGraphics();
        Guid guid = Guid.NewGuid();
        byte[] bytes = guid.ToByteArray();
        World world = new(new WorldSettings("Test" + guid.ToString("N"))
        { 
            Seeds = new WorldSeed()
            {
                ChunkSeed = 0x1234567890ABCDEFUL ^ BitConverter.ToUInt64(bytes, 0)
            }
        });
        Console.WriteLine($"World has generated with id {guid:N}");
        for (int i = -1; i <= 1; i++) 
            for (int j = -1; j <= 1; j++)
            {
                CellData[] grid = world.DataBuffers.Island.Generate(world, i, j);
                Assert.AreEqual(BlockChunk.CHUNK_SIZE * BlockChunk.CHUNK_SIZE, grid.Length);

                using var writer = new StreamWriter($"chunk_{i}_{j}.txt");
                for (int y = 0; y < BlockChunk.CHUNK_SIZE; y++)
                {
                    for (int x = 0; x < BlockChunk.CHUNK_SIZE; x++)
                    {
                        writer.Write(grid[x | (y << BlockChunk.CHUNK_SIZE_BIT)].ToString());
                        if (x < BlockChunk.CHUNK_SIZE - 1) writer.Write(' ');
                    }
                    writer.WriteLine();
                }
            }

    }
}
