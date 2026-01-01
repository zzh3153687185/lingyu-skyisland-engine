using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace AuraEngine.Test;

[TestClass]
public class SquareRootAlgorithmTest 
{
    // 你的原始方法
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float InvSqrt(float x)
    {
        if (Avx.IsSupported)
        {
            var vec = Vector128.Create(x);
            var invSqrt = Avx.ReciprocalSqrtScalar(vec);
            return invSqrt.ToScalar();
        }
        const float threehalfs = 1.5f;
        float x2 = x * 0.5f;
        int i = BitConverter.SingleToInt32Bits(x);
        i = 0x5f3759df - (i >> 1);
        float y = BitConverter.Int32BitsToSingle(i);
        y *= (threehalfs - (x2 * y * y));
        return y;
    }

    // 优化的快速平方根倒数（Quake算法）- 去掉了条件判断
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float FastInvSqrt(float x)
    {
        const float threehalfs = 1.5f;
        float x2 = x * 0.5f;
        int i = BitConverter.SingleToInt32Bits(x);
        i = 0x5f3759df - (i >> 1);
        float y = BitConverter.Int32BitsToSingle(i);
        y *= (threehalfs - (x2 * y * y));
        // 可选：再执行一次牛顿迭代提高精度
        // y *= (threehalfs - (x2 * y * y));
        return y;
    }

    // 使用硬件指令的方法
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float HwInvSqrt(float x)
    {
        var vec = Vector128.Create(x);
        var invSqrt = Avx.ReciprocalSqrtScalar(vec);
        return invSqrt.ToScalar();
    }

    // 基线方法
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float BaselineInvSqrt(float x)
    {
        return 1.0f / MathF.Sqrt(x);
    }

    [TestMethod]
    public void RunBenchmark()
    {
        const int iterations = 20_000_000; // 2e7次
        const int warmupRuns = 100_000;    // 预热次数
        float[] testData = new float[iterations];
        Random rand = new Random(42); // 固定种子保证可重复性

        // 生成测试数据 (1到1000之间的随机数)
        for (int i = 0; i < iterations; i++)
        {
            testData[i] = (float)(rand.NextDouble() * 999 + 1); // 避免0
        }

        Console.WriteLine("=== 平方根倒数算法性能测试 ===");
        Console.WriteLine($"测试次数: {iterations:N0}");
        Console.WriteLine($"AVX支持: {Avx.IsSupported}");
        Console.WriteLine("--------------------------------");

        // 预热
        Console.WriteLine("正在预热...");
        for (int i = 0; i < warmupRuns; i++)
        {
            float val = testData[i % 1000];
            var _ = BaselineInvSqrt(val);
            _ = FastInvSqrt(val);
            if (Avx.IsSupported) _ = HwInvSqrt(val);
        }

        // 测试1: 基线方法 (1.0f / MathF.Sqrt(x))
        Console.WriteLine("\n1. 测试基线方法 (1.0f / MathF.Sqrt(x))...");
        float baselineSum = 0;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            baselineSum += BaselineInvSqrt(testData[i]);
        }
        sw.Stop();
        var baselineTime = sw.ElapsedMilliseconds;
        Console.WriteLine($"耗时: {baselineTime} ms");
        Console.WriteLine($"速率: {iterations / (baselineTime / 1000.0):N0} 次/秒");

        // 测试2: 快速平方根倒数算法
        Console.WriteLine("\n2. 测试快速平方根倒数算法 (Quake III算法)...");
        float fastSum = 0;
        sw.Restart();
        for (int i = 0; i < iterations; i++)
        {
            fastSum += FastInvSqrt(testData[i]);
        }
        sw.Stop();
        var fastTime = sw.ElapsedMilliseconds;
        Console.WriteLine($"耗时: {fastTime} ms");
        Console.WriteLine($"速率: {iterations / (fastTime / 1000.0):N0} 次/秒");
        Console.WriteLine($"相对基线加速: {baselineTime / (double)fastTime:F2}x");

        // 精度检查
        float sampleValue = 25.0f;
        float baselineResult = BaselineInvSqrt(sampleValue);
        float fastResult = FastInvSqrt(sampleValue);
        float error = MathF.Abs((fastResult - baselineResult) / baselineResult) * 100;
        Console.WriteLine($"精度检查 (x=25): 基线={baselineResult:F8}, 快速={fastResult:F8}, 误差={error:F4}%");

        // 测试3: AVX硬件指令方法 (如果支持)
        float hwSum = 0.0f;
        if (Avx.IsSupported)
        {
            Console.WriteLine("\n3. 测试AVX硬件指令方法 (Avx.ReciprocalSqrtScalar)...");
            hwSum = 0;
            sw.Restart();
            for (int i = 0; i < iterations; i++)
            {
                hwSum += HwInvSqrt(testData[i]);
            }
            sw.Stop();
            var hwTime = sw.ElapsedMilliseconds;
            Console.WriteLine($"耗时: {hwTime} ms");
            Console.WriteLine($"速率: {iterations / (hwTime / 1000.0):N0} 次/秒");
            Console.WriteLine($"相对基线加速: {baselineTime / (double)hwTime:F2}x");

            // AVX精度检查
            float hwResult = HwInvSqrt(sampleValue);
            float hwError = MathF.Abs((hwResult - baselineResult) / baselineResult) * 100;
            Console.WriteLine($"精度检查 (x=25): AVX={hwResult:F8}, 误差={hwError:F4}%");
        }

        // 测试4: 你的原始方法
        Console.WriteLine("\n4. 测试你的原始方法 (带条件判断)...");
        float originalSum = 0;
        sw.Restart();
        for (int i = 0; i < iterations; i++)
        {
            originalSum += InvSqrt(testData[i]);
        }
        sw.Stop();
        var originalTime = sw.ElapsedMilliseconds;
        Console.WriteLine($"耗时: {originalTime} ms");
        Console.WriteLine($"速率: {iterations / (originalTime / 1000.0):N0} 次/秒");
        Console.WriteLine($"相对基线加速: {baselineTime / (double)originalTime:F2}x");

        // 验证结果一致性
        Console.WriteLine("\n=== 结果验证 ===");
        Console.WriteLine($"基线方法总和: {baselineSum:E4}");
        Console.WriteLine($"快速算法总和: {fastSum:E4}");
        if (Avx.IsSupported)
            Console.WriteLine($"AVX方法总和: {hwSum:E4}");
        Console.WriteLine($"原始方法总和: {originalSum:E4}");
    }

    [TestMethod]
    public void TestAccuracy()
    {
        Console.WriteLine("\n=== 精度详细测试 ===");
        float[] testValues = { 0.5f, 1.0f, 2.0f, 4.0f, 10.0f, 25.0f, 100.0f, 1000.0f };

        Console.WriteLine($"{"x",10} | {"基线",12} | {"快速",12} | {"误差%",8} | {"AVX",12} | {"误差%",8}");
        Console.WriteLine(new string('-', 70));

        foreach (float x in testValues)
        {
            float baseline = BaselineInvSqrt(x);
            float fast = FastInvSqrt(x);
            float fastError = MathF.Abs((fast - baseline) / baseline) * 100;

            if (Avx.IsSupported)
            {
                float hw = HwInvSqrt(x);
                float hwError = MathF.Abs((hw - baseline) / baseline) * 100;
                Console.WriteLine($"{x,10:F2} | {baseline,12:F8} | {fast,12:F8} | {fastError,8:F4} | {hw,12:F8} | {hwError,8:F4}");
            }
            else
            {
                Console.WriteLine($"{x,10:F2} | {baseline,12:F8} | {fast,12:F8} | {fastError,8:F4} | {"N/A",12} | {"N/A",8}");
            }
        }
    }
      
}
