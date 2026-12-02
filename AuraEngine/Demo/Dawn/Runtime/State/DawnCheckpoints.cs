using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Whole-state developer fixtures, sourced from the reviewed checkpoint CSV.</summary>
public static class DawnCheckpoints
{
    public static IReadOnlyList<string> Ids { get; } = new ReadOnlyCollection<string>(new[]
    {
        "dawn.new_game", "dawn.first_ingot", "dawn.automation", "dawn.flight_ready",
        "dawn.guardian", "dawn.talisman", "dawn.crossing", "dawn.ending"
    });

    public static DawnPlaythroughState Create(string checkpointId, DawnCatalog catalog) => Build(checkpointId, catalog, normal: false);
    public static DawnPlaythroughState CreateNormal(DawnCatalog catalog) => Build("dawn.new_game", catalog, normal: true);

    private static DawnPlaythroughState Build(string checkpointId, DawnCatalog catalog, bool normal)
    {
        if (!Ids.Contains(checkpointId)) throw new InvalidDataException("Unknown Dawn checkpoint: " + checkpointId);
        var rows = DawnStateConfiguration.Rows(catalog, "checkpoints.csv").ToDictionary(r => r["id"], StringComparer.Ordinal);
        if (!rows.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(Ids)) throw new InvalidDataException("Checkpoint CSV must contain exactly the eight registered IDs.");
        var row = rows[checkpointId];
        var anchor = DawnMapAnchors.Get(row["spawn_anchor"]);
        if (anchor.RegionId != row["region_id"] || !DawnMapAnchors.IsOnLand(anchor.RegionId, anchor.X, anchor.Y))
            throw new InvalidDataException("Checkpoint spawn anchor does not match a walkable region.");
        var inventory = new DawnInventory(catalog, 24);
        var simulation = new DawnSimulation(catalog, inventory);
        string loadout = row["loadout_profile"];
        var supplies = Loadout(loadout);
        var give = inventory.TryExchange(new Dictionary<string, long>(), supplies);
        if (!give.Success) throw new InvalidDataException("Checkpoint loadout cannot fit: " + give.Message);
        var packed = inventory.Capture();
        int ordinal = 0;
        foreach (var stack in packed.Slots.Where(s => s?.InstanceId is not null))
            stack!.InstanceId = $"fixture:{checkpointId}:packed:{++ordinal}";
        inventory.Restore(packed);
        var state = new DawnPlaythroughState
        {
            SouthQuarry = true, WestTerraces = true,
            RunKind = normal ? "normal" : "developer", IsFixture = !normal, CheckpointId = checkpointId,
            RegionId = row["region_id"], PlayerX = anchor.X, PlayerY = anchor.Y, PlayerHP = 100,
            ResourceNodes = DawnStateConfiguration.ResourceBaseline(catalog, westTerraces: true), EnemyStates = DawnStateConfiguration.EnemyBaseline(catalog),
            BookAcquired = supplies.ContainsKey("dawn.book"),
            SealOpen = DawnStateConfiguration.Boolean(row["seal_open"]),
            RidgeArrived = DawnStateConfiguration.Boolean(row["ridge_arrived"]),
            TalismanConsumed = DawnStateConfiguration.Integer(row["talisman_consumed"]) == 1,
            TalismanClaimed = DawnStateConfiguration.Integer(row["talisman_held"]) == 1 || DawnStateConfiguration.Integer(row["talisman_consumed"]) == 1,
            ChapterComplete = DawnStateConfiguration.Integer(row["talisman_consumed"]) == 1
        };
        foreach (string technology in row["unlocked_technology"].Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!catalog.Technologies.ContainsKey(technology)) throw new InvalidDataException("Unknown checkpoint technology: " + technology);
            simulation.State.UnlockedTech.Add(technology);
        }
        CompleteThrough(simulation.State, catalog, row["completed_quest_through"]);
        simulation.State.XP = DawnStateConfiguration.Integer(row["xp"]);
        simulation.State.TechPoints = DawnStateConfiguration.Integer(row["unspent_tech_points"]);
        simulation.State.BatteryEnergy = DawnStateConfiguration.Number(row["battery_energy"]);
        SeedEvents(simulation.State, loadout, state, DawnStateConfiguration.Integer(row["automated_plates"]));
        foreach (string key in packed.KeyItems.Keys) simulation.State.GrantedUniqueKeys.Add(key);
        if (state.TalismanClaimed) simulation.State.GrantedUniqueKeys.Add("dawn.ancient_talisman");
        string guardian = row["guardian_state"];
        if (guardian == "defeated_looted")
        {
            var enemy = state.EnemyStates["dawn.enemy.guardian"];
            enemy.HP = 0; enemy.Defeated = true; enemy.DropClaimed = true;
            state.GuardianKeyClaimed = true;
            simulation.State.EventCounts["killed:dawn.enemy.guardian"] = 1;
        }
        else if (guardian != "alive") throw new InvalidDataException("Unknown checkpoint guardian state.");
        BuildDevices(simulation.State, catalog, row["world_profile"], checkpointId);
        state.Simulation = simulation.CaptureState();
        // Use the same strict restore and outer validation as actual disk loads.
        simulation.RestoreState(state.Simulation);
        DawnPlaythroughValidator.Validate(state, catalog);
        return state;
    }

    private static Dictionary<string, long> Loadout(string profile)
    {
        var result = new Dictionary<string, long>(StringComparer.Ordinal);
        void Add(string id, long amount) => result.Add("dawn." + id, amount);
        if (profile == "empty") return result;
        if (profile == "starter")
        {
            Add("wood", 18); Add("stone", 14); Add("copper_ore", 8); Add("berry", 4); Add("crude_tool", 1); Add("book", 1);
            return result;
        }
        if (profile == "automation")
        {
            Add("wood", 20); Add("stone", 10); Add("copper_ore", 10); Add("copper_ingot", 4); Add("berry", 4); Add("crude_tool", 1); Add("book", 1);
            return result;
        }
        if (profile is not "flight" and not "expedition" and not "with_key" and not "with_talisman" and not "after_crossing")
            throw new InvalidDataException("Unknown checkpoint loadout profile: " + profile);
        Add("wood", 8); Add("stone", 8); Add("berry", 6);
        foreach (string equipment in new[] { "crude_tool", "copper_blade", "spirit_battery", "glider", "book" }) Add(equipment, 1);
        if (profile is "with_key" or "with_talisman" or "after_crossing") Add("polyhedron_key", 1);
        if (profile == "with_talisman") Add("ancient_talisman", 1);
        return result;
    }

    private static void CompleteThrough(DawnSimulationState state, DawnCatalog catalog, string id)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (!string.IsNullOrEmpty(id))
        {
            if (!visited.Add(id) || !catalog.Quests.TryGetValue(id, out var quest)) throw new InvalidDataException("Invalid checkpoint quest chain.");
            state.CompletedQuests.Add(id);
            id = quest.Prerequisite ?? string.Empty;
        }
    }

    private static void SeedEvents(DawnSimulationState simulation, string loadout, DawnPlaythroughState state, long automatedPlates)
    {
        if (loadout == "empty") return;
        void Event(string kind, string target, long count = 1) => simulation.EventCounts[kind + ":" + target] = count;
        foreach (string item in new[] { "wood", "stone", "copper_ore" }) Event("gathered", "dawn." + item);
        foreach (string item in new[] { "crude_tool", "furnace" }) Event("crafted", "dawn." + item);
        Event("key", "dawn.book"); Event("dialogue", "dawn.lanbo.intro");
        Event("discovered", "dawn.cave"); Event("discovered", "dawn.homestead");
        if (loadout != "starter")
        {
            foreach (string item in new[] { "copper_ingot", "spirit_collector", "press", "copper_plate", "miner" }) Event("crafted", "dawn." + item);
            Event("powered_device_batch", string.Empty); Event("device_completed_batch", string.Empty, 2);
            Event("discovered", "dawn.spring"); Event("discovered", "dawn.orefield");
        }
        if (loadout is not "starter" and not "automation")
        {
            Event("crafted", "dawn.copper_ingot", 40); Event("crafted", "dawn.copper_plate", 20); Event("crafted", "dawn.machine_part", 3);
            foreach (string item in new[] { "assembler", "spirit_battery", "glider", "copper_blade" }) Event("crafted", "dawn." + item);
            Event("gathered", "dawn.spirit_crystal"); Event("created_valid_link", string.Empty, 2);
            Event("device_completed_batch", string.Empty, 65);
        }
        if (automatedPlates > 0) { Event("automation", "dawn.copper_plate", automatedPlates); Event("automation_first", string.Empty); }
        if (state.RidgeArrived) { Event("flight_arrival", "dawn.ridge"); Event("discovered", "dawn.ridge"); }
        if (state.SealOpen) Event("opened", "dawn.cave.seal");
        if (state.TalismanClaimed) { Event("key", "dawn.ancient_talisman"); Event("discovered", "dawn.relic"); }
        if (state.TalismanConsumed)
        {
            Event("consumed", "dawn.ancient_talisman"); Event("arrived", "xuanhuang.arrival");
            Event("discovered", "xuanhuang.arrival"); Event("portal_committed", string.Empty);
        }
        if (loadout is "with_key" or "with_talisman" or "after_crossing") Event("key", "dawn.polyhedron_key");
    }

    private static void BuildDevices(DawnSimulationState state, DawnCatalog catalog, string profile, string checkpoint)
    {
        if (profile is not "baseline" and not "starter_furnace" and not "unlinked_line" and not "linked_full_line")
            throw new InvalidDataException("Unknown checkpoint world profile: " + profile);
        state.EnergyPools.Add("dawn.main", new());
        state.EnergyPools.Add("dawn.ridge", new());
        state.EnergyPools.Add("xuanhuang.arrival", new());
        if (profile == "baseline") return;
        int ordinal = 0;
        void Device(string anchorId, string typeId, string? recipeId)
        {
            var anchor = DawnMapAnchors.Get(anchorId);
            var type = catalog.Devices[typeId];
            var device = new DawnDeviceState
            {
                Id = anchorId, TypeId = typeId, EquipmentInstanceId = $"fixture:{checkpoint}:building:{++ordinal}",
                X = checked((int)anchor.X), Y = checked((int)anchor.Y), AreaId = "dawn.main",
                RegionId = DawnMapAnchors.RegionAt(anchor.X + type.Width / 2.0, anchor.Y + type.Height / 2.0),
                RecipeId = recipeId, Durability = type.Durability, MaxDurability = type.Durability,
                Status = typeId == "dawn.device.spirit_collector" ? DawnDeviceStatus.Collecting : DawnDeviceStatus.MissingInputs
            };
            if (recipeId is not null)
            {
                if (!catalog.Recipes.TryGetValue(recipeId, out var recipe) || recipe.Station != typeId) throw new InvalidDataException("Invalid checkpoint machine recipe.");
                device.Inputs = recipe.Inputs.ToDictionary(p => p.Key, _ => new DawnBufferState(), StringComparer.Ordinal);
            }
            state.Devices.Add(anchorId, device);
        }
        if (profile == "starter_furnace") { Device("home.furnace", "dawn.device.furnace", "dawn.recipe.fuel_ingot"); return; }
        Device("home.collector", "dawn.device.spirit_collector", null);
        Device("home.miner", "dawn.device.miner", "dawn.recipe.mine_copper");
        Device("home.furnace", "dawn.device.furnace", "dawn.recipe.spirit_ingot");
        Device("home.press", "dawn.device.press", "dawn.recipe.copper_plate");
        state.EnergyPools["dawn.main"].Stored = 100;
        state.EnergyPools["dawn.main"].SupplyPerSecond = 12;
        if (profile == "unlinked_line") return;
        Device("home.assembler", "dawn.device.assembler", "dawn.recipe.glider");
        state.Devices["home.assembler"].Continuous = false;
        state.Devices["home.assembler"].RemainingBatches = 0;
        state.Links.Add("home.link.ore", new() { Id = "home.link.ore", SourceId = "home.miner", TargetId = "home.furnace", ItemId = "dawn.copper_ore" });
        state.Links.Add("home.link.ingot", new() { Id = "home.link.ingot", SourceId = "home.furnace", TargetId = "home.press", ItemId = "dawn.copper_ingot" });
    }
}
