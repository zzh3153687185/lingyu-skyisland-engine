using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

internal readonly record struct DawnObjectiveStep(string Text, string? Shortcut = null, string? Detail = null);

/// <summary>Derives the current instruction from the live quest, inventory and machines.</summary>
internal static class DawnObjectiveHints
{
    internal static DawnObjectiveStep Next(string questId, DawnPlaythroughState save, DawnSimulation sim, DawnCatalog catalog)
        => questId switch
        {
            "dawn.quest.awaken" => Step("Book", "E"),
            "dawn.quest.tools" => Tools(sim, catalog),
            "dawn.quest.first_ingot" => BuildOrPlace(sim, catalog, "furnace", "furnace", "BuildFurnace", "PlaceFurnace")
                ?? RunDevice(sim, catalog, "furnace", "fuel_ingot"),
            "dawn.quest.power" => Power(sim, catalog),
            "dawn.quest.automation" => Automation(sim, catalog),
            "dawn.quest.glider" => Flight(sim, catalog),
            "dawn.quest.guardian" => save.EnemyStates.Values.Any(e => e.TypeId == "dawn.enemy.guardian" && e.Defeated)
                ? Step("TakeKey", "E") : Step("FightGuardian"),
            "dawn.quest.talisman" => save.SealOpen ? Step("TakeTalisman", "E")
                : !sim.State.UnlockedTech.Contains("dawn.tech.ancient") ? Step("LearnAncient", "B") : Step("OpenSeal", "E"),
            "dawn.quest.crossing" => Step("Cross", "E"),
            _ => Step("FollowGuide")
        };

    private static DawnObjectiveStep Tools(DawnSimulation sim, DawnCatalog catalog)
    {
        if (sim.EventCount("discovered", "dawn.homestead") == 0) return Step("ReachWorkshop", "M");
        return Craft(sim, catalog, "crude_tool", "CraftTool");
    }

    private static DawnObjectiveStep Power(DawnSimulation sim, DawnCatalog catalog)
    {
        if (!sim.State.UnlockedTech.Contains("dawn.tech.fire")) return Step("LearnFire", "B");
        if (!Devices(sim, "spirit_collector").Any() &&
            Devices(sim, "furnace").Any(d => d.Output.ItemId == "dawn.copper_ingot" && d.Output.Amount > 0) &&
            sim.Inventory.Count("dawn.copper_ingot") < catalog.Recipes["dawn.recipe.collector"].Inputs["dawn.copper_ingot"])
            return Step("TakeOutput", "E");
        return BuildOrPlace(sim, catalog, "collector", "collector", "BuildCollector", "PlaceCollector")
            ?? BuildOrPlace(sim, catalog, "furnace", "furnace", "BuildFurnace", "PlaceFurnace")
            ?? RunDevice(sim, catalog, "furnace", "spirit_ingot");
    }

    private static DawnObjectiveStep Automation(DawnSimulation sim, DawnCatalog catalog)
    {
        if (!sim.State.UnlockedTech.Contains("dawn.tech.metal")) return Step("LearnMetal", "B");
        var press = BuildOrPlace(sim, catalog, "press", "press", "BuildPress", "PlacePress");
        if (press is not null) return press.Value;
        if (sim.EventCount("crafted", "dawn.copper_plate") == 0) return RunDevice(sim, catalog, "press", "copper_plate");
        if (!sim.State.UnlockedTech.Contains("dawn.tech.automation")) return Step("LearnAutomation", "B");
        var miner = BuildOrPlace(sim, catalog, "miner", "miner", "BuildMiner", "PlaceMiner");
        if (miner is not null) return miner.Value;
        if (!sim.HasConnectedChain("dawn.device.miner>dawn.device.furnace>dawn.device.press"))
            return Step("LinkProduction", "L");
        return Step("WatchAutomation", detail: DawnText.Format("ObjectiveAutomationCount", sim.EventCount("automation", "dawn.copper_plate")));
    }

    private static DawnObjectiveStep Flight(DawnSimulation sim, DawnCatalog catalog)
    {
        if (!sim.State.UnlockedTech.Contains("dawn.tech.flight")) return Step("LearnFlight", "B");
        var assembler = BuildOrPlace(sim, catalog, "assembler", "assembler", "BuildAssembler", "PlaceAssembler");
        if (assembler is not null) return assembler.Value;
        if (sim.Inventory.Count("dawn.glider") == 0) return RunDevice(sim, catalog, "assembler", "glider");
        if (sim.Inventory.Count("dawn.spirit_battery") == 0) return RunDevice(sim, catalog, "assembler", "battery");
        return sim.CheckFlightEnergy(requireReturnReserve: true).Success ? Step("TakeOff", "E") : Step("Charge");
    }

    private static IEnumerable<DawnDeviceState> Devices(DawnSimulation sim, string kind)
        => sim.State.Devices.Values.Where(device => device.TypeId == "dawn.device." + kind);

    private static DawnObjectiveStep? BuildOrPlace(DawnSimulation sim, DawnCatalog catalog, string item, string recipe,
        string build, string place)
    {
        string type = item == "collector" ? "spirit_collector" : item;
        if (Devices(sim, type).Any()) return null;
        return sim.Inventory.Count("dawn." + type) > 0 ? Step(place, "I") : Craft(sim, catalog, recipe, build);
    }

    private static DawnObjectiveStep Craft(DawnSimulation sim, DawnCatalog catalog, string recipe, string build)
    {
        foreach (var (item, amount) in catalog.Recipes["dawn.recipe." + recipe].Inputs)
        {
            long missing = amount - sim.Inventory.Count(item);
            if (missing > 0) return Step("GatherMaterials", detail: Material(catalog, item, missing));
        }
        return Step(build, "C");
    }

    private static DawnObjectiveStep RunDevice(DawnSimulation sim, DawnCatalog catalog, string type, string recipeName)
    {
        var recipe = catalog.Recipes["dawn.recipe." + recipeName];
        var devices = Devices(sim, type).ToArray();
        if (devices.Any(device => device.Output.ItemId == recipe.Output && device.Output.Amount > 0))
            return Step("TakeOutput", "E");
        var machine = devices.Where(device => device.RecipeId == recipe.Id)
            .OrderByDescending(device => device.Status == DawnDeviceStatus.Working)
            .ThenByDescending(device => device.ProgressSeconds)
            .FirstOrDefault();
        if (machine is null) return Step("SelectRecipe", "E", recipe.Name);
        if (machine.Durability <= 0) return Step("Repair", "E");
        if (machine.Status == DawnDeviceStatus.OutputBlocked) return Step("TakeOutput", "E");
        if (machine.Status == DawnDeviceStatus.Working) return Step("WaitForOutput");
        foreach (var (item, amount) in recipe.Inputs)
        {
            long need = amount - (machine.Inputs.GetValueOrDefault(item)?.Amount ?? 0);
            if (need <= 0) continue;
            long missing = need - sim.Inventory.Count(item);
            if (missing > 0) return Step("GatherMaterials", detail: Material(catalog, item, missing));
        }
        if (recipe.Inputs.Any(input => (machine.Inputs.GetValueOrDefault(input.Key)?.Amount ?? 0) < input.Value))
            return Step("LoadMachine", "E", recipe.Name);
        if (!machine.Continuous && machine.RemainingBatches <= 0) return Step("StartMachine", "E");
        return machine.Status == DawnDeviceStatus.NoEnergy ? Step("CheckCoverage") : Step("WaitForOutput");
    }

    private static string Material(DawnCatalog catalog, string item, long missing)
        => DawnText.Format("ObjectiveMaterial", catalog.Items[item].Name, missing);

    private static DawnObjectiveStep Step(string key, string? shortcut = null, string? detail = null)
        => new(DawnText.Get("Objective_" + key), shortcut, detail);
}
