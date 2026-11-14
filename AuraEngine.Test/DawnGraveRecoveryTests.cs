using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass]
public sealed class DawnGraveRecoveryTests
{
    private static readonly IReadOnlyDictionary<string,long> Empty = new Dictionary<string,long>();

    private static DawnCatalog Catalog()
    {
        var explicitPath = Environment.GetEnvironmentVariable("DAWN_TEST_FIXTURES");
        if (!string.IsNullOrEmpty(explicitPath)) return DawnCatalog.LoadCsvDirectory(explicitPath);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "AuraEngine.Test", "Fixtures", "Dawn");
            if (File.Exists(Path.Combine(candidate, "items.csv"))) return DawnCatalog.LoadCsvDirectory(candidate);
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Dawn test fixtures not found.");
    }

    private static void Give(IDawnInventory inventory, string item, long amount)
        => Assert.IsTrue(inventory.TryExchange(Empty, new Dictionary<string,long> { [item] = amount }).Success);

    private static void Take(IDawnInventory inventory, string item, long amount)
        => Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long> { [item] = amount }, Empty).Success);

    private static long Left(DawnPlaythroughState state, string item)
        => state.Grave?.Items.GetValueOrDefault(item) ?? 0;

    private static DawnPlaythroughState WithGrave(DawnCatalog catalog, params (string Item,long Amount)[] items)
    {
        var state = DawnCheckpoints.CreateNormal(catalog);
        state.Grave = new DawnGraveState { RegionId = "dawn.homestead", X = 0, Y = 0,
            Items = items.ToDictionary(x => x.Item, x => x.Amount, StringComparer.Ordinal) };
        return state;
    }

    [TestMethod, TestCategory("CI")]
    public void EmptyBagRecoversAllMaterialsAndRemovesEmptyGrave()
    {
        var c = Catalog(); var inventory = new DawnInventory(c);
        var state = WithGrave(c, ("dawn.stone", 5), ("dawn.copper_plate", 6), ("dawn.copper_ore", 11), ("dawn.wood", 1));
        DawnGraveRecovery.Recover(state, inventory);
        Assert.IsNull(state.Grave);
        Assert.AreEqual(5L, inventory.Count("dawn.stone")); Assert.AreEqual(6L, inventory.Count("dawn.copper_plate"));
        Assert.AreEqual(11L, inventory.Count("dawn.copper_ore")); Assert.AreEqual(1L, inventory.Count("dawn.wood"));
    }

    [TestMethod, TestCategory("CI")]
    public void FullBagKeepsGraveAndRepeatedInteractionLosesNothing()
    {
        var c = Catalog(); var inventory = new DawnInventory(c, 1); Give(inventory, "dawn.wood", 64);
        var state = WithGrave(c, ("dawn.stone", 5), ("dawn.wood", 3));
        DawnGraveRecovery.Recover(state, inventory); DawnGraveRecovery.Recover(state, inventory);
        Assert.AreEqual(64L, inventory.Count("dawn.wood")); Assert.AreEqual(0L, inventory.Count("dawn.stone"));
        Assert.AreEqual(3L, Left(state, "dawn.wood")); Assert.AreEqual(5L, Left(state, "dawn.stone"));
    }

    [TestMethod, TestCategory("CI")]
    public void ExistingStackTakesOnlyAvailableCapacityAndRetainsRemainder()
    {
        var c = Catalog(); var inventory = new DawnInventory(c, 1); Give(inventory, "dawn.wood", 62);
        var state = WithGrave(c, ("dawn.wood", 5));
        DawnGraveRecovery.Recover(state, inventory);
        Assert.AreEqual(64L, inventory.Count("dawn.wood")); Assert.AreEqual(3L, Left(state, "dawn.wood"));
        DawnGraveRecovery.Recover(state, inventory);
        Assert.AreEqual(64L, inventory.Count("dawn.wood")); Assert.AreEqual(3L, Left(state, "dawn.wood"));
        Take(inventory, "dawn.wood", 3);
        DawnGraveRecovery.Recover(state, inventory);
        Assert.AreEqual(64L, inventory.Count("dawn.wood")); Assert.IsNull(state.Grave);
    }

    [TestMethod, TestCategory("CI")]
    public void MixedMaterialsRetainExistingItemOrderWhenOneSlotIsAvailable()
    {
        var c = Catalog(); var inventory = new DawnInventory(c, 1);
        var state = WithGrave(c, ("dawn.wood", 3), ("dawn.stone", 2));
        DawnGraveRecovery.Recover(state, inventory);
        Assert.AreEqual(2L, inventory.Count("dawn.stone")); Assert.AreEqual(0L, inventory.Count("dawn.wood"));
        Assert.AreEqual(0L, Left(state, "dawn.stone")); Assert.AreEqual(3L, Left(state, "dawn.wood"));
    }

    [TestMethod, TestCategory("CI")]
    public void PartialRecoverySurvivesSaveReloadAndSubsequentRecovery()
    {
        var c = Catalog(); var state = WithGrave(c, ("dawn.wood", 3), ("dawn.copper_ore", 5));
        var sim = new DawnSimulation(c, new DawnInventory(c), state.Simulation);
        Give(sim.Inventory, "dawn.stone", 23 * 64); Give(sim.Inventory, "dawn.wood", 63);
        DawnGraveRecovery.Recover(state, sim.Inventory);
        Assert.AreEqual(64L, sim.Inventory.Count("dawn.wood")); Assert.AreEqual(2L, Left(state, "dawn.wood"));
        Assert.AreEqual(5L, Left(state, "dawn.copper_ore"));

        var directory = Path.Combine(Path.GetTempPath(), "DawnGraveTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new DawnSaveStore(Path.Combine(directory, "journey.json"), c);
            state.Simulation = sim.CaptureState(); store.Save(state);
            var restored = store.Load(); var resumed = new DawnSimulation(c, new DawnInventory(c), restored.Simulation);
            Assert.AreEqual(64L, resumed.Inventory.Count("dawn.wood")); Assert.AreEqual(2L, Left(restored, "dawn.wood"));
            Assert.AreEqual(5L, Left(restored, "dawn.copper_ore"));
            Take(resumed.Inventory, "dawn.stone", 64);
            DawnGraveRecovery.Recover(restored, resumed.Inventory);
            Assert.AreEqual(5L, resumed.Inventory.Count("dawn.copper_ore")); Assert.AreEqual(2L, Left(restored, "dawn.wood"));
            Take(resumed.Inventory, "dawn.copper_ore", 5);
            DawnGraveRecovery.Recover(restored, resumed.Inventory);
            Assert.AreEqual(66L, resumed.Inventory.Count("dawn.wood")); Assert.IsNull(restored.Grave);
        }
        finally
        {
            File.Delete(Path.Combine(directory, "journey.json"));
            File.Delete(Path.Combine(directory, "journey.json.bak"));
            Directory.Delete(directory);
        }
    }
}
