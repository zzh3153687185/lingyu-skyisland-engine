using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;

namespace AuraEngine.Test;

[TestClass]
public sealed class DawnLinkPathfinderTests
{
    private static bool MainGround(DawnPathPoint p) => DawnMap.Area(p.X) == "dawn.main" && DawnMap.Walkable(p.X, p.Y, false);

    [TestMethod, TestCategory("CI")]
    public void TouchingMinerAndFurnaceShareTheirRealPortWithoutEnteringEitherBuilding()
    {
        var miner = new DawnLinkFootprint("miner", 13, -4, 2, 2);
        var furnace = new DawnLinkFootprint("furnace", 15, -4, 2, 2);
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(miner, furnace, new[] { miner, furnace }, MainGround, out var path));
        Assert.AreEqual(1, path.Count);
        Assert.AreEqual(new DawnPathPoint(15, -3), path[0]);
    }

    [TestMethod, TestCategory("CI")]
    public void RealQaOffsetMinerAndExistingFurnaceUseTheOneTileGroundGap()
    {
        var tower = new DawnLinkFootprint("tower", 7, -7, 3, 3);
        var miner = new DawnLinkFootprint("miner", 12, -3, 2, 2);
        var furnace = new DawnLinkFootprint("furnace", 15, -4, 2, 2);
        var press = new DawnLinkFootprint("press", 18, -4, 2, 2);
        var devices = new[] { tower, miner, furnace, press };
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(miner, furnace, devices, MainGround, out var orePath));
        Assert.AreEqual(new DawnPathPoint(14, -2), orePath[0]);
        Assert.AreEqual(new DawnPathPoint(15, -3), orePath[^1]);
        Assert.IsTrue(orePath.Any(p => p.X > 14 && p.X < 15), "The ore line must use the free gap, not tunnel through a machine.");
        Assert.IsTrue(orePath.All(MainGround));
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(furnace, press, devices, MainGround, out var ingotPath));
        Assert.AreEqual(new DawnPathPoint(17, -3), ingotPath[0]);
        Assert.AreEqual(new DawnPathPoint(18, -3), ingotPath[^1]);
    }

    [TestMethod, TestCategory("CI")]
    public void ReverseFacingRouteTravelsAroundTheMachinesInsteadOfThroughThem()
    {
        var source = new DawnLinkFootprint("source", 4, 0, 2, 2);
        var target = new DawnLinkFootprint("target", 0, 0, 2, 2);
        bool Ground(DawnPathPoint p) => p.X >= -2 && p.X <= 8 && p.Y >= -2 && p.Y <= 4;
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(source, target, new[] { source, target }, Ground, out var path));
        Assert.AreEqual(new DawnPathPoint(6, 1), path[0]);
        Assert.AreEqual(new DawnPathPoint(0, 1), path[^1]);
        Assert.IsTrue(path.Any(p => p.Y < 0 || p.Y > 2), "A reverse route must leave the occupied two-tile band.");
    }

    [TestMethod, TestCategory("CI")]
    public void ADeviceAcrossTheOnlyGroundCorridorCannotBeCrossed()
    {
        var source = new DawnLinkFootprint("source", 0, 0, 2, 2);
        var target = new DawnLinkFootprint("target", 6, 0, 2, 2);
        var wall = new DawnLinkFootprint("wall", 3, 0, 2, 2);
        bool Ground(DawnPathPoint p) => p.X >= 0 && p.X <= 8 && p.Y > 0 && p.Y < 2;
        Assert.IsFalse(DawnLinkPathfinder.TryFindPath(source, target, new[] { source, target, wall }, Ground, out var path));
        Assert.AreEqual(0, path.Count);
    }

    [TestMethod, TestCategory("CI")]
    public void SharedPortShortcutStillRejectsAThirdOccupiedFootprint()
    {
        var source = new DawnLinkFootprint("source", 13, -4, 2, 2);
        var target = new DawnLinkFootprint("target", 15, -4, 2, 2);
        var blocker = new DawnLinkFootprint("blocker", 14, -4, 2, 2);
        Assert.IsFalse(DawnLinkPathfinder.TryFindPath(source, target, new[] { source, target, blocker }, MainGround, out _));
    }

    [TestMethod, TestCategory("CI")]
    public void SharedPortInsideSealedRoomRequiresTheRealSealToBeOpen()
    {
        var source = new DawnLinkFootprint("source", -27, -13, 2, 2);
        var target = new DawnLinkFootprint("target", -25, -13, 2, 2);
        var devices = new[] { source, target };
        Assert.IsFalse(DawnLinkPathfinder.TryFindPath(source, target, devices, p => DawnMap.Walkable(p.X, p.Y, false), out _));
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(source, target, devices, p => DawnMap.Walkable(p.X, p.Y, true), out var opened));
        Assert.AreEqual(new DawnPathPoint(-25, -12), opened[0]);
    }

    [TestMethod, TestCategory("CI")]
    public void SeparateIslandsHaveNoGroundLogisticsRouteAcrossTheVoid()
    {
        var source = new DawnLinkFootprint("source", 27, -1, 2, 2);
        var target = new DawnLinkFootprint("target", 60, -1, 2, 2);
        Assert.IsFalse(DawnLinkPathfinder.TryFindPath(source, target, new[] { source, target }, p => DawnMap.Walkable(p.X, p.Y, true), out var path));
        Assert.AreEqual(0, path.Count);
    }

    [TestMethod, TestCategory("CI")]
    public void AChestUsesItsHalfTilePortAndAnExhaustedBudgetNeverReturnsAPartialLine()
    {
        var chest = new DawnLinkFootprint("chest", 0, 0, 1, 1);
        var furnace = new DawnLinkFootprint("furnace", 5, 0, 2, 2);
        Assert.IsTrue(DawnLinkPathfinder.TryFindPath(chest, furnace, new[] { chest, furnace }, MainGround, out var path));
        Assert.AreEqual(new DawnPathPoint(1, .5), path[0]);
        Assert.AreEqual(new DawnPathPoint(5, 1), path[^1]);
        Assert.IsFalse(DawnLinkPathfinder.TryFindPath(chest, furnace, new[] { chest, furnace }, MainGround, out var incomplete, maximumExpandedNodes: 1));
        Assert.AreEqual(0, incomplete.Count);
    }
}
