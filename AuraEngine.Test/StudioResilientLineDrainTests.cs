using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioResilientLineDrainTests
{
    private sealed class FailingReader : TextReader
    {
        public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException<int>(new IOException("simulated read failure"));
    }

    [TestMethod]
    public async Task SinkFailureDoesNotStopDrainingAndIsReturned()
    {
        using var reader = new StringReader("first\n" + new string('x', 200_000) + "\nlast");
        var expected = new IOException("simulated disk failure");
        var calls = 0;
        var result = await ResilientLineDrain.DrainAsync(reader, 8, (_, _) =>
        {
            calls++;
            throw expected;
        });
        Assert.AreEqual(1, calls);
        Assert.AreEqual(3L, result.LinesRead);
        Assert.AreEqual(1L, result.TruncatedLines);
        Assert.AreSame(expected, result.SinkFailure);
        Assert.AreEqual(-1, reader.Read());
    }

    [TestMethod]
    public async Task ReaderFailurePropagatesAndCannotLookLikeCompleteDrain()
    {
        using var reader = new FailingReader();
        await Assert.ThrowsExceptionAsync<IOException>(async () =>
            await ResilientLineDrain.DrainAsync(reader, 8, (_, _) => { }));
    }

    [TestMethod]
    public async Task SuccessfulSinkReceivesTruncationAndNoFailure()
    {
        using var reader = new StringReader("abc\ntoolong\n");
        var received = new List<(string, bool)>();
        var result = await ResilientLineDrain.DrainAsync(reader, 3, (line, truncated) => received.Add((line, truncated)));
        CollectionAssert.AreEqual(new[] { ("abc", false), ("too", true) }, received.ToArray());
        Assert.AreEqual(2L, result.LinesRead);
        Assert.AreEqual(1L, result.TruncatedLines);
        Assert.IsNull(result.SinkFailure);
    }
}