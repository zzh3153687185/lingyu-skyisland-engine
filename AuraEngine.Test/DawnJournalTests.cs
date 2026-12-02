using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Simulation;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnJournalTests
{
    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(Path.Combine(DawnLaunchProtocolTests.RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));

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
        Assert.AreEqual(Check().Code, sim.TryCraftHand(recipe.Id).Code);
        Assert.AreEqual(4L, inventory.Count("dawn.wood"));
        inventory.TryExchange(new Dictionary<string, long> { ["dawn.wood"] = 1 }, empty);
        Assert.IsTrue(Check().Success, "Consuming the exact quantity frees a slot.");
        Assert.AreEqual(0L, inventory.Count(recipe.Output));
        Assert.IsTrue(sim.TryCraftHand(recipe.Id).Success);
        Assert.AreEqual(1L, inventory.Count(recipe.Output));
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
