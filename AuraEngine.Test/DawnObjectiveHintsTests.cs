using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnObjectiveHintsTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(
        Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));

    [TestMethod]
    public void FirstCopperGuidanceTracksMaterialsPackedFurnaceAndSelectedRecipe()
    {
        var catalog = Catalog();
        var save = DawnCheckpoints.CreateNormal(catalog);
        var sim = new DawnSimulation(catalog, new DawnInventory(catalog), save.Simulation);
        DawnObjectiveStep Next() => DawnObjectiveHints.Next("dawn.quest.first_ingot", save, sim, catalog);

        Assert.AreEqual(DawnText.Get("Objective_GatherMaterials"), Next().Text);
        Assert.IsTrue(sim.Inventory.TryExchange(new Dictionary<string, long>(),
            new Dictionary<string, long> { ["dawn.wood"] = 4, ["dawn.stone"] = 8 }).Success);
        Assert.AreEqual("C", Next().Shortcut);
        Assert.AreEqual(DawnText.Get("Objective_BuildFurnace"), Next().Text);
        Assert.IsTrue(sim.Inventory.TryExchange(new Dictionary<string, long>(),
            new Dictionary<string, long> { ["dawn.furnace"] = 1 }).Success);
        Assert.AreEqual(DawnText.Get("Objective_PlaceFurnace"), Next().Text);

        save = DawnCheckpoints.Create("dawn.first_ingot", catalog);
        sim = new DawnSimulation(catalog, new DawnInventory(catalog), save.Simulation);
        sim.State.Devices["home.furnace"].RecipeId = null;
        Assert.AreEqual(DawnText.Get("Objective_SelectRecipe"), Next().Text);
        Assert.IsTrue(sim.TrySetRecipe("home.furnace", "dawn.recipe.fuel_ingot").Success);
        Assert.AreEqual(DawnText.Get("Objective_LoadMachine"), Next().Text);
    }

    [TestMethod]
    public void PowerGuidancePrioritizesTheFireTechnologyAndTakingReadyCopper()
    {
        var catalog = Catalog();
        var save = DawnCheckpoints.Create("dawn.first_ingot", catalog);
        var sim = new DawnSimulation(catalog, new DawnInventory(catalog), save.Simulation);
        DawnObjectiveStep Next() => DawnObjectiveHints.Next("dawn.quest.power", save, sim, catalog);
        Assert.AreEqual(DawnText.Get("Objective_LearnFire"), Next().Text);
        Assert.AreEqual("B", Next().Shortcut);

        sim.State.UnlockedTech.Add("dawn.tech.fire");
        var output = sim.State.Devices["home.furnace"].Output;
        output.Add("dawn.copper_ingot", 1, DawnMaterialTrace.None);
        Assert.AreEqual(DawnText.Get("Objective_TakeOutput"), Next().Text);
    }
}
