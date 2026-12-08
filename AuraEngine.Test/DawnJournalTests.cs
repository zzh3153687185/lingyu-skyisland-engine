using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnJournalTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));

    [TestMethod]
    public void OpeningGuideTracksWorkshopThenLiveIngredientsAndSkipsDepletedNodes()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog);
        var sim = new DawnSimulation(catalog, inventory);
        var save = new AuraEngine.Demo.Dawn.Runtime.State.DawnPlaythroughState();
        var origin = AuraEngine.Framework.Vector2f.Zero;
        DawnSession.OpeningGuide Guide() => DawnSession.ResolveOpeningGuide(save, sim, catalog, origin)!;
        Assert.AreEqual("dawn.book", Guide().Icon);
        Assert.IsTrue(DawnSession.ResolveOpeningGuide(save, sim, catalog, new(-18, -12))!.BookInReach);
        save.BookAcquired = true;
        Assert.AreEqual(origin, Guide().Target!.Value);
        sim.RecordDiscovery("dawn.homestead", false);
        save.ResourceNodes.Add("empty", new() { ItemId = "dawn.wood", X = 1, Remaining = 0 });
        save.ResourceNodes.Add("wood", new() { ItemId = "dawn.wood", X = 4, Remaining = 1 });
        Assert.AreEqual(4f, Guide().Target!.Value.X);
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { ["dawn.wood"] = 3 }).Success);
        Assert.AreEqual("dawn.stone", Guide().Icon);
        Assert.IsNull(Guide().Target);
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { ["dawn.stone"] = 2 }).Success);
        Assert.AreEqual("dawn.crude_tool", Guide().Icon);
        Assert.IsTrue(sim.TryCraftHand("dawn.recipe.crude_tool").Success);
        Assert.IsNull(DawnSession.ResolveOpeningGuide(save, sim, catalog, origin));
    }

    [TestMethod]
    public void FirstIngotGuideFollowsTheFurnaceFromRecipeToInventoryToWorld()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog);
        var sim = new DawnSimulation(catalog, inventory);
        var goal = catalog.Quests["dawn.quest.first_ingot"].Conditions.Single();
        Assert.AreEqual("JourneyCraftFirstFurnace", DawnSession.ProductionHintKey(sim, goal));
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), catalog.Recipes["dawn.recipe.furnace"].Inputs).Success);
        Assert.IsTrue(sim.TryCraftHand("dawn.recipe.furnace").Success);
        Assert.AreEqual("JourneyPlaceFirstFurnace", DawnSession.ProductionHintKey(sim, goal));
        sim.State.Devices.Add("placed", new() { TypeId = "dawn.device.furnace" });
        Assert.AreEqual("JourneyUseFirstFurnace", DawnSession.ProductionHintKey(sim, goal));
    }

    [TestMethod]
    public void ProductionHintsFollowTheFirstPlateBeforeAskingForTheMiner()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog);
        var sim = new DawnSimulation(catalog, inventory);
        var power = catalog.Quests["dawn.quest.power"].Conditions.Single();
        var chain = catalog.Quests["dawn.quest.automation"].Conditions.First(c => c.EventKind == "connected_chain");
        Assert.AreEqual("JourneyLearnFire", DawnSession.ProductionHintKey(sim, power));
        sim.State.UnlockedTech.Add("dawn.tech.fire");
        Assert.AreEqual("JourneyCraftTower", DawnSession.ProductionHintKey(sim, power));
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { ["dawn.spirit_collector"] = 1 }).Success);
        Assert.AreEqual("JourneyPlaceTower", DawnSession.ProductionHintKey(sim, power));
        sim.State.Devices.Add("tower", new() { TypeId = "dawn.device.spirit_collector" });
        Assert.AreEqual("JourneyPowerFurnace", DawnSession.ProductionHintKey(sim, power));

        Assert.AreEqual("JourneyLearnMetal", DawnSession.ProductionHintKey(sim, chain));
        sim.State.UnlockedTech.Add("dawn.tech.metal");
        Assert.AreEqual("JourneyCraftPress", DawnSession.ProductionHintKey(sim, chain));
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { ["dawn.press"] = 1 }).Success);
        Assert.AreEqual("JourneyPlacePress", DawnSession.ProductionHintKey(sim, chain));
        sim.State.Devices.Add("press", new() { TypeId = "dawn.device.press" });
        Assert.AreEqual("JourneyFeedPress", DawnSession.ProductionHintKey(sim, chain));
        sim.State.EventCounts["crafted:dawn.copper_plate"] = 1;
        Assert.AreEqual("JourneyLearnAutomation", DawnSession.ProductionHintKey(sim, chain));
        sim.State.UnlockedTech.Add("dawn.tech.automation");
        Assert.AreEqual("JourneyCraftMiner", DawnSession.ProductionHintKey(sim, chain));
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), new Dictionary<string,long> { ["dawn.miner"] = 1 }).Success);
        Assert.AreEqual("JourneyPlaceMiner", DawnSession.ProductionHintKey(sim, chain));
        sim.State.Devices.Add("miner", new() { TypeId = "dawn.device.miner" });
        Assert.IsNull(DawnSession.ProductionHintKey(sim, chain));
    }

    [TestMethod]
    public void LastPartialPageNeverSelectsANonexistentRecipe()
    {
        var cursor = new DawnJournalCursor(6, 1);
        cursor.SetCount(10);
        cursor.Select(5);
        cursor.Move(1);
        Assert.AreEqual(1, cursor.Page);
        Assert.AreEqual(6, cursor.PageStart);
        Assert.AreEqual(10, cursor.PageEnd);
        cursor.Move(99);
        Assert.AreEqual(9, cursor.Index);
        cursor.ChangePage(1);
        Assert.AreEqual(9, cursor.Index);
        cursor.ChangePage(-1);
        Assert.AreEqual(0, cursor.Index);
    }

    [TestMethod]
    public void GridFocusIsClampedWhenTheInventoryShrinksOrIsEmpty()
    {
        var cursor = new DawnJournalCursor(12, 4);
        cursor.SetCount(24);
        cursor.Select(2);
        cursor.Move(cursor.Columns);
        Assert.AreEqual(6, cursor.Index);
        cursor.ChangePage(1);
        cursor.SetCount(3);
        Assert.AreEqual(2, cursor.Index);
        cursor.SetCount(0);
        Assert.AreEqual(0, cursor.Index);
        Assert.AreEqual(0, cursor.PageEnd);
    }

    [TestMethod]
    public void CraftInspectionMatchesOutputSpaceAfterConsumingMaterials()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog, 2);
        var sim = new DawnSimulation(catalog, inventory);
        var recipe = catalog.Recipes["dawn.recipe.crude_tool"];
        DawnActionResult Check() => DawnSession.InspectHandRecipe(catalog, sim, recipe);
        var empty = new Dictionary<string, long>();
        Assert.AreEqual("missing_material", Check().Code);
        inventory.TryExchange(empty, new Dictionary<string, long> { ["dawn.wood"] = 4, ["dawn.stone"] = 3 });
        Assert.AreEqual("inventory_full", Check().Code);
        Assert.AreEqual("JournalBagFull", DawnSession.CraftStatusKey(Check()));
        Assert.AreEqual(Check().Code, sim.TryCraftHand(recipe.Id).Code);
        Assert.AreEqual(4L, inventory.Count("dawn.wood"));
        inventory.TryExchange(new Dictionary<string, long> { ["dawn.wood"] = 1 }, empty);
        Assert.IsTrue(Check().Success, "Consuming the exact quantity frees a slot.");
        Assert.AreEqual(0L, inventory.Count(recipe.Output));
        Assert.IsTrue(sim.TryCraftHand(recipe.Id).Success);
        Assert.AreEqual(1L, inventory.Count(recipe.Output));
    }

    [TestMethod]
    public void CraftListExplainsLockedMissingReadyAndPostCraftStates()
    {
        var catalog = Catalog();
        var inventory = new DawnInventory(catalog);
        var sim = new DawnSimulation(catalog, inventory);
        var tool = catalog.Recipes["dawn.recipe.crude_tool"];
        var locked = catalog.Recipes.Values.First(r => r.Station == "hand" && r.RequiredTechnology is not null);
        string Status(DawnRecipeDefinition recipe) => DawnSession.CraftStatusKey(DawnSession.InspectHandRecipe(catalog, sim, recipe));
        Assert.AreEqual("JournalLocked", Status(locked));
        Assert.AreEqual("JournalNeedStock", Status(tool));
        Assert.IsTrue(inventory.TryExchange(new Dictionary<string,long>(), tool.Inputs).Success);
        Assert.AreEqual("JournalCanCraft", Status(tool));
        Assert.IsTrue(sim.TryCraftHand(tool.Id).Success);
        Assert.AreEqual("JournalNeedStock", Status(tool));
        Assert.AreEqual(1L, inventory.Count(tool.Output));
    }

    [TestMethod]
    public void AllVisibleResearchConditionsAndCatalogDescriptionsHaveDisplayText()
    {
        var catalog = Catalog();
        Assert.IsFalse(string.IsNullOrWhiteSpace(catalog.Items["dawn.spirit_battery"].Effect));
        Assert.IsFalse(string.IsNullOrWhiteSpace(catalog.Items["dawn.stone"].Source));
        foreach (var tech in catalog.Technologies.Values)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(tech.Effect), tech.Id);
            foreach (var condition in tech.Visibility)
            {
                string key = condition.EventKind == "key" ? "JournalPossess" : "JournalEvent_" + condition.EventKind;
                Assert.AreNotEqual(key, DawnText.Get(key), condition.EventKind);
            }
        }
    }
}
