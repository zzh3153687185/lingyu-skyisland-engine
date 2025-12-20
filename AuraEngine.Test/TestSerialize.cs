using AuraEngine.Framework;
using System.Diagnostics;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass]
public class TestSerialize
{
    public class SmallObject
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public DateTime Created { get; set; }
    }
    [TestMethod]
    public void TestDeserializePerformance()
    {
        SmallObject smallObject = Activator.CreateInstance<SmallObject>();
        int iterations = 1000;
        var json = "{\"Id\":123,\"Name\":\"test\",\"Created\":\"2024-01-01T00:00:00\"}";
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var obj0 = JsonSerializer.Deserialize<SmallObject>(json, options);
        var totalMemoryBefore = GC.GetTotalMemory(true);

        var stopwatch = Stopwatch.StartNew();

        for (int i = 0; i < iterations; i++)
        {
            var obj = JsonSerializer.Deserialize<SmallObject>(json, options);
            // 简单使用避免被优化掉
            if (obj.Id == -1) Console.WriteLine("impossible");
        }

        stopwatch.Stop();
        var totalMemoryAfter = GC.GetTotalMemory(true);

        Console.WriteLine($"迭代次数: {iterations:N0}");
        Console.WriteLine($"总耗时: {stopwatch.ElapsedMilliseconds}ms");
        Console.WriteLine($"平均每次: {stopwatch.ElapsedMilliseconds / (double)iterations:F4}ms");
        Console.WriteLine($"每秒处理: {iterations / stopwatch.Elapsed.TotalSeconds:F0}次");
        Console.WriteLine($"内存变化: {(totalMemoryAfter - totalMemoryBefore) / 1024}KB");
    }
}
