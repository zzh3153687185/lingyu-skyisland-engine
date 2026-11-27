using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass,TestCategory("CI")]
public sealed class DawnFlightPreparationTests
{
    [TestMethod]
    public void NewConfirmationDoesNotSetAnImplicitTarget()
    {
        var preparation=new DawnFlightPreparation();
        Assert.IsNull(preparation.Choice);
        Assert.IsNull(preparation.Consume());
    }

    [TestMethod]
    [DataRow(-3)]
    [DataRow(0)]
    [DataRow(3)]
    public void ExplicitSelectionAppliesExactlyOnceWithoutChangingTheLaneValue(int lane)
    {
        var preparation=new DawnFlightPreparation();
        preparation.Open();
        preparation.Select((DawnFlightLane)lane);
        Assert.AreEqual((DawnFlightLane?)lane,preparation.Choice);
        Assert.AreEqual((double?)lane,preparation.Consume());
        Assert.IsNull(preparation.Consume());
    }

    [TestMethod]
    public void ReopeningTheConfirmationClearsAnEarlierIntent()
    {
        var preparation=new DawnFlightPreparation();
        preparation.Select(DawnFlightLane.Left);
        preparation.Open();
        Assert.IsNull(preparation.Choice);
        preparation.Select(DawnFlightLane.Right);
        preparation.Select(DawnFlightLane.Center);
        Assert.AreEqual((double?)0d,preparation.Consume());
    }

    [TestMethod]
    public void InvalidLaneCannotEnterPreparation()
    {
        var preparation=new DawnFlightPreparation();
        preparation.Select(DawnFlightLane.Left);
        Assert.ThrowsException<System.ArgumentOutOfRangeException>(()=>preparation.Select((DawnFlightLane)2));
        Assert.AreEqual((DawnFlightLane?)DawnFlightLane.Left,preparation.Choice);
    }
}
