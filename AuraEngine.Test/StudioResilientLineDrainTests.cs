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

    private sealed class ReadThenFailReader : TextReader
    {
        private bool _sent;
        public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent) return ValueTask.FromException<int>(new IOException("simulated read failure"));
            _sent = true;
            "line\n".AsSpan().CopyTo(buffer.Span);
            return ValueTask.FromResult(5);
        }
    }

    private sealed class ReadThenCancelReader(OperationCanceledException cancellation) : TextReader
    {
        private bool _sent;
        public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent) return ValueTask.FromException<int>(cancellation);
            _sent = true;
            "line\n".AsSpan().CopyTo(buffer.Span);
            return ValueTask.FromResult(5);
        }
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
    public async Task ReaderFailureAfterSinkFailureRetainsBothErrors()
    {
        using var reader = new ReadThenFailReader();
        var sinkError = new IOException("simulated sink failure");
        var error = await Assert.ThrowsExceptionAsync<ResilientLineDrain.ReadAfterSinkFailureException>(async () =>
            await ResilientLineDrain.DrainAsync(reader, 8, (_, _) => throw sinkError));
        Assert.AreSame(sinkError, error.SinkFailure);
        Assert.IsInstanceOfType(error.InnerException, typeof(IOException));
    }

    [TestMethod]
    public async Task CancellationAfterSinkFailurePreservesBothAndRemainsCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancellation = new OperationCanceledException(cts.Token);
        var sinkError = new IOException("simulated sink failure");
        using var reader = new ReadThenCancelReader(cancellation);
        var task = ResilientLineDrain.DrainAsync(reader, 8, (_, _) => throw sinkError);
        var error = await Assert.ThrowsExceptionAsync<ResilientLineDrain.CanceledAfterSinkFailureException>(async () => await task);
        Assert.IsTrue(task.IsCanceled);
        Assert.AreEqual(cts.Token, error.CancellationToken);
        Assert.AreSame(cancellation, error.InnerException);
        Assert.AreSame(sinkError, error.SinkFailure);
    }

    [TestMethod]
    public async Task CancellationWithoutPriorSinkFailurePropagatesUnchanged()
    {
        using var cts = new CancellationTokenSource();
        var cancellation = new OperationCanceledException(cts.Token);
        using var reader = new ReadThenCancelReader(cancellation);
        var task = ResilientLineDrain.DrainAsync(reader, 8, (_, _) => { });
        var error = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await task);
        Assert.IsTrue(task.IsCanceled);
        Assert.AreSame(cancellation, error);
    }

    [TestMethod]
    public async Task CancellationFromSinkIsNotTreatedAsARecoverableFailure()
    {
        using var cts = new CancellationTokenSource();
        var cancellation = new OperationCanceledException(cts.Token);
        using var reader = new StringReader("line\n");
        var task = ResilientLineDrain.DrainAsync(reader, 8, (_, _) => throw cancellation);
        var error = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await task);
        Assert.IsTrue(task.IsCanceled);
        Assert.AreSame(cancellation, error);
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
