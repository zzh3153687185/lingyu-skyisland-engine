using AuraEngine.Utilities;

namespace AuraEngine.Test;

[TestClass]
public class MathUtilContractTests
{
    [TestMethod]
    [TestCategory("CI")]
    public void PosmodKeepsResultsWithinPositiveRange()
    {
        Assert.AreEqual(4, MathUtil.Posmod(-1, 5));
        Assert.AreEqual(0, MathUtil.Posmod(-5, 5));
        Assert.AreEqual(1, MathUtil.Posmod(6, 5));
    }

    [TestMethod]
    [TestCategory("CI")]
    public void InvSqrtApproximatesReferenceForPositiveInputs()
    {
        foreach (float input in new[] { 0.5f, 1f, 25f, 100f })
        {
            float expected = 1f / MathF.Sqrt(input);
            float actual = MathUtil.InvSqrt(input);
            Assert.IsTrue(float.IsFinite(actual), $"InvSqrt({input}) returned a non-finite value.");
            Assert.IsTrue(MathF.Abs(actual - expected) <= expected * 0.01f,
                $"InvSqrt({input}) = {actual}, expected within 1% of {expected}.");
        }
    }
}
