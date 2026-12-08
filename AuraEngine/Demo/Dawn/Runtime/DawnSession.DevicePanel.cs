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
        device.TypeId != "dawn.device.chest" ? device : null;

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
        DawnDeviceStatus.MissingInputs => DescribeMissingInputs(device, recipe),
        DawnDeviceStatus.Paused => DawnText.Get("DevicePausedHint"),
        DawnDeviceStatus.Broken => DawnText.Get("RepairCostHint"),
        DawnDeviceStatus.NoRecipe when recipe?.RequiredTechnology is string tech &&
            _catalog.Technologies.TryGetValue(tech, out var required) => DawnText.Format("RequiresTechnology", required.Name),
        DawnDeviceStatus.NoRecipe => DawnText.Get("SelectRecipeFirst"),
        _ => recipe?.Name ?? DawnText.Get("SelectRecipeFirst")
    };

    private string DescribeMissingInputs(DawnDeviceState device, DawnRecipeDefinition? recipe)
    {
        if (recipe is null) return DawnText.Get("DeviceNeedsInputs");

        var missing = recipe.Inputs
            .Select(input => (ItemId: input.Key, Amount: MissingInputAmount(device, input)))
            .Where(input => input.Amount > 0)
            .Select(input => DawnText.Format("DeviceMissingInputItem", _catalog.Items[input.ItemId].Name, input.Amount))
            .ToArray();
        return missing.Length == 0
            ? DawnText.Get("DeviceNeedsInputs")
            : DawnText.Format("DeviceMissingInputSummary", string.Join(DawnText.Get("MaterialSeparator"), missing));
    }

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
            _collectorFocus = null;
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

        if (device.TypeId == "dawn.device.spirit_collector")
        {
            DrawCollectorPanel(device);
            return;
        }

        DrawDeviceTab(DevicePage.Overview, "DeviceOverview", 834, 96);
        DrawDeviceTab(DevicePage.Input, "DeviceInput", 938, 96);
        DrawDeviceTab(DevicePage.Recipe, "DeviceRecipes", 1042, 96);
        DrawDeviceTab(DevicePage.Details, "DeviceDetails", 1146, 98);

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
        string? outputId = device.Output.Amount > 0 ? device.Output.ItemId : null;
        var accent = outputId is null ? NetworkStatusTint(device.Status) : DawnCanvas.Amber;
        _canvas.Skin("panel_soft", 834, 122, 410, 124, .087f);
        _canvas.Box(834, 130, 3, 106, accent, .07f);
        string title = DeviceStatusLabel(device, recipe);
        string reason = DeviceStatusReason(device, recipe);
        float titleX = 846;
        if (outputId is not null)
        {
            reason = DawnText.Format("DeviceBatchState", title);
            title = DawnText.Format("DeviceOutputStock", _catalog.Items[outputId].Name, device.Output.Amount);
            if (_canvas.ItemIcon(outputId, 846, 129, 32, 32)) titleX = 886;
        }
        else if (DeviceStatusIcon(device.Status) is string icon)
        {
            _canvas.Picture("Demo/Dawn/Art/DeviceStatus/dawn_status_" + icon + ".png", 846, 129, 32, 32);
            titleX = 886;
        }
        _canvas.Text(FitUiText(title, 1232 - titleX, 1.2f), titleX, 135, 1.2f, accent);
        UiTextBlock(reason, 846, 163, 386, 1, DawnCanvas.Muted, 2);
        if (outputId is not null)
        {
            string claim = DawnText.Format("DeviceClaimStock", _catalog.Items[outputId].Name, device.Output.Amount);
            UiItemButton(outputId, claim, 1024, 202, 216, () => TakePanelOutput(device));
        }
        else switch (device.Status)
        {
            case DawnDeviceStatus.MissingInputs:
                UiButton(DawnText.Get("DeviceViewMissingInput"), 846, 202, 174, () => _devicePage = DevicePage.Input);
                break;
            case DawnDeviceStatus.NoEnergy:
                UiButton(DawnText.Get("NetworkInspectPower"), 846, 202, 174, () => _devicePage = DevicePage.Details);
                break;
            case DawnDeviceStatus.NoRecipe:
                UiButton(DawnText.Get("DeviceRecipes"), 846, 202, 174, () => _devicePage = DevicePage.Recipe);
                break;
            case DawnDeviceStatus.Broken:
                UiButton(DawnText.Get("Repair"), 846, 202, 174, () => ShowDeviceAction(_sim.TryRepairDevice(device.Id)));
                break;
        }

        string output = device.Output.Amount > 0 && device.Output.ItemId is string item
            ? DawnText.Format("DeviceOutputStock", _catalog.Items[item].Name, device.Output.Amount) : DawnText.Get("DeviceOutputEmpty");
        bool lackingInput = device.Status == DawnDeviceStatus.MissingInputs;
        bool blockedOutput = device.Status == DawnDeviceStatus.OutputBlocked;
        string inputLabel = DawnText.Get(recipe is null ? "DeviceUnset" : "NoManualInput");
        if (recipe is { Inputs.Count: > 0 })
        {
            var ingredient = recipe.Inputs.FirstOrDefault(input => MissingInputAmount(device, input) > 0);
            if (ingredient.Key is null) ingredient = recipe.Inputs.First();
            long stock = device.Inputs.GetValueOrDefault(ingredient.Key)?.Amount ?? 0;
            inputLabel = $"{_catalog.Items[ingredient.Key].Name} {stock}/{ingredient.Value}";
        }
        DrawDeviceFlowSlot(834, 116, "DeviceInput", inputLabel, lackingInput, () => _devicePage = DevicePage.Input);
        _canvas.Text("›", 953, 276, 1, DawnCanvas.Muted);
        DrawDeviceFlowSlot(968, 132, "DeviceRecipes", recipe?.Name ?? DawnText.Get("DeviceUnset"), false,
            () => _devicePage = DevicePage.Recipe);
        _canvas.Text("›", 1103, 276, 1, DawnCanvas.Muted);
        DrawDeviceFlowSlot(1118, 126, "DeviceOutput", output, blockedOutput || outputId is not null, () => TakePanelOutput(device), device.Output.Amount > 0);

        string mode = device.Continuous ? DawnText.Get("Continuous") : DawnText.Format("RemainingBatches", device.RemainingBatches);
        _canvas.Text(FitUiText(mode, 410), 834, 338);
        if (recipe is not null)
        {
            float progress = (float)Math.Clamp(device.ProgressSeconds / recipe.BaseSeconds, 0, 1);
            _canvas.Text(DawnText.Format("DeviceBatchProgress", device.ProgressSeconds, recipe.BaseSeconds), 1080, 338, 1, DawnCanvas.Muted);
            _canvas.Box(834, 366, 410, 6, new col(44, 64, 66));
            if (progress > 0) _canvas.Box(834, 366, progress * 410, 6, accent);
        }
        UiButton(DawnText.Get("Minus"), 834, 389, 40, () => _limitedCount = Math.Max(0, _limitedCount - 1));
        _canvas.Text(_limitedCount.ToString(), 885, 399);
        UiButton(DawnText.Get("Plus"), 928, 389, 40, () => _limitedCount = Math.Min(999, _limitedCount + 1));
        UiButton(DawnText.Get("DeviceApplyBatch"), 980, 389, 124, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, false, _limitedCount)));
        UiButton(DawnText.Get("SetContinuous"), 1114, 389, 130, () => ShowDeviceAction(_sim.TrySetProductionMode(device.Id, true)));

        UiButton(DawnText.Get("DeviceRepairShort"), 834, 445, 120, () => ShowDeviceAction(_sim.TryRepairDevice(device.Id)), device.Durability < device.MaxDurability);
        UiButton(DawnText.Get("BeginLinking"), 962, 445, 144, () =>
        {
            _linkingMode = true;
            _linkSource = null;
            SetOverlay("");
        });
        if (device.TypeId == "dawn.device.assembler")
            UiButton(DawnText.Get("OpenTuning"), 1114, 445, 130, () => { _tuningPage = 0; _tuningTarget = null; SetOverlay("tuning"); });
        UiButton(DawnText.Get("Dismantle"), 834, 503, 194, () =>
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
        _canvas.Box(834, 503, 194, 2, new col(200, 124, 103));
    }

    private void DrawDeviceFlowSlot(float x, float width, string label, string value, bool blocked, Action action, bool enabled = true)
    {
        UiButton(DawnText.Get(label), x, 255, width, action, enabled);
        if (blocked) _canvas.Box(x, 255, width, 3, DawnCanvas.Amber);
        UiTextBlock(value, x + 5, 298, width - 10, 1, blocked ? DawnCanvas.Amber : DawnCanvas.Muted, 2);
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
            _canvas.ItemIcon(input.Key, 836, y + 1, 32, 32);
            UiTextBlock(DawnText.Format("DeviceInputStock", _catalog.Items[input.Key].Name, stored, input.Value,
                _sim.Inventory.Count(input.Key)), 880, y + 3, 360, 1, missing > 0 ? DawnCanvas.Amber : DawnCanvas.Muted, 2);
            UiButton(DawnText.Format("FeedMissing", missing), 834, y + 40, 190,
                () => ShowDeviceAction(_sim.TryFeedDevice(device.Id, input.Key, missing)), missing > 0);
            y += 88;
        }
        if (pages > 1) DrawCompactPages(_deviceInputPage, pages, 834, 492, 410, page => _deviceInputPage = page);
    }

    private void DrawDeviceDetails(DawnDeviceState device)
    {
        UiTextBlock(DawnText.Format("DeviceDurability", device.Durability, device.MaxDurability), 834, 129, 410, 1, DawnCanvas.Ink, 2);
        UiTextBlock(DevicePowerSummary(device), 834, 180, 410, 1, DawnCanvas.Muted, 4);
        UiTextBlock(DawnText.Format("DeviceActual", device.Last60SecondsOutput, device.Last60SecondsEnergy), 834, 274, 410, 1, DawnCanvas.Ink, 3);
        UiTextBlock(DawnText.Get("RepairCostHint"), 834, 345, 410, 1, DawnCanvas.Muted, 2);
    }

    private void TakePanelOutput(DawnDeviceState device)
    {
        string item = device.Output.ItemId;
        var before = _sim.Inventory.Capture();
        var result = _sim.TryTakeOutput(device.Id);
        if (!result.Success)
        {
            ShowDeviceAction(result);
            if (result.Code == "inventory_full") _deviceFeedback = DawnText.Get("ClaimBagFull");
            return;
        }

        int slot = SingleClaimSlot(before, _sim.Inventory.Capture(), item);
        _claim = new(item, result.Amount, slot, LocatorTime);
        string receipt = DawnText.Format("ClaimStored", _catalog.Items[item].Name, result.Amount);
        if (slot >= 0) receipt += DawnText.Format("ClaimSlot", slot + 1);
        if (device.Output.Amount > 0) receipt += DawnText.Format("ClaimRemainder", device.Output.Amount);
        ShowDeviceAction(result, receipt);
    }
}
