using AuraEngine.Demo.Dawn.Runtime;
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
    public void SceneryTreesUseRegularWoodNodesAndCanBeTargetedByTheirCanopy()
    {
        var catalog = Catalog();
        var state = DawnCheckpoints.CreateNormal(catalog);
        var regularTree = state.ResourceNodes["dawn.resource.wood.01"];
        Assert.AreEqual(20, state.ResourceNodes.Values.Count(node => node.ItemId == DawnTrees.WoodItemId));
        foreach (var placement in DawnTrees.Placements.Values)
        {
            var tree = state.ResourceNodes[placement.Id];
            Assert.AreEqual(DawnTrees.WoodItemId, tree.ItemId);
            Assert.AreEqual(placement.X, tree.X);
            Assert.AreEqual(placement.Y, tree.Y);
            Assert.AreEqual(regularTree.YieldPerGather, tree.YieldPerGather);
            Assert.AreEqual(regularTree.RespawnDelaySeconds, tree.RespawnDelaySeconds);
            Assert.IsTrue(DawnGatherAction.HitsNode(tree, tree.X, tree.Y - placement.Height * .75));
            Assert.IsFalse(DawnGatherAction.HitsNode(tree, tree.X, tree.Y - placement.Height - .2));
        }

        var groveTree = state.ResourceNodes["dawn.resource.tree.home.grove.01"];
        var simulation = new DawnSimulation(catalog, new DawnInventory(catalog), state.Simulation);
        string? target = groveTree.Id;
        Assert.IsFalse(DawnGatherAction.MissingTool(groveTree, false, ref target));
        var (result, amount) = DawnGatherAction.Attempt(simulation, groveTree, ref target);
        Assert.IsTrue(result.Success);
        Assert.AreEqual((long)amount, simulation.Inventory.Count(DawnTrees.WoodItemId));
        Assert.AreEqual(groveTree.MaxAmount - amount, groveTree.Remaining);
    }

    [TestMethod]
    public void ExistingDeviceCanStillOccupyAFormerSceneryLocation()
    {
        var catalog = Catalog();
        const string id = "dawn.resource.tree.home.grove.01";
        var furnace = new DawnDeviceState { TypeId = "dawn.device.furnace", X = -16, Y = 3 };
        Assert.IsTrue(DawnScenery.ResourceCoveredByDevice(id, new[] { furnace }, catalog));
        Assert.IsFalse(DawnScenery.ResourceCoveredByDevice(id, Array.Empty<DawnDeviceState>(), catalog));
    }

    [TestMethod]
    public void BlueFlowersYieldTheSameHerbsAsExistingNodes()
    {
        var catalog = Catalog();
        var state = DawnCheckpoints.CreateNormal(catalog);
        var template = state.ResourceNodes["dawn.resource.herb.01"];
        Assert.AreEqual(7, state.ResourceNodes.Values.Count(node => node.ItemId == DawnHerbs.ItemId));
        Assert.IsFalse(DawnScenery.Props.Any(prop => prop.Texture == DawnHerbs.Texture));
        var simulation = new DawnSimulation(catalog, new DawnInventory(catalog), state.Simulation);
        foreach (string id in DawnHerbs.Placements.Keys)
        {
            var node = state.ResourceNodes[id];
            Assert.AreEqual(template.MaxAmount, node.MaxAmount);
            Assert.AreEqual(template.RespawnDelaySeconds, node.RespawnDelaySeconds);
            string? target = id;
            var (result, amount) = DawnGatherAction.Attempt(simulation, node, ref target);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(template.YieldPerGather, amount);
        }
        Assert.AreEqual(4L, simulation.Inventory.Count(DawnHerbs.ItemId));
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
