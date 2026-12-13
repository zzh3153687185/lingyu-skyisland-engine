using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private enum DevicePage { Overview, Recipe, Details }

    private DevicePage _devicePage;
    private long _deviceFeedBatches = 1;
    private string? _deviceFeedback;
    private bool _deviceActionSucceeded;
    private double _deviceFeedbackTime;

    private DawnDeviceState? ProductionPanelDevice() =>
        _overlay == "device" && _selectedDevice is not null &&
        _sim.State.Devices.TryGetValue(_selectedDevice, out var device) &&
        device.TypeId is not "dawn.device.chest" and not "dawn.device.spirit_collector" ? device : null;

    private static string? DeviceStatusIcon(DawnDeviceStatus status) => status switch
    {
        DawnDeviceStatus.Working => "running",
        DawnDeviceStatus.MissingInputs => "need_material",
        DawnDeviceStatus.NoEnergy => "no_power",
        DawnDeviceStatus.OutputBlocked => "output_full",
        _ => null
    };

    private string DeviceStatusLabel(DawnDeviceState device, DawnRecipeDefinition? recipe) =>
        DawnText.Get(device.Status switch
        {
            DawnDeviceStatus.NoRecipe when recipe?.RequiredTechnology is string tech &&
                !_sim.State.UnlockedTech.Contains(tech) => "DeviceRecipeLocked",
            DawnDeviceStatus.NoEnergy when HasCollectorCoverage(device) => "DeviceWaitingForPower",
            DawnDeviceStatus.NoEnergy => "DeviceOutsideCoverage",
            _ => "Status_" + device.Status
        });

    private string? DeviceStatusReason(DawnDeviceState device, DawnRecipeDefinition? recipe) => device.Status switch
    {
        DawnDeviceStatus.NoEnergy when HasCollectorCoverage(device) => DawnText.Get("DevicePowerWaitingHint"),
        DawnDeviceStatus.NoEnergy => DevicePowerSummary(device),
        DawnDeviceStatus.OutputBlocked when recipe is not null &&
            device.Output.Amount > 0 && device.Output.ItemId != recipe.Output => DawnText.Get("DeviceOutputMismatch"),
        DawnDeviceStatus.OutputBlocked => DawnText.Get("DeviceOutputSpace"),
        DawnDeviceStatus.Paused => DawnText.Get("DevicePausedHint"),
        DawnDeviceStatus.Broken => DawnText.Get("RepairCostHint"),
        DawnDeviceStatus.NoRecipe when recipe?.RequiredTechnology is string tech &&
            _catalog.Technologies.TryGetValue(tech, out var required) => DawnText.Format("RequiresTechnology", required.Name),
        DawnDeviceStatus.NoRecipe => DawnText.Get("SelectRecipeFirst"),
        _ => null
    };

    private void ShowDeviceAction(DawnActionResult result, string? success = null)
    {
        Result(result);
        _deviceActionSucceeded = result.Success;
        _deviceFeedback = result.Success ? success ?? DawnText.Get("ActionCompleted") : _toast;
        _deviceFeedbackTime = _sim.State.ElapsedSeconds + 4;
        if (!result.Success) _toastTime = 0;
    }

    private void DrawProductionPanel(DawnDeviceState device)
    {
        if (_deviceUiId != device.Id)
        {
            _deviceUiId = device.Id;
            _deviceRecipePage = 0;
            _deviceFeedBatches = 1;
            _devicePage = DevicePage.Overview;
            _deviceFeedback = null;
        }

        var panel = DawnHudLayout.DevicePanel;
        var recipe = device.RecipeId is string recipeId ? _catalog.Recipes.GetValueOrDefault(recipeId) : null;
        _canvas.Box(panel.X, panel.Y, panel.Width, panel.Height, new col(18, 34, 38));
        _canvas.Skin("panel",panel.X,panel.Y,panel.Width,panel.Height,.095f);
        _canvas.Box(panel.X, panel.Y, panel.Width, 2, DawnCanvas.Jade);
        const float titleSize = 1.35f;
        string suffix = _locatorSuffix ?? "";
        string title = FitUiText(_locatorName ?? _catalog.Devices[device.TypeId].Name, 300 - UiTextWidth(suffix, titleSize), titleSize);
        _canvas.Text(title, 834, 29, titleSize);
        _canvas.Text(suffix, 838 + UiTextWidth(title, titleSize), 29, titleSize, DawnCanvas.Jade);
        UiButton(DawnText.Get("Close"), 1148, 26, 96, () => SetOverlay(""));

        DrawDeviceTab(DevicePage.Overview, "DeviceOverview", 834, 130);
        DrawDeviceTab(DevicePage.Recipe, "DeviceRecipes", 974, 130);
        DrawDeviceTab(DevicePage.Details, "DeviceDetails", 1114, 130);

        switch (_devicePage)
        {
            case DevicePage.Overview: DrawDeviceOverview(device, recipe); break;
            case DevicePage.Recipe: DrawDeviceRecipes(device); break;
            case DevicePage.Details: DrawDeviceDetails(device); break;
        }

        if (_deviceFeedback is string feedback && _sim.State.ElapsedSeconds < _deviceFeedbackTime)
        {
            var accent = _deviceActionSucceeded ? DawnCanvas.Jade : new col(236, 148, 126);
            _canvas.Box(834, 568, 410, 50, new col(24, 44, 46));
            _canvas.Box(834, 568, 3, 50, accent);
            UiTextBlock(feedback, 846, 573, 386, 1, accent, 2);
        }
    }

    private void DrawDeviceTab(DevicePage page, string label, float x, float width)
    {
        UiButton(DawnText.Get(label), x, 72, width, () => _devicePage = page);
        if (_devicePage == page)
            _canvas.Box(x, 107, width, 3, DawnCanvas.Amber);
    }

    private void DrawDeviceOverview(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        var accent = device.Status == DawnDeviceStatus.Working ? DawnCanvas.Jade : DawnCanvas.Amber;
        _canvas.Skin("panel_soft", 834, 122, 410, 92, .082f);
        _canvas.Text(FitUiText(recipe?.Name ?? DawnText.Get("DeviceUnset"), 378, 1.23f), 848, 134, 1.23f);
        string? icon = DeviceStatusIcon(device.Status);
        if (icon is not null) _canvas.Picture("Demo/Dawn/Art/DeviceStatus/dawn_status_" + icon + ".png", 848, 161, 22, 22);
        _canvas.Text(DeviceStatusLabel(device, recipe), icon is null ? 848 : 876, 164, 1, accent);
        if (DeviceStatusReason(device, recipe) is string reason)
            _canvas.Text(FitUiText(reason, 378), 848, 189, 1, DawnCanvas.Muted);

        DrawDeviceFeedControls(device, recipe);
        DrawDeviceOutputSummary(device, recipe);

        _canvas.Box(834, 454, 410, 1, new col(44, 68, 65));
        _canvas.Text(DawnText.Get("DeviceProductionPlan"), 834, 466, 1, DawnCanvas.Jade);
        string mode = device.Continuous ? DawnText.Get("Continuous") : DawnText.Format("RemainingBatches", device.RemainingBatches);
        _canvas.Text(FitUiText(mode, 136), 920, 466, 1, DawnCanvas.Muted);
        if (recipe is not null)
        {
            float progress = (float)Math.Clamp(device.ProgressSeconds / recipe.BaseSeconds, 0, 1);
            string timing = DawnText.Format("DeviceBatchProgress", device.ProgressSeconds, recipe.BaseSeconds);
            _canvas.Text(timing, 1244 - UiTextWidth(timing), 466, 1, DawnCanvas.Muted);
            _canvas.Box(834, 491, 410, 6, new col(44, 68, 65));
            if (progress > 0) _canvas.Box(834, 491, 410 * progress, 6, accent);
        }
        UiButton(DawnText.Get("Minus"), 834, 510, 40, () => _limitedCount = Math.Max(0, _limitedCount - 1), _limitedCount > 0);
        _canvas.Text(_limitedCount.ToString(), 895 - UiTextWidth(_limitedCount.ToString()) / 2, 521);
        UiButton(DawnText.Get("Plus"), 918, 510, 40, () => _limitedCount = Math.Min(999, _limitedCount + 1), _limitedCount < 999);
        UiButton(DawnText.Get("DeviceApplyBatch"), 970, 510, 134, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, false, _limitedCount)));
        UiButton(DawnText.Get("SetContinuous"), 1114, 510, 130, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, true)));
    }

    private void DrawDeviceFeedControls(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        _canvas.Skin("panel_soft", 834, 226, 266, 158, .082f);
        _canvas.Text(DawnText.Get("DeviceMaterials"), 847, 237, 1.09f, DawnCanvas.Jade);
        if (recipe is null || recipe.Inputs.Count == 0)
        {
            UiTextBlock(DawnText.Get(recipe is null ? "SelectRecipeFirst" : "NoManualInput"), 847, 272, 240, 1, DawnCanvas.Muted, 2);
            return;
        }

        long max = _sim.AvailableManualFeedBatches(device, recipe);
        _deviceFeedBatches = Math.Clamp(_deviceFeedBatches, 1, Math.Max(1, max));
        var inputs = recipe.Inputs.Select(input => (
            Item: input.Key, Units: input.Value,
            Stored: device.Inputs.GetValueOrDefault(input.Key)?.Amount ?? 0,
            Backpack: _sim.Inventory.Count(input.Key))).ToArray();
        bool completePartialBatch = max == 0 && inputs.Any(input => input.Stored > 0) &&
            inputs.Any(input => input.Stored < input.Units) &&
            inputs.All(input => input.Backpack >= input.Units - input.Stored);

        const float storedX = 974, backpackX = 1021, plannedX = 1070;
        DrawDeviceColumn(DawnText.Get("DeviceMaterialInSlot"), storedX, 263, DawnCanvas.Muted);
        DrawDeviceColumn(DawnText.Get("DeviceMaterialInBag"), backpackX, 263, DawnCanvas.Muted);
        DrawDeviceColumn(DawnText.Get("DeviceMaterialToLoad"), plannedX, 263, DawnCanvas.Muted);

        float y = 286;
        foreach (var (item, units, stored, backpack) in inputs)
        {
            long planned = completePartialBatch ? Math.Max(0, units - stored) : units * _deviceFeedBatches;
            bool hasIcon = _canvas.ItemIcon(item, 847, y, 26, 26);
            float materialX = hasIcon ? 878 : 847;
            _canvas.Text(FitUiText(_catalog.Items[item].Name, 952 - materialX), materialX, y + 5);
            DrawDeviceColumn(stored.ToString(), storedX, y + 5, DawnCanvas.Ink);
            DrawDeviceColumn(backpack.ToString(), backpackX, y + 5, DawnCanvas.Muted);
            DrawDeviceColumn(planned.ToString(), plannedX, y + 5, backpack < planned ? DawnCanvas.Amber : DawnCanvas.Jade);
            y += 28;
        }

        UiButton(DawnText.Get("Minus"), 834, 396, 44, () => _deviceFeedBatches--, _deviceFeedBatches > 1);
        DrawDeviceColumn(DawnText.Format("DeviceFeedQuantity", _deviceFeedBatches), 920, 407, DawnCanvas.Ink);
        UiButton(DawnText.Get("Plus"), 962, 396, 44, () => _deviceFeedBatches++, _deviceFeedBatches < max);
        UiButton(DawnText.Get("DeviceMaxFeed"), 1016, 396, 76, () => _deviceFeedBatches = max, _deviceFeedBatches < max);
        string label = completePartialBatch ? "DeviceCompleteBatch" : "DeviceInput";
        long quantity = _deviceFeedBatches;
        UiButton(DawnText.Get(label), 1102, 396, 142, () =>
        {
            var result = _sim.TryFeedDeviceBatches(device.Id, recipe.Id, quantity, completePartialBatch);
            ShowDeviceAction(result, DawnText.Format("DeviceFedBatches", quantity));
        }, max > 0 || completePartialBatch);
        if (max > 0 || completePartialBatch) _canvas.Box(1103, 397, 140, 2, DawnCanvas.Jade, .039f);
        else
        {
            string block = inputs.Any(input => input.Backpack < input.Units) ? "DeviceFeedMissing" : "DeviceFeedFull";
            _canvas.Text(DawnText.Get(block), 834, 437, 1, DawnCanvas.Amber);
        }
    }

    private void DrawDeviceColumn(string text, float center, float y, col color) =>
        _canvas.Text(text, center - UiTextWidth(text) / 2, y, 1, color);

    private void DrawDeviceOutputSummary(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        _canvas.Skin("panel_soft", 1110, 226, 134, 158, .082f);
        _canvas.Text(DawnText.Get("DeviceOutput"), 1123, 237, 1.09f, DawnCanvas.Jade);
        bool ready = device.Output.Amount > 0;
        string? item = ready ? device.Output.ItemId : recipe?.Output;
        if (item is null || !_catalog.Items.TryGetValue(item, out var output))
        {
            DrawDeviceColumn(DawnText.Get("DeviceOutputEmpty"), 1177, 298, DawnCanvas.Muted);
            return;
        }

        var slot = new rect(1146, 263, 62, 62);
        bool hover = ready && slot.Contains((MouseSystem.RawPosition - _canvas.Offset) / _canvas.Scale);
        bool pressed = hover && MouseSystem.IsLeftDown();
        float offset = pressed ? 1 : 0;
        _canvas.Skin(hover ? "btn_hover" : ready ? "slot" : "slot_empty", slot.X, slot.Y, slot.Width, slot.Height, .074f);
        _canvas.ItemIcon(item, slot.X + 6, slot.Y + 6 + offset, 50, 50, ready ? col.White : col.White * .52f);
        if (ready)
        {
            _canvas.Box(slot.X + 3, slot.Bottom - 3, slot.Width - 6, 2, DawnCanvas.Jade * (hover ? 1f : .54f), .071f);
            _canvas.HitArea(slot.X, slot.Y, slot.Width, slot.Height, () => TakePanelOutput(device));
        }
        DrawDeviceColumn(FitUiText(output.Name, 110), 1177, 332, DawnCanvas.Ink);
        DrawDeviceColumn(DawnText.Format("DeviceOutputQuantity", device.Output.Amount), 1177, 354, ready ? DawnCanvas.Jade : DawnCanvas.Muted);
    }

    private void DrawDeviceMaintenance(DawnDeviceState device)
    {
        _canvas.Box(834, 381, 410, 1, new col(44, 68, 65));
        _canvas.Text(DawnText.Get("DeviceManagement"), 834, 392, 1, DawnCanvas.Jade);
        UiButton(DawnText.Get("DeviceRepairShort"), 834, 418, 120, () => ShowDeviceAction(_sim.TryRepairDevice(device.Id)), device.Durability < device.MaxDurability);
        UiButton(DawnText.Get("BeginLinking"), 962, 418, 144, () =>
        {
            _linkingMode = true;
            _linkSource = null;
            SetOverlay("");
        });
        if (device.TypeId == "dawn.device.assembler")
            UiButton(DawnText.Get("OpenTuning"), 1114, 418, 130, () => { _tuningPage = 0; _tuningTarget = null; SetOverlay("tuning"); });
        UiButton(DawnText.Get("Dismantle"), 834, 473, 194, () =>
        {
            var result = _sim.TryDismantleDevice(device.Id);
            if (result.Success)
            {
                ReportUiAction(result);
                SetOverlay("");
            }
            else
                ShowDeviceAction(result);
        });
        _canvas.Box(834, 473, 194, 2, new col(200, 124, 103));
    }

    private void DrawDeviceRecipes(DawnDeviceState device)
    {
        const int perPage = 4;
        var recipes = _catalog.Recipes.Values.Where(recipe => recipe.Station == device.TypeId).ToArray();
        int pages = Math.Max(1, (recipes.Length + perPage - 1) / perPage);
        _deviceRecipePage = Math.Clamp(_deviceRecipePage, 0, pages - 1);
        float y = 129;
        foreach (var recipe in recipes.Skip(_deviceRecipePage * perPage).Take(perPage))
        {
            bool unlocked = recipe.RequiredTechnology is null || _sim.State.UnlockedTech.Contains(recipe.RequiredTechnology);
            UiItemButton(recipe.Output, DawnText.Format(device.RecipeId == recipe.Id ? "SelectedRecipeLabel" : "SelectRecipeLabel", recipe.Name),
                834, y, 410, () =>
                {
                    var result = _sim.TrySetRecipe(device.Id, recipe.Id);
                    ShowDeviceAction(result, DawnText.Format("RecipeSelected", recipe.Name));
                    if (result.Success) { _deviceFeedBatches = 1; _devicePage = DevicePage.Overview; }
                }, unlocked);
            string detail = unlocked ? DawnText.Format("RecipeOutputSummary", _catalog.Items[recipe.Output].Name, recipe.OutputAmount, recipe.BaseSeconds, recipe.EnergyPerSecond)
                : DawnText.Format("RequiresTechnology", _catalog.Technologies[recipe.RequiredTechnology!].Name);
            UiTextBlock(detail, 842, y + 42, 394, 1, unlocked ? DawnCanvas.Muted : DawnCanvas.Amber, 2);
            y += 88;
        }
        if (pages > 1) DrawCompactPages(_deviceRecipePage, pages, 834, 492, 410, page => _deviceRecipePage = page);
    }

    private void DrawDeviceDetails(DawnDeviceState device)
    {
        UiTextBlock(DawnText.Format("DeviceDurability", device.Durability, device.MaxDurability), 834, 129, 410, 1, DawnCanvas.Ink, 2);
        UiTextBlock(DevicePowerSummary(device), 834, 175, 410, 1, DawnCanvas.Muted, 4);
        UiTextBlock(DawnText.Format("DeviceActual", device.Last60SecondsOutput, device.Last60SecondsEnergy), 834, 260, 410, 1, DawnCanvas.Ink, 3);
        UiTextBlock(DawnText.Get("RepairCostHint"), 834, 326, 410, 1, DawnCanvas.Muted, 2);
        DrawDeviceMaintenance(device);
    }

    private void TakePanelOutput(DawnDeviceState device)
    {
        var result = _sim.TryTakeOutput(device.Id);
        if (result.Success)
        {
            Result(result);
            _deviceFeedback = null;
        }
        else ShowDeviceAction(result);
    }
}
