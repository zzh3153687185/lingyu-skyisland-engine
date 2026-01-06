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
        var redFlower = new RedFlowerItem();
        var blueFlower = new BlueFlowerItem();
        StaticTable.RegisterRecipe(
            RecipeType.CraftingTable,
            [new(redFlower, 1), new(blueFlower, 1)],
            [new(redFlower, 2)],
            defaultMode
        );
        StaticTable.RegisterRecipe(
            RecipeType.CraftingTable,
            [new(redFlower, 1), new(blueFlower, 1)],
            [new(blueFlower, 2)],
            defaultMode
        );
    }
}
