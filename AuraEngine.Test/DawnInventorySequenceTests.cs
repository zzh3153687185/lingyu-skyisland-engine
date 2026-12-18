using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass]
[TestCategory("CI")]
public sealed class DawnInventorySequenceTests
{
    private static DawnInventory Create(long sequence)
    {
        var catalog = new DawnCatalog();
        catalog.Items.Add("wood", new("wood", "原木", "material", 64, false));
        catalog.Items.Add("tool", new("tool", "工具", "tool", 1, false));
        var inventory = new DawnInventory(catalog, 2);
        inventory.Restore(new()
        {
            Slots = [new() { ItemId = "wood", Amount = 1 }, null],
            NextInstanceSequence = sequence
        });
        return inventory;
    }

    [TestMethod]
    [DataRow(long.MaxValue, 1L)]
    [DataRow(long.MaxValue - 1, 2L)]
    public void ExhaustionRollsBackEntireExchange(long sequence, long quantity)
    {
        var inventory = Create(sequence);
        var result = inventory.TryExchange(new Dictionary<string, long> { ["wood"] = 1 },
            new Dictionary<string, long> { ["tool"] = quantity });
        Assert.IsFalse(result.Success);
        Assert.AreEqual("instance_sequence_exhausted", result.Code);
        Assert.AreEqual(1L, inventory.Count("wood"));
        Assert.AreEqual(0L, inventory.Count("tool"));
        Assert.AreEqual(sequence, inventory.Capture().NextInstanceSequence);
    }

    [TestMethod]
    public void LastSafeInstanceCanBeRestoredAndMaterialsStillStack()
    {
        var inventory = Create(long.MaxValue - 1);
        var empty = new Dictionary<string, long>();
        Assert.IsTrue(inventory.TryExchange(empty, new Dictionary<string, long> { ["tool"] = 1 }).Success);
        var snapshot = inventory.Capture();
        Assert.AreEqual(long.MaxValue, snapshot.NextInstanceSequence);
        Assert.AreEqual($"tool/{long.MaxValue - 1}", snapshot.Slots[1]!.InstanceId);
        inventory.Restore(snapshot);
        Assert.IsTrue(inventory.TryExchange(empty, new Dictionary<string, long> { ["wood"] = 1 }).Success);
        Assert.AreEqual(2L, inventory.Count("wood"));
    }
}
