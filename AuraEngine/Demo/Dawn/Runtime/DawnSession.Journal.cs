using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private readonly DawnJournalCursor _bagCursor = new(12, 4);
    private readonly DawnJournalCursor _recipeCursor = new(6, 1);
    private readonly DawnJournalCursor _researchCursor = new(6, 1);
    private DawnRecipeDefinition[]? _handRecipes;
    private DawnTechnologyDefinition[]? _technologies;
    private DawnRecipeDefinition[] HandRecipes => _handRecipes ??= _catalog.Recipes.Values.Where(recipe => recipe.Station == "hand").ToArray();
    private DawnTechnologyDefinition[] Technologies => _technologies ??= _catalog.Technologies.Values.ToArray();
    private static readonly col PaperInk = new(49, 48, 35);
    private static readonly col PaperRule = new(127, 103, 70);
    private static bool IsJournal(string overlay) => overlay is "inventory" or "craft" or "book";
    private DawnJournalCursor JournalCursor => _overlay switch { "inventory" => _bagCursor, "craft" => _recipeCursor, _ => _researchCursor };

    private bool HandleJournalKeys()
    {
        if (!IsJournal(_overlay)) return false;
        var keys = GameStates.KeyInput;
        var cursor = JournalCursor;
        // Pressing the current tab shortcut already closes it in Update; the other tab shortcuts switch pages.
        if (keys.OnPress(Keys.I)) SetOverlay("inventory");
        else if (keys.OnPress(Keys.C)) SetOverlay("craft");
        else if (keys.OnPress(Keys.B) && _save.BookAcquired) SetOverlay("book");
        else if (keys.OnPress(Keys.Left)) cursor.Move(-1);
        else if (keys.OnPress(Keys.Right)) cursor.Move(1);
        else if (keys.OnPress(Keys.Up)) cursor.Move(-cursor.Columns);
        else if (keys.OnPress(Keys.Down)) cursor.Move(cursor.Columns);
        else if (keys.OnPress(Keys.PageUp)) cursor.ChangePage(-1);
        else if (keys.OnPress(Keys.PageDown)) cursor.ChangePage(1);
        else if (keys.OnPress(Keys.Enter)) InvokeJournalAction();
        else return false;
        return true;
    }

    private void DrawJournal()
    {
        _canvas.Box(0, 0, 1280, 720, new col(4, 13, 18, 195), .025f);
        _canvas.Skin("panel", 110, 52, 1060, 610, .022f);
        _canvas.Box(126, 67, 4, 45, DawnCanvas.Amber);
        _canvas.Picture("Demo/Dawn/Art/UI/ui_" + _overlay + ".png", 146, 72, 38, 38);
        _canvas.Text(DawnText.Get("Panel_" + _overlay), 200, 76, 1.65f, DawnCanvas.Ink);
        DrawJournalTab("inventory", "I", 548);
        DrawJournalTab("craft", "C", 682);
        DrawJournalTab("book", "B", 816);
        UiButton(DawnText.Get("Close"), 1012, 75, 128, () => SetOverlay(""));
        _canvas.Box(138, 128, 1004, 1, new col(73, 98, 89));
        if (_overlay == "inventory") DrawInventory();
        else if (_overlay == "craft") DrawCrafting();
        else DrawBook();
        _canvas.Box(138, 601, 1004, 1, new col(73, 98, 89));
        _canvas.Text(DawnText.Get("JournalKeyGuide"), 146, 620, 1, DawnCanvas.Muted);
    }

    private void DrawJournalTab(string panel, string key, int x)
    {
        bool enabled = panel != "book" || _save.BookAcquired;
        _canvas.Button(DawnText.Get("JournalTab_" + panel), x, 75, 125, () => SetOverlay(panel), enabled, shortcut: key);
        if (_overlay == panel) _canvas.Box(x + 10, 111, 105, 3, DawnCanvas.Amber);
    }

    private void PageControls(DawnJournalCursor cursor, int x, int y, int width)
    {
        if (cursor.PageCount < 2) return;
        UiButton(DawnText.Get("PreviousPage"), x, y, 104, () => cursor.ChangePage(-1), cursor.Page > 0);
        _canvas.Text(DawnText.Format("Page", cursor.Page + 1, cursor.PageCount), x + 119, y + 11, 1, DawnCanvas.Muted);
        UiButton(DawnText.Get("NextPage"), x + width - 104, y, 104, () => cursor.ChangePage(1), cursor.Page + 1 < cursor.PageCount);
    }

    private void JournalSelect(DawnJournalCursor cursor, int index, int x, int y, int width, int height, bool empty = false)
    {
        bool selected = index == cursor.Index;
        var point = (MouseSystem.RawPosition - _canvas.Offset) / _canvas.Scale;
        bool over = new rect(x, y, width, height).Contains(point);
        _canvas.Skin(selected ? "slot_selected" : over ? "btn_hover" : empty ? "slot_empty" : "slot", x, y, width, height, .018f);
        if (selected) _canvas.Box(x + 2, y + 7, 3, height - 14, DawnCanvas.Amber);
        _canvas.HitArea(x, y, width, height, () => cursor.Select(index));
    }

    private void JournalRule(string label, int x, int y, int width, bool paper = false)
    {
        _canvas.Text(label, x, y, 1, paper ? PaperInk : DawnCanvas.Muted);
        float start = UiTextWidth(label) + 14;
        if (start < width) _canvas.Box(x + start, y + 9, width - start, 1, paper ? PaperRule : new col(68, 94, 85));
    }

    private void DrawInventory()
    {
        var bag = _sim.Inventory.Capture();
        _bagCursor.SetCount(bag.Slots.Count);
        JournalRule(DawnText.Format("JournalBagCount", bag.Slots.Count(s => s is not null), bag.Slots.Count), 146, 151, 526);
        for (int index = _bagCursor.PageStart; index < _bagCursor.PageEnd; index++)
        {
            int local = index - _bagCursor.PageStart;
            int x = 146 + local % 4 * 134, y = 186 + local / 4 * 92;
            var stack = bag.Slots[index];
            JournalSelect(_bagCursor, index, x, y, 124, 82, stack is null);
            _canvas.Text((index + 1).ToString("00"), x + 10, y + 7, .8f, DawnCanvas.Muted);
            if (stack is null) continue;
            _canvas.ItemIcon(stack.ItemId, x + 39, y + 4, 47, 41);
            _canvas.Text(FitUiText(_catalog.Items[stack.ItemId].Name, 104), x + 10, y + 48);
            _canvas.Text("×" + stack.Amount, x + 10, y + 65, .8f, DawnCanvas.Amber);
        }
        PageControls(_bagCursor, 146, 466, 526);
        JournalRule(DawnText.Get("JournalKeyItems"), 146, 523, 526);
        string[] held = bag.KeyItems.Keys.Select(id => _catalog.Items[id].Name).ToArray();
        UiTextBlock(held.Length == 0 ? DawnText.Get("JournalNoKeys") : string.Join("  /  ", held), 146, 551, 520, 1, DawnCanvas.Ink, 2);
        _canvas.Skin("panel_soft", 696, 149, 441, 442, .018f);
        JournalRule(DawnText.Format("JournalSlot", _bagCursor.Index + 1), 719, 172, 393);
        var selected = bag.Slots.ElementAtOrDefault(_bagCursor.Index);
        if (selected is null)
        {
            _canvas.Picture("Demo/Dawn/Art/UI/ui_inventory.png", 728, 224, 56, 56);
            _canvas.Text(DawnText.Get("JournalEmptySlot"), 806, 237, 1.45f);
            UiTextBlock(DawnText.Get("JournalEmptyHint"), 722, 326, 385, 1, DawnCanvas.Muted);
        }
        else
        {
            var item = _catalog.Items[selected.ItemId];
            _canvas.Skin("slot", 719, 209, 82, 82, .016f);
            _canvas.ItemIcon(item.Id, 730, 220, 60, 60);
            _canvas.Text(FitUiText(item.Name, 292, 1.4f), 816, 220, 1.4f);
            _canvas.Text(DawnText.Format("JournalQuantity", selected.Amount, item.StackLimit), 816, 260, 1, DawnCanvas.Amber);
            JournalRule(DawnText.Get("JournalUsage"), 719, 315, 393);
            UiTextBlock(item.Effect, 719, 342, 393, 1.1f, DawnCanvas.Ink, 2);
            if (selected.Metadata is { } metadata)
                _canvas.Text(DawnText.Format("JournalDurability", metadata.Durability, metadata.MaxDurability), 719, 401, 1, DawnCanvas.Jade);
            else if (item.Source.Length > 0)
                UiTextBlock(DawnText.Format("JournalSource", item.Source), 719, 401, 393, 1, DawnCanvas.Muted, 2);
            var action = BagAction(selected);
            if (action == "JournalConsume" && !CanRecoverHealth)
                _canvas.Text(DawnText.Get(_save.PlayerHP >= 100 ? "JournalFullHealth" : "JournalMealCooldown"), 719, 431, 1, DawnCanvas.Amber);
            if (action.Length != 0)
                UiButton(DawnText.Get(action), 719, 459, 393, InvokeJournalAction, CanUseBagAction(action));
        }
        UiButton(DawnText.Get("ProductionOverview"), 719, 537, 192, () => SetOverlay("production"));
        UiButton(DawnText.Get("EatBerry"), 925, 537, 187, () => EatFromJournal("dawn.berry"), _sim.Inventory.Count("dawn.berry") > 0 && CanRecoverHealth);
    }

    private bool CanRecoverHealth => _save.PlayerHP < 100 && _foodCooldown <= 0;
    private bool CanUseBagAction(string action) => action != "JournalConsume" || CanRecoverHealth;

    private string BagAction(DawnItemStack stack)
    {
        if (_catalog.Devices.Values.Any(device => device.ItemId == stack.ItemId)) return "Place";
        if (stack.InstanceId is not null && (_catalog.Items[stack.ItemId].Category == "weapon" || stack.ItemId == "dawn.glider")) return "Equip";
        if (stack.ItemId is "dawn.berry" or "dawn.healing_paste") return "JournalConsume";
        return "";
    }

    private void EatFromJournal(string item)
    {
        double hp = _save.PlayerHP;
        Eat(item);
        if (_save.PlayerHP > hp)
            Toast(DawnText.Format("JournalRecovered", Math.Ceiling(_save.PlayerHP - hp)), success: true);
    }

    private void InvokeJournalAction()
    {
        if (_overlay == "craft" && _recipeCursor.Index < HandRecipes.Length)
        {
            var recipe = HandRecipes[_recipeCursor.Index];
            var quote = CraftQuote(recipe);
            if (!quote.Success)
            {
                ReportUiAction(quote);
                return;
            }
            var result = _sim.TryCraftHand(recipe.Id);
            _craftQuotes.Clear();
            _lastCraftedRecipe = result.Success ? recipe.Id : null;
            ReportUiAction(result, DawnText.Format("CraftCompleted", _catalog.Items[recipe.Output].Name, recipe.OutputAmount), DawnAudioCue.Craft);
        }
        else if (_overlay == "book" && _researchCursor.Index < Technologies.Length)
        {
            var tech = Technologies[_researchCursor.Index];
            if (!_sim.State.UnlockedTech.Contains(tech.Id))
                ReportUiAction(_sim.TryResearch(tech.Id), DawnText.Format("JournalResearchSuccess", tech.Name), DawnAudioCue.Research);
        }
        else if (_overlay == "inventory" && _sim.Inventory.Capture().Slots.ElementAtOrDefault(_bagCursor.Index) is { } stack)
        {
            string action = BagAction(stack);
            if (!CanUseBagAction(action)) return;
            switch (action)
            {
                case "Place":
                    _placingType = _catalog.Devices.Values.First(device => device.ItemId == stack.ItemId).Id;
                    SetOverlay("");
                    break;
                case "Equip": Equip(stack.InstanceId!); break;
                case "JournalConsume": EatFromJournal(stack.ItemId); break;
            }
        }
    }

    private void DrawCrafting()
    {
        _recipeCursor.SetCount(HandRecipes.Length);
        JournalRule(DawnText.Get("JournalHandRecipes"), 146, 151, 358);
        if (HandRecipes.Length == 0) return;
        for (int index = _recipeCursor.PageStart; index < _recipeCursor.PageEnd; index++)
        {
            var recipe = HandRecipes[index];
            int y = 185 + (index - _recipeCursor.PageStart) * 55;
            JournalSelect(_recipeCursor, index, 146, y, 358, 49);
            _canvas.ItemIcon(recipe.Output, 157, y + 5, 40, 38);
            _canvas.Text(FitUiText(_catalog.Items[recipe.Output].Name, 193), 208, y + 15);
            var quote = CraftQuote(recipe);
            _canvas.Text(DawnText.Get(CraftStatusKey(quote)), 428, y + 15, 1, quote.Success ? DawnCanvas.Jade : DawnCanvas.Amber);
        }
        PageControls(_recipeCursor, 146, 540, 358);
        var active = HandRecipes[_recipeCursor.Index];
        var output = _catalog.Items[active.Output];
        _canvas.Skin("panel_soft", 527, 149, 610, 442, .018f);
        _canvas.Skin("slot", 550, 172, 86, 86, .016f);
        _canvas.ItemIcon(output.Id, 559, 179, 68, 68);
        _canvas.Text(FitUiText(output.Name, 444, 1.5f), 654, 183, 1.5f);
        _canvas.Text(DawnText.Format("JournalYield", active.OutputAmount, _sim.Inventory.Count(output.Id)), 654, 224, 1, DawnCanvas.Jade);
        JournalRule(DawnText.Get("JournalIngredients"), 550, 279, 562);
        int row = 0;
        foreach (var input in active.Inputs)
        {
            int y = 309 + row++ * 42;
            long owned = _sim.Inventory.Count(input.Key);
            _canvas.ItemIcon(input.Key, 552, y, 30, 30);
            _canvas.Text(_catalog.Items[input.Key].Name, 597, y + 5);
            _canvas.Text(DawnText.Format("JournalStock", owned, input.Value), 778, y + 5, 1, DawnCanvas.Ink);
            _canvas.Text(owned >= input.Value ? DawnText.Get("JournalSufficient") : DawnText.Format("JournalShortfall", input.Value - owned),
                982, y + 5, 1, owned >= input.Value ? DawnCanvas.Jade : DawnCanvas.Amber);
        }
        var check = CraftQuote(active);
        string readiness = check.Code == "technology_locked" ? DawnText.Format("RequiresTechnology", _catalog.Technologies[active.RequiredTechnology!].Name)
            : DawnText.Get(check.Success ? "JournalCraftReady" : check.Code == "missing_material" ? "CraftMissing" : "Error_" + check.Code);
        bool justCrafted = _lastCraftedRecipe == active.Id;
        UiTextBlock(justCrafted ? DawnText.Format("JournalNextBatch", readiness) : readiness, 551, 455, 555, 1,
            check.Success ? DawnCanvas.Jade : DawnCanvas.Amber, 2);
        if (justCrafted)
        {
            string receipt = active.Output == "dawn.crude_tool" ? DawnText.Get("JournalToolCrafted")
                : DawnText.Format("CraftCompleted", output.Name, active.OutputAmount);
            UiTextBlock(receipt, 551, 505, 555, 1, DawnCanvas.Jade, 1);
            UiButton(DawnText.Get("JournalReturnWorld"), 912, 539, 200, () => SetOverlay(""));
        }
        UiButton(DawnText.Format("CraftOutputLabel", output.Name, active.OutputAmount), 550, 539, justCrafted ? 346 : 562, InvokeJournalAction, check.Success);
    }

    private readonly Dictionary<string, DawnActionResult> _craftQuotes = new();
    private string? _lastCraftedRecipe;

    private DawnActionResult CraftQuote(DawnRecipeDefinition recipe)
    {
        // Simulation is paused in the journal. Only a craft command or overlay change invalidates the quotes.
        if (!_craftQuotes.TryGetValue(recipe.Id, out var quote))
            _craftQuotes[recipe.Id] = quote = InspectHandRecipe(_catalog, _sim, recipe);
        return quote;
    }

    internal static string CraftStatusKey(DawnActionResult quote) => quote.Success ? "JournalCanCraft" : quote.Code switch
    {
        "technology_locked" => "JournalLocked",
        "missing_material" => "JournalNeedStock",
        "inventory_full" => "JournalBagFull",
        _ => "JournalUnavailable"
    };

    internal static DawnActionResult InspectHandRecipe(DawnCatalog catalog, DawnSimulation simulation, DawnRecipeDefinition recipe)
        => recipe.RequiredTechnology is { } tech && !simulation.State.UnlockedTech.Contains(tech)
            ? DawnActionResult.Fail("technology_locked", DawnText.Get("Error_technology_locked"))
            : DawnInventory.TryPlanExchange(catalog, simulation.Inventory.Capture(), recipe.Inputs,
            new Dictionary<string, long> { [recipe.Output] = recipe.OutputAmount }, out _);


    private void DrawBook()
    {
        _researchCursor.SetCount(Technologies.Length);
        JournalRule(DawnText.Format("JournalStudies", _sim.State.UnlockedTech.Count, Technologies.Length), 146, 151, 358);
        if (Technologies.Length == 0) return;
        for (int index = _researchCursor.PageStart; index < _researchCursor.PageEnd; index++)
        {
            var tech = Technologies[index];
            int y = 185 + (index - _researchCursor.PageStart) * 55;
            JournalSelect(_researchCursor, index, 146, y, 358, 49);
            bool known = _sim.State.UnlockedTech.Contains(tech.Id);
            _canvas.Text(tech.Name, 163, y + 14, 1.12f);
            string listStatus = known ? DawnText.Get("JournalLearned") : DawnText.Format("JournalCost", tech.Cost);
            _canvas.Text(listStatus, 413, y + 15, 1, known ? DawnCanvas.Jade : DawnCanvas.Amber);
        }
        PageControls(_researchCursor, 146, 540, 358);
        var active = Technologies[_researchCursor.Index];
        _canvas.Skin("book_page", 527, 149, 610, 442, .018f);
        _canvas.Text(active.Name, 552, 177, 1.65f, PaperInk);
        _canvas.Text(DawnText.Format("ResearchPoints", _sim.State.TechPoints, _sim.State.XP), 552, 218, 1, PaperInk);
        UiTextBlock(active.Effect, 552, 256, 550, 1.15f, PaperInk, 2);
        JournalRule(DawnText.Get("JournalResearchNeeds"), 552, 317, 556, true);
        int row = 0;
        void Requirement(string label, bool met)
        {
            int y = 349 + row++ * 32;
            _canvas.Picture("Demo/Dawn/Art/UI/" + (met ? "icon_check" : "icon_pin") + ".png", 555, y, 22, 22);
            _canvas.Text(FitUiText(label, 454), 588, y + 2, 1, PaperInk);
            _canvas.Text(DawnText.Get(met ? "JournalMet" : "JournalUnmet"), 1044, y + 2, 1, PaperInk);
        }
        foreach (string prerequisite in active.Prerequisites)
            Requirement(_catalog.Technologies[prerequisite].Name, _sim.State.UnlockedTech.Contains(prerequisite));
        foreach (var condition in active.Visibility)
            Requirement(ConditionCaption(condition), _sim.ConditionMet(condition));
        bool learned = _sim.State.UnlockedTech.Contains(active.Id);
        if (!learned) Requirement(DawnText.Format("JournalPoints", _sim.State.TechPoints, active.Cost), _sim.State.TechPoints >= active.Cost);
        bool canLearn = !learned && active.Prerequisites.All(_sim.State.UnlockedTech.Contains) && active.Visibility.All(_sim.ConditionMet) && _sim.State.TechPoints >= active.Cost;
        string actionLabel = learned ? DawnText.Get("JournalLearned")
            : canLearn ? DawnText.Format("LearnTech", active.Name, active.Cost) : DawnText.Get("JournalResearchBlocked");
        UiButton(actionLabel, 552, 532, 558, InvokeJournalAction, !learned);
    }

    private string ConditionCaption(DawnCondition condition)
    {
        if (condition.EventKind == "key" && _catalog.Items.TryGetValue(condition.Target, out var key))
            return DawnText.Format("JournalPossess", key.Name);
        string target = _catalog.Items.TryGetValue(condition.Target, out var item) ? item.Name
            : _catalog.Regions.ContainsKey(condition.Target) ? DawnText.Get("Region_" + condition.Target) : "";
        long done = _sim.EventCount(condition.EventKind, condition.Target);
        return DawnText.Format("JournalEvent_" + condition.EventKind, target, Math.Min(done, condition.Count), condition.Count);
    }
}

internal sealed class DawnJournalCursor
{
    public int PageSize { get; }
    public int Columns { get; }
    public int Index { get; private set; }
    public int Count { get; private set; }
    public int Page => Index / PageSize;
    public int PageCount => Math.Max(1, (Count + PageSize - 1) / PageSize);
    public int PageStart => Page * PageSize;
    public int PageEnd => Math.Min(Count, PageStart + PageSize);

    public DawnJournalCursor(int pageSize, int columns) => (PageSize, Columns) = (pageSize, columns);
    public void SetCount(int count) { Count = count; Select(Index); }
    public void Select(int index) => Index = Math.Clamp(index, 0, Math.Max(0, Count - 1));
    public void Move(int delta) => Select(Index + delta);
    public void ChangePage(int delta)
    {
        int next = Page + delta;
        if (next >= 0 && next < PageCount) Select(next * PageSize);
    }
}
