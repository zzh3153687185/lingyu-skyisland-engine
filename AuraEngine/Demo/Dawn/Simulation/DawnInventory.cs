using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Simulation;

/// <summary>Headless implementation and atomic planner shared with the real player-inventory adapter.</summary>
public sealed class DawnInventory : IDawnInventory
{
    private readonly DawnCatalog _catalog;
    private DawnInventorySnapshot _snapshot;

    public DawnInventory(DawnCatalog catalog, int slotCount = 24)
    {
        if (slotCount <= 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
        this._catalog = catalog;
        this._snapshot = new() { Slots = Enumerable.Repeat<DawnItemStack?>(null, slotCount).ToList() };
    }

    public long Count(string itemId) => this._snapshot.Slots.Where(x => x?.ItemId == itemId).Sum(x => x!.Amount) + this._snapshot.KeyItems.GetValueOrDefault(itemId);
    public DawnInventorySnapshot Capture() => Clone(this._snapshot);

    public DawnActionResult TryExchange(IReadOnlyDictionary<string, long> consume, IReadOnlyDictionary<string, long> produce)
    {
        var result = TryPlanExchange(this._catalog, this._snapshot, consume, produce, out var planned);
        if (result.Success) this._snapshot = planned!;
        return result;
    }

    public void Restore(DawnInventorySnapshot snapshot)
    {
        ValidateSnapshot(this._catalog, snapshot);
        this._snapshot = Clone(snapshot);
    }

    public static DawnActionResult TryPlanExchange(DawnCatalog catalog, DawnInventorySnapshot before,
        IReadOnlyDictionary<string, long> consume, IReadOnlyDictionary<string, long> produce, out DawnInventorySnapshot? after)
    {
        after = null;
        try { ValidateSnapshot(catalog, before); }
        catch (InvalidDataException exception) { return DawnActionResult.Fail("invalid_inventory", exception.Message); }
        if (consume.Concat(produce).Any(x => x.Value < 0 || !catalog.Items.ContainsKey(x.Key)))
            return DawnActionResult.Fail("invalid_item", "物品或数量无效。");
        var planned = Clone(before);
        foreach (var input in consume)
        {
            if (input.Value == 0) continue;
            long total = planned.Slots.Where(x => x?.ItemId == input.Key).Sum(x => x!.Amount) + planned.KeyItems.GetValueOrDefault(input.Key);
            if (total < input.Value) return DawnActionResult.Fail("missing_material", $"材料不足：{catalog.Items[input.Key].Name}");
            long remaining = input.Value;
            if (catalog.Items[input.Key].Critical)
            {
                planned.KeyItems[input.Key] -= remaining;
                if (planned.KeyItems[input.Key] == 0) planned.KeyItems.Remove(input.Key);
                continue;
            }
            for (int i = 0; i < planned.Slots.Count && remaining > 0; i++)
            {
                var stack = planned.Slots[i];
                if (stack?.ItemId != input.Key) continue;
                long take = Math.Min(remaining, stack.Amount);
                stack.Amount -= take; remaining -= take;
                if (stack.Amount == 0) planned.Slots[i] = null;
            }
        }
        foreach (var output in produce)
        {
            if (output.Value == 0) continue;
            long remaining = output.Value;
            var item = catalog.Items[output.Key];
            if (item.Critical)
            {
                long existing = planned.KeyItems.GetValueOrDefault(output.Key);
                if (remaining > 1 - existing) return DawnActionResult.Fail("unique_key", "关键物品只能持有一份。");
                planned.KeyItems[output.Key] = existing + remaining;
                continue;
            }
            for (int i = 0; i < planned.Slots.Count && remaining > 0; i++)
            {
                DawnItemStack? stack = planned.Slots[i];
                if (stack?.ItemId != output.Key) continue;
                long moved = Math.Min(remaining, item.StackLimit - stack.Amount);
                stack.Amount += moved; remaining -= moved;
            }
            if (item.StackLimit > 1)
            {
                bool hasExistingStack = planned.Slots.Any(x => x?.ItemId == output.Key);
                if (hasExistingStack && remaining > 0)
                {
                    return DawnActionResult.Fail("stack_limit_reached", "该物品已达单格堆叠上限（64），无法继续获取。");
                }
            }
            for (int i = 0; i < planned.Slots.Count && remaining > 0; i++)
            {
                if (planned.Slots[i] is not null) continue;
                long moved = Math.Min(remaining, item.StackLimit);
                planned.Slots[i] = new() { ItemId = output.Key, Amount = moved };
                if (item.StackLimit == 1)
                {
                    planned.Slots[i]!.InstanceId = output.Key + "/" + planned.NextInstanceSequence++;
                    DawnDeviceDefinition? deviceType = catalog.Devices.Values.FirstOrDefault(d => d.ItemId == output.Key);
                    double durability = deviceType?.Durability ?? 100;
                    planned.Slots[i]!.Metadata = new() { Durability = durability, MaxDurability = durability };
                }
                remaining -= moved;
                if (item.StackLimit > 1 && remaining > 0)
                {
                    return DawnActionResult.Fail("stack_limit_reached", "该物品已达单格堆叠上限（64），无法继续获取。");
                }
            }
            if (remaining > 0) return DawnActionResult.Fail("inventory_full", "背包空间不足，未消耗任何材料。");
        }
        CompactSlots(planned.Slots);
        after = planned;
        return DawnActionResult.Ok();
    }

    public static void CompactSlots(IList<DawnItemStack?> slots)
    {
        int writeIndex = 0;
        for (int readIndex = 0; readIndex < slots.Count; readIndex++)
        {
            DawnItemStack? stack = slots[readIndex];
            if (stack is null)
            {
                continue;
            }
            if (writeIndex != readIndex)
            {
                slots[writeIndex] = stack;
                slots[readIndex] = null;
            }
            writeIndex++;
        }
    }

    public static void ValidateSnapshot(DawnCatalog catalog, DawnInventorySnapshot snapshot)
    {
        if (snapshot.Slots is null || snapshot.KeyItems is null || snapshot.Slots.Count <= 0 || snapshot.NextInstanceSequence < 1) throw new InvalidDataException("Invalid inventory layout/instance sequence.");
        var instanceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stack in snapshot.Slots)
        {
            if (stack is null) continue;
            if (stack.ItemId is null || !catalog.Items.TryGetValue(stack.ItemId, out var item) || item.Critical || stack.Amount <= 0 || stack.Amount > item.StackLimit)
                throw new InvalidDataException("Invalid inventory stack.");
            if (item.StackLimit == 1 && (string.IsNullOrWhiteSpace(stack.InstanceId) || !instanceIds.Add(stack.InstanceId)))
                throw new InvalidDataException("Equipment/building instances require unique identities.");
            if (stack.InstanceId is string id)
            {
                int slash = id.LastIndexOf('/');
                if (slash >= 0 && long.TryParse(id.Substring(slash + 1), out long sequence) && (sequence <= 0 || sequence >= snapshot.NextInstanceSequence))
                    throw new InvalidDataException("Instance allocator sequence would reuse an identity.");
            }
            if (item.StackLimit == 1) ValidateInstanceMetadata(catalog, stack.ItemId, stack.Metadata);
            else if (stack.InstanceId is not null || stack.Metadata is not null) throw new InvalidDataException("Stackable materials cannot carry equipment identities.");
        }
        foreach (var key in snapshot.KeyItems)
            if (!catalog.Items.TryGetValue(key.Key, out var item) || !item.Critical || key.Value != 1)
                throw new InvalidDataException("Invalid key-item page.");
    }

    internal static void ValidateInstanceMetadata(DawnCatalog catalog, string itemId, DawnInstanceMetadata? meta)
    {
        if (meta is null || !double.IsFinite(meta.Durability) || !double.IsFinite(meta.MaxDurability) || meta.Durability < 0 || meta.MaxDurability <= 0 || meta.Durability > meta.MaxDurability)
            throw new InvalidDataException("Invalid instance durability metadata.");
        var type = catalog.Devices.Values.FirstOrDefault(d => d.ItemId == itemId);
        double expectedMax = type?.Durability ?? 100;
        if (meta.TuningId == "dawn.tuning.earth")
        {
            if (type is null || type.Id is "dawn.device.spirit_collector" or "dawn.device.chest") throw new InvalidDataException("Earth tuning requires a production device.");
            expectedMax *= 1.25;
        }
        else if (meta.TuningId == "dawn.tuning.fire")
        {
            if (itemId != "dawn.glider") throw new InvalidDataException("Fire tuning requires a glider.");
        }
        else if (meta.TuningId != "dawn.tuning.none") throw new InvalidDataException("Unknown instance tuning.");
        if (Math.Abs(meta.MaxDurability - expectedMax) > 1e-7) throw new InvalidDataException("Tuning/durability metadata disagree.");
    }

    public static DawnInventorySnapshot Clone(DawnInventorySnapshot snapshot) => new()
    {
        Slots = snapshot.Slots.Select(x => x is null ? null : new DawnItemStack
        {
            ItemId = x.ItemId, Amount = x.Amount, InstanceId = x.InstanceId,
            Metadata = x.Metadata is null ? null : new DawnInstanceMetadata { TuningId = x.Metadata.TuningId, Durability = x.Metadata.Durability, MaxDurability = x.Metadata.MaxDurability }
        }).ToList(),
        KeyItems = new(snapshot.KeyItems, StringComparer.Ordinal),
        NextInstanceSequence = snapshot.NextInstanceSequence
    };
}
