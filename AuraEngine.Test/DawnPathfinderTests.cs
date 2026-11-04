using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;

namespace AuraEngine.Test;

[TestClass]
public sealed class DawnPathfinderTests
{
    private static void AssertWalkable(IReadOnlyList<DawnPathPoint> path, Func<DawnPathPoint, bool> walkable)
    {
        Assert.IsTrue(path.Count >= 2);
        for (int i = 1; i < path.Count; i++)
            Assert.IsTrue(DawnPathfinder.IsSegmentWalkable(path[i - 1], path[i], walkable), "A path edge crosses blocked ground.");
    }

    [TestMethod, TestCategory("CI")]
    public void IntegerCaveSpawnAndFractionalClickStayOnTheRealIsland()
    {
        bool Walkable(DawnPathPoint p) => DawnMap.Walkable(p.X, p.Y, false) && DawnMap.Area(p.X) == "dawn.main";
        var start = new DawnPathPoint(-18, -12);
        var goal = new DawnPathPoint(.2, .7);
        Assert.IsTrue(DawnPathfinder.TryFindPath(start, goal, Walkable, out var path));
        Assert.AreEqual(start, path[0]); Assert.AreEqual(goal, path[^1]);
        AssertWalkable(path, Walkable);
    }

    [TestMethod, TestCategory("CI")]
    public void BuildingMarginForcesADetourAndTheOneTileGapRemainsUsable()
    {
        bool Walkable(DawnPathPoint p) => p.X >= -3 && p.X <= 8 && p.Y >= -3 && p.Y <= 6
            && !(p.X > -.15 && p.X < 2.15 && p.Y > -.15 && p.Y < 2.15)
            && !(p.X > 2.85 && p.X < 5.15 && p.Y > -.15 && p.Y < 2.15);
        Assert.IsTrue(DawnPathfinder.TryFindPath(new(2.5, -2), new(2.5, 4), Walkable, out var gap));
        AssertWalkable(gap, Walkable);
        Assert.IsTrue(gap.Any(p => p.X > 2.15 && p.X < 2.85 && p.Y > 0 && p.Y < 2));
        Assert.IsTrue(DawnPathfinder.TryFindPath(new(-2, 1), new(7, 1), Walkable, out var detour));
        AssertWalkable(detour, Walkable);
        Assert.IsTrue(detour.Any(p => p.Y < -.15 || p.Y > 2.15));
    }

    [TestMethod, TestCategory("CI")]
    public void DiagonallyTouchingBlockedCellsCannotBeCutThrough()
    {
        bool Walkable(DawnPathPoint p) => p.X >= 0 && p.X < 2 && p.Y >= 0 && p.Y < 2
            && ((p.X < 1 && p.Y < 1) || (p.X >= 1 && p.Y >= 1));
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(.5, .5), new(1.5, 1.5), Walkable, out var path));
        Assert.AreEqual(0, path.Count);
        Assert.IsFalse(DawnPathfinder.IsSegmentWalkable(new(.5, .5), new(1.5, 1.5), Walkable));
    }

    [TestMethod, TestCategory("CI")]
    public void VoidAndClosedSealNeverBecomeWalkableShortcuts()
    {
        bool Walkable(DawnPathPoint p) => DawnMap.Walkable(p.X, p.Y, false);
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(27, 0), new(60, 0), Walkable, out _));
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(-23, -12), new(-26, -12), Walkable, out _));
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(0, 0), new(40, 0), Walkable, out _));
    }

    [TestMethod, TestCategory("CI")]
    public void NewlyPlacedObstacleInvalidatesTheNextEdgeWithoutASecondSearch()
    {
        bool blocked = false;
        bool Walkable(DawnPathPoint p) => p.X >= -2 && p.X <= 4 && Math.Abs(p.Y) < 2
            && !(blocked && p.X > .7 && p.X < 1.3);
        Assert.IsTrue(DawnPathfinder.TryFindPath(new(0, .5), new(3, .5), Walkable, out var path));
        AssertWalkable(path, Walkable);
        blocked = true;
        Assert.IsTrue(Enumerable.Range(1, path.Count - 1).Any(i => !DawnPathfinder.IsSegmentWalkable(path[i - 1], path[i], Walkable)));
    }

    [TestMethod, TestCategory("CI")]
    public void InvalidInputsAndExhaustedSearchBudgetReturnNoPartialPath()
    {
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(double.NaN, 0), new(1, 1), _ => true, out _));
        Assert.IsFalse(DawnPathfinder.TryFindPath(new(0, 0), new(200, 200), _ => true, out var path, maximumExpandedNodes: 3));
        Assert.AreEqual(0, path.Count);
    }
}
