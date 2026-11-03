using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioLineDrainObservationTests
{
    private static async Task<ResilientLineDrain.Result> CanceledAfterFailure(Exception sink, CancellationToken token)
    {
        await Task.Yield();
        throw new ResilientLineDrain.CanceledAfterSinkFailureException(new OperationCanceledException(token), sink);
    }

    [TestMethod]
    public async Task CombinedObservationsKeepCanceledStreamSinkFailureAndOtherResult()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var sink = new IOException("simulated sink failure");
        var output = LineDrainObservation.ObserveAsync(CanceledAfterFailure(sink, cts.Token));
        var errorOutput = LineDrainObservation.ObserveAsync(Task.FromResult(new ResilientLineDrain.Result(2, 0, null)));
        var observations = await Task.WhenAll(output, errorOutput);
        Assert.AreEqual(LineDrainObservation.State.Canceled, observations[0].Status);
        Assert.AreSame(sink, observations[0].SinkFailure);
        Assert.IsInstanceOfType(observations[0].Error, typeof(OperationCanceledException));
        Assert.AreEqual(cts.Token, ((OperationCanceledException)observations[0].Error!).CancellationToken);
        Assert.AreEqual(LineDrainObservation.State.Drained, observations[1].Status);
        Assert.AreEqual(2L, observations[1].Result!.LinesRead);
    }

    [TestMethod]
    public async Task DrainedStreamCanStillReportSinkFailure()
    {
        var sink = new IOException("disk full");
        var outcome = await LineDrainObservation.ObserveAsync(Task.FromResult(new ResilientLineDrain.Result(3, 1, sink)));
        Assert.AreEqual(LineDrainObservation.State.Drained, outcome.Status);
        Assert.AreSame(sink, outcome.SinkFailure);
        Assert.AreEqual(1L, outcome.Result!.TruncatedLines);
    }

    [TestMethod]
    public async Task ReaderFailureRetainsBothErrors()
    {
        var sink = new IOException("disk full");
        var read = new IOException("read failed");
        var failure = new ResilientLineDrain.ReadAfterSinkFailureException(read, sink);
        var outcome = await LineDrainObservation.ObserveAsync(Task.FromException<ResilientLineDrain.Result>(failure));
        Assert.AreEqual(LineDrainObservation.State.Failed, outcome.Status);
        Assert.AreSame(failure, outcome.Error);
        Assert.AreSame(sink, outcome.SinkFailure);
    }
}