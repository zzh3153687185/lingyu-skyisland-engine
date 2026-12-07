using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private bool ShowJourneyPower => _flying || _sim.State.BatteryEnergy > 0 ||
        _sim.State.Devices.Count > 0 || _sim.State.UnlockedTech.Contains("dawn.tech.fire") ||
        _sim.Inventory.Count("dawn.spirit_battery") > 0;

    private rect JourneyStatusBounds() => DawnHudLayout.StatusBounds(ShowJourneyPower);

    private void DrawJourneyHud(rect status, rect objective, OpeningGuide? opening)
    {
        float x = status.X + 14, y = status.Y + 12;
        _canvas.Skin("panel_soft", status.X, status.Y, status.Width, status.Height, .10f);
        _canvas.Box(status.X, status.Y + 9, 3, status.Height - 18, DawnCanvas.Jade, .08f);
        _canvas.Picture("Demo/Dawn/Art/UI/icon_pin.png", x, y, 24, 24);
        _canvas.Text(DawnText.Get(State.DawnMapAnchors.PlaceLabel(Position.X, Position.Y, _save.WestTerraces)), x + 31, y, 1.35f);
        string health = DawnText.Format("Health", Math.Ceiling(_save.PlayerHP));
        _canvas.Text(health, status.Right - 14 - UiTextWidth(health), y + 4, color: DawnCanvas.Ink);
        DrawMeter(x, y + 32, status.Width - 28, 4, _save.PlayerHP / 100d, new col(226, 152, 124));

        if (ShowJourneyPower)
        {
            var pool = _sim.State.EnergyPools.GetValueOrDefault(DawnMap.Area(Position.X));
            string energy = DawnText.Format("Energy", pool?.Stored ?? 0, pool?.SupplyPerSecond ?? 0,
                pool?.DemandPerSecond ?? 0);
            _canvas.Text(FitUiText(energy, status.Width - 28), x, y + 48, color: DawnCanvas.Muted);
            _canvas.Text(DawnText.Format("Battery", _sim.State.BatteryEnergy), x, y + 73, color: DawnCanvas.Jade);
            DrawMeter(x, y + 97, status.Width - 28, 4, _sim.State.BatteryEnergy / DawnSimulation.BatteryCapacity, DawnCanvas.Jade);
        }

        var quest = _catalog.Quests.Values.FirstOrDefault(q => !_sim.State.CompletedQuests.Contains(q.Id) &&
            (q.Prerequisite is null || _sim.State.CompletedQuests.Contains(q.Prerequisite)));
        float left = objective.X + 16;
        float inner = objective.Width - 32;
        _canvas.Skin("panel", objective.X, objective.Y, objective.Width, objective.Height, .10f);
        _canvas.Picture("Demo/Dawn/Art/UI/icon_quest.png", left, objective.Y + 10, 23, 23);
        _canvas.Text(FitUiText(quest?.Name ?? DawnText.Get("ChapterComplete"), inner - 94, 1.35f),
            left + 32, objective.Y + 10, 1.35f, DawnCanvas.Amber);
        string step = $"{_sim.State.CompletedQuests.Count} / {_catalog.Quests.Count}";
        _canvas.Text(step, objective.Right - 16 - UiTextWidth(step), objective.Y + 14, color: DawnCanvas.Muted);
        _canvas.Box(left, objective.Y + 42, inner, 1, new col(77, 91, 78), .075f);
        if (quest is null) return;
        if (opening is { } guide)
        {
            UiTextBlock(guide.Instruction, left, objective.Y + 54, inner, 1.08f, DawnCanvas.Ink, 2);
            _canvas.ItemIcon(guide.Icon, left, objective.Bottom - 39, 29, 29);
            _canvas.Text(FitUiText(guide.Detail, inner - 38), left + 37, objective.Bottom - 31, 1, DawnCanvas.Jade);
            return;
        }

        // The active instruction and its counter follow the same condition as the simulation.
        var next = quest.Conditions.FirstOrDefault(condition => !_sim.ConditionMet(condition));
        string key = ProductionHintKey(_sim, next) ?? "JourneyStep_" + next?.EventKind + "_" + next?.Target;
        string action = DawnText.Get(key);
        if (next is null || action == key)
            action = DawnText.Get("Hint_" + quest.Id.Split('.')[^1]);
        UiTextBlock(action, left, objective.Y + 54, inner, 1.05f, DawnCanvas.Ink, 3);
        if (next is null) return;
        int done = quest.Conditions.Count(_sim.ConditionMet);
        string detail = next.Count > 1
            ? DawnText.Format("JourneyAmount", Math.Min(next.Count, _sim.EventCount(next.EventKind, next.Target)), next.Count)
            : DawnText.Format("JourneySteps", done, quest.Conditions.Count);
        _canvas.Text(detail, left, objective.Bottom - 25, color: DawnCanvas.Muted);
    }

    internal static string? ProductionHintKey(DawnSimulation sim, DawnCondition? condition)
    {
        var tech = sim.State.UnlockedTech;
        var machines = sim.State.Devices.Values;
        if (condition is { EventKind: "crafted", Target: "dawn.copper_ingot" })
        {
            if (machines.Any(d => d.TypeId == "dawn.device.furnace")) return "JourneyUseFirstFurnace";
            return sim.Inventory.Count("dawn.furnace") > 0 ? "JourneyPlaceFirstFurnace" : "JourneyCraftFirstFurnace";
        }
        if (condition?.EventKind == "powered_device_batch")
        {
            if (!tech.Contains("dawn.tech.fire")) return "JourneyLearnFire";
            if (!machines.Any(d => d.TypeId == "dawn.device.spirit_collector"))
                return sim.Inventory.Count("dawn.spirit_collector") > 0 ? "JourneyPlaceTower" : "JourneyCraftTower";
            return "JourneyPowerFurnace";
        }
        if (condition?.EventKind != "connected_chain" ||
            condition.Target != "dawn.device.miner>dawn.device.furnace>dawn.device.press") return null;

        if (!tech.Contains("dawn.tech.automation"))
        {
            if (!tech.Contains("dawn.tech.metal")) return "JourneyLearnMetal";
            if (sim.EventCount("crafted", "dawn.copper_plate") > 0) return "JourneyLearnAutomation";
            if (machines.Any(d => d.TypeId == "dawn.device.press")) return "JourneyFeedPress";
            return sim.Inventory.Count("dawn.press") > 0 ? "JourneyPlacePress" : "JourneyCraftPress";
        }
        if (!machines.Any(d => d.TypeId == "dawn.device.miner"))
            return sim.Inventory.Count("dawn.miner") > 0 ? "JourneyPlaceMiner" : "JourneyCraftMiner";
        return null;
    }

    private void DrawMeter(float x, float y, float width, float height, double fraction, col fill)
    {
        _canvas.Box(x, y, width, height, new col(54, 73, 70), .075f);
        float value = (float)Math.Clamp(fraction, 0, 1) * width;
        if (value > 0) _canvas.Box(x, y, value, height, fill, .07f);
    }
}
