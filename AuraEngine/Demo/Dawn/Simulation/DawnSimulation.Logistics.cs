using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Simulation;

public sealed partial class DawnSimulation
{
    public DawnActionResult TryCreateLink(string linkId, string sourceId, string targetId, string itemId)
    {
        if (string.IsNullOrWhiteSpace(linkId) || this.State.Links.ContainsKey(linkId)) return DawnActionResult.Fail("duplicate_id", "物流通路编号无效或重复。");
        if (sourceId == targetId || !this.State.Devices.TryGetValue(sourceId, out var source) || !this.State.Devices.TryGetValue(targetId, out var target))
            return DawnActionResult.Fail("invalid_endpoint", "物流需要两个不同的有效装置。");
        if (source.AreaId != target.AreaId) return DawnActionResult.Fail("different_area", "物流不能跨场景连接。");
        if (!this._catalog.Items.ContainsKey(itemId) || this._catalog.Items[itemId].Critical || this._catalog.Devices[source.TypeId].OutputPorts == 0 || this._catalog.Devices[target.TypeId].InputPorts == 0)
            return DawnActionResult.Fail("no_port", "物品或物流端口无效。");
        if (!this.SourceCompatible(source, itemId) || !this.TargetCompatible(target, itemId))
            return DawnActionResult.Fail("incompatible_item", "输出与输入物品不兼容；请先选择配方或木箱输出筛选。");
        this.State.Links.Add(linkId, new() { Id = linkId, SourceId = sourceId, TargetId = targetId, ItemId = itemId });
        this.RecordGameplayEvent("created_valid_link");
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryTakeLinkBuffer(string linkId, long amount = long.MaxValue) => this.State.Links.TryGetValue(linkId, out var link)
        ? this.TakeBuffer(link.Buffer, amount) : DawnActionResult.Fail("invalid_link", "物流通路不存在。");

    public DawnActionResult TryTakeChestItem(string deviceId, string itemId, long amount = long.MaxValue)
    {
        if (!this.State.Devices.TryGetValue(deviceId, out var device) || device.TypeId != "dawn.device.chest")
            return DawnActionResult.Fail("invalid_device", "木箱不存在。");
        if (!this._catalog.Items.TryGetValue(itemId, out var item) || item.Critical)
            return DawnActionResult.Fail("invalid_input", "木箱物品无效。");
        return device.ChestStock.TryGetValue(itemId, out var buffer)
            ? this.TakeBuffer(buffer, amount) : DawnActionResult.Fail("empty", "箱中没有这种物品。");
    }

    public DawnActionResult TryDismantleLink(string linkId)
    {
        if (!this.State.Links.TryGetValue(linkId, out var link)) return DawnActionResult.Fail("invalid_link", "物流通路不存在。");
        var before = this.Inventory.Capture();
        var result = DawnInventory.TryPlanExchange(this._catalog, before, Empty, link.Buffer.Amount > 0 ? Amounts(link.Buffer.ItemId, link.Buffer.Amount) : Empty, out var planned);
        if (!result.Success) return result;
        RestoreReturnedInstances(before, planned!, link.Buffer.Lots.Where(l => l.InstanceId is not null).Select(l => new DawnItemStack
            { ItemId = link.Buffer.ItemId, Amount = 1, InstanceId = l.InstanceId, Metadata = l.Metadata?.Clone() }));
        this.Inventory.Restore(planned!);
        this.State.Links.Remove(linkId);
        return DawnActionResult.Ok();
    }

    private DawnActionResult TakeBuffer(DawnBufferState buffer, long requested)
    {
        if (requested <= 0) return DawnActionResult.Fail("invalid_count", "取出数量无效。");
        if (buffer.Amount <= 0) return DawnActionResult.Fail("empty", "这里没有可取出的物品。");
        string itemId = buffer.ItemId;
        long low = 0, high = Math.Min(requested, buffer.Amount);
        var snapshot = this.Inventory.Capture();
        while (low < high)
        {
            long mid = low + (high - low + 1) / 2;
            var plan = DawnInventory.TryPlanExchange(this._catalog, snapshot, Empty, Amounts(itemId, mid), out _);
            if (plan.Success) low = mid; else high = mid - 1;
        }
        if (low == 0) return DawnActionResult.Fail("inventory_full", "背包没有可用空间。");
        var result = DawnInventory.TryPlanExchange(this._catalog, snapshot, Empty, Amounts(itemId, low), out var planned);
        if (!result.Success) return result;
        long toMove = low;
        var instances = new List<DawnItemStack>();
        foreach (var lot in buffer.Lots)
        {
            if (toMove <= 0) break;
            long taking = Math.Min(toMove, lot.Amount);
            if (lot.InstanceId is not null) instances.Add(new() { ItemId = itemId, Amount = 1, InstanceId = lot.InstanceId, Metadata = lot.Metadata?.Clone() });
            toMove -= taking;
        }
        RestoreReturnedInstances(snapshot, planned!, instances);
        this.Inventory.Restore(planned!);
        buffer.Take(low); // Hand-carrying intentionally removes automation provenance.
        return DawnActionResult.Ok(low);
    }

    private void PumpLogistics()
    {
        foreach (var source in this.State.Devices.Values.OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            var buffer = this.SourceBuffer(source);
            if (buffer is null || buffer.Amount == 0) continue;
            // A recipe change can invalidate a receiver while its link still holds cargo.
            var links = this.State.Links.Values.Where(l => l.SourceId == source.Id && l.ItemId == buffer.ItemId
                    && this.State.Devices.TryGetValue(l.TargetId, out var target) && this.TargetCompatible(target, l.ItemId))
                .OrderBy(l => l.Id, StringComparer.Ordinal).ToList();
            if (links.Count == 0) continue;
            int first = Math.Abs(source.OutputRoundRobin % links.Count);
            for (int i = 0; i < links.Count && buffer.Amount > 0; i++)
            {
                int index = (first + i) % links.Count;
                var link = links[index];
                long moved = Math.Min(buffer.Amount, 64 - link.Buffer.Amount);
                if (moved <= 0) continue;
                string itemId = buffer.ItemId;
                foreach (var lot in buffer.Take(moved)) link.Buffer.Add(itemId, lot.Amount, lot.Trace, lot.InstanceId, lot.Metadata);
                source.OutputRoundRobin = (index + 1) % links.Count;
            }
        }
        foreach (var link in this.State.Links.Values.OrderBy(l => l.Id, StringComparer.Ordinal))
        {
            if (link.Buffer.Amount == 0 || !this.State.Devices.TryGetValue(link.TargetId, out var target)) continue;
            long moved = Math.Min(link.Buffer.Amount, this.InputFree(target, link.ItemId));
            if (moved <= 0) continue;
            this.AddInput(target, link.ItemId, link.Buffer.Take(moved));
        }
    }

    private bool SourceCompatible(DawnDeviceState source, string itemId) => source.TypeId == "dawn.device.chest"
        ? source.ChestOutputFilter == itemId
        : source.RecipeId is not null && this._catalog.Recipes.TryGetValue(source.RecipeId, out var recipe) && recipe.Output == itemId;

    private bool TargetCompatible(DawnDeviceState target, string itemId) => target.TypeId == "dawn.device.chest"
        || target.RecipeId is not null && this._catalog.Recipes.TryGetValue(target.RecipeId, out var recipe) && recipe.Inputs.ContainsKey(itemId);

    private DawnBufferState? SourceBuffer(DawnDeviceState device)
    {
        if (device.TypeId != "dawn.device.chest") return device.Output;
        if (device.ChestOutputFilter is null) return null;
        return device.ChestStock.GetValueOrDefault(device.ChestOutputFilter);
    }

    private const long ManualInputBatchCapacity = 64;

    private static long ManualInputCapacity(long unitsPerBatch) =>
        unitsPerBatch > long.MaxValue / ManualInputBatchCapacity ? long.MaxValue : unitsPerBatch * ManualInputBatchCapacity;

    private long InputFree(DawnDeviceState device, string itemId, bool manualBatch = false)
    {
        if (!this.TargetCompatible(device, itemId)) return 0;
        if (device.TypeId == "dawn.device.chest")
        {
            int stackLimit = this._catalog.Items[itemId].StackLimit;
            long amount = device.ChestStock.GetValueOrDefault(itemId)?.Amount ?? 0;
            long used = device.ChestStock.Sum(p => (p.Value.Amount + this._catalog.Items[p.Key].StackLimit - 1) / this._catalog.Items[p.Key].StackLimit);
            long tailCapacity = amount == 0 || amount % stackLimit == 0 ? 0 : stackLimit - amount % stackLimit;
            return Math.Max(0, (24 - used) * stackLimit + tailCapacity);
        }
        var recipe = this._catalog.Recipes[device.RecipeId!];
        long units = recipe.Inputs[itemId];
        // Automatic links fill the next batch. Players may load a larger queue by hand.
        long capacity = manualBatch ? ManualInputCapacity(units) : units;
        return Math.Max(0, capacity - (device.Inputs.GetValueOrDefault(itemId)?.Amount ?? 0));
    }

    private void AddInput(DawnDeviceState device, string itemId, IEnumerable<DawnMaterialLot> lots)
    {
        var ports = device.TypeId == "dawn.device.chest" ? device.ChestStock : device.Inputs;
        if (!ports.TryGetValue(itemId, out var buffer)) ports.Add(itemId, buffer = new());
        foreach (var lot in lots) buffer.Add(itemId, lot.Amount, lot.Trace, lot.InstanceId, lot.Metadata);
    }

    private static void RestoreReturnedInstances(DawnInventorySnapshot before, DawnInventorySnapshot planned, IEnumerable<DawnItemStack> instances)
    {
        var originalIds = before.Slots.Where(s => s?.InstanceId is not null).Select(s => s!.InstanceId!).ToHashSet(StringComparer.Ordinal);
        var available = planned.Slots.Where(s => s?.InstanceId is not null && !originalIds.Contains(s.InstanceId)).Select(s => s!).ToList();
        foreach (var instance in instances)
        {
            var target = available.FirstOrDefault(s => s.ItemId == instance.ItemId)
                ?? throw new InvalidOperationException("An atomic item refund did not reserve an instance slot.");
            target.InstanceId = instance.InstanceId;
            target.Metadata = instance.Metadata?.Clone();
            available.Remove(target);
        }
    }
}
