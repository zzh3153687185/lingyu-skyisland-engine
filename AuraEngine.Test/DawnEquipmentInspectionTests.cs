using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;
using System.Reflection;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnEquipmentInspectionTests
{
    private static DawnCatalog Catalog()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "AuraEngine.Test", "Fixtures", "Dawn");
            if (File.Exists(Path.Combine(candidate, "items.csv"))) return DawnCatalog.LoadCsvDirectory(candidate);
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Cannot locate checked-in Dawn candidate fixtures.");
    }

    private static DawnItemStack Glider(string? id, string tuning) => new()
    {
        ItemId = "dawn.glider", Amount = 1, InstanceId = id,
        Metadata = new() { TuningId = tuning }
    };

    [TestMethod]
    public void WeaponPresenceNeverOverridesTheActualQuickSlot()
    {
        var inventory = new DawnInventorySnapshot
        {
            Slots = new()
            {
                new() { ItemId = "dawn.wood", Amount = 3 },
                new() { ItemId = "dawn.copper_blade", Amount = 1, InstanceId = "blade-a" },
                Glider("glider-a", "dawn.tuning.none")
            }
        };
        var wood = DawnEquipmentInspection.Project(inventory, 0);
        var blade = DawnEquipmentInspection.Project(inventory, 1);
        Assert.AreEqual("dawn.wood", wood.HeldItemId);
        Assert.IsNull(wood.HeldInstanceId, "A held material need not have an equipment instance ID.");
        Assert.AreEqual("dawn.copper_blade", blade.HeldItemId);
        Assert.AreEqual("blade-a", blade.HeldInstanceId);
        Assert.AreEqual(0, wood.SelectedSlot, "Producing a later projection must not change an earlier one.");
        Assert.AreEqual("dawn.wood", wood.HeldItemId);
    }

    [TestMethod]
    public void EmptyAndInvalidQuickSlotsAreDistinctAndDoNotFallbackToAnotherWeapon()
    {
        var inventory = new DawnInventorySnapshot
        {
            Slots = Enumerable.Repeat<DawnItemStack?>(null, 10).ToList()
        };
        inventory.Slots[0] = new() { ItemId = "dawn.copper_blade", Amount = 1, InstanceId = "blade-a" };
        inventory.Slots[8] = new() { ItemId = "dawn.stone_blade", Amount = 1, InstanceId = "blade-b" };
        var empty = DawnEquipmentInspection.Project(inventory, 7);
        Assert.AreEqual(7, empty.SelectedSlot);
        Assert.IsNull(empty.HeldItemId);
        foreach (int invalid in new[] { -1, int.MinValue, 8, int.MaxValue })
        {
            var result = DawnEquipmentInspection.Project(inventory, invalid);
            Assert.AreEqual(invalid, result.SelectedSlot, "Preserve the bad value so the tool can report it.");
            Assert.IsNull(result.HeldItemId);
            Assert.IsNull(result.HeldInstanceId);
        }
        var shortInventory = new DawnInventorySnapshot { Slots = new() { inventory.Slots[0] } };
        Assert.IsNull(DawnEquipmentInspection.Project(shortInventory, 7).HeldItemId,
            "A valid quick-slot number can still be absent from an invalid short inventory.");
    }

    [TestMethod]
    public void ProjectionCannotMutateLiveInventoryOrRetainMutableItemAliases()
    {
        var inventory = new DawnInventory(Catalog());
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string, long>(),
            new Dictionary<string, long> { ["dawn.copper_blade"] = 1, ["dawn.glider"] = 1 }).Success);
        var captured = inventory.Capture();
        string liveBefore = JsonSerializer.Serialize(inventory.Capture());
        string capturedBefore = JsonSerializer.Serialize(captured);
        var projected = DawnEquipmentInspection.Project(captured, 0);
        Assert.AreEqual(capturedBefore, JsonSerializer.Serialize(captured));
        Assert.AreEqual(liveBefore, JsonSerializer.Serialize(inventory.Capture()));

        string? heldId = projected.HeldItemId, instanceId = projected.HeldInstanceId;
        captured.Slots[0]!.ItemId = "changed-in-detached-test-capture";
        captured.Slots[0]!.InstanceId = "changed-instance";
        captured.Slots.Clear();
        Assert.AreEqual(heldId, projected.HeldItemId);
        Assert.AreEqual(instanceId, projected.HeldInstanceId);
        Assert.AreEqual(liveBefore, JsonSerializer.Serialize(inventory.Capture()));
    }

    [TestMethod]
    public void MultipleGliderOrderMatchesTheExistingFlightConsumer()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog);
        var captured = inventory.Capture();
        captured.Slots[0] = Glider("wing-plain", "dawn.tuning.none");
        captured.Slots[4] = Glider("wing-fire", "dawn.tuning.fire");
        inventory.Restore(captured);
        var simulation = new DawnSimulation(catalog, inventory);

        var first = DawnEquipmentInspection.Project(inventory.Capture(), 2);
        Assert.AreEqual("wing-plain", first.FlightGliderInstanceId);
        Assert.IsFalse(simulation.IsGliderFireTuned,
            "The later fire glider must not replace the actual first glider in diagnostics or the consumer.");

        (captured.Slots[0], captured.Slots[4]) = (captured.Slots[4], captured.Slots[0]);
        inventory.Restore(captured);
        var swapped = DawnEquipmentInspection.Project(inventory.Capture(), 2);
        Assert.AreEqual("wing-fire", swapped.FlightGliderInstanceId);
        Assert.IsTrue(simulation.IsGliderFireTuned);
        Assert.AreEqual("first-inventory-instance", swapped.FlightGliderSelection);
        Assert.AreEqual("wing-plain", first.FlightGliderInstanceId);
    }

    [TestMethod]
    public void MissingFirstGliderIdentityDoesNotBorrowTheSecondGliderIdentity()
    {
        // This deliberately incomplete capture tests null reporting, not a loadable save or new equipment rule.
        var captured = new DawnInventorySnapshot
        {
            Slots = new() { Glider(null, "dawn.tuning.none"), Glider("later-wing", "dawn.tuning.fire") }
        };
        var result = DawnEquipmentInspection.Project(captured, 0);
        Assert.AreEqual("dawn.glider", result.HeldItemId);
        Assert.IsNull(result.HeldInstanceId);
        Assert.IsNull(result.FlightGliderInstanceId);
        Assert.AreEqual("first-inventory-instance", result.FlightGliderSelection);
    }

    [TestMethod]
    public void JsonContractPreservesExplicitNullsAndReportsTheActualBuildConfiguration()
    {
        var empty = new DawnInventorySnapshot { Slots = Enumerable.Repeat<DawnItemStack?>(null, 8).ToList() };
        var payload = JsonSerializer.SerializeToElement(DawnEquipmentInspection.Project(empty, 3),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.AreEqual(3, payload.GetProperty("selectedSlot").GetInt32());
        Assert.AreEqual(JsonValueKind.Null, payload.GetProperty("heldItemId").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, payload.GetProperty("heldInstanceId").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, payload.GetProperty("flightGliderInstanceId").ValueKind);
        Assert.AreEqual("first-inventory-instance", payload.GetProperty("flightGliderSelection").GetString());
        Assert.IsFalse(payload.TryGetProperty("gliderEquipped", out _));
        Assert.AreEqual(typeof(DawnSession).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration,
            DawnEquipmentInspection.BuildConfiguration,
            "The diagnostic build mode must agree with the loaded engine assembly, not a runKind or environment guess.");
    }
}
