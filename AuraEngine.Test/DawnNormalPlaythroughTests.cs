using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

/// <summary>
/// A headless playthrough of real domain commands from an empty normal save.
/// It does not certify movement, UI, combat or rendered experience.
/// </summary>
[TestClass]
public sealed class DawnNormalPlaythroughTests
{
    private static DawnCatalog Catalog()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string path = Path.Combine(directory.FullName, "AuraEngine.Test", "Fixtures", "Dawn");
            if (File.Exists(Path.Combine(path, "checkpoints.csv"))) return DawnCatalog.LoadCsvDirectory(path);
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Dawn fixtures not found.");
    }

    private sealed class Journey
    {
        public DawnCatalog Catalog { get; } = DawnNormalPlaythroughTests.Catalog();
        public DawnPlaythroughState Save { get; }
        public DawnSimulation Sim { get; }
        public Dictionary<string, long> Gathered { get; } = new(StringComparer.Ordinal);

        public Journey()
        {
            this.Save = DawnCheckpoints.CreateNormal(this.Catalog);
            this.Sim = new(this.Catalog, new DawnInventory(this.Catalog), this.Save.Simulation);
        }

        public void GatherUntil(string item, long needed)
        {
            while (this.Sim.Inventory.Count(item) < needed)
            {
                var node = this.Save.ResourceNodes.Values.FirstOrDefault(n => n.ItemId == item && n.Remaining > 0);
                Assert.IsNotNull(node, "The reviewed mature resource layout cannot supply " + item);
                long amount = Math.Min(node.YieldPerGather, node.Remaining);
                var result = this.Sim.Inventory.TryExchange(new Dictionary<string, long>(), new Dictionary<string, long> { [item] = amount });
                Assert.IsTrue(result.Success, result.Message);
                node.Remaining -= amount;
                this.Gathered[item] = this.Gathered.GetValueOrDefault(item) + amount;
                this.Sim.RecordGather(item, amount);
            }
        }

        public void Ensure(string item, long amount)
        {
            if (item == "dawn.copper_ingot") this.Ingots(amount);
            else if (item == "dawn.copper_plate") this.Plates(amount);
            else if (item == "dawn.machine_part") Assert.IsTrue(this.Sim.Inventory.Count(item) >= amount, "Parts must actually be assembled first.");
            else this.GatherUntil(item, amount);
        }

        public void CraftHand(string recipeId)
        {
            var recipe = this.Catalog.Recipes[recipeId];
            foreach (var input in recipe.Inputs) this.Ensure(input.Key, input.Value);
            var result = this.Sim.TryCraftHand(recipeId);
            Assert.IsTrue(result.Success, recipeId + ": " + result.Message);
        }

        public void Place(string typeId, string id, string anchorId)
        {
            var anchor = DawnMapAnchors.Get(anchorId);
            var result = this.Sim.TryPlaceDevice(typeId, id, (int)anchor.X, (int)anchor.Y, anchor.RegionId, "dawn.main", onCopperDeposit: typeId == "dawn.device.miner");
            Assert.IsTrue(result.Success, id + ": " + result.Message);
        }

        public void Wait(Func<bool> condition, string description, Action? eachStep = null, double timeoutSeconds = 180)
        {
            double deadline = this.Sim.State.ElapsedSeconds + timeoutSeconds;
            while (!condition() && this.Sim.State.ElapsedSeconds < deadline)
            {
                this.Sim.Advance(0.1);
                eachStep?.Invoke();
            }
            Assert.IsTrue(condition(), "Progress stalled: " + description);
        }

        private void Collect(string device)
        {
            if (this.Sim.State.Devices[device].Output.Amount <= 0) return;
            var result = this.Sim.TryTakeOutput(device);
            Assert.IsTrue(result.Success, result.Message);
        }

        private void DetachIngotRoute()
        {
            if (this.Sim.State.Links.ContainsKey("ingot")) Assert.IsTrue(this.Sim.TryDismantleLink("ingot").Success);
        }

        public void Ingots(long amount)
        {
            if (this.Sim.Inventory.Count("dawn.copper_ingot") >= amount) return;
            this.DetachIngotRoute();
            if (this.Sim.State.Links.ContainsKey("ore"))
            {
                this.Wait(() => this.Sim.Inventory.Count("dawn.copper_ingot") >= amount, "automatic smelting for reserved ingots", () => this.Collect("furnace"));
                return;
            }
            while (this.Sim.Inventory.Count("dawn.copper_ingot") < amount)
            {
                this.Collect("furnace");
                if (this.Sim.Inventory.Count("dawn.copper_ingot") >= amount) break;
                var furnace = this.Sim.State.Devices["furnace"];
                var recipe = this.Catalog.Recipes[furnace.RecipeId!];
                foreach (var input in recipe.Inputs)
                {
                    long missing = input.Value - furnace.Inputs[input.Key].Amount;
                    if (missing <= 0) continue;
                    this.GatherUntil(input.Key, missing);
                    Assert.IsTrue(this.Sim.TryFeedDevice("furnace", input.Key, missing).Success);
                }
                this.Wait(() => furnace.Output.Amount > 0, "bootstrap furnace batch", timeoutSeconds: 10);
                this.Collect("furnace");
            }
        }

        public void Plates(long amount)
        {
            if (this.Sim.Inventory.Count("dawn.copper_plate") >= amount) return;
            Assert.IsTrue(this.Sim.State.Links.ContainsKey("ore"), "This path uses the real mined production line.");
            if (!this.Sim.State.Links.ContainsKey("ingot")) Assert.IsTrue(this.Sim.TryCreateLink("ingot", "furnace", "press", "dawn.copper_ingot").Success);
            this.Wait(() => this.Sim.Inventory.Count("dawn.copper_plate") >= amount, "automatic plate supply", () => this.Collect("press"));
        }

        public void Assemble(string recipeId)
        {
            var recipe = this.Catalog.Recipes[recipeId];
            foreach (var input in recipe.Inputs) this.Ensure(input.Key, input.Value);
            Assert.IsTrue(this.Sim.TrySetRecipe("assembler", recipeId).Success);
            Assert.IsTrue(this.Sim.TrySetProductionMode("assembler", false, 1).Success);
            foreach (var input in recipe.Inputs) Assert.IsTrue(this.Sim.TryFeedDevice("assembler", input.Key, input.Value).Success);
            this.Wait(() => this.Sim.State.Devices["assembler"].Output.Amount > 0, recipeId, timeoutSeconds: 30);
            this.Collect("assembler");
        }

        public void ValidateSave()
        {
            this.Save.Simulation = this.Sim.CaptureState();
            this.Save.GameSeconds = this.Sim.State.ElapsedSeconds;
            DawnPlaythroughValidator.Validate(this.Save, this.Catalog);
        }
    }

    [TestMethod, TestCategory("CI")]
    public void AllTenHeadlessConfigurationTablesMatchPackagedCandidateTables()
    {
        var catalog = Catalog();
        string root = Path.GetFullPath(Path.Combine(catalog.SourceDirectory!, "..", "..", ".."));
        string packaged = Path.Combine(root, "AuraEngine", "Content", "Demo", "Dawn", "Config");
        foreach (string table in new[] { "items", "recipes", "devices", "regions", "technology", "quests", "enemies", "checkpoints", "resource_nodes", "tuning" })
        {
            string fixture = File.ReadAllText(Path.Combine(catalog.SourceDirectory!, table + ".csv")).Replace("\r\n", "\n");
            string runtime = File.ReadAllText(Path.Combine(packaged, table + ".csv")).Replace("\r\n", "\n");
            Assert.AreEqual(runtime, fixture, "Runtime/headless candidate configuration diverged: " + table);
        }
    }

    [TestMethod, TestCategory("CI")]
    public void EmptyNormalRunCanReachRealAutomatedProductionResearchAndChargedFlightEquipment()
    {
        var journey = new Journey();
        var s = journey.Sim;
        Assert.AreEqual(0L, s.State.XP); Assert.AreEqual(0, s.State.Devices.Count);
        Assert.IsTrue(s.GrantKeyItem("dawn.book").Success); journey.Save.BookAcquired = true;
        journey.CraftHand("dawn.recipe.crude_tool");
        s.RecordDiscovery("dawn.homestead", false);
        journey.CraftHand("dawn.recipe.furnace");
        journey.Place("dawn.device.furnace", "furnace", "home.furnace");
        Assert.IsTrue(s.TrySetRecipe("furnace", "dawn.recipe.fuel_ingot").Success);
        journey.Ingots(1);
        Assert.IsTrue(s.State.CompletedQuests.Contains("dawn.quest.first_ingot"));
        Assert.IsTrue(s.TryResearch("dawn.tech.metal").Success, "Normal startup must afford metal without injected points.");
        Assert.IsTrue(s.TryResearch("dawn.tech.fire").Success, "Normal startup must afford fire without injected points.");
        journey.CraftHand("dawn.recipe.collector");
        journey.Place("dawn.device.spirit_collector", "tower", "home.collector");
        Assert.IsTrue(s.TrySetRecipe("furnace", "dawn.recipe.spirit_ingot").Success);
        journey.CraftHand("dawn.recipe.press");
        journey.Place("dawn.device.press", "press", "home.press");
        Assert.IsTrue(s.TrySetRecipe("press", "dawn.recipe.copper_plate").Success);
        journey.Ingots(1);
        Assert.IsTrue(s.TryFeedDevice("press", "dawn.copper_ingot", 1).Success);
        journey.Wait(() => s.State.Devices["press"].Output.Amount > 0, "first manually supplied copper plate");
        Assert.IsTrue(s.TryTakeOutput("press").Success);
        Assert.IsTrue(s.State.CompletedQuests.Contains("dawn.quest.power"));
        Assert.IsTrue(s.TryResearch("dawn.tech.automation").Success);
        journey.CraftHand("dawn.recipe.miner");
        journey.Place("dawn.device.miner", "miner", "home.miner");
        Assert.IsTrue(s.TrySetRecipe("miner", "dawn.recipe.mine_copper").Success);
        Assert.IsTrue(s.TryCreateLink("ore", "miner", "furnace", "dawn.copper_ore").Success);
        Assert.IsTrue(s.TryCreateLink("ingot", "furnace", "press", "dawn.copper_ingot").Success);
        const string chain = "dawn.device.miner>dawn.device.furnace>dawn.device.press";
        Assert.IsTrue(s.HasConnectedChain(chain));
        Assert.AreEqual(0L, s.EventCount("automation", "dawn.copper_plate"), "Empty links and the manual bootstrap plate are not automation.");
        journey.Wait(() => s.EventCount("automation", "dawn.copper_plate") >= 6, "six actual mined/smelted/pressed plates");
        Assert.IsTrue(s.State.CompletedQuests.Contains("dawn.quest.automation"));
        Assert.AreEqual(1L, s.EventCount("connected_chain", chain));
        Assert.IsTrue(s.TryResearch("dawn.tech.flight").Success);
        Assert.IsTrue(s.TryTakeOutput("press").Success);
        journey.ValidateSave();

        journey.CraftHand("dawn.recipe.assembler");
        journey.Place("dawn.device.assembler", "assembler", "home.assembler");
        for (int i = 0; i < 3; i++) journey.Assemble("dawn.recipe.machine_part");
        journey.Assemble("dawn.recipe.battery");
        journey.Assemble("dawn.recipe.glider");
        journey.CraftHand("dawn.recipe.copper_blade");
        journey.GatherUntil("dawn.berry", 4);
        s.SetBatteryCharging(true, "dawn.main", 10, -3);
        journey.Wait(() => s.State.BatteryEnergy >= DawnSimulation.BatteryCapacity - 1e-7, "charging the actual wearable storage device", timeoutSeconds: 60);
        Assert.AreEqual(1L, s.Inventory.Count("dawn.glider"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.spirit_battery"));
        Assert.AreEqual(1L, s.Inventory.Count("dawn.copper_blade"));
        Assert.IsFalse(s.TryResearch("dawn.tech.ancient").Success, "A prepared wing cannot fake landing and the guardian key.");
        Assert.IsTrue(s.TryReserveFlightEnergy(requireReturnReserve: true).Success);
        Assert.AreEqual(90.0, s.State.BatteryEnergy, 1e-7);
        Assert.IsFalse(journey.Save.RidgeArrived);
        Assert.IsFalse(s.State.CompletedQuests.Contains("dawn.quest.glider"), "Flight preparation must not fake the required arrival.");
        Assert.IsTrue(s.EventCount("crafted", "dawn.copper_ingot") >= 40);
        Assert.IsTrue(journey.Gathered.GetValueOrDefault("dawn.wood") <= 100);
        Assert.IsTrue(journey.Gathered.GetValueOrDefault("dawn.stone") <= 100);
        Assert.IsTrue(journey.Gathered.GetValueOrDefault("dawn.copper_ore") <= 100);
        Assert.AreEqual(2L, journey.Gathered["dawn.spirit_crystal"]);
        journey.ValidateSave();
        TestContext.WriteLine($"Normal flight preparation: XP={s.State.XP}, unspent={s.State.TechPoints}, simulationSeconds={s.State.ElapsedSeconds:F1}, woodGathered={journey.Gathered.GetValueOrDefault("dawn.wood")}, stoneGathered={journey.Gathered.GetValueOrDefault("dawn.stone")}, handOreGathered={journey.Gathered.GetValueOrDefault("dawn.copper_ore")}, actualIngots={s.EventCount("crafted", "dawn.copper_ingot")}, actualPlates={s.EventCount("crafted", "dawn.copper_plate")}.");
    }

    public TestContext TestContext { get; set; } = null!;
}
