using AuraEngine.DevStudio.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class StudioOperationFailureStatusTests
{
    [TestMethod]
    public void PreparationFailurePersistsUntilNextOperationStarts()
    {
        var status = new OperationFailureStatus();
        Assert.IsFalse(status.HasFailure);
        status.Record(new CloudPreviewPreparationException(new IOException("image unavailable")));
        Assert.IsTrue(status.HasFailure);
        Assert.AreEqual("CloudPreviewNotSent", status.ResourceKey);
        Assert.AreEqual("CloudPreviewNotSent", status.ResourceKey); // Refresh does not consume the state.
        status.Clear();
        Assert.IsFalse(status.HasFailure);
        Assert.IsNull(status.ResourceKey);
    }

    [TestMethod]
    public void TimeoutOrOtherFailureDoesNotClaimPreviewWasNotSent()
    {
        var status = new OperationFailureStatus();
        status.Record(new TimeoutException("command outcome unknown"));
        Assert.AreEqual("OperationFailed", status.ResourceKey);
        status.Record(new IOException("other operation"));
        Assert.AreEqual("OperationFailed", status.ResourceKey);
    }
}
