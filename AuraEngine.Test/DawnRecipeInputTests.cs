using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass]
[TestCategory("CI")]
public sealed class DawnRecipeInputTests
{
    [TestMethod]
    public void DuplicateMaterialReportsItsId()
    {
        var error = Assert.ThrowsException<InvalidDataException>(() =>
            DawnCatalog.ParseAmounts("dawn.wood:3|dawn.stone:2|dawn.wood:1"));
        StringAssert.Contains(error.Message, "dawn.wood");
    }

    [TestMethod]
    public void EmptyMaterialIdIsRejected()
    {
        Assert.ThrowsException<InvalidDataException>(() => DawnCatalog.ParseAmounts(":2"));
    }

    [TestMethod]
    public void CrudeToolInputsKeepTheirSeparateAmounts()
    {
        var inputs = DawnCatalog.ParseAmounts("dawn.wood:3|dawn.stone:2");
        Assert.AreEqual(2, inputs.Count);
        Assert.AreEqual(3L, inputs["dawn.wood"]);
        Assert.AreEqual(2L, inputs["dawn.stone"]);
    }
}
