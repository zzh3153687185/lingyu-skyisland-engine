using AuraEngine.Demo.Dawn.Runtime;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnMeadowDressingTests
{
    [TestMethod]
    public void MeadowClustersLeavePathLandmarksAndProductionApronClear()
    {
        var props = DawnScenery.Props.Where(prop => prop.Id.StartsWith("dawn.scenery.meadow.", StringComparison.Ordinal)).ToArray();
        Assert.IsTrue(props.Any(prop => prop.Id.Contains("workshop-grove")));
        Assert.IsTrue(props.Any(prop => prop.Id.Contains("trail-east")));
        Assert.AreEqual(props.Length, props.Select(prop => prop.Id).Distinct().Count());
        foreach (var prop in props)
        {
            Assert.IsTrue(DawnMap.IsGround(prop.X, prop.Y));
            Assert.IsTrue(DawnGroundArt.GuidePathDistance(prop.X, prop.Y) >= Math.Max(.3, prop.Width * .45) + 1.1);
            Assert.IsFalse(DawnScenery.OverlapsPoint(prop, -2, 0, 3.5));
            Assert.IsFalse(DawnScenery.OverlapsFootprint(prop, 5, -11, 20, 17, .7));
        }
    }

    [TestMethod]
    public void TurfToneVariesContinuouslyAcrossTiles()
    {
        double left = DawnGroundArt.TurfVariation(-10.0001, 6.1);
        double right = DawnGroundArt.TurfVariation(-9.9999, 6.1);
        Assert.AreEqual(left, right, .001);
        Assert.AreNotEqual(left, DawnGroundArt.TurfVariation(-19, 7), .015);
    }
}
