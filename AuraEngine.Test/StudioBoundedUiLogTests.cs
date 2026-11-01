using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioBoundedUiLogTests
{
    [TestMethod]
    public void OverflowRetainsNewestLinesAndReportsLossOnce()
    {
        var buffer = new BoundedUiLog(capacity: 3, maxLineLength: 8);
        foreach (var line in new[] { "a", "b", "c", "d", "e" }) buffer.Enqueue(line);

        var first = buffer.Drain(2);
        CollectionAssert.AreEqual(new[] { "c", "d" }, first.Lines.ToArray());
        Assert.AreEqual(2L, first.DroppedCount);
        var second = buffer.Drain(2);
        CollectionAssert.AreEqual(new[] { "e" }, second.Lines.ToArray());
        Assert.AreEqual(0L, second.DroppedCount);
    }

    [TestMethod]
    public void TruncationDoesNotSplitSurrogatePair()
    {
        var buffer = new BoundedUiLog(capacity: 2, maxLineLength: 3);
        buffer.Enqueue("a😀b");
        buffer.Enqueue("abc");
        var batch = buffer.Drain(5);
        CollectionAssert.AreEqual(new[] { "a…", "abc" }, batch.Lines.ToArray());
    }

    [TestMethod]
    public async Task ConcurrentProducersRemainBoundedAndAccountForLoss()
    {
        const int producers = 8, perProducer = 1000, capacity = 64;
        var buffer = new BoundedUiLog(capacity, 64);
        await Task.WhenAll(Enumerable.Range(0, producers).Select(p => Task.Run(() =>
        {
            for (var i = 0; i < perProducer; i++) buffer.Enqueue($"{p}:{i}");
        })));

        var first = buffer.Drain(17);
        var second = buffer.Drain(capacity);
        Assert.AreEqual(17, first.Lines.Count);
        Assert.AreEqual(capacity - 17, second.Lines.Count);
        Assert.AreEqual((long)producers * perProducer - capacity, first.DroppedCount);
        Assert.AreEqual(0L, second.DroppedCount);
        Assert.AreEqual(capacity, first.Lines.Concat(second.Lines).Distinct().Count());
    }

    [TestMethod]
    public async Task ConcurrentDrainPreservesProducerOrderAndAccountsForEveryLine()
    {
        const int producers = 4, perProducer = 300;
        var buffer = new BoundedUiLog(capacity: 32, maxLineLength: 64);
        var writers = Task.WhenAll(Enumerable.Range(0, producers).Select(p => Task.Run(() =>
        {
            for (var i = 0; i < perProducer; i++) buffer.Enqueue($"{p}:{i}");
        })));
        var received = new List<string>();
        long dropped = 0;
        do
        {
            var batch = buffer.Drain(7);
            received.AddRange(batch.Lines);
            dropped += batch.DroppedCount;
            await Task.Yield();
        } while (!writers.IsCompleted);
        await writers;
        var rest = buffer.Drain(32);
        received.AddRange(rest.Lines);
        dropped += rest.DroppedCount;
        Assert.AreEqual((long)producers * perProducer, received.Count + dropped);
        var last = Enumerable.Repeat(-1, producers).ToArray();
        foreach (var line in received)
        {
            var parts = line.Split(':');
            var producer = int.Parse(parts[0]);
            var sequence = int.Parse(parts[1]);
            Assert.IsTrue(sequence > last[producer]);
            last[producer] = sequence;
        }
    }

    [TestMethod]
    public void InvalidLimitsAreRejected()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoundedUiLog(0, 10));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoundedUiLog(1, 1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BoundedUiLog().Drain(0));
    }
}
