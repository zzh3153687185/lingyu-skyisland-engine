using AuraEngine.Sandbox;

namespace AuraEngine.Test;

[TestClass]
public sealed class WorldTickLifecycleTests
{
    [TestMethod]
    [TestCategory("CI")]
    [DataRow(10_000_000L, 10_000_000L, 62.5)]
    [DataRow(1_000_000_000L, 1_000_000_000L, 62.5)]
    [DataRow(2_500_000_000L, 1_000_000_000L, 156.25)]
    public void FrameTimeUsesStopwatchFrequency(long elapsed, long frequency, double expectedFrames)
    {
        Assert.AreEqual(expectedFrames, TickEventRegistery.FramesFromElapsedTicks(elapsed, frequency), 0.00001);
    }

    [TestMethod]
    [TestCategory("CI")]
    public void StopInterruptsLongTickSleepAndNoMoreCallbacksRun()
    {
        using var entered = new ManualResetEventSlim();
        var loop = new TickEventRegistery(() => 0.1f); // Ten-second tick interval.
        int callbacks = 0;
        loop.Register(_ =>
        {
            Interlocked.Increment(ref callbacks);
            entered.Set();
        }, TickEventRegistery.GameTickGroup.EveryTick);
        try
        {
            loop.Start();
            Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(3)), "The real tick worker never started.");
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(2)), "Shutdown must wake the tick sleep instead of waiting ten seconds.");
            int stoppedCount = Volatile.Read(ref callbacks);
            Thread.Sleep(40);
            Assert.AreEqual(stoppedCount, Volatile.Read(ref callbacks), "A tick ran after Stop reported completion.");
        }
        finally
        {
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(2)));
        }
    }

    [TestMethod]
    [TestCategory("CI")]
    public void ABlockedCallbackPreventsSuccessfulStopUntilItReturns()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var loop = new TickEventRegistery(() => 20f);
        loop.RegisterOnce(_ =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
        });
        try
        {
            loop.Start();
            Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(3)));
            Assert.IsFalse(loop.Stop(TimeSpan.FromMilliseconds(25)), "Saving would race a still-running callback.");
            release.Set();
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(3)), "A timed-out shutdown must be retryable.");
        }
        finally
        {
            release.Set();
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(3)));
        }
    }

    [TestMethod]
    [TestCategory("CI")]
    public void WorkerCannotJoinItselfAndCanThenBeJoinedByOwner()
    {
        using var returned = new ManualResetEventSlim();
        var loop = new TickEventRegistery(() => 20f);
        bool selfJoinResult = true;
        bool isWorker = false;
        loop.RegisterOnce(_ =>
        {
            isWorker = loop.IsCurrentThread;
            selfJoinResult = loop.Stop(TimeSpan.FromSeconds(2));
            returned.Set();
        });
        try
        {
            loop.Start();
            Assert.IsTrue(returned.Wait(TimeSpan.FromSeconds(3)), "Self-join blocked the tick worker.");
            Assert.IsTrue(isWorker);
            Assert.IsFalse(selfJoinResult);
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(2)));
        }
        finally
        {
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(3)));
        }
    }

    [TestMethod]
    [TestCategory("CI")]
    public void CallbackFailureIsRecordedAndWorkerStillStops()
    {
        var expected = new InvalidOperationException("Tick regression test failure");
        var loop = new TickEventRegistery(() => 20f);
        loop.RegisterOnce(_ => throw expected);
        try
        {
            loop.Start();
            Assert.IsTrue(SpinWait.SpinUntil(() => loop.Failure is not null, TimeSpan.FromSeconds(3)));
            Assert.AreSame(expected, loop.Failure);
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(2)));
        }
        finally
        {
            Assert.IsTrue(loop.Stop(TimeSpan.FromSeconds(3)));
        }
    }

    [TestMethod]
    [TestCategory("CI")]
    public void AStoppedLoopCannotRestart()
    {
        var loop = new TickEventRegistery(() => 20f);
        Assert.IsTrue(loop.Stop(TimeSpan.Zero));
        Assert.ThrowsException<InvalidOperationException>(loop.Start);
    }
}
