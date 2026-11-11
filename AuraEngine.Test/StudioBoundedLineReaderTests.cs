using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioBoundedLineReaderTests
{
    private sealed class OneCharReader(string text) : TextReader
    {
        private int _position;
        public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_position == text.Length) return ValueTask.FromResult(0);
            buffer.Span[0] = text[_position++];
            return ValueTask.FromResult(1);
        }
    }

    [TestMethod]
    public async Task ReadsCrLfCrAndLfAcrossChunkBoundaries()
    {
        using var reader = new OneCharReader("one\r\ntwo\rthree\n\nlast");
        var output = new List<(string Text, bool Truncated)>();
        await BoundedLineReader.DrainAsync(reader, 10, (line, truncated) => output.Add((line, truncated)));
        CollectionAssert.AreEqual(new[] { "one", "two", "three", "", "last" }, output.Select(x => x.Text).ToArray());
        Assert.IsTrue(output.All(x => !x.Truncated));
    }

    [TestMethod]
    public async Task OversizedLineIsTruncatedButReaderContinuesDraining()
    {
        using var reader = new StringReader(new string('x', 200_000) + "\nnext\n");
        var output = new List<(string Text, bool Truncated)>();
        await BoundedLineReader.DrainAsync(reader, 5, (line, truncated) => output.Add((line, truncated)));
        CollectionAssert.AreEqual(new[] { "xxxxx", "next" }, output.Select(x => x.Text).ToArray());
        Assert.IsTrue(output[0].Truncated);
        Assert.IsFalse(output[1].Truncated);
    }

    [TestMethod]
    public async Task TruncationDoesNotReturnHalfASurrogatePair()
    {
        using var reader = new OneCharReader("ab😀more");
        var output = new List<(string Text, bool Truncated)>();
        await BoundedLineReader.DrainAsync(reader, 3, (line, truncated) => output.Add((line, truncated)));
        Assert.AreEqual("ab", output.Single().Text);
        Assert.IsTrue(output.Single().Truncated);
    }

    [TestMethod]
    public async Task CallbackExceptionsPropagateInsteadOfPretendingOutputWasRecorded()
    {
        using var reader = new StringReader("test\n");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            await BoundedLineReader.DrainAsync(reader, 8, (_, _) => throw new InvalidOperationException()));
    }
}