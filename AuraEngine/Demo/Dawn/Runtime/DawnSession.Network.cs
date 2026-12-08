using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private static col NetworkStatusTint(DawnDeviceStatus status) => status switch
    {
        DawnDeviceStatus.Working or DawnDeviceStatus.Collecting => DawnCanvas.Jade,
        DawnDeviceStatus.Broken => new col(241, 152, 130),
        DawnDeviceStatus.Storage or DawnDeviceStatus.Paused => DawnCanvas.Muted,
        _ => DawnCanvas.Amber
    };

    private void DrawProduction()
    {
        var devices = _sim.State.Devices.Values.OrderBy(device => device.Id, StringComparer.Ordinal).ToList();
        _canvas.Text(DawnText.Format("NetworkDevices", devices.Count), 220, 158, 1.2f);
        _canvas.Text(DawnText.Format("NetworkRunning", devices.Count(device => device.Status == DawnDeviceStatus.Working)),
            435, 158, 1.2f, DawnCanvas.Jade);
        UiButton(DawnText.Get("NetworkLogistics"), 846, 144, 194, () => SetOverlay("links"));
        _canvas.Text(DawnText.Get("ProductionDescription"), 220, 198, color: DawnCanvas.Muted);

        const int perPage = 4;
        int pages = Math.Max(1, (devices.Count + perPage - 1) / perPage);
        _productionPage = Math.Clamp(_productionPage, 0, pages - 1);
        if (devices.Count == 0)
            DrawNetworkEmpty("NoDevicesYet", "NetworkEmptyProduction", "craft");
        int row = 0;
        foreach (var device in devices.Skip(_productionPage * perPage).Take(perPage))
        {
            float y = 230 + row++ * 75;
            var type = _catalog.Devices[device.TypeId];
            var accent = NetworkStatusTint(device.Status);
            _canvas.Skin("panel_soft", 220, y, 820, 66, .085f);
            _canvas.Box(220, y + 6, 3, 54, accent, .07f);
            _canvas.ItemIcon(type.ItemId, 232, y + 10, 44, 44);
            string label = type.Name + "·" + DeviceOrdinal(device, devices);
            _canvas.Text(FitUiText(label, 158, 1.18f), 289, y + 8, 1.18f);
            _canvas.Text($"({device.X}, {device.Y})", 289, y + 38, color: DawnCanvas.Muted);
            var recipe = device.RecipeId is string id ? _catalog.Recipes.GetValueOrDefault(id) : null;
            _canvas.Text(FitUiText(DeviceStatusLabel(device, recipe), 227), 462, y + 9, color: accent);
            _canvas.Text(FitUiText(DevicePowerSummary(device), 555), 462, y + 38, color: DawnCanvas.Muted);
            _canvas.Text(DawnText.Format("NetworkOutput", device.Last60SecondsOutput), 713, y + 9);
            _canvas.Text(DawnText.Format("NetworkEnergy", device.Last60SecondsEnergy), 879, y + 9);
        }
        if (pages > 1) DrawPages(_productionPage, pages, 546, page => _productionPage = page);
        _canvas.Text(DawnText.Format("AutomatedPlateCount", _sim.EventCount("automation", "dawn.copper_plate")),
            220, 604, color: DawnCanvas.Amber);
    }

    private void DrawLinks()
    {
        var links = _sim.State.Links.Values.OrderBy(link => link.Id, StringComparer.Ordinal).ToList();
        _canvas.Text(DawnText.Format("NetworkLinks", links.Count), 220, 157, 1.25f);
        UiButton(DawnText.Get("NetworkProduction"), 667, 144, 155, () => SetOverlay("production"));
        UiButton(DawnText.Get("BeginLinking"), 836, 144, 204, () =>
        {
            _linkingMode = true;
            _linkSource = null;
            SetOverlay("");
        });
        UiTextBlock(DawnText.Get("LogisticsWindowHelp"), 220, 198, 820, 1, DawnCanvas.Muted, 2);
        const int perPage = 3;
        int pages = Math.Max(1, (links.Count + perPage - 1) / perPage);
        _linksPage = Math.Clamp(_linksPage, 0, pages - 1);
        if (links.Count == 0) DrawNetworkEmpty("NoLinksYet", "NetworkEmptyLinks", "links");
        int row = 0;
        foreach (var link in links.Skip(_linksPage * perPage).Take(perPage))
        {
            float y = 246 + row++ * 98;
            long amount = link.Buffer.Amount;
            col accent = amount >= 64 ? DawnCanvas.Amber : DawnCanvas.Jade;
            _canvas.Skin("panel_soft", 220, y, 820, 91, .085f);
            _canvas.ItemIcon(link.ItemId, 232, y + 15, 40, 40);
            _canvas.Text(DawnText.Get("NetworkSource"), 286, y + 11, color: DawnCanvas.Muted);
            _canvas.Text("→", 443, y + 30, 1.3f, accent);
            _canvas.Text(DawnText.Get("NetworkSink"), 484, y + 11, color: DawnCanvas.Muted);
            _canvas.Text(FitUiText(DeviceLocation(link.SourceId), 154), 286, y + 36);
            _canvas.Text(FitUiText(DeviceLocation(link.TargetId), 198), 484, y + 36);
            _canvas.Text(FitUiText(_catalog.Items[link.ItemId].Name, 130), 286, y + 65, color: accent);
            _canvas.Text(DawnText.Format("NetworkBuffer", amount), 484, y + 65, color: accent);
            DrawMeter(626, y + 71, 71, 4, amount / 64d, accent);
            UiButton(DawnText.Get("TakeBuffer"), 715, y + 26, 148,
                () => ReportUiAction(_sim.TryTakeLinkBuffer(link.Id)), amount > 0);
            UiButton(DawnText.Get("Remove"), 879, y + 26, 143, () => ReportUiAction(_sim.TryDismantleLink(link.Id)));
        }
        if (pages > 1) DrawPages(_linksPage, pages, 550, page => _linksPage = page);
    }

    private void DrawNetworkEmpty(string title, string hint, string icon)
    {
        _canvas.Skin("panel_soft", 220, 273, 820, 155, .085f);
        _canvas.Picture("Demo/Dawn/Art/UI/ui_" + icon + ".png", 251, 315, 56, 56);
        _canvas.Text(DawnText.Get(title), 335, 306, 1.35f, DawnCanvas.Ink);
        UiTextBlock(DawnText.Get(hint), 335, 349, 650, 1, DawnCanvas.Muted, 3);
    }
}
