using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnGatherActionTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(
        Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));
    private static readonly IReadOnlyDictionary<string,long> Empty = new Dictionary<string,long>();

    private static (DawnSimulation Simulation, DawnResourceNodeState Node) Setup(string item, int slots = 1)
    {
        var catalog = Catalog();
        var state = DawnCheckpoints.CreateNormal(catalog);
        var node = state.ResourceNodes.Values.First(x => x.ItemId == item);
        return (new DawnSimulation(catalog, new DawnInventory(catalog, slots)), node);
    }

    [TestMethod]
    public void FullInventoryCancelsAutoTargetWithoutConsumingResourceOrAddingEvent()
    {
        var (sim, node) = Setup("dawn.stone");
        Assert.IsTrue(sim.Inventory.TryExchange(Empty, new Dictionary<string,long> { ["dawn.wood"] = 64 }).Success);
        long before = node.Remaining;
        string? target = node.Id;
        var (result, amount) = DawnGatherAction.Attempt(sim, node, ref target);
        Assert.IsFalse(result.Success); Assert.AreEqual("inventory_full", result.Code);
        Assert.IsNull(target); Assert.AreEqual(before, node.Remaining);
        Assert.AreEqual(64L, sim.Inventory.Count("dawn.wood")); Assert.AreEqual(0L, sim.Inventory.Count(node.ItemId));
        Assert.AreEqual(0L, sim.EventCount("gathered", node.ItemId));
        Assert.AreEqual(node.YieldPerGather, amount);
    }

    [TestMethod]
    public void SuccessfulGatherPreservesAutoTargetAndRecordsActualProduction()
    {
        var (sim, node) = Setup("dawn.stone"); long before = node.Remaining;
        string? target = node.Id;
        var (result, amount) = DawnGatherAction.Attempt(sim, node, ref target);
        Assert.IsTrue(result.Success); Assert.AreEqual(node.Id, target);
        Assert.AreEqual(before - amount, node.Remaining); Assert.AreEqual((long)amount, sim.Inventory.Count(node.ItemId));
        Assert.AreEqual((long)amount, sim.EventCount("gathered", node.ItemId));
    }

    [TestMethod]
    public void FullInventoryDoesNotChangeManualIntentOrResource()
    {
        var (sim, node) = Setup("dawn.stone");
        Assert.IsTrue(sim.Inventory.TryExchange(Empty, new Dictionary<string,long> { ["dawn.wood"] = 64 }).Success);
        long before = node.Remaining; string? manualTarget = null;
        var (result, _) = DawnGatherAction.Attempt(sim, node, ref manualTarget);
        Assert.AreEqual("inventory_full", result.Code); Assert.IsNull(manualTarget);
        Assert.AreEqual(before, node.Remaining); Assert.AreEqual(0L, sim.EventCount("gathered", node.ItemId));
    }

    [TestMethod]
    public void NonCapacityErrorDoesNotCancelAutomaticTarget()
    {
        var (sim, _) = Setup("dawn.stone");
        var invalidNode = new DawnResourceNodeState { Id = "bad-test-node", ItemId = "dawn.not_an_item", Remaining = 7, YieldPerGather = 2 };
        string? target = invalidNode.Id;
        var (result, _) = DawnGatherAction.Attempt(sim, invalidNode, ref target);
        Assert.AreEqual("invalid_item", result.Code); Assert.AreEqual(invalidNode.Id, target);
        Assert.AreEqual(7L, invalidNode.Remaining);
    }

    [TestMethod]
    public void MissingCopperToolCancelsOnlyAutomaticIntentAndKeepsOtherPaths()
    {
        var (_, ore) = Setup("dawn.copper_ore");
        var (_, stone) = Setup("dawn.stone");
        long before = ore.Remaining;
        string? automatic = ore.Id;
        Assert.IsTrue(DawnGatherAction.MissingTool(ore, false, ref automatic)); Assert.IsNull(automatic);
        string? manual = null;
        Assert.IsTrue(DawnGatherAction.MissingTool(ore, false, ref manual)); Assert.IsNull(manual);
        automatic = ore.Id;
        Assert.IsFalse(DawnGatherAction.MissingTool(ore, true, ref automatic)); Assert.AreEqual(ore.Id, automatic);
        automatic = stone.Id;
        Assert.IsFalse(DawnGatherAction.MissingTool(stone, false, ref automatic)); Assert.AreEqual(stone.Id, automatic);
        Assert.AreEqual(before, ore.Remaining);
    }
}
