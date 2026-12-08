using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

public static class DawnPlaythroughValidator
{
    public static void Validate(DawnPlaythroughState state, DawnCatalog catalog)
    {
        Check(state is not null && state.SaveVersion == 1 && state.DemoVersion == DawnCatalog.Version, "Unsupported playthrough version. Preserve the original save.");
        Check(state.RunKind is "normal" or "developer", "Unknown run kind.");
        Check(state.SelectedSlot>=0&&state.SelectedSlot<8,"Invalid quick-slot selection.");
        Check(state.IsFixture == (state.RunKind == "developer") && DawnCheckpoints.Ids.Contains(state.CheckpointId), "Invalid fixture/checkpoint identity.");
        Check(state.RunKind != "normal" || state.CheckpointId == "dawn.new_game", "A normal run cannot originate from a developer fixture.");
        Check(Guid.TryParseExact(state.SessionId, "N", out _) && Guid.TryParseExact(state.SaveId, "N", out _), "Invalid session/save identity.");
        Check(state.Simulation is not null && state.ResourceNodes is not null && state.EnemyStates is not null, "Missing complete world state.");
        Check(!state.WestTerraces || state.SouthQuarry, "Western terraces require the connected south quarry.");
        Check(state.RegionId is not null && catalog.Regions.ContainsKey(state.RegionId) && DawnMapAnchors.IsOnLand(state.RegionId, state.PlayerX, state.PlayerY,state.SouthQuarry,state.WestTerraces), "Player position is outside the registered playable island.");
        Check(Finite(state.PlayerHP) && state.PlayerHP >= 0 && state.PlayerHP <= 100 && Finite(state.GameSeconds) && state.GameSeconds >= 0 && Finite(state.FacingX) && Finite(state.FacingY) && Finite(state.InvulnerabilitySeconds) && state.InvulnerabilitySeconds >= 0, "Invalid player/time state.");
        var inventory = new DawnInventory(catalog);
        _ = new DawnSimulation(catalog, inventory, state.Simulation);
        long available = state.Simulation.XP / 25 + state.Simulation.CompletedQuests.Sum(q => (long)catalog.Quests[q].RewardTechPoints)
            - state.Simulation.UnlockedTech.Sum(t => (long)catalog.Technologies[t].Cost);
        Check(available == state.Simulation.TechPoints, "Tech-point balance does not match experience, completed rewards and learned technology.");
        Check((inventory.Count("dawn.book") == 1) == state.BookAcquired, "Book ownership and story flag disagree.");
        Check((inventory.Count("dawn.polyhedron_key") == 1) == state.GuardianKeyClaimed, "Guardian key ownership and claim flag disagree.");
        Check(!state.BookAcquired || state.Simulation.GrantedUniqueKeys.Contains("dawn.book"), "Book claim history is missing.");
        Check(!state.GuardianKeyClaimed || state.Simulation.GrantedUniqueKeys.Contains("dawn.polyhedron_key"), "Guardian key claim history is missing.");
        Check(!state.TalismanConsumed || state.TalismanClaimed && state.ChapterComplete, "Consumed talisman requires a committed chapter crossing.");
        Check(inventory.Count("dawn.ancient_talisman") == (state.TalismanClaimed && !state.TalismanConsumed ? 1 : 0), "Talisman ownership and consumption disagree.");
        Check(!state.TalismanClaimed || state.SealOpen, "The talisman cannot be claimed through a closed seal.");
        Check(!state.TalismanClaimed || state.Simulation.GrantedUniqueKeys.Contains("dawn.ancient_talisman"), "Talisman claim history is missing.");
        Check(state.Simulation.EventCounts.GetValueOrDefault("consumed:dawn.ancient_talisman") == (state.TalismanConsumed ? 1 : 0), "Talisman consumption event and committed state disagree.");
        Check(!state.SealOpen || state.GuardianKeyClaimed, "The seal requires the guardian key.");
        Check(!state.ChapterComplete || state.TalismanConsumed && state.RidgeArrived, "Chapter completion lacks the real travel prerequisites.");
        Check(state.RegionId != "dawn.cave.seal" || state.SealOpen, "Player cannot load inside a closed sealed room.");
        Check(state.RegionId != "dawn.ridge" || state.RidgeArrived, "Player cannot load on an unvisited flight destination.");
        Check(state.RegionId != "xuanhuang.arrival" || state.ChapterComplete, "Xuanhuang requires a committed chapter crossing.");
        Check(!state.RidgeArrived || state.Simulation.EventCounts.GetValueOrDefault("flight_arrival:dawn.ridge") > 0, "Ridge arrival is missing its gameplay event.");
        var resources = DawnStateConfiguration.ResourceBaseline(catalog,state.WestTerraces);
        Check(resources.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(state.ResourceNodes.Keys), "Resource snapshot must include every versioned node exactly once.");
        foreach (var pair in state.ResourceNodes)
        {
            var node = pair.Value;
            var baseline = resources[pair.Key];
            Check(node is not null && node.Id == pair.Key && node.ItemId == baseline.ItemId && node.RegionId == baseline.RegionId && node.X == baseline.X && node.Y == baseline.Y && node.MaxAmount == baseline.MaxAmount && node.YieldPerGather == baseline.YieldPerGather && node.RespawnDelaySeconds == baseline.RespawnDelaySeconds, "Resource node identity/configuration has changed.");
            Check(catalog.Items.ContainsKey(node.ItemId) && DawnMapAnchors.IsOnLand(node.RegionId, node.X, node.Y,state.SouthQuarry,state.WestTerraces) && node.MaxAmount > 0 && node.Remaining >= 0 && node.Remaining <= node.MaxAmount && node.YieldPerGather > 0 && Finite(node.RespawnDelaySeconds) && node.RespawnDelaySeconds >= 0 && Finite(node.RespawnSeconds) && node.RespawnSeconds >= 0 && node.RespawnSeconds <= node.RespawnDelaySeconds, "Invalid resource amount/respawn state.");
            Check(node.RespawnDelaySeconds > 0 || node.RespawnSeconds == 0, "Finite deposits cannot silently regenerate.");
        }
        var enemies = DawnStateConfiguration.EnemyBaseline(catalog);
        var maxHP = DawnStateConfiguration.EnemyMaxHP(catalog);
        Check(enemies.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(state.EnemyStates.Keys), "Enemy snapshot must contain every versioned enemy.");
        foreach (var pair in state.EnemyStates)
        {
            var enemy = pair.Value;
            var baseline = enemies[pair.Key];
            Check(enemy is not null && enemy.Id == pair.Key && enemy.TypeId == baseline.TypeId && enemy.RegionId == baseline.RegionId && enemy.SpawnX == baseline.SpawnX && enemy.SpawnY == baseline.SpawnY, "Enemy spawn identity/configuration has changed.");
            Check(DawnMapAnchors.IsOnLand(enemy.RegionId, enemy.X, enemy.Y,state.SouthQuarry,state.WestTerraces) && Finite(enemy.HP) && enemy.HP >= 0 && enemy.HP <= maxHP[enemy.TypeId] && enemy.Defeated == (enemy.HP == 0) && Finite(enemy.RespawnSeconds) && enemy.RespawnSeconds >= 0, "Invalid enemy health/location/respawn state.");
            Check(!enemy.DropClaimed || enemy.Defeated, "A live enemy cannot have a claimed death drop.");
            if (enemy.TypeId == "dawn.enemy.guardian") Check(enemy.RespawnSeconds == 0 && enemy.DropClaimed == state.GuardianKeyClaimed && (!state.GuardianKeyClaimed || enemy.Defeated), "Guardian state would duplicate or regenerate the unique key.");
        }
        if (state.Grave is { } grave)
        {
            Check(grave.RegionId is not null && catalog.Regions.ContainsKey(grave.RegionId) && DawnMapAnchors.IsOnLand(grave.RegionId, grave.X, grave.Y,state.SouthQuarry,state.WestTerraces) && grave.Items is not null, "Invalid grave location.");
            foreach (var item in grave.Items)
                Check(catalog.Items.TryGetValue(item.Key, out var definition) && definition.Category == "material" && !definition.Critical && item.Value > 0, "A grave may only contain positive material amounts.");
        }
    }

    private static bool Finite(double value) => double.IsFinite(value);
    private static void Check([DoesNotReturnIf(false)] bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
}
