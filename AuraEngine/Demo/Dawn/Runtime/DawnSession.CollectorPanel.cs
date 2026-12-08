using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private string? _collectorFocus;
    private bool _showCollectorRadius;
    private const string CollectorArt = "Demo/Dawn/Art/CollectorUI/dawn03_ui_";

    private string CollectorMachineName(DawnDeviceState device) =>
        $"{_catalog.Devices[device.TypeId].Name}·{DeviceOrdinal(device, _sim.State.Devices.Values)}";

    private void DrawCollectorRange(DawnDeviceState tower, DawnHudVisibility hud, List<rect> obstacles)
    {
        if (_showCollectorRadius && tower.Durability > 0)
        {
            var type = _catalog.Devices[tower.TypeId];
            double x = tower.X + type.Width * .5, y = tower.Y + type.Height * .5;
            for (int i = 0; i < 96; i++)
            {
                double angle = Math.Tau * i / 96;
                var point = Project(x + Math.Cos(angle) * DawnSimulation.CollectorRadius, y + Math.Sin(angle) * DawnSimulation.CollectorRadius);
                _canvas.Box(point.X - 3, point.Y - 3, 6, 6, new col(19, 42, 40), .22f);
                _canvas.Box(point.X - 2, point.Y - 2, 4, 4, DawnCanvas.Jade, .21f);
            }
        }
        if (_collectorFocus is null || !_sim.State.Devices.TryGetValue(_collectorFocus, out var machine)) return;
        var bounds = ProjectDeviceBounds(machine);
        if (DeviceVisibleFraction(bounds) <= 0) return;

        _canvas.Box(bounds.Left, bounds.Bottom, bounds.Width, 4, DawnCanvas.Amber, .21f);
        string label = CollectorMachineName(machine);
        if (DawnHudLayout.FindWorldCaption(bounds, UiTextWidth(label), hud, obstacles) is rect tag)
        {
            obstacles.Add(tag);
            _canvas.Box(tag.Left, tag.Top, tag.Width, tag.Height, DawnCanvas.Amber, .20f);
            _canvas.Box(tag.Left + 1, tag.Top + 1, tag.Width - 2, tag.Height - 2, new col(40, 34, 24), .19f);
            _canvas.Text(label, tag.Left + 4, tag.Top + 2, 1, DawnCanvas.Amber, .18f);
        }
    }
    private bool CoveredByTower(DawnDeviceState device, DawnDeviceState tower)
    {
        var machine = _catalog.Devices[device.TypeId];
        var source = _catalog.Devices[tower.TypeId];
        double dx = device.X - tower.X + (machine.Width - source.Width) * .5;
        double dy = device.Y - tower.Y + (machine.Height - source.Height) * .5;
        return tower.Durability > 0 && dx * dx + dy * dy <= DawnSimulation.CollectorRadius * DawnSimulation.CollectorRadius;
    }

    private void SelectCollectorMachine(DawnDeviceState device)
    {
        _collectorFocus = device.Id;
        var bounds = ProjectDeviceBounds(device);
        if (DeviceVisibleFraction(bounds) >= .65f && !bounds.Intersects(DawnHudLayout.DevicePanelQuest) && !bounds.Intersects(JourneyStatusBounds())) return;
        var target = FindLocatorDestination(bounds, SceneData.Camera.Centre, SceneData.Camera.FollowedCentre,
            Position, SceneData.Camera.Scale / _canvas.Scale);
        if (target is null) return;
        _cameraStart = SceneData.Camera.Centre;
        _cameraTarget = target.Value;
        _cameraSince = LocatorTime;
        _returningCamera = false;
        SceneData.Camera.PresentationCentre = _reduceLocatorMotion ? target.Value : _cameraStart;
    }

    private void DrawCollectorPanel(DawnDeviceState tower)
    {
        var pool = _sim.State.EnergyPools.GetValueOrDefault(tower.AreaId);
        double supply = pool?.SupplyPerSecond ?? 0, demand = pool?.DemandPerSecond ?? 0;
        double stored = pool?.Stored ?? 0;
        var devices = _sim.State.Devices.Values.Where(d => d.AreaId == tower.AreaId &&
            d.TypeId is not "dawn.device.spirit_collector" and not "dawn.device.chest")
            .OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        bool uncovered = devices.Any(d => d.Status == DawnDeviceStatus.NoEnergy && !HasCollectorCoverage(d));
        var (status, hint, icon, ink) = tower.Durability <= 0
            ? ("Status_Broken", "CollectorRepairHint", "st_short", DawnCanvas.Amber)
            : uncovered ? ("CollectorDisconnected", "CollectorDisconnectedHint", "st_short", DawnCanvas.Amber)
            : demand > supply ? ("CollectorDeficit", "CollectorDeficitHint", "st_short", DawnCanvas.Amber)
            : demand == 0 ? ("CollectorIdle", "CollectorIdleHint", "st_idle", DawnCanvas.Muted)
            : ("CollectorServing", "CollectorServingHint", "st_ok", DawnCanvas.Jade);

        _canvas.Box(834, 76, 407, 72, new col(31, 53, 54), .08f);
        _canvas.Box(834, 76, 3, 72, ink, .07f);
        _canvas.Picture(CollectorArt + icon + "_16.png", 848, 86, 32, 32);
        _canvas.Text(DawnText.Get(status), 894, 91, 1, ink);
        _canvas.Text(DawnText.Get(hint), 848, 122, 1, DawnCanvas.Ink);

        void Metric(string symbol, string text, int y)
        {
            _canvas.Picture(CollectorArt + symbol + "_16.png", 837, y, 24, 24);
            _canvas.Text(text, 875, y + 4, 1, DawnCanvas.Ink);
        }
        Metric("tower", DawnText.Format("PlacementTowerSupply", _catalog.Regions[tower.RegionId].EnergySupplyPerSecond).Trim(), 158);
        Metric("supply", DawnText.Format("CollectorFlow", supply, demand), 189);
        Metric("pool", DawnText.Format("CollectorReserve", stored, DawnSimulation.EnergyCapacity), 220);
        DrawMeter(838, 250, 400, 5, stored / DawnSimulation.EnergyCapacity, DawnCanvas.Jade);
        UiButton(DawnText.Get(_showCollectorRadius ? "CollectorHideRange" : "CollectorShowRange"), 836, 267, 402,
            () => _showCollectorRadius = !_showCollectorRadius, tower.Durability > 0);

        _canvas.Text(DawnText.Get("CollectorSelectMachine"), 836, 318, 1, DawnCanvas.Muted);
        int pages = Math.Max(1, (devices.Count + 1) / 2);
        _deviceInputPage = Math.Clamp(_deviceInputPage, 0, pages - 1);
        int y = 346;
        if (devices.Count == 0) _canvas.Text(DawnText.Get("CollectorNoDevices"), 836, y, 1, DawnCanvas.Muted);
        foreach (var device in devices.Skip(_deviceInputPage * 2).Take(2))
        {
            bool selected = _collectorFocus == device.Id;
            var recipe = device.RecipeId is null ? null : _catalog.Recipes.GetValueOrDefault(device.RecipeId);
            string coverage = DawnText.Get(CoveredByTower(device, tower) ? "CollectorIn" : "CollectorOut");
            _canvas.Box(836, y, 402, 46, selected ? new col(56, 47, 32) : new col(29, 49, 49), .08f);
            if (selected) _canvas.Box(836, y, 4, 46, DawnCanvas.Amber, .07f);
            _canvas.Text(CollectorMachineName(device), 849, y + 4, 1, selected ? DawnCanvas.Amber : DawnCanvas.Ink);
            _canvas.Text(coverage, 849, y + 25, 1, DawnCanvas.Muted);
            _canvas.Text(FitUiText(DeviceStatusLabel(device, recipe), 188), 1040, y + 25, 1, DawnCanvas.Ink);
            if (selected) _canvas.Text(DawnText.Get("CollectorLocated"), 1123, y + 4, 1, DawnCanvas.Amber);
            _canvas.HitArea(836, y, 402, 46, () => SelectCollectorMachine(device));
            y += 50;
        }
        if (pages > 1) DrawCompactPages(_deviceInputPage, pages, 836, 447, 402, page =>
        {
            _deviceInputPage = page;
            _collectorFocus = null;
            ReturnLocatorCamera();
        });
        _canvas.Text(DawnText.Format("CollectorWear", tower.Durability, tower.MaxDurability), 836, 491, 1);
        UiButton(DawnText.Get("Repair"), 836, 512, 184, () => ReportUiAction(_sim.TryRepairDevice(tower.Id)), tower.Durability < tower.MaxDurability);
        UiButton(DawnText.Get("Dismantle"), 1034, 512, 204, () => RequestDismantle(tower.Id));
        UiButton(DawnText.Get("BeginLinking"), 836, 562, 225, () => { _linkingMode = true; _linkSource = null; SetOverlay(""); });
    }
}
