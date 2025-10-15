using AuraEngine.Framework;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;

namespace AuraEngine.Test
{
    [TestClass]
    public sealed class TestRenderManager
    {
        /// <summary>
        /// Estimate the total VRAM usage of the current game state by iterating through all resources in the graphics device.
        /// </summary>
        /// <returns></returns>
        public static long EstimateTotalVRAMUsage()
        {
            var gd = GameStates.Global.Device;
            long total = 0;
             
            if (gd.GetType()
                .GetField("_resources", 
                    BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?
                .GetValue(gd) is List<WeakReference> resources)
            {
                foreach (var pointer in resources)
                {
                    var resource = pointer.Target;

                    if (resource is Texture2D tex)
                        total += tex.Width * tex.Height * 4;

                    if (resource is VertexBuffer vb)
                        total += vb.VertexCount * vb.VertexDeclaration.VertexStride;
                }
            }

            return total;
        }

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
        }

        [TestMethod]
        public void TestRenderProductionPool()
        {
            InitializeGraphics();

            // Assume that a render production will not allocate too many render targets in real logic. We only need 4.
            RenderTarget2D[] _bufferSlots = new RenderTarget2D[4];

            // data input for each line:
            // op=1: 1 id width height
            // op=0: 0 id.
            // If op is 1, it means get a buffer, if op is 0, it means release a buffer.
            // id is the index of the buffer slot, width and height are the size of the render target.
            string testCases =
                """
                1 0 1920 1080
                1 1 1920 1080
                0 0
                0 1
                1 0 1920 1080
                1 1 500 500
                0 0
                0 1
                1 0 500 500
                1 1 500 500
                1 2 1920 1080
                0 0
                0 1
                0 2
                1 0 500 500
                1 1 500 500
                1 2 500 500
                1 3 500 500
                0 3
                1 3 1920 1080
                0 3
                0 2
                0 1
                0 0
                1 0 1820 1080
                0 0
                1 0 1720 1080
                0 0
                1 0 1620 1080
                0 0
                1 0 1520 1080
                0 0
                1 0 1420 1080
                0 0
                1 0 1420 1080
                1 1 500 500
                0 0
                0 1
                1 0 1420 1080
                1 1 500 500
                1 2 500 500
                0 0
                0 1
                0 2
                """;

            List<double> mbMemoryTrace = [], msTimeTrace = [];

            double memoryScore, timeScore;
            double memoryWeight = 0.4, timeWeight = 1.0 - memoryWeight;
            double memoryJudger(double curMemory)
            {
                // less than 75MB gets full mark
                if (curMemory <= 75.0) return 100.0;
                // more than 200MB gets 0 mark
                if (curMemory >= 200.0) return 0.0;
                return MathUtil.InvLerp(75.0, 200.0, curMemory) * 100.0;
            }
            // Test the get buffer and release buffer, evaluate the time and memory 
            Stopwatch stopwatch = new();
            const int REPEAT = 50;
            for (int i = 0; i < REPEAT; i++)
            {
                foreach (string line in testCases.Split('\n'))
                {
                    stopwatch.Start();
                    string[] parts = line.Trim().Split(' ');
                    if (parts.Length == 0) continue;
                    int op = int.Parse(parts[0]);
                    int id = int.Parse(parts[1]);
                    if (op == 1)
                    {
                        // Get buffer
                        int width = int.Parse(parts[2]);
                        int height = int.Parse(parts[3]);
                        _bufferSlots[id] = RenderProduction.GetBuffer(width, height);
                        // check the buffer is correct
                        if (_bufferSlots[id].Width != width || _bufferSlots[id].Height != height)
                        {
                            throw new InvalidOperationException($"Buffer size mismatch: expected {width}x{height}, got {_bufferSlots[id].Width}x{_bufferSlots[id].Height}");
                        }
                    }
                    else if (op == 0)
                    {
                        // Release buffer
                        RenderProduction.ReleaseBuffer(_bufferSlots[id]);
                        _bufferSlots[id] = null!;
                    }
                    long timeCost = stopwatch.ElapsedTicks;
                    double milliseconds = (double)timeCost / Stopwatch.Frequency * 1000.0;
                    msTimeTrace.Add(milliseconds);
                    mbMemoryTrace.Add(EstimateTotalVRAMUsage() / 1024.0 / 1024.0);

                    stopwatch.Reset();
                }
            }

            // Check the memory usage and time cost
            double maxMemory = mbMemoryTrace.Max();
            double totalTime = msTimeTrace.Sum();
            double averageTime = msTimeTrace.Average();

            Debug.WriteLine($"Max Memory Usage: {maxMemory:F2} MB");
            Debug.WriteLine($"Total Time Cost: {totalTime:F4} ms");
            Debug.WriteLine($"Average Time Cost: {averageTime:F5} ms");

            // calculate memory score by harmonic average 
            memoryScore = 0.0;
            foreach(double memUsage in mbMemoryTrace)
            {
                memoryScore += 1.0 / Math.Max(memoryJudger(memUsage), 1e-3);
            }
            memoryScore = 1.0 / (memoryScore / mbMemoryTrace.Count);

            // time score is directly defines as follow
            timeScore = 100.0 / Math.Max(averageTime * 100.0, 1.0);

            double finalScore = memoryScore * memoryWeight + timeScore * timeWeight;
            Debug.WriteLine($"Memory Score: {memoryScore:F2}, Time Score: {timeScore:F2}, Final Score: {finalScore:F2}");
        }
    }
}
