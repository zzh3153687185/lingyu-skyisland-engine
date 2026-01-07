using AuraEngine.AssetLoading;
using AuraEngine.Framework.Initialize;
using AuraEngine.Sandbox.Items;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace AuraEngine.Sandbox.Recipes;

public static class TestRecipe
{
    [GameInitializer(1, dependency: typeof(SharedAssets))]
    public static void AddTestRecipe()
    {
        var defaultMode = new DefaultExecuterFactory();
        var charcoal = new CharcoalShardItem();
        var log = new OakLogItem();
        var stick = new WoodStickItem();
        var gravel = new GravelItem();
        var torch = new TorchItem();
        var spear = new SimpleSpearItem();
        var fiber = new FiberItem();
        StaticTable.RegisterRecipe(
            RecipeType.CraftingTable,
            [new(log, 1)],
            [new(stick, 4)],
            defaultMode
        );
        StaticTable.RegisterRecipe(
            RecipeType.CraftingTable,
            [new(stick, 1), new(charcoal, 1)],
            [new(torch, 1)],
            defaultMode
        );
        StaticTable.RegisterRecipe(
            RecipeType.CraftingTable,
            [new(stick, 3), new(gravel, 1), new(fiber, 2)],
            [new(spear, 1)],
            defaultMode
        );
    }
}
