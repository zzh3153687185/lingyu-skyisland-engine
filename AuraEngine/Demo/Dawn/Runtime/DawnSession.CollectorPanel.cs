using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private string? _collectorFocus;
    private bool _showCollectorRadius;

    private void DrawCollectorRange(DawnDeviceState tower)
    {
        var type = _catalog.Devices[tower.TypeId];
        double x = tower.X + type.Width * .5, y = tower.Y + type.Height * .5;
        if (_showCollectorRadius && tower.Durability > 0)
            for (int i = 0; i < 96; i++)
            {
                double angle = Math.Tau * i / 96;
                var point = Project(x + Math.Cos(angle) * DawnSimulation.CollectorRadius, y + Math.Sin(angle) * DawnSimulation.CollectorRadius);
                _canvas.Box(point.X - 2, point.Y - 2, 4, 4, DawnCanvas.Jade, .2f);
            }
        if (_collectorFocus is not null && _sim.State.Devices.TryGetValue(_collectorFocus, out var machine))
        {
            var bounds = ProjectDeviceBounds(machine);
            _canvas.Box(bounds.X, bounds.Bottom, bounds.Width, 3, DawnCanvas.Amber, .2f);
        }
    }

    private void DrawCollectorPanel(DawnDeviceState tower)
    {
        var pool = _sim.State.EnergyPools.GetValueOrDefault(tower.AreaId);
        double supply = pool?.SupplyPerSecond ?? 0, demand = pool?.DemandPerSecond ?? 0;
        double stored = pool?.Stored ?? 0;
        const string art = "Demo/Dawn/Art/CollectorUI/dawn03_ui_";
        void Row(string icon, string label, int y)
        {
            _canvas.Picture(art + icon + "_16.png", 836, y, 32, 32);
            _canvas.Text(FitUiText(label, 365), 884, y + 6, 1, DawnCanvas.Ink);
        }
        bool deficit = demand > supply;
        string status = tower.Durability <= 0 ? "Status_Broken" : deficit ? "CollectorDeficit" :
            demand == 0 ? "CollectorIdle" : "CollectorServing";
        Row(tower.Durability <= 0 || deficit ? "st_short" : demand == 0 ? "st_idle" : "st_ok", DawnText.Get(status), 85);
        Row("tower", DawnText.Format("PlacementTowerSupply", _catalog.Regions[tower.RegionId].EnergySupplyPerSecond).Trim(), 132);
        Row("supply", DawnText.Format("CollectorFlow", supply, demand), 173);
        Row("pool", DawnText.Format("CollectorReserve", stored, DawnSimulation.EnergyCapacity), 214);
        DrawMeter(837, 253, 401, 5, stored / DawnSimulation.EnergyCapacity, DawnCanvas.Jade);
        UiTextBlock(DawnText.Get("CollectorOperationHelp"), 836, 268, 400, 1, DawnCanvas.Muted, 4);
        UiButton(DawnText.Get(_showCollectorRadius ? "CollectorHideRange" : "CollectorShowRange"), 836, 345, 400, () => _showCollectorRadius = !_showCollectorRadius, tower.Durability > 0);

        var devices = _sim.State.Devices.Values.Where(d => d.AreaId == tower.AreaId &&
            d.TypeId is not "dawn.device.spirit_collector" and not "dawn.device.chest")
            .OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        int pages = Math.Max(1, (devices.Count + 1) / 2);
        _deviceInputPage = Math.Clamp(_deviceInputPage, 0, pages - 1);
        int y = 390;
        if (devices.Count == 0) _canvas.Text(DawnText.Get("CollectorNoDevices"), 836, y, 1, DawnCanvas.Muted);
        foreach (var device in devices.Skip(_deviceInputPage * 2).Take(2))
        {
            string name = _catalog.Devices[device.TypeId].Name;
            var recipe = device.RecipeId is null ? null : _catalog.Recipes.GetValueOrDefault(device.RecipeId);
            var type = _catalog.Devices[device.TypeId];
            var towerType = _catalog.Devices[tower.TypeId];
            double dx = device.X - tower.X + (type.Width - towerType.Width) * .5;
            double dy = device.Y - tower.Y + (type.Height - towerType.Height) * .5;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            string coverage = DawnText.Get(distance <= DawnSimulation.CollectorRadius && tower.Durability > 0 ? "CollectorIn" : "CollectorOut");
            string label = $"{name} ({device.X},{device.Y}) · {coverage} · {DeviceStatusLabel(device, recipe)}";
            _canvas.HitArea(834, y, 404, 29, () => _collectorFocus = device.Id);
            _canvas.Text(FitUiText(label, 402), 836, y, 1, DawnCanvas.Ink);
            y += 30;
        }
        if (pages > 1) DrawCompactPages(_deviceInputPage, pages, 836, 451, 399, page => _deviceInputPage = page);
        _canvas.Text(DawnText.Format("CollectorWear", tower.Durability, tower.MaxDurability), 836, 491, 1);
        UiButton(DawnText.Get("Repair"), 836, 512, 184, () => ReportUiAction(_sim.TryRepairDevice(tower.Id)), tower.Durability < tower.MaxDurability);
        UiButton(DawnText.Get("Dismantle"), 1034, 512, 204, () => RequestDismantle(tower.Id));
        UiButton(DawnText.Get("BeginLinking"), 836, 562, 225, () => { _linkingMode = true; _linkSource = null; SetOverlay(""); });
    }
}
