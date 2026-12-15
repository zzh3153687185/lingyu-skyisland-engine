using AuraEngine.Demo.Dawn.Simulation;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass]
public sealed class DawnSimulationTests
{
    private static readonly IReadOnlyDictionary<string, long> Empty = new Dictionary<string, long>();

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

    private static DawnSimulation Create(int slots = 24)
    {
        var catalog = Catalog();
        return new(catalog, new DawnInventory(catalog, slots));
    }

    private static void Give(DawnSimulation simulation, string id, long count) => Assert.IsTrue(simulation.Inventory.TryExchange(Empty, new Dictionary<string, long> { [id] = count }).Success, id);
    private static void UnlockForProduction(DawnSimulation s) => s.State.UnlockedTech.UnionWith(new[] { "dawn.tech.metal", "dawn.tech.fire", "dawn.tech.automation", "dawn.tech.flight" });
    private static string Json(DawnSimulation s) => JsonSerializer.Serialize(s.CaptureState());

    private static void Place(DawnSimulation s, string type, string id, int x, int y, string region = "dawn.homestead", string area = "surface")
    {
        string item = Catalog().Devices[type].ItemId;
        Give(s, item, 1);
        var placed = s.TryPlaceDevice(type, id, x, y, region, area, onCopperDeposit: true);
        Assert.IsTrue(placed.Success, placed.Message);
    }

    private static DawnSimulation Line()
    {
        var s = Create();
        UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.spring");
        Place(s, "dawn.device.miner", "miner", 4, 0);
        Place(s, "dawn.device.furnace", "furnace", 7, 0);
        Place(s, "dawn.device.press", "press", 10, 0);
        Assert.IsTrue(s.TrySetRecipe("miner", "dawn.recipe.mine_copper").Success);
        Assert.IsTrue(s.TrySetRecipe("furnace", "dawn.recipe.spirit_ingot").Success);
        Assert.IsTrue(s.TrySetRecipe("press", "dawn.recipe.copper_plate").Success);
        Assert.IsTrue(s.TryCreateLink("ore", "miner", "furnace", "dawn.copper_ore").Success);
        Assert.IsTrue(s.TryCreateLink("ingot", "furnace", "press", "dawn.copper_ingot").Success);
        return s;
    }

    private static long Buffered(DawnSimulation s, string item) => s.State.Devices.Values.Sum(d =>
        d.Inputs.Values.Concat(d.ChestStock.Values).Append(d.Output).Where(b => b.ItemId == item).Sum(b => b.Amount))
        + s.State.Links.Values.Where(l => l.Buffer.ItemId == item).Sum(l => l.Buffer.Amount);

    private static void AssertLineConserved(DawnSimulation s)
    {
        long mined = s.State.Devices["miner"].TotalBatches;
        long smelted = s.State.Devices["furnace"].TotalBatches;
        long pressed = s.State.Devices["press"].TotalBatches;
        Assert.AreEqual(mined - 2 * smelted, Buffered(s, "dawn.copper_ore") + s.Inventory.Count("dawn.copper_ore"));
        Assert.AreEqual(smelted - pressed, Buffered(s, "dawn.copper_ingot") + s.Inventory.Count("dawn.copper_ingot"));
        Assert.AreEqual(pressed, Buffered(s, "dawn.copper_plate") + s.Inventory.Count("dawn.copper_plate"));
    }

    [TestMethod, TestCategory("CI")]
    public void RecipeChangeStopsNewDeliveriesToIncompatibleLinkAndKeepsQueuedWood()
    {
        var s = Create();
        UnlockForProduction(s);
        Place(s, "dawn.device.chest", "source", 0, 0);
        Place(s, "dawn.device.furnace", "f", 2, 0);
        Assert.IsTrue(s.TrySetChestFilter("source", "dawn.wood").Success);
        Assert.IsTrue(s.TrySetRecipe("f", "dawn.recipe.fuel_ingot").Success);
        Assert.IsTrue(s.TryCreateLink("wood", "source", "f", "dawn.wood").Success);
        Give(s, "dawn.wood", 5);
        Assert.IsTrue(s.TryFeedDevice("source", "dawn.wood", 2).Success);
        s.Advance(0.1);
        var link = s.State.Links["wood"];
        Assert.AreEqual(1L, link.Buffer.Amount);

        Assert.IsTrue(s.TrySetRecipe("f", "dawn.recipe.spirit_ingot").Success);
        Assert.IsTrue(s.TryFeedDevice("source", "dawn.wood", 3).Success);
        s.Advance(0.1);
        Assert.AreEqual(1L, link.Buffer.Amount);
        Assert.AreEqual(3L, s.State.Devices["source"].ChestStock["dawn.wood"].Amount);
        Assert.IsTrue(s.TrySetRecipe("f", "dawn.recipe.fuel_ingot").Success);
        s.Advance(0.1);
        Assert.AreEqual(1L, s.State.Devices["f"].Inputs["dawn.wood"].Amount);
        Assert.AreEqual(3L, link.Buffer.Amount);
        Assert.AreEqual(1L, s.Inventory.Count("dawn.wood"));
    }

    [TestMethod, TestCategory("CI")]
    public void WholeSecondOutputStaysInProductionHistoryUntilItsSixtiethSecond()
    {
        var s = Create();
        const string recipe = "dawn.recipe.fuel_ingot";
        Place(s, "dawn.device.furnace", "f", 0, 0);
        Assert.IsTrue(s.TrySetRecipe("f", recipe).Success);
        Give(s, "dawn.copper_ore", 4);
        Give(s, "dawn.wood", 2);
        Assert.IsTrue(s.TryFeedDeviceBatches("f", recipe, 2).Success);
        s.Advance(8);
        var furnace = s.State.Devices["f"];
        Assert.AreEqual(2L, furnace.Output.Amount);
        s.Advance(59.9);
        Assert.AreEqual(1L, furnace.Last60SecondsOutput);
        s.Advance(0.1);
        Assert.AreEqual(0L, furnace.Last60SecondsOutput);
    }

    [TestMethod, TestCategory("CI")]
    public void ReviewedCsvCatalogResolvesAndRequiresActualFlightForAncientResearch()
    {
        var c = Catalog();
        Assert.AreEqual(24, c.Items.Count);
        Assert.AreEqual(6, c.Devices.Count);
        Assert.AreEqual(17, c.Recipes.Count);
        var conditions = c.Technologies["dawn.tech.ancient"].Visibility;
        Assert.IsTrue(conditions.Any(x => x.EventKind == "flight_arrival" && x.Target == "dawn.ridge"));
        Assert.IsTrue(conditions.Any(x => x.EventKind == "key" && x.Target == "dawn.polyhedron_key"));
    }

    [TestMethod, TestCategory("CI")]
    public void CraftingValidatesAllMaterialsAndSpaceBeforeConsumingAnything()
    {
        var s = Create(3);
        Give(s, "dawn.wood", 4);
        Give(s, "dawn.stone", 4);
        Give(s, "dawn.berry", 64);
        string before = Json(s);
        Assert.IsFalse(s.TryCraftHand("dawn.recipe.furnace").Success);
        Assert.AreEqual(before, Json(s), "Missing inputs changed inventory or progress.");
        Assert.IsFalse(s.TryCraftHand("dawn.recipe.stone_blade").Success, "Output requires an empty slot even though materials exist.");
        Assert.AreEqual(before, Json(s), "Full-bag crafting consumed materials.");
        Assert.IsTrue(s.Inventory.TryExchange(new Dictionary<string, long> { ["dawn.berry"] = 64 }, Empty).Success);
        Assert.IsTrue(s.TryCraftHand("dawn.recipe.stone_blade").Success);
        Assert.AreEqual(1L, s.Inventory.Count("dawn.wood"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.stone"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.stone_blade"));
    }

    [TestMethod, TestCategory("CI")]
    public void EnemyBerryFitsEmptyOrPartiallyFilledStackButFullInventoryRejectsIt()
    {
        var s = Create(1);
        var berry = new Dictionary<string, long> { ["dawn.berry"] = 1 };
        Assert.IsTrue(s.Inventory.TryExchange(Empty, berry).Success);
        Give(s, "dawn.berry", 62);
        Assert.IsTrue(s.Inventory.TryExchange(Empty, berry).Success, "A partial stack must remain usable even when no slot is empty.");
        Assert.AreEqual(64L, s.Inventory.Count("dawn.berry"));
        string before = Json(s);
        var rejected = s.Inventory.TryExchange(Empty, berry);
        Assert.IsFalse(rejected.Success);
        Assert.AreEqual("inventory_full", rejected.Code);
        Assert.AreEqual(before, Json(s), "A rejected drop must not change inventory or progress.");
    }

    [TestMethod, TestCategory("CI")]
    public void KeyPageBypassesFullMaterialSlotsAndCannotBeClaimedTwice()
    {
        var s = Create(1);
        Give(s, "dawn.stone", 64);
        Assert.IsTrue(s.GrantKeyItem("dawn.book").Success);
        string before = Json(s);
        Assert.IsFalse(s.GrantKeyItem("dawn.book").Success);
        Assert.AreEqual(before, Json(s));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.book"));
    }

    [TestMethod, TestCategory("CI")]
    public void FullPhysicalProductionLineCreatesSixTraceablePlatesWithoutLosingMaterial()
    {
        var s = Line();
        s.Advance(60);
        Assert.IsTrue(s.EventCount("automation", "dawn.copper_plate") >= 6);
        AssertLineConserved(s);
        Assert.IsTrue(s.State.Devices.Values.All(d => d.TotalEnergySpent >= 0));
        Assert.AreEqual(12.0, s.State.EnergyPools["surface"].SupplyPerSecond);
    }

    [TestMethod, TestCategory("CI")]
    public void BackpressureStopsUpstreamThenResumesWithConservedBuffers()
    {
        var s = Line();
        Assert.IsTrue(s.TrySetProductionMode("press", false, 0).Success);
        s.Advance(1000);
        Assert.AreEqual(64L, s.State.Links["ingot"].Buffer.Amount);
        Assert.AreEqual(64L, s.State.Devices["furnace"].Output.Amount);
        Assert.AreEqual(DawnDeviceStatus.OutputBlocked, s.State.Devices["furnace"].Status);
        Assert.IsTrue(s.State.Links.Values.All(l => l.Buffer.Amount <= 64));
        AssertLineConserved(s);
        long before = s.State.Devices["furnace"].TotalBatches;
        Assert.IsTrue(s.TrySetProductionMode("press", true).Success);
        s.Advance(12);
        Assert.IsTrue(s.State.Devices["furnace"].TotalBatches > before);
        Assert.IsTrue(s.State.Devices["press"].TotalBatches > 0);
        AssertLineConserved(s);
    }

    [TestMethod, TestCategory("CI")]
    public void HandCarriedOreAndIngotNeverCountAsAutomatedPlates()
    {
        var s = Line();
        Assert.IsTrue(s.TryDismantleLink("ingot").Success);
        Give(s, "dawn.copper_ingot", 1);
        Assert.IsTrue(s.TryFeedDevice("press", "dawn.copper_ingot", 1).Success);
        s.Advance(4);
        Assert.AreEqual(1L, s.EventCount("crafted", "dawn.copper_plate"));
        Assert.AreEqual(0L, s.EventCount("automation", "dawn.copper_plate"));
    }

    [TestMethod, TestCategory("CI")]
    public void SnapshotRoundtripKeepsProgressTracesAndDeterministicFuture()
    {
        var s = Line();
        s.Advance(13.37);
        var snapshot = s.CaptureState();
        var restored = new DawnSimulation(Catalog(), new DawnInventory(Catalog()), snapshot);
        snapshot.Devices["miner"].Durability = 0; // Detached snapshot does not mutate either simulation.
        Assert.IsTrue(s.State.Devices["miner"].Durability > 0);
        Assert.IsTrue(restored.State.Devices["miner"].Durability > 0);
        s.Advance(47.03);
        for (int i = 0; i < 470; i++) restored.Advance(0.1);
        restored.Advance(0.03);
        Assert.AreEqual(s.State.Devices["press"].TotalBatches, restored.State.Devices["press"].TotalBatches);
        Assert.AreEqual(s.EventCount("automation", "dawn.copper_plate"), restored.EventCount("automation", "dawn.copper_plate"));
        Assert.AreEqual(s.State.EnergyPools["surface"].Stored, restored.State.EnergyPools["surface"].Stored, 1e-7);
        AssertLineConserved(restored);
    }

    [TestMethod, TestCategory("CI")]
    public void SupplyUsesMaximumTowerAndDoesNotLeakAcrossAreaOrCoverage()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "low", 0, 0, "dawn.cave");
        Place(s, "dawn.device.spirit_collector", "high", 0, 4, "dawn.spring");
        Place(s, "dawn.device.miner", "outside", 50, 0);
        Place(s, "dawn.device.miner", "other-area", 4, 0, area: "cave");
        s.TrySetRecipe("outside", "dawn.recipe.mine_copper");
        s.TrySetRecipe("other-area", "dawn.recipe.mine_copper");
        s.Advance(1);
        Assert.AreEqual(12.0, s.State.EnergyPools["surface"].Stored, 1e-7);
        Assert.AreEqual(12.0, s.State.EnergyPools["surface"].SupplyPerSecond);
        Assert.AreEqual(0.0, s.State.Devices["outside"].TotalEnergySpent);
        Assert.AreEqual(0.0, s.State.Devices["other-area"].TotalEnergySpent);
        Assert.AreEqual(DawnDeviceStatus.NoEnergy, s.State.Devices["outside"].Status);
    }

    [TestMethod, TestCategory("CI")]
    public void RegionEfficiencyChangesActualBatchTimeAndMissingInputsUseNoEnergy()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.furnace", "slow", 0, 0, "dawn.cave");
        Place(s, "dawn.device.furnace", "fast", 4, 0, "dawn.spring");
        foreach (string id in new[] { "slow", "fast" })
        {
            s.TrySetRecipe(id, "dawn.recipe.fuel_ingot");
            Give(s, "dawn.copper_ore", 2); Give(s, "dawn.wood", 1);
            s.TryFeedDevice(id, "dawn.copper_ore", 2); s.TryFeedDevice(id, "dawn.wood", 1);
        }
        s.Advance(3.2);
        Assert.AreEqual(1L, s.State.Devices["fast"].Output.Amount);
        Assert.AreEqual(0L, s.State.Devices["slow"].Output.Amount);
        Assert.AreEqual(2.4, s.State.Devices["slow"].ProgressSeconds, 1e-7);
        s.Advance(2.2);
        Assert.AreEqual(1L, s.State.Devices["slow"].Output.Amount);
        Assert.AreEqual(0.0, s.State.Devices["fast"].TotalEnergySpent);
    }

    [TestMethod, TestCategory("CI")]
    public void ScarcePowerRotatesFairlyInsteadOfStarvingStableLastMachine()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.cave");
        foreach (var pair in new[] { ("a", 4), ("b", 7), ("c", 10) })
        {
            Place(s, "dawn.device.miner", pair.Item1, pair.Item2, 0);
            s.TrySetRecipe(pair.Item1, "dawn.recipe.mine_copper");
        }
        s.Advance(60);
        var outputs = new[] { "a", "b", "c" }.Select(id => s.State.Devices[id].TotalBatches).ToArray();
        Assert.IsTrue(outputs.Min() > 0);
        Assert.IsTrue(outputs.Max() - outputs.Min() <= 1, string.Join(",", outputs));
        Assert.IsTrue(s.State.Devices.Values.Sum(d => d.TotalEnergySpent) <= 240 + 1e-7);
    }

    [TestMethod, TestCategory("CI")]
    public void ManualFeedQueuesFourBatchesAndKeepsThemAfterReload()
    {
        var s = Create();
        const string recipeId = "dawn.recipe.fuel_ingot";
        Place(s, "dawn.device.furnace", "f", 0, 0);
        Assert.IsTrue(s.TrySetRecipe("f", recipeId).Success);
        Give(s, "dawn.copper_ore", 8);
        Give(s, "dawn.wood", 4);
        Assert.AreEqual(4L, s.AvailableManualFeedBatches(s.State.Devices["f"], Catalog().Recipes[recipeId]));

        Assert.AreEqual(4L, s.TryFeedDeviceBatches("f", recipeId, 4).Amount);
        Assert.AreEqual(0L, s.Inventory.Count("dawn.copper_ore"));
        Assert.AreEqual(0L, s.Inventory.Count("dawn.wood"));
        var loaded = Create();
        loaded.RestoreState(s.CaptureState());
        Assert.AreEqual(8L, loaded.State.Devices["f"].Inputs["dawn.copper_ore"].Amount);
        Assert.AreEqual(4L, loaded.State.Devices["f"].Inputs["dawn.wood"].Amount);

        loaded.Advance(16);
        Assert.AreEqual(4L, loaded.TryTakeOutput("f").Amount);
        Assert.AreEqual(4L, loaded.Inventory.Count("dawn.copper_ingot"));
        Assert.AreEqual(0L, loaded.State.Devices["f"].Output.Amount);
    }

    [TestMethod, TestCategory("CI")]
    public void InvalidManualFeedLeavesBothInventoryAndPortsUnchanged()
    {
        var s = Create();
        const string recipeId = "dawn.recipe.fuel_ingot";
        Place(s, "dawn.device.furnace", "f", 0, 0);
        Assert.IsTrue(s.TrySetRecipe("f", recipeId).Success);
        Give(s, "dawn.copper_ore", 8);
        Give(s, "dawn.wood", 3);
        string before = Json(s);

        Assert.AreEqual("missing_material", s.TryFeedDeviceBatches("f", recipeId, 4).Code);
        Assert.AreEqual("port_full", s.TryFeedDeviceBatches("f", recipeId, long.MaxValue).Code);
        Assert.AreEqual("invalid_recipe", s.TryFeedDeviceBatches("f", "dawn.recipe.spirit_ingot", 1).Code);
        Assert.AreEqual(before, Json(s));
    }

    [TestMethod, TestCategory("CI")]
    public void ManualFeedCanCompleteAPartialBatchWithoutTakingAnAlreadyLoadedMaterial()
    {
        var s = Create();
        const string recipeId = "dawn.recipe.fuel_ingot";
        Place(s, "dawn.device.furnace", "f", 0, 0);
        Assert.IsTrue(s.TrySetRecipe("f", recipeId).Success);
        Give(s, "dawn.copper_ore", 2);
        Assert.IsTrue(s.TryFeedDevice("f", "dawn.copper_ore", 2).Success);
        Give(s, "dawn.wood", 1);

        Assert.IsTrue(s.TryFeedDeviceBatches("f", recipeId, 1, completePartialBatch: true).Success);
        Assert.AreEqual(2L, s.State.Devices["f"].Inputs["dawn.copper_ore"].Amount);
        Assert.AreEqual(1L, s.State.Devices["f"].Inputs["dawn.wood"].Amount);
        Assert.AreEqual(0L, s.Inventory.Count("dawn.wood"));
    }

    [TestMethod, TestCategory("CI")]
    public void ReducingLimitedCountDoesNotCancelAlreadyStartedBatch()
    {
        var s = Create();
        Place(s, "dawn.device.furnace", "f", 0, 0);
        s.TrySetRecipe("f", "dawn.recipe.fuel_ingot");
        Give(s, "dawn.copper_ore", 2); Give(s, "dawn.wood", 1);
        s.TryFeedDevice("f", "dawn.copper_ore", 2); s.TryFeedDevice("f", "dawn.wood", 1);
        s.TrySetProductionMode("f", false, 1);
        s.Advance(2);
        s.TrySetProductionMode("f", false, 0);
        s.Advance(2);
        Assert.AreEqual(1L, s.State.Devices["f"].Output.Amount);
        Assert.AreEqual(0L, s.State.Devices["f"].RemainingBatches);
    }

    [TestMethod, TestCategory("CI")]
    public void RecipeRefundFailurePreservesInputsAndProgress()
    {
        var s = Create(3); UnlockForProduction(s);
        Place(s, "dawn.device.furnace", "f", 0, 0);
        s.TrySetRecipe("f", "dawn.recipe.fuel_ingot");
        Give(s, "dawn.copper_ore", 2); Give(s, "dawn.wood", 1);
        s.TryFeedDevice("f", "dawn.copper_ore", 2); s.TryFeedDevice("f", "dawn.wood", 1);
        s.Advance(1);
        Give(s, "dawn.stone", 192);
        string before = Json(s);
        Assert.IsFalse(s.TrySetRecipe("f", "dawn.recipe.spirit_ingot").Success);
        Assert.AreEqual(before, Json(s));
        s.Inventory.TryExchange(new Dictionary<string, long> { ["dawn.stone"] = 192 }, Empty);
        Assert.IsTrue(s.TrySetRecipe("f", "dawn.recipe.spirit_ingot").Success);
        Assert.AreEqual(0.0, s.State.Devices["f"].ProgressSeconds);
        Assert.AreEqual(2L, s.Inventory.Count("dawn.copper_ore"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.wood"));
    }

    [TestMethod, TestCategory("CI")]
    public void StoredCollectorRequiresFreshConfirmationAndKeepsExistingMultiTowerClearRule()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "first", 0, 0, "dawn.spring");
        Place(s, "dawn.device.spirit_collector", "second", 5, 0, "dawn.spring");
        s.Advance(2);
        double energy = s.State.EnergyPools["surface"].Stored;
        Assert.IsTrue(energy > 0);
        string before = Json(s);
        var quote = s.QuoteCollectorDismantle("first");
        Assert.IsNotNull(quote);
        Assert.AreEqual(energy, quote.StoredEnergy);
        var refusal = s.TryDismantleDevice("first");
        Assert.AreEqual("dismantle_confirmation_required", refusal.Code);
        Assert.AreEqual(before, Json(s), "Preview, refusal and cancellation must not mutate the world.");
        string originalEquipment = s.State.Devices["first"].EquipmentInstanceId;
        Assert.IsTrue(s.TryDismantleDevice("first", quote).Success);
        Assert.IsTrue(s.State.Devices.ContainsKey("second"));
        Assert.AreEqual(0.0, s.State.EnergyPools["surface"].Stored);
        Assert.IsTrue(s.Inventory.Capture().Slots.Any(item => item?.InstanceId == originalEquipment));
        string after = Json(s);
        Assert.IsFalse(s.TryDismantleDevice("first", quote).Success);
        Assert.AreEqual(after, Json(s), "Repeated confirmation must not return a second item.");
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("energy")]
    [DataRow("inventory")]
    [DataRow("device")]
    public void CollectorConfirmationRejectsChangedContextWithoutMutation(string changed)
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.spring");
        s.Advance(2);
        var quote = s.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(quote);
        if (changed == "energy") s.Advance(.1);
        else if (changed == "inventory") Give(s, "dawn.wood", 1);
        else s.State.Devices["tower"].Durability -= 1;
        string before = Json(s);
        var refused = s.TryDismantleDevice("tower", quote);
        Assert.AreEqual("dismantle_changed", refused.Code);
        Assert.AreEqual(before, Json(s));
        Assert.IsNotNull(s.QuoteCollectorDismantle("tower"), "The player can request a new confirmation.");
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("add")]
    [DataRow("remove")]
    [DataRow("buffer")]
    public void CollectorConfirmationRejectsChangedAttachedLinkWithoutMutation(string change)
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0);
        s.Advance(2);
        // Collector links are injected to exercise defensive handling of loaded
        // state; this does not imply they can be created through gameplay.
        var link = new DawnLinkState { Id = "edge", SourceId = "tower", TargetId = "other", ItemId = "dawn.wood",
            Buffer = new DawnBufferState { ItemId = "dawn.wood", Lots = new() { new DawnMaterialLot { Amount = 1 } } } };
        if (change != "add") s.State.Links.Add(link.Id, link);
        var quote = s.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(quote);
        if (change == "add") s.State.Links.Add(link.Id, link);
        else if (change == "remove") s.State.Links.Remove(link.Id);
        else s.State.Links["edge"].Buffer.Lots[0].Amount++;
        string before = Json(s);
        Assert.AreEqual("dismantle_changed", s.TryDismantleDevice("tower", quote).Code);
        Assert.AreEqual(before, Json(s), "A stale confirmation must not mutate inventory, device, energy or links.");
    }

    [TestMethod, TestCategory("CI")]
    public void CollectorConfirmationRejectsIdenticalReplacementWithSameId()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0);
        s.Advance(2);
        var quote = s.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(quote);
        string deviceJson = JsonSerializer.Serialize(s.State.Devices["tower"]);
        s.State.Devices["tower"] = JsonSerializer.Deserialize<DawnDeviceState>(deviceJson)!;
        Assert.AreEqual(deviceJson, JsonSerializer.Serialize(s.State.Devices["tower"]));
        string before = Json(s);
        Assert.AreEqual("dismantle_changed", s.TryDismantleDevice("tower", quote).Code);
        Assert.AreEqual(before, Json(s));
    }

    [TestMethod, TestCategory("CI")]
    public void CollectorConfirmationCannotCrossSimulationsAndFullInventoryDoesNotClearEnergy()
    {
        var s = Create(1); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.spring");
        s.Advance(2);
        Give(s, "dawn.wood", 64);
        var quote = s.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(quote);
        string before = Json(s);
        Assert.AreEqual("inventory_full", s.TryDismantleDevice("tower", quote).Code);
        Assert.AreEqual(before, Json(s));
        var other = Create(); UnlockForProduction(other);
        Place(other, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.spring");
        other.Advance(2);
        string otherBefore = Json(other);
        Assert.AreEqual("dismantle_changed", other.TryDismantleDevice("tower", quote).Code);
        Assert.AreEqual(otherBefore, Json(other));
    }

    [TestMethod, TestCategory("CI")]
    public void EmptyCollectorStillRequiresConfirmationButOrdinaryDeviceDoesNot()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0);
        Place(s, "dawn.device.furnace", "furnace", 5, 0);
        Assert.AreEqual("dismantle_confirmation_required", s.TryDismantleDevice("tower").Code);
        var quote = s.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(quote);
        Assert.AreEqual(0.0, quote.StoredEnergy);
        Assert.IsTrue(s.TryDismantleDevice("tower", quote).Success);
        Assert.IsNull(s.QuoteCollectorDismantle("furnace"));
        Assert.IsTrue(s.TryDismantleDevice("furnace").Success);
        var charged = Create(); UnlockForProduction(charged);
        Place(charged, "dawn.device.spirit_collector", "tower", 0, 0);
        var emptyQuote = charged.QuoteCollectorDismantle("tower");
        Assert.IsNotNull(emptyQuote);
        charged.Advance(.1);
        string before = Json(charged);
        Assert.AreEqual("dismantle_changed", charged.TryDismantleDevice("tower", emptyQuote).Code);
        Assert.AreEqual(before, Json(charged));
    }

    [TestMethod, TestCategory("CI")]
    public void PackedTuningAndDismantleRetainIdentityAndWear()
    {
        var s = Create();
        Give(s, "dawn.furnace", 1); Give(s, "dawn.stone", 4);
        var packed = s.Inventory.Capture();
        var furnace = packed.Slots.First(x => x?.ItemId == "dawn.furnace")!;
        string identity = furnace.InstanceId!;
        furnace.Metadata!.Durability = 40;
        s.Inventory.Restore(packed);
        Assert.IsTrue(s.TryTunePackedDeviceWithEarth(identity).Success);
        Assert.IsTrue(s.TryPlaceDevice("dawn.device.furnace", "f", 0, 0, "dawn.homestead").Success);
        Assert.AreEqual(50.0, s.State.Devices["f"].Durability);
        Assert.AreEqual(125.0, s.State.Devices["f"].MaxDurability);
        Assert.IsTrue(s.TryDismantleDevice("f").Success);
        var returned = s.Inventory.Capture().Slots.First(x => x?.ItemId == "dawn.furnace")!;
        Assert.AreEqual(identity, returned.InstanceId);
        Assert.AreEqual(50.0, returned.Metadata!.Durability);
        Assert.AreEqual("dawn.tuning.earth", returned.Metadata.TuningId);
        Assert.IsFalse(s.TryTunePackedDeviceWithEarth(identity).Success);
        Assert.IsTrue(s.TryPlaceDevice("dawn.device.furnace", "f2", 0, 0, "dawn.homestead").Success);
        Assert.AreEqual(50.0, s.State.Devices["f2"].Durability);
    }

    [TestMethod, TestCategory("CI")]
    public void DismantlingMachineAndAttachedBufferIsOneInventoryTransaction()
    {
        var s = Line();
        s.Advance(20);
        string before = Json(s);
        var fill = s.Inventory.Capture();
        for (int i = 0; i < fill.Slots.Count; i++) fill.Slots[i] = new() { ItemId = "dawn.stone", Amount = 64 };
        s.Inventory.Restore(fill);
        string full = Json(s);
        Assert.IsFalse(s.TryDismantleDevice("furnace").Success);
        Assert.AreEqual(full, Json(s));
        s.Inventory.TryExchange(new Dictionary<string, long> { ["dawn.stone"] = 24 * 64 }, Empty);
        long ore = Buffered(s, "dawn.copper_ore"), ingot = Buffered(s, "dawn.copper_ingot");
        Assert.IsTrue(s.TryDismantleDevice("furnace").Success);
        Assert.IsFalse(s.State.Links.ContainsKey("ore")); Assert.IsFalse(s.State.Links.ContainsKey("ingot"));
        Assert.AreEqual(ore, Buffered(s, "dawn.copper_ore") + s.Inventory.Count("dawn.copper_ore"));
        Assert.AreEqual(ingot, Buffered(s, "dawn.copper_ingot") + s.Inventory.Count("dawn.copper_ingot"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.furnace"));
    }

    [TestMethod, TestCategory("CI")]
    public void PartialCollectionAndLinkDismantleNeverDiscardOverflow()
    {
        var s = Create(1); UnlockForProduction(s);
        Place(s, "dawn.device.furnace", "f", 0, 0);
        s.TrySetRecipe("f", "dawn.recipe.fuel_ingot");
        s.State.Devices["f"].Output.ItemId = "dawn.copper_ingot";
        s.State.Devices["f"].Output.Lots.Add(new() { Amount = 10 });
        Give(s, "dawn.copper_ingot", 63);
        var result = s.TryTakeOutput("f");
        Assert.IsTrue(result.Success); Assert.AreEqual(1L, result.Amount);
        Assert.AreEqual(9L, s.State.Devices["f"].Output.Amount);
        Assert.AreEqual(64L, s.Inventory.Count("dawn.copper_ingot"));
    }

    [TestMethod, TestCategory("CI")]
    public void ResearchAndQuestRewardsRequireActualEventsAndAreIdempotent()
    {
        var s = Create();
        s.State.TechPoints = 10;
        Give(s, "dawn.copper_ingot", 1);
        Assert.IsFalse(s.TryResearch("dawn.tech.metal").Success, "Possessing ingots must not mean having crafted them.");
        s.RecordGameplayEvent("crafted", "dawn.copper_ingot");
        Assert.IsTrue(s.TryResearch("dawn.tech.metal").Success);
        long points = s.State.TechPoints;
        Assert.IsFalse(s.TryResearch("dawn.tech.metal").Success);
        Assert.AreEqual(points, s.State.TechPoints);
        s.GrantKeyItem("dawn.book");
        s.RecordGameplayEvent("crafted", "dawn.crude_tool");
        s.RecordDiscovery("dawn.homestead", false);
        Assert.IsTrue(s.State.CompletedQuests.Contains("dawn.quest.first_ingot"));
        points = s.State.TechPoints;
        s.RecordDiscovery("dawn.homestead", false);
        Assert.AreEqual(points, s.State.TechPoints);
        var restored = new DawnSimulation(Catalog(), new DawnInventory(Catalog()), s.CaptureState());
        restored.RecordDiscovery("dawn.homestead", false);
        Assert.AreEqual(points, restored.State.TechPoints);
    }

    [TestMethod, TestCategory("CI")]
    public void GatherXpCountsActionsAndNormalRegionsDoNotGrantIslandDiscoveryXp()
    {
        var s = Create();
        s.RecordGather("dawn.wood", 20); Assert.AreEqual(5L, s.State.XP);
        s.RecordGather("dawn.wood", 20); Assert.AreEqual(6L, s.State.XP);
        s.RecordDiscovery("dawn.homestead", false); Assert.AreEqual(6L, s.State.XP);
        s.RecordDiscovery("dawn.ridge", true); Assert.AreEqual(21L, s.State.XP);
        s.RecordDiscovery("dawn.ridge", true); Assert.AreEqual(21L, s.State.XP);
    }

    [TestMethod, TestCategory("CI")]
    public void ChestAndLogisticsPreservePackedEquipmentIdentityTuningAndDamage()
    {
        var s = Create();
        Place(s, "dawn.device.chest", "a", 0, 0);
        Place(s, "dawn.device.chest", "b", 2, 0);
        Give(s, "dawn.furnace", 1); Give(s, "dawn.stone", 4);
        string identity = s.Inventory.Capture().Slots.First(x => x?.ItemId == "dawn.furnace")!.InstanceId!;
        Assert.IsTrue(s.TryTunePackedDeviceWithEarth(identity).Success);
        var before = s.Inventory.Capture();
        before.Slots.First(x => x?.InstanceId == identity)!.Metadata!.Durability = 31.25;
        s.Inventory.Restore(before);
        Assert.IsTrue(s.TryFeedDevice("a", "dawn.furnace", 1).Success);
        Assert.IsTrue(s.TrySetChestFilter("a", "dawn.furnace").Success);
        Assert.IsTrue(s.TrySetChestFilter("b", "dawn.furnace").Success);
        Assert.IsTrue(s.TryCreateLink("transfer", "a", "b", "dawn.furnace").Success);
        s.Advance(0.1);
        var restored = new DawnSimulation(Catalog(), new DawnInventory(Catalog()), s.CaptureState());
        Assert.IsTrue(restored.TrySetChestFilter("b", "dawn.wood").Success);
        Assert.IsTrue(restored.TryTakeChestItem("b", "dawn.furnace").Success, "Direct retrieval must not depend on the logistics output filter.");
        var returned = restored.Inventory.Capture().Slots.First(x => x?.ItemId == "dawn.furnace")!;
        Assert.AreEqual(identity, returned.InstanceId);
        Assert.AreEqual(31.25, returned.Metadata!.Durability);
        Assert.AreEqual(125.0, returned.Metadata.MaxDurability);
        Assert.AreEqual("dawn.tuning.earth", returned.Metadata.TuningId);
    }

    [TestMethod, TestCategory("CI")]
    public void DirectChestRetrievalPartiallyFitsAndRejectsInvalidOrFullTransfersWithoutMutation()
    {
        var s = Create(2);
        Place(s, "dawn.device.chest", "chest", 0, 0);
        Give(s, "dawn.wood", 10);
        Assert.IsTrue(s.TryFeedDevice("chest", "dawn.wood", 10).Success);
        Give(s, "dawn.wood", 63); Give(s, "dawn.stone", 64);
        string before = Json(s);
        Assert.IsFalse(s.TryTakeChestItem("missing", "dawn.wood").Success);
        Assert.IsFalse(s.TryTakeChestItem("chest", "unknown").Success);
        Assert.IsFalse(s.TryTakeChestItem("chest", "dawn.book").Success);
        Assert.IsFalse(s.TryTakeChestItem("chest", "dawn.stone").Success);
        Assert.IsFalse(s.TryTakeChestItem("chest", "dawn.wood", 0).Success);
        Assert.AreEqual(before, Json(s));
        var taken = s.TryTakeChestItem("chest", "dawn.wood");
        Assert.IsTrue(taken.Success); Assert.AreEqual(1L, taken.Amount);
        Assert.AreEqual(64L, s.Inventory.Count("dawn.wood"));
        Assert.AreEqual(9L, s.State.Devices["chest"].ChestStock["dawn.wood"].Amount);
        before = Json(s);
        Assert.AreEqual("inventory_full", s.TryTakeChestItem("chest", "dawn.wood", 1).Code);
        Assert.AreEqual(before, Json(s));
    }

    [TestMethod, TestCategory("CI")]
    public void HandTakingAnActualAutomatedIngotFromAChestRemovesItsProductionProvenance()
    {
        var s = Line();
        Assert.IsTrue(s.TryDismantleLink("ingot").Success);
        Place(s, "dawn.device.chest", "chest", 16, 4);
        Assert.IsTrue(s.TryCreateLink("stored-ingot", "furnace", "chest", "dawn.copper_ingot").Success);
        s.Advance(20);
        var stock = s.State.Devices["chest"].ChestStock["dawn.copper_ingot"];
        Assert.IsTrue(stock.CountWith(DawnMaterialTrace.AutomatedIngot) > 0);
        var taken = s.TryTakeChestItem("chest", "dawn.copper_ingot", 1);
        Assert.IsTrue(taken.Success); Assert.AreEqual(1L, taken.Amount);
        Assert.IsTrue(s.TryFeedDevice("press", "dawn.copper_ingot", 1).Success);
        s.Advance(3);
        Assert.AreEqual(1L, s.EventCount("crafted", "dawn.copper_plate"));
        Assert.AreEqual(0L, s.EventCount("automation", "dawn.copper_plate"));
        string before = Json(s);
        Assert.IsFalse(s.TryTakeChestItem("furnace", "dawn.copper_ore").Success);
        Assert.AreEqual(before, Json(s));
    }

    [TestMethod, TestCategory("CI")]
    public void HighPowerBatteryReceivesFairTurnsAlongsideCheaperMachine()
    {
        var s = Create(); UnlockForProduction(s);
        Place(s, "dawn.device.spirit_collector", "tower", 0, 0, "dawn.cave");
        Place(s, "dawn.device.miner", "miner", 4, 0);
        s.TrySetRecipe("miner", "dawn.recipe.mine_copper");
        Give(s, "dawn.spirit_battery", 1);
        s.SetBatteryCharging(true, "surface", 4, 4);
        s.Advance(30);
        Assert.IsTrue(s.State.BatteryEnergy > 20, "A battery cannot be starved by cheaper machines forever.");
        Assert.IsTrue(s.State.Devices["miner"].TotalBatches > 0);
        Assert.IsTrue(s.State.BatteryEnergy + s.State.Devices["miner"].TotalEnergySpent <= 120 + 1e-7);
    }

    [TestMethod, TestCategory("CI")]
    public void FullOutputUsesNoPowerAndBrokenMachineRequiresPaidRepair()
    {
        var s = Line();
        var press = s.State.Devices["press"];
        press.Output.ItemId = "dawn.copper_plate";
        press.Output.Lots.Add(new() { Amount = 64 });
        s.Advance(20);
        Assert.AreEqual(DawnDeviceStatus.OutputBlocked, press.Status);
        Assert.AreEqual(0.0, press.TotalEnergySpent);
        press.Output.Lots.Clear(); press.Output.ItemId = string.Empty;
        press.Durability = 0;
        s.Advance(5);
        Assert.AreEqual(DawnDeviceStatus.Broken, press.Status);
        Assert.AreEqual(0.0, press.TotalEnergySpent);
        Assert.IsFalse(s.TryRepairDevice("press").Success);
        Give(s, "dawn.copper_ingot", 3);
        Assert.IsTrue(s.TryRepairDevice("press").Success); Assert.AreEqual(50.0, press.Durability);
        Assert.IsTrue(s.TryRepairDevice("press").Success); Assert.AreEqual(100.0, press.Durability);
        Assert.IsFalse(s.TryRepairDevice("press").Success);
        Assert.AreEqual(1L, s.Inventory.Count("dawn.copper_ingot"), "A full machine must not charge maintenance again.");
    }

    [TestMethod, TestCategory("CI")]
    public void BufferedLinkRefundAndChestFilterChangesAreAtomic()
    {
        var s = Create();
        Place(s, "dawn.device.chest", "a", 0, 0); Place(s, "dawn.device.chest", "b", 2, 0);
        s.TrySetChestFilter("a", "dawn.wood");
        Assert.IsTrue(s.TryCreateLink("l", "a", "b", "dawn.wood").Success);
        var buffer = s.State.Links["l"].Buffer;
        buffer.ItemId = "dawn.wood"; buffer.Lots.Add(new() { Amount = 10 });
        Give(s, "dawn.stone", 24 * 64);
        string before = Json(s);
        Assert.IsFalse(s.TrySetChestFilter("a", "dawn.stone").Success);
        Assert.IsFalse(s.TryDismantleLink("l").Success);
        Assert.AreEqual(before, Json(s));
        s.Inventory.TryExchange(new Dictionary<string, long> { ["dawn.stone"] = 64 }, Empty);
        Assert.IsTrue(s.TryDismantleLink("l").Success);
        Assert.AreEqual(10L, s.Inventory.Count("dawn.wood"));
        Assert.IsFalse(s.State.Links.ContainsKey("l"));
        Assert.IsTrue(s.TrySetChestFilter("a", "dawn.stone").Success);
    }

    [TestMethod, TestCategory("CI")]
    public void RepeatedHandCraftingDoesNotFarmMachineBatchExperience()
    {
        var s = Create();
        Give(s, "dawn.wood", 30); Give(s, "dawn.stone", 20);
        for (int i = 0; i < 10; i++) Assert.IsTrue(s.TryCraftHand("dawn.recipe.crude_tool").Success);
        Assert.AreEqual(10L, s.State.XP);
        Assert.AreEqual(0L, s.EventCount("device_completed_batch"));
    }

    [TestMethod, TestCategory("CI")]
    public void InvalidCatalogRatesAreRejectedBeforeSimulationCreation()
    {
        var c = Catalog();
        c.Regions["dawn.spring"] = c.Regions["dawn.spring"] with { ProductionRateMultiplier = double.NaN };
        Assert.ThrowsException<InvalidDataException>(() => new DawnSimulation(c, new DawnInventory(c)));
    }

    [TestMethod, TestCategory("CI")]
    public void ConnectedChainQueriesActualGraphInsteadOfTrustingHistoricalFlags()
    {
        const string chain = "dawn.device.miner>dawn.device.furnace>dawn.device.press";
        var s = Line();
        Assert.IsTrue(s.HasConnectedChain(chain));
        Assert.IsTrue(s.TryDismantleLink("ingot").Success);
        s.RecordGameplayEvent("connected_chain", chain); // A saved/event flag cannot forge a live graph.
        Assert.IsFalse(s.HasConnectedChain(chain));
        Assert.IsFalse(s.ConditionMet(new("connected_chain", chain, 1)));
        Assert.IsFalse(s.TryCreateLink("wrong", "press", "furnace", "dawn.copper_plate").Success);
        Assert.IsTrue(s.TryCreateLink("replacement", "furnace", "press", "dawn.copper_ingot").Success);
        Assert.IsTrue(s.HasConnectedChain(chain));
        Assert.IsFalse(s.HasConnectedChain("dawn.device.miner>dawn.device.unknown"));
    }

    [TestMethod, TestCategory("CI")]
    public void ProperlyFilteredChestCanRelayAChainButAnIncompatibleFilterBreaksIt()
    {
        const string chain = "dawn.device.miner>dawn.device.furnace>dawn.device.press";
        var s = Line();
        s.TryDismantleLink("ingot");
        Place(s, "dawn.device.chest", "relay", 16, 4);
        Assert.IsTrue(s.TrySetChestFilter("relay", "dawn.copper_ingot").Success);
        Assert.IsTrue(s.TryCreateLink("into-relay", "furnace", "relay", "dawn.copper_ingot").Success);
        Assert.IsTrue(s.TryCreateLink("from-relay", "relay", "press", "dawn.copper_ingot").Success);
        Assert.IsTrue(s.HasConnectedChain(chain));
        s.Advance(60);
        Assert.IsTrue(s.EventCount("automation", "dawn.copper_plate") >= 6, "Relaying real lots must preserve their source provenance.");
        // Keep the physical connection but empty its buffer before changing the filter.
        if (s.State.Links["from-relay"].Buffer.Amount > 0) Assert.IsTrue(s.TryTakeLinkBuffer("from-relay").Success);
        Assert.IsTrue(s.TrySetChestFilter("relay", "dawn.stone").Success);
        Assert.IsFalse(s.HasConnectedChain(chain));
    }

    [TestMethod, TestCategory("CI")]
    public void AnIdleConnectedLineCannotTurnHandFedPlatesIntoAutomaticProduction()
    {
        const string chain = "dawn.device.miner>dawn.device.furnace>dawn.device.press";
        var s = Line();
        s.TrySetProductionMode("miner", false, 0);
        s.TrySetProductionMode("furnace", false, 0);
        for (int i = 0; i < 6; i++)
        {
            Give(s, "dawn.copper_ingot", 1);
            Assert.IsTrue(s.TryFeedDevice("press", "dawn.copper_ingot", 1).Success);
            s.Advance(3);
            Assert.IsTrue(s.TryTakeOutput("press").Success);
        }
        Assert.IsTrue(s.HasConnectedChain(chain));
        Assert.AreEqual(6L, s.EventCount("crafted", "dawn.copper_plate"));
        Assert.AreEqual(0L, s.EventCount("automation", "dawn.copper_plate"));
        Assert.IsFalse(Catalog().Quests["dawn.quest.automation"].Conditions.All(s.ConditionMet));
    }

    [TestMethod, TestCategory("CI")]
    public void UnrelatedPairwiseLinksDoNotCountAsOneContinuousProductionChain()
    {
        var s = Line();
        s.TryDismantleLink("ingot");
        Place(s, "dawn.device.furnace", "other-furnace", 16, 0);
        Assert.IsTrue(s.TrySetRecipe("other-furnace", "dawn.recipe.spirit_ingot").Success);
        Assert.IsTrue(s.TryCreateLink("unrelated", "other-furnace", "press", "dawn.copper_ingot").Success);
        Assert.IsFalse(s.HasConnectedChain("dawn.device.miner>dawn.device.furnace>dawn.device.press"));
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("version")]
    [DataRow("demo")]
    [DataRow("negative_xp")]
    [DataRow("energy")]
    [DataRow("port_overflow")]
    [DataRow("endpoint")]
    [DataRow("technology")]
    [DataRow("duplicate_instance")]
    [DataRow("null_inventory")]
    public void InvalidSnapshotIsRejectedWithoutChangingRunningState(string defect)
    {
        var s = Line(); s.Advance(10);
        string before = Json(s);
        var invalid = s.CaptureState();
        switch (defect)
        {
            case "version": invalid.SaveVersion++; break;
            case "demo": invalid.DemoVersion = "future"; break;
            case "negative_xp": invalid.XP = -1; break;
            case "energy": invalid.EnergyPools["surface"].Stored = double.NaN; break;
            case "port_overflow": invalid.Links["ore"].Buffer.ItemId = "dawn.copper_ore"; invalid.Links["ore"].Buffer.Lots = new() { new() { Amount = 65 } }; break;
            case "endpoint": invalid.Links["ore"].TargetId = "missing"; break;
            case "technology": invalid.UnlockedTech.Add("unknown"); break;
            case "duplicate_instance": invalid.Devices["press"].EquipmentInstanceId = invalid.Devices["miner"].EquipmentInstanceId; break;
            case "null_inventory": invalid.Inventory.Slots = null!; break;
        }
        Assert.ThrowsException<InvalidDataException>(() => s.RestoreState(invalid));
        Assert.AreEqual(before, Json(s));
    }
}
