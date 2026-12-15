using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AuraEngine.Demo.Dawn.Simulation;

/// <summary>Deterministic candidate mechanics. All frame durations passed here are seconds.</summary>
public sealed partial class DawnSimulation
{
    public const double FixedStepSeconds = 0.1;
    public const double EnergyCapacity = 100;
    public const double CollectorRadius = 12;
    public const double BatteryCapacity = 120;
    private static readonly IReadOnlyDictionary<string, long> Empty = new Dictionary<string, long>();
    private readonly DawnCatalog _catalog;
    public IDawnInventory Inventory { get; }
    public DawnSimulationState State { get; private set; } = new();

    public DawnSimulation(DawnCatalog catalog, IDawnInventory inventory, DawnSimulationState? state = null)
    {
        this._catalog = catalog;
        this.Inventory = inventory;
        catalog.Validate();
        if (state is not null) this.RestoreState(state);
        else this.State.Inventory = inventory.Capture();
    }

    public DawnActionResult TryCraftHand(string recipeId)
    {
        if (!this._catalog.Recipes.TryGetValue(recipeId, out var recipe) || recipe.Station != "hand")
            return DawnActionResult.Fail("invalid_recipe", "这不是手工配方。");
        if (!this.RecipeUnlocked(recipe)) return DawnActionResult.Fail("technology_locked", "请先在无字书中学习所需科技。");
        var result = this.Inventory.TryExchange(recipe.Inputs, Amounts(recipe.Output, recipe.OutputAmount));
        if (!result.Success) return result;
        this.RecordCraft(recipe.Output, recipe.OutputAmount, false, false);
        return DawnActionResult.Ok(recipe.OutputAmount);
    }

    public DawnActionResult CheckPlaceDevice(string typeId, string instanceId, int x, int y, string regionId,
        string areaId = "dawn.surface", bool onCopperDeposit = false)
    {
        if (!this._catalog.Devices.TryGetValue(typeId, out var type) || !this._catalog.Regions.ContainsKey(regionId) || string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(areaId))
            return DawnActionResult.Fail("invalid_device", "装置类型、区域或实例编号无效。");
        if (this.State.Devices.ContainsKey(instanceId)) return DawnActionResult.Fail("duplicate_id", "装置编号已存在。");
        var recipe = this._catalog.Recipes.Values.FirstOrDefault(r => r.Station == "hand" && r.Output == type.ItemId);
        if (recipe is not null && !this.RecipeUnlocked(recipe)) return DawnActionResult.Fail("technology_locked", "装置科技尚未解锁。");
        if (typeId == "dawn.device.miner" && !onCopperDeposit) return DawnActionResult.Fail("requires_ore", "矿机需要放在铜矿脉上。");
        foreach (var other in this.State.Devices.Values.Where(d => d.AreaId == areaId))
        {
            var otherType = this._catalog.Devices[other.TypeId];
            if ((long)x < (long)other.X + otherType.Width && (long)x + type.Width > other.X && (long)y < (long)other.Y + otherType.Height && (long)y + type.Height > other.Y)
                return DawnActionResult.Fail("occupied", "装置占地重叠。");
        }
        return DawnInventory.TryPlanExchange(this._catalog, this.Inventory.Capture(), Amounts(type.ItemId, 1), Empty, out _);
    }

    public DawnActionResult TryPlaceDevice(string typeId, string instanceId, int x, int y, string regionId,
        string areaId = "dawn.surface", bool onCopperDeposit = false)
    {
        var check = this.CheckPlaceDevice(typeId, instanceId, x, y, regionId, areaId, onCopperDeposit);
        if (!check.Success) return check;
        var type = this._catalog.Devices[typeId];
        var packed = this.Inventory.Capture().Slots.FirstOrDefault(s => s?.ItemId == type.ItemId);
        var result = this.Inventory.TryExchange(Amounts(type.ItemId, 1), Empty);
        if (!result.Success) return result;
        this.State.Devices.Add(instanceId, new()
        {
            Id = instanceId, TypeId = typeId, X = x, Y = y, RegionId = regionId, AreaId = areaId,
            EquipmentInstanceId = packed?.InstanceId ?? instanceId,
            Durability = packed?.Metadata?.Durability ?? type.Durability, MaxDurability = packed?.Metadata?.MaxDurability ?? type.Durability,
            EarthTuned = packed?.Metadata?.TuningId == "dawn.tuning.earth",
            Status = typeId == "dawn.device.chest" ? DawnDeviceStatus.Storage : DawnDeviceStatus.NoRecipe
        });
        return DawnActionResult.Ok(1);
    }

    public DawnActionResult TrySetRecipe(string deviceId, string recipeId)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || !this._catalog.Recipes.TryGetValue(recipeId, out var recipe) || recipe.Station != device.TypeId)
            return DawnActionResult.Fail("invalid_recipe", "这个装置无法使用该配方。");
        if (!this.RecipeUnlocked(recipe)) return DawnActionResult.Fail("technology_locked", "配方科技尚未解锁。");
        if (device.RecipeId == recipeId) return DawnActionResult.Ok();
        if (device.Output.Amount > 0 && device.Output.ItemId != recipe.Output)
            return DawnActionResult.Fail("output_not_empty", "请先取空旧配方输出。");
        var refund = device.Inputs.ToDictionary(x => x.Key, x => x.Value.Amount, StringComparer.Ordinal);
        var result = this.Inventory.TryExchange(Empty, refund);
        if (!result.Success) return result;
        device.RecipeId = recipeId;
        device.ProgressSeconds = 0;
        device.Inputs = recipe.Inputs.ToDictionary(x => x.Key, _ => new DawnBufferState(), StringComparer.Ordinal);
        device.Status = DawnDeviceStatus.MissingInputs;
        return DawnActionResult.Ok();
    }

    public DawnActionResult TrySetProductionMode(string deviceId, bool continuous, long remainingBatches = 1)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || remainingBatches < 0)
            return DawnActionResult.Fail("invalid_mode", "生产次数无效。");
        device.Continuous = continuous;
        device.RemainingBatches = remainingBatches;
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryFeedDevice(string deviceId, string itemId, long amount)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || amount <= 0 || !this._catalog.Items.ContainsKey(itemId) || this._catalog.Items[itemId].Critical)
            return DawnActionResult.Fail("invalid_input", "输入无效。");
        long capacity = this.InputFree(device, itemId);
        if (amount > capacity) return DawnActionResult.Fail("port_full", "输入空间不足。");
        var result = this.FeedDeviceInputs(device, Amounts(itemId, amount));
        return result.Success ? DawnActionResult.Ok(amount) : result;
    }

    internal long AvailableManualFeedBatches(DawnDeviceState device, DawnRecipeDefinition recipe)
    {
        if (recipe.Inputs.Count == 0 || !this.RecipeUnlocked(recipe)) return 0;
        long batches = ManualInputBatchCapacity;
        foreach (var (item, units) in recipe.Inputs)
        {
            if (this._catalog.Items[item].Critical) return 0;
            long available = Math.Min(this.Inventory.Count(item), this.InputFree(device, item, manualBatch: true));
            batches = Math.Min(batches, available / units);
        }
        return batches;
    }

    internal DawnActionResult TryFeedDeviceBatches(string deviceId, string recipeId, long batches, bool completePartialBatch = false)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || device.RecipeId != recipeId ||
            !this._catalog.Recipes.TryGetValue(recipeId, out var recipe) || recipe.Inputs.Count == 0)
            return DawnActionResult.Fail("invalid_recipe", "请先选择有效的生产配方。");
        if (!this.RecipeUnlocked(recipe)) return DawnActionResult.Fail("technology_locked", "配方科技尚未解锁。");
        if (batches <= 0 || (completePartialBatch && batches != 1))
            return DawnActionResult.Fail("invalid_input", "投料份数无效。");

        var amounts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (item, units) in recipe.Inputs)
        {
            if (this._catalog.Items[item].Critical) return DawnActionResult.Fail("invalid_input", "关键物品不能投料。");
            if (completePartialBatch)
            {
                long stored = device.Inputs.GetValueOrDefault(item)?.Amount ?? 0;
                if (stored < units) amounts.Add(item, units - stored);
                continue;
            }
            if (batches > this.InputFree(device, item, manualBatch: true) / units)
                return DawnActionResult.Fail("port_full", "输入空间不足。");
            amounts.Add(item, units * batches);
        }
        if (amounts.Count == 0) return DawnActionResult.Fail("invalid_input", "当前批次已备齐材料。");

        var result = this.FeedDeviceInputs(device, amounts);
        return result.Success ? DawnActionResult.Ok(batches) : result;
    }

    private DawnActionResult FeedDeviceInputs(DawnDeviceState device, IReadOnlyDictionary<string, long> amounts)
    {
        DawnInventorySnapshot? snapshot = null;
        var inputs = new Dictionary<string, List<DawnMaterialLot>>(StringComparer.Ordinal);
        foreach (var (item, amount) in amounts)
        {
            if (this._catalog.Items[item].StackLimit == 1)
            {
                snapshot ??= this.Inventory.Capture();
                inputs.Add(item, snapshot.Slots.Where(stack => stack?.ItemId == item)
                    .Take((int)Math.Min(amount, snapshot.Slots.Count))
                    .Select(stack => new DawnMaterialLot { Amount = 1, InstanceId = stack!.InstanceId, Metadata = stack.Metadata?.Clone() }).ToList());
            }
            else
            {
                inputs.Add(item, [new() { Amount = amount, Trace = DawnMaterialTrace.None }]);
            }
        }
        var result = this.Inventory.TryExchange(amounts, Empty);
        if (!result.Success) return result;
        foreach (var (item, lots) in inputs) this.AddInput(device, item, lots);
        return result;
    }

    public DawnActionResult TryTakeOutput(string deviceId, long amount = long.MaxValue)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device)) return DawnActionResult.Fail("invalid_device", "装置不存在。");
        var buffer = this.SourceBuffer(device);
        return buffer is null ? DawnActionResult.Fail("empty", "输出为空或木箱尚未选择筛选。") : this.TakeBuffer(buffer, amount);
    }

    public DawnActionResult TrySetChestFilter(string deviceId, string itemId)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || device.TypeId != "dawn.device.chest" || !this._catalog.Items.ContainsKey(itemId) || this._catalog.Items[itemId].Critical)
            return DawnActionResult.Fail("invalid_filter", "木箱输出筛选无效。");
        if (this.State.Links.Values.Any(l => l.SourceId == deviceId && l.ItemId != itemId && l.Buffer.Amount > 0))
            return DawnActionResult.Fail("buffer_not_empty", "旧物品仍在输出通路中，请先取空。");
        if (device.Output.Amount > 0 && device.Output.ItemId != itemId)
            return DawnActionResult.Fail("output_not_empty", "请先取空旧输出。");
        device.ChestOutputFilter = itemId;
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryRepairDevice(string deviceId)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device)) return DawnActionResult.Fail("invalid_device", "装置不存在。");
        if (device.Durability >= device.MaxDurability) return DawnActionResult.Fail("already_repaired", "装置无需维修。");
        var result = this.Inventory.TryExchange(Amounts("dawn.copper_ingot", 1), Empty);
        if (!result.Success) return result;
        double restored = this.State.UnlockedTech.Contains("dawn.tech.earth") ? 75 : 50;
        device.Durability = Math.Min(device.MaxDurability, device.Durability + restored);
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryTunePackedDeviceWithEarth(string instanceId)
    {
        var before = this.Inventory.Capture();
        var packed = before.Slots.FirstOrDefault(s => s?.InstanceId == instanceId);
        if (packed is null || !this._catalog.Devices.Values.Any(d => d.ItemId == packed.ItemId && d.Id is not "dawn.device.spirit_collector" and not "dawn.device.chest"))
            return DawnActionResult.Fail("invalid_device", "请先拆回背包中的生产装置。");
        if (packed.Metadata?.TuningId is not null and not "dawn.tuning.none") return DawnActionResult.Fail("already_tuned", "每个实例只能调校一次。");
        var result = DawnInventory.TryPlanExchange(this._catalog, before, Amounts("dawn.stone", 4), Empty, out var planned);
        if (!result.Success) return result;
        var target = planned!.Slots.First(s => s?.InstanceId == instanceId)!;
        target.Metadata ??= new();
        target.Metadata.TuningId = "dawn.tuning.earth";
        target.Metadata.Durability *= 1.25;
        target.Metadata.MaxDurability *= 1.25;
        this.Inventory.Restore(planned!);
        return DawnActionResult.Ok();
    }

    /// <summary>A one-session preview, not an authorization across restored worlds.</summary>
    public sealed class CollectorDismantleQuote
    {
        internal CollectorDismantleQuote(DawnSimulation owner, DawnDeviceState device, string snapshot, double storedEnergy)
        { Owner = owner; Device = device; DeviceId = device.Id; Snapshot = snapshot; StoredEnergy = storedEnergy; }
        internal DawnSimulation Owner { get; }
        internal DawnDeviceState Device { get; }
        internal string Snapshot { get; }
        public string DeviceId { get; }
        public double StoredEnergy { get; }
    }

    private string DismantleSnapshot(DawnDeviceState device) => JsonSerializer.Serialize(new
    {
        Device = device,
        Inventory = this.Inventory.Capture(),
        Pool = this.State.EnergyPools.GetValueOrDefault(device.AreaId),
        Links = this.State.Links.Values.Where(l => l.SourceId == device.Id || l.TargetId == device.Id)
            .OrderBy(l => l.Id, StringComparer.Ordinal).ToArray()
    });

    public CollectorDismantleQuote? QuoteCollectorDismantle(string deviceId)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || device.TypeId != "dawn.device.spirit_collector") return null;
        double stored = this.State.EnergyPools.GetValueOrDefault(device.AreaId)?.Stored ?? 0;
        return new(this, device, this.DismantleSnapshot(device), stored);
    }

    public DawnActionResult TryDismantleDevice(string deviceId, CollectorDismantleQuote? confirmation = null)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device)) return DawnActionResult.Fail("invalid_device", "装置不存在。");
        if (confirmation is not null && (!ReferenceEquals(confirmation.Owner, this) || !ReferenceEquals(confirmation.Device, device)
            || confirmation.Snapshot != this.DismantleSnapshot(device)))
            return DawnActionResult.Fail("dismantle_changed", "装置或相关物品和存能已变化，请重新确认。");
        if (device.TypeId == "dawn.device.spirit_collector" && confirmation is null)
            return DawnActionResult.Fail("dismantle_confirmation_required", "拆除集灵塔会清空当前场景的设备存能，请先确认。");
        var linked = this.State.Links.Values.Where(l => l.SourceId == deviceId || l.TargetId == deviceId).ToList();
        var refund = Amounts(this._catalog.Devices[device.TypeId].ItemId, 1);
        foreach (var input in device.Inputs.Values.Concat(device.ChestStock.Values).Append(device.Output))
            if (input.Amount > 0) refund[input.ItemId] = refund.GetValueOrDefault(input.ItemId) + input.Amount;
        foreach (var link in linked)
            if (link.Buffer.Amount > 0) refund[link.Buffer.ItemId] = refund.GetValueOrDefault(link.Buffer.ItemId) + link.Buffer.Amount;
        var before = this.Inventory.Capture();
        var result = DawnInventory.TryPlanExchange(this._catalog, before, Empty, refund, out var planned);
        if (!result.Success) return result;
        var instances = new List<DawnItemStack> { new()
        {
            ItemId = this._catalog.Devices[device.TypeId].ItemId, Amount = 1, InstanceId = device.EquipmentInstanceId,
            Metadata = new() { Durability = device.Durability, MaxDurability = device.MaxDurability, TuningId = device.EarthTuned ? "dawn.tuning.earth" : "dawn.tuning.none" }
        } };
        foreach (var buffer in device.Inputs.Values.Concat(device.ChestStock.Values).Append(device.Output).Concat(linked.Select(l => l.Buffer)))
            instances.AddRange(buffer.Lots.Where(l => l.InstanceId is not null).Select(l => new DawnItemStack { ItemId = buffer.ItemId, Amount = 1, InstanceId = l.InstanceId, Metadata = l.Metadata?.Clone() }));
        RestoreReturnedInstances(before, planned!, instances);
        this.Inventory.Restore(planned!);
        foreach (var link in linked) this.State.Links.Remove(link.Id);
        this.State.Devices.Remove(deviceId);
        if (device.TypeId == "dawn.device.spirit_collector" && this.State.EnergyPools.TryGetValue(device.AreaId, out var pool)) pool.Stored = 0;
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryResearch(string technologyId)
    {
        if (!this._catalog.Technologies.TryGetValue(technologyId, out var technology)) return DawnActionResult.Fail("invalid_technology", "科技不存在。");
        if (this.State.UnlockedTech.Contains(technologyId)) return DawnActionResult.Fail("already_learned", "已经学习该科技。");
        if (!technology.Prerequisites.All(this.State.UnlockedTech.Contains) || !technology.Visibility.All(this.ConditionMet))
            return DawnActionResult.Fail("prerequisite", "尚未达成科技前置条件。");
        if (this.State.TechPoints < technology.Cost) return DawnActionResult.Fail("insufficient_points", "科技点不足。");
        this.State.TechPoints -= technology.Cost;
        this.State.UnlockedTech.Add(technologyId);
        return DawnActionResult.Ok();
    }

    public DawnActionResult GrantKeyItem(string itemId)
    {
        if (!this._catalog.Items.TryGetValue(itemId, out var item) || !item.Critical) return DawnActionResult.Fail("invalid_key", "不是关键物品。");
        if (this.State.GrantedUniqueKeys.Contains(itemId)) return DawnActionResult.Fail("already_claimed", "该关键物品已经领取。");
        var result = this.Inventory.TryExchange(Empty, Amounts(itemId, 1));
        if (!result.Success) return result;
        this.State.GrantedUniqueKeys.Add(itemId);
        this.Increment("key", itemId, 1);
        this.EvaluateQuests();
        return DawnActionResult.Ok(1);
    }

    public DawnActionResult TryConsumeKeyItem(string itemId)
    {
        if (!this._catalog.Items.TryGetValue(itemId, out var item) || !item.Critical) return DawnActionResult.Fail("invalid_key", "不是关键物品。");
        var result = this.Inventory.TryExchange(Amounts(itemId, 1), Empty);
        if (!result.Success) return result;
        this.RecordGameplayEvent("consumed", itemId);
        return DawnActionResult.Ok(1);
    }

    public void RecordGather(string itemId, long amount)
    {
        if (!this._catalog.Items.ContainsKey(itemId) || amount <= 0) throw new ArgumentException("Invalid gather event.");
        bool first = this.EventCount("gathered", itemId) == 0;
        this.Increment("gathered", itemId, amount);
        this.AddXP(first ? 5 : 1);
        this.EvaluateQuests();
    }

    public void RecordDiscovery(string regionId, bool isIsland)
    {
        if (!this._catalog.Regions.ContainsKey(regionId)) throw new ArgumentException("Unknown region.");
        bool first = this.EventCount("discovered", regionId) == 0;
        this.Increment("discovered", regionId, 1);
        if (first && isIsland) this.AddXP(15);
        this.EvaluateQuests();
    }

    public void RecordGameplayEvent(string kind, string target = "", long count = 1)
    {
        if (string.IsNullOrWhiteSpace(kind) || count <= 0) throw new ArgumentException("Invalid gameplay event.");
        bool first = this.EventCount(kind, target) == 0;
        if (kind == "killed" && target == "dawn.enemy.guardian" && !first) return;
        this.Increment(kind, target, count);
        if (kind == "killed") this.AddXP(first ? 15 : 3);
        this.EvaluateQuests();
    }

    public long EventCount(string kind, string target = "") => this.State.EventCounts.GetValueOrDefault(EventKey(kind, target));
    public bool ConditionMet(DawnCondition condition) => condition.EventKind switch
    {
        "key" => this.Inventory.Count(condition.Target) >= condition.Count,
        "connected_chain" => condition.Count == 1 && this.HasConnectedChain(condition.Target),
        _ => this.EventCount(condition.EventKind, condition.Target) >= condition.Count
    };

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        this.State.StepRemainder += seconds;
        while (this.State.StepRemainder + 1e-9 >= FixedStepSeconds)
        {
            this.State.StepRemainder = Math.Max(0, this.State.StepRemainder - FixedStepSeconds);
            // Keep the 0.1 s clock on its tick grid so whole-second samples never fall into the previous second.
            this.State.ElapsedSeconds = Math.Round(this.State.ElapsedSeconds + FixedStepSeconds, 1);
            this.Step(FixedStepSeconds);
        }
    }

    public DawnSimulationState CaptureState()
    {
        this.RefreshConnectedChainHistory();
        this.State.Inventory = this.Inventory.Capture();
        return Clone(this.State);
    }

    public void RestoreState(DawnSimulationState snapshot)
    {
        this.ValidateState(snapshot);
        var candidate = Clone(snapshot);
        this.ValidateState(candidate);
        this.Inventory.Restore(candidate.Inventory);
        this.State = candidate;
    }

    private static DawnSimulationState Clone(DawnSimulationState state) => JsonSerializer.Deserialize<DawnSimulationState>(JsonSerializer.Serialize(state))
        ?? throw new InvalidDataException("Could not clone Dawn state.");

    private bool RecipeUnlocked(DawnRecipeDefinition recipe) => recipe.RequiredTechnology is null || this.State.UnlockedTech.Contains(recipe.RequiredTechnology);
    private static Dictionary<string, long> Amounts(string itemId, long amount) => new(StringComparer.Ordinal) { [itemId] = amount };
    private static string EventKey(string kind, string target) => kind + ":" + target;
    private void Increment(string kind, string target, long amount) => this.State.EventCounts[EventKey(kind, target)] = checked(this.EventCount(kind, target) + amount);

    private void AddXP(long amount)
    {
        long previousLevel = this.State.XP / 25;
        this.State.XP = checked(this.State.XP + amount);
        this.State.TechPoints += this.State.XP / 25 - previousLevel;
    }

    private void RecordCraft(string itemId, long amount, bool deviceBatch, bool automated)
    {
        bool first = this.EventCount("crafted", itemId) == 0;
        this.Increment("crafted", itemId, amount);
        if (first) this.AddXP(10);
        if (deviceBatch)
        {
            this.Increment("device_completed_batch", string.Empty, 1);
            if (this.EventCount("device_completed_batch") % 5 == 0) this.AddXP(1);
        }
        if (automated)
        {
            bool firstAutomation = this.EventCount("automation_first") == 0;
            this.Increment("automation", itemId, amount);
            if (firstAutomation) { this.Increment("automation_first", string.Empty, 1); this.AddXP(20); }
        }
        this.EvaluateQuests();
    }

    private void EvaluateQuests()
    {
        this.RefreshConnectedChainHistory();
        bool changed;
        do
        {
            changed = false;
            foreach (var quest in this._catalog.Quests.Values.OrderBy(q => q.Id, StringComparer.Ordinal))
            {
                if (this.State.CompletedQuests.Contains(quest.Id) || (quest.Prerequisite is not null && !this.State.CompletedQuests.Contains(quest.Prerequisite)) || !quest.Conditions.All(this.ConditionMet)) continue;
                this.State.CompletedQuests.Add(quest.Id);
                this.State.TechPoints += quest.RewardTechPoints;
                changed = true;
            }
        } while (changed);
    }
}
