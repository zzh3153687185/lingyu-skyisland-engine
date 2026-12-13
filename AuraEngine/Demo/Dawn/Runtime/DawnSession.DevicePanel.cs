using AuraEngine.Demo.Dawn.Simulation;
using System.Collections.Generic;
using System;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private enum DevicePage { Overview, Recipe, Input, Details }

    private DevicePage _devicePage;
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

    private string DeviceStatusReason(DawnDeviceState device, DawnRecipeDefinition? recipe) => device.Status switch
    {
        DawnDeviceStatus.NoEnergy when HasCollectorCoverage(device) => DawnText.Get("DevicePowerWaitingHint"),
        DawnDeviceStatus.NoEnergy => DevicePowerSummary(device),
        DawnDeviceStatus.OutputBlocked when recipe is not null &&
            device.Output.Amount > 0 && device.Output.ItemId != recipe.Output => DawnText.Get("DeviceOutputMismatch"),
        DawnDeviceStatus.OutputBlocked => DawnText.Get("DeviceOutputSpace"),
        DawnDeviceStatus.MissingInputs => DawnText.Get("DeviceNeedsInputs"),
        DawnDeviceStatus.Paused => DawnText.Get("DevicePausedHint"),
        DawnDeviceStatus.Broken => DawnText.Get("RepairCostHint"),
        DawnDeviceStatus.NoRecipe when recipe?.RequiredTechnology is string tech &&
            _catalog.Technologies.TryGetValue(tech, out var required) => DawnText.Format("RequiresTechnology", required.Name),
        DawnDeviceStatus.NoRecipe => DawnText.Get("SelectRecipeFirst"),
        _ => DawnText.Get("DeviceStatusWorkingHint")
    };

    private static long MissingInputAmount(DawnDeviceState device, KeyValuePair<string, long> input) =>
        Math.Max(0, input.Value - (device.Inputs.GetValueOrDefault(input.Key)?.Amount ?? 0));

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
            _deviceRecipePage = _deviceInputPage = 0;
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

        DrawDeviceTab(DevicePage.Overview, "DeviceOverview", 834, 94);
        DrawDeviceTab(DevicePage.Input, "DeviceInput", 938, 94);
        DrawDeviceTab(DevicePage.Recipe, "DeviceRecipes", 1042, 96);
        DrawDeviceTab(DevicePage.Details, "DeviceDetails", 1148, 96);

        switch (_devicePage)
        {
            case DevicePage.Overview: DrawDeviceOverview(device, recipe); break;
            case DevicePage.Recipe: DrawDeviceRecipes(device); break;
            case DevicePage.Input: DrawDeviceInputs(device, recipe); break;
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
        _canvas.Skin("panel_soft", 834, 122, 410, 82, .082f);
        _canvas.Box(836, 129, 3, 67, accent, .079f);
        string? icon = DeviceStatusIcon(device.Status);
        if (icon is not null) _canvas.Picture("Demo/Dawn/Art/DeviceStatus/dawn_status_" + icon + ".png", 849, 132, 32, 32);
        float titleX = icon is null ? 850 : 890;
        _canvas.Text(FitUiText(DeviceStatusLabel(device, recipe), 1232 - titleX, 1.2f), titleX, 135, 1.2f, accent);
        UiTextBlock(DeviceStatusReason(device, recipe), 850, 161, 378, 1, DawnCanvas.Muted, 2);

        _canvas.Box(834, 216, 410, 44, new col(18, 39, 42), .079f);
        _canvas.Text(DawnText.Get("DeviceCurrentRecipe"), 848, 230, 1, DawnCanvas.Muted);
        _canvas.Text(FitUiText(recipe?.Name ?? DawnText.Get("DeviceUnset"), 296, 1.1f), 930, 229, 1.1f);
        DrawDeviceMaterialSummary(device, recipe);
        DrawDeviceOutputSummary(device, recipe);

        string mode = device.Continuous ? DawnText.Get("Continuous") : DawnText.Format("RemainingBatches", device.RemainingBatches);
        _canvas.Text(FitUiText(mode, 234), 834, 438);
        if (recipe is not null)
        {
            float progress = (float)Math.Clamp(device.ProgressSeconds / recipe.BaseSeconds, 0, 1);
            _canvas.Text(DawnText.Format("DeviceBatchProgress", device.ProgressSeconds, recipe.BaseSeconds), 1080, 438, 1, DawnCanvas.Muted);
            _canvas.Box(834, 463, 410, 6, new col(44, 68, 65));
            if (progress > 0) _canvas.Box(834, 463, 410 * progress, 6, accent);
        }
        UiButton(DawnText.Get("Minus"), 834, 483, 40, () => _limitedCount = Math.Max(0, _limitedCount - 1));
        _canvas.Text(_limitedCount.ToString(), 885, 493);
        UiButton(DawnText.Get("Plus"), 928, 483, 40, () => _limitedCount = Math.Min(999, _limitedCount + 1));
        UiButton(DawnText.Get("DeviceApplyBatch"), 980, 483, 124, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, false, _limitedCount)));
        UiButton(DawnText.Get("SetContinuous"), 1114, 483, 130, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, true)));
    }

    private void DrawDeviceMaterialSummary(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        _canvas.Skin("panel_soft", 834, 274, 202, 146, .082f);
        _canvas.Text(DawnText.Get("DeviceInput"), 847, 286, 1.09f, DawnCanvas.Jade);
        if (recipe is null || recipe.Inputs.Count == 0)
        {
            UiTextBlock(DawnText.Get(recipe is null ? "DeviceUnset" : "NoManualInput"), 847, 323, 172, maxLines: 2);
            return;
        }

        var inputs = recipe.Inputs.OrderByDescending(input => MissingInputAmount(device, input) > 0).Take(2).ToArray();
        float y = 313;
        foreach (var (item, required) in inputs)
        {
            long stored = device.Inputs.GetValueOrDefault(item)?.Amount ?? 0;
            bool icon = _canvas.ItemIcon(item, 847, y, 28, 28);
            float materialX = icon ? 881 : 847;
            _canvas.Text(FitUiText(_catalog.Items[item].Name, 1021 - materialX), materialX, y);
            _canvas.Text(DawnText.Format("DeviceInputRatio", stored, required), materialX, y + 16, 1,
                stored < required ? DawnCanvas.Amber : DawnCanvas.Muted);
            y += 34;
        }
        if (recipe.Inputs.Count > inputs.Length)
            _canvas.Text(DawnText.Format("DeviceOtherMaterials", recipe.Inputs.Count - inputs.Length),
                847, 393, 1, DawnCanvas.Muted);
    }

    private void DrawDeviceOutputSummary(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        _canvas.Skin("panel_soft", 1042, 274, 202, 146, .082f);
        _canvas.Text(DawnText.Get("DeviceOutput"), 1055, 286, 1.09f, DawnCanvas.Jade);
        bool ready = device.Output.Amount > 0;
        string? item = ready ? device.Output.ItemId : recipe?.Output;
        if (item is not null && _catalog.Items.TryGetValue(item, out var output))
        {
            bool icon = _canvas.ItemIcon(item, 1054, 310, 44, 44, ready ? col.White : col.White * .50f);
            float nameX = icon ? 1102 : 1055;
            _canvas.Text(FitUiText(output.Name, 1231 - nameX), nameX, 316);
            _canvas.Text(ready ? DawnText.Format("DeviceReadyStock", device.Output.Amount) : DawnText.Get("DeviceOutputEmpty"),
                nameX, 335, 1, ready ? DawnCanvas.Jade : DawnCanvas.Muted);
        }
        else _canvas.Text(DawnText.Get("DeviceOutputEmpty"), 1055, 330, 1, DawnCanvas.Muted);
        if (ready) UiButton(DawnText.Get("TakeOutput"), 1055, 370, 176, () => TakePanelOutput(device));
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
                    if (result.Success) { _deviceInputPage = 0; _devicePage = DevicePage.Overview; }
                }, unlocked);
            string detail = unlocked ? DawnText.Format("RecipeOutputSummary", _catalog.Items[recipe.Output].Name, recipe.OutputAmount, recipe.BaseSeconds, recipe.EnergyPerSecond)
                : DawnText.Format("RequiresTechnology", _catalog.Technologies[recipe.RequiredTechnology!].Name);
            UiTextBlock(detail, 842, y + 42, 394, 1, unlocked ? DawnCanvas.Muted : DawnCanvas.Amber, 2);
            y += 88;
        }
        if (pages > 1) DrawCompactPages(_deviceRecipePage, pages, 834, 492, 410, page => _deviceRecipePage = page);
    }

    private void DrawDeviceInputs(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        if (recipe is null || recipe.Inputs.Count == 0)
        {
            UiTextBlock(DawnText.Get(recipe is null ? "SelectRecipeFirst" : "NoManualInput"), 834, 129, 410);
            return;
        }

        const int perPage = 4;
        int pages = (recipe.Inputs.Count + perPage - 1) / perPage;
        _deviceInputPage = Math.Clamp(_deviceInputPage, 0, pages - 1);
        float y = 129;
        foreach (var input in recipe.Inputs.Skip(_deviceInputPage * perPage).Take(perPage))
        {
            long stored = device.Inputs.GetValueOrDefault(input.Key)?.Amount ?? 0;
            long missing = MissingInputAmount(device, input);
            _canvas.Skin("panel_soft", 834, y, 410, 73, .082f);
            bool icon = _canvas.ItemIcon(input.Key, 844, y + 15, 40, 40);
            float nameX = icon ? 892 : 846;
            _canvas.Text(FitUiText(_catalog.Items[input.Key].Name, 1060 - nameX), nameX, y + 12);
            _canvas.Text(FitUiText(DawnText.Format("DeviceInputRatio", stored, input.Value), 1060 - nameX),
                nameX, y + 31, 1, missing > 0 ? DawnCanvas.Amber : DawnCanvas.Jade);
            _canvas.Text(FitUiText(DawnText.Format("DeviceBackpackStock", _sim.Inventory.Count(input.Key)), 1060 - nameX),
                nameX, y + 50, 1, DawnCanvas.Muted);
            UiButton(DawnText.Format("FeedMissing", missing), 1064, y + 17, 168,
                () => ShowDeviceAction(_sim.TryFeedDevice(device.Id, input.Key, missing)), missing > 0);
            y += 88;
        }
        if (pages > 1) DrawCompactPages(_deviceInputPage, pages, 834, 492, 410, page => _deviceInputPage = page);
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
        ShowDeviceAction(result, DawnText.Format("DeviceOutputTaken", result.Amount));
    }
}
