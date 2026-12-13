using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Simulation;

public sealed partial class DawnSimulation
{
    private void ValidateState(DawnSimulationState state)
    {
        if (state is null) throw new InvalidDataException("Dawn snapshot is null.");
        Check(state.SaveVersion == 1 && state.DemoVersion == DawnCatalog.Version, "Unsupported Dawn save/demo version; the original file must be preserved.");
        Check(FiniteNonnegative(state.ElapsedSeconds) && FiniteNonnegative(state.StepRemainder) && state.StepRemainder < FixedStepSeconds + 1e-8, "Invalid simulation clock.");
        Check(state.Inventory is not null && state.UnlockedTech is not null && state.CompletedQuests is not null && state.GrantedUniqueKeys is not null && state.EventCounts is not null && state.Devices is not null && state.Links is not null && state.EnergyPools is not null, "Snapshot collections cannot be null.");
        DawnInventory.ValidateSnapshot(this._catalog, state.Inventory!);
        Check(state.XP >= 0 && state.TechPoints >= 0 && state.EventCounts!.All(e => !string.IsNullOrEmpty(e.Key) && e.Value >= 0), "Invalid progress counters.");
        foreach (string id in state.UnlockedTech!)
            Check(id is not null && this._catalog.Technologies.TryGetValue(id, out var technology) && technology.Prerequisites.All(state.UnlockedTech.Contains), "Unknown technology or missing prerequisite.");
        foreach (string id in state.CompletedQuests!)
            Check(id is not null && this._catalog.Quests.TryGetValue(id, out var quest) && (quest.Prerequisite is null || state.CompletedQuests.Contains(quest.Prerequisite)), "Unknown quest or missing prerequisite.");
        foreach (string id in state.GrantedUniqueKeys!)
            Check(id is not null && this._catalog.Items.TryGetValue(id, out var item) && item.Critical, "Unknown unique key item.");
        Check(FiniteNonnegative(state.BatteryEnergy) && state.BatteryEnergy <= BatteryCapacity && double.IsFinite(state.ChargingX) && double.IsFinite(state.ChargingY), "Invalid battery state.");
        var instanceIds = state.Inventory!.Slots.Where(s => s?.InstanceId is not null).Select(s => s!.InstanceId!).ToHashSet(StringComparer.Ordinal);
        void RegisterBufferInstances(DawnBufferState buffer)
        {
            foreach (var lot in buffer.Lots)
            {
                if (lot.InstanceId is null) { Check(lot.Metadata is null, "Metadata requires an equipment identity."); continue; }
                Check(lot.Amount == 1 && this._catalog.Items[buffer.ItemId].StackLimit == 1 && instanceIds.Add(lot.InstanceId), "Duplicate/invalid buffered equipment identity.");
                ValidateSequence(lot.InstanceId, state.Inventory.NextInstanceSequence);
                DawnInventory.ValidateInstanceMetadata(this._catalog, buffer.ItemId, lot.Metadata);
            }
        }
        var seen = new List<DawnDeviceState>();
        foreach (var entry in state.Devices!)
        {
            var device = entry.Value;
            Check(device is not null && !string.IsNullOrWhiteSpace(entry.Key) && entry.Key == device.Id && !string.IsNullOrWhiteSpace(device.AreaId), "Invalid device identity/area.");
            Check(device!.TypeId is not null && device.RegionId is not null, "Unknown device type/region.");
            Check(this._catalog.Devices.TryGetValue(device!.TypeId, out var type) && this._catalog.Regions.ContainsKey(device.RegionId), "Unknown device type/region.");
            Check(!string.IsNullOrWhiteSpace(device.EquipmentInstanceId) && instanceIds.Add(device.EquipmentInstanceId), "Duplicate or missing equipment instance identity.");
            ValidateSequence(device.EquipmentInstanceId, state.Inventory.NextInstanceSequence);
            Check(FiniteNonnegative(device.Durability) && double.IsFinite(device.MaxDurability) && device.MaxDurability > 0 && device.Durability <= device.MaxDurability, "Invalid device durability.");
            double expectedMax = type!.Durability * (device.EarthTuned ? 1.25 : 1);
            Check(Math.Abs(device.MaxDurability - expectedMax) < 1e-7, "Device tuning and durability metadata disagree.");
            Check(FiniteNonnegative(device.ProgressSeconds) && device.RemainingBatches >= 0 && device.TotalBatches >= 0 && device.OutputRoundRobin >= 0 && FiniteNonnegative(device.TotalEnergySpent) && Enum.IsDefined(device.Status), "Invalid production state.");
            Check(device.Inputs is not null && device.Output is not null && device.ChestStock is not null && device.RecentProduction is not null, "Device collections cannot be null.");
            DawnRecipeDefinition? recipe = null;
            if (device.RecipeId is not null)
                Check(this._catalog.Recipes.TryGetValue(device.RecipeId, out recipe) && recipe.Station == device.TypeId, "Unknown or incompatible selected recipe.");
            Check(recipe is not null || device.ProgressSeconds == 0, "Progress requires a selected recipe.");
            if (recipe is not null)
                Check(device.ProgressSeconds < recipe.BaseSeconds + 1e-8 && (recipe.RequiredTechnology is null || state.UnlockedTech!.Contains(recipe.RequiredTechnology)), "Invalid/locked production progress.");
            foreach (var input in device.Inputs!)
            {
                Check(recipe is not null && recipe.Inputs.ContainsKey(input.Key), "Unexpected production input port.");
                this.ValidateBuffer(input.Value, input.Key, ManualInputCapacity(recipe!.Inputs[input.Key]));
                RegisterBufferInstances(input.Value);
            }
            if (recipe is not null)
                Check(recipe.Inputs.Keys.All(device.Inputs!.ContainsKey), "Missing production input port.");
            this.ValidateBuffer(device.Output!, recipe?.Output, 64);
            RegisterBufferInstances(device.Output!);
            Check(recipe is not null || device.Output!.Amount == 0, "Output requires a selected recipe.");
            if (device.TypeId != "dawn.device.chest") Check(device.ChestStock!.Count == 0 && device.ChestOutputFilter is null, "Only chests can contain storage/filter state.");
            if (device.ChestOutputFilter is not null) Check(this._catalog.Items.ContainsKey(device.ChestOutputFilter) && !this._catalog.Items[device.ChestOutputFilter].Critical, "Invalid chest output filter.");
            long usedSlots = 0;
            foreach (var stock in device.ChestStock!)
            {
                Check(this._catalog.Items.TryGetValue(stock.Key, out var item) && !item.Critical, "Invalid chest item.");
                this.ValidateBuffer(stock.Value, stock.Key, 24L * item!.StackLimit);
                RegisterBufferInstances(stock.Value);
                usedSlots += (stock.Value.Amount + item.StackLimit - 1) / item.StackLimit;
            }
            Check(usedSlots <= 24, "Chest storage exceeds 24 slots.");
            long previousSecond = -1;
            foreach (var sample in device.RecentProduction!)
            {
                Check(sample is not null && sample.Second >= 0 && sample.Second >= previousSecond && sample.Second <= Math.Floor(state.ElapsedSeconds) && sample.OutputUnits >= 0 && FiniteNonnegative(sample.EnergySpent), "Invalid production telemetry.");
                previousSecond = sample!.Second;
            }
            foreach (var other in seen.Where(d => d.AreaId == device.AreaId))
            {
                var otherType = this._catalog.Devices[other.TypeId];
                Check((long)device.X >= (long)other.X + otherType.Width || (long)device.X + type.Width <= other.X || (long)device.Y >= (long)other.Y + otherType.Height || (long)device.Y + type.Height <= other.Y, "Device footprints overlap.");
            }
            seen.Add(device);
        }
        foreach (var entry in state.Links!)
        {
            var link = entry.Value;
            Check(link is not null && !string.IsNullOrWhiteSpace(entry.Key) && entry.Key == link.Id && link.SourceId != link.TargetId, "Invalid link identity.");
            Check(link!.SourceId is not null && link.TargetId is not null, "Link endpoint is missing.");
            Check(state.Devices!.TryGetValue(link!.SourceId, out var source) && state.Devices.TryGetValue(link.TargetId, out var target), "Link endpoint is missing.");
            // Resolve separately so definite assignment does not depend on Check's implementation.
            source = state.Devices[link.SourceId];
            var sink = state.Devices[link.TargetId];
            Check(source.AreaId == sink.AreaId && this._catalog.Devices[source.TypeId].OutputPorts > 0 && this._catalog.Devices[sink.TypeId].InputPorts > 0, "Invalid link direction or cross-area connection.");
            Check(link.ItemId is not null && this._catalog.Items.TryGetValue(link.ItemId, out var item) && !item.Critical, "Unknown link item.");
            this.ValidateBuffer(link.Buffer, link.ItemId, 64);
            RegisterBufferInstances(link.Buffer);
        }
        foreach (var entry in state.EnergyPools!)
        {
            var pool = entry.Value;
            Check(!string.IsNullOrWhiteSpace(entry.Key) && pool is not null && FiniteNonnegative(pool.Stored) && pool.Stored <= EnergyCapacity && FiniteNonnegative(pool.SupplyPerSecond) && FiniteNonnegative(pool.DemandPerSecond) && pool.RoundRobin >= 0, "Invalid energy pool.");
        }
    }

    private void ValidateBuffer(DawnBufferState? buffer, string? expectedItem, long capacity)
    {
        Check(buffer is not null && buffer.Lots is not null, "Null item buffer.");
        long amount = 0;
        foreach (var lot in buffer!.Lots)
        {
            Check(lot is not null && lot.Amount > 0 && (lot.Trace & ~(DawnMaterialTrace.Miner | DawnMaterialTrace.AutomatedIngot | DawnMaterialTrace.AutomatedPlate)) == 0, "Invalid material lot.");
            Check(lot!.Amount <= capacity - amount, "Item buffer exceeds capacity.");
            amount += lot.Amount;
        }
        if (amount > 0)
            Check(buffer.ItemId is not null && this._catalog.Items.TryGetValue(buffer.ItemId, out var item) && !item.Critical && (expectedItem is null || buffer.ItemId == expectedItem), "Unknown or incompatible buffered item.");
        else Check(string.IsNullOrEmpty(buffer.ItemId) || this._catalog.Items.ContainsKey(buffer.ItemId), "Unknown empty buffer item.");
    }

    private static void ValidateSequence(string instanceId, long nextSequence)
    {
        int slash = instanceId.LastIndexOf('/');
        if (slash >= 0 && long.TryParse(instanceId.Substring(slash + 1), out long number))
            Check(number > 0 && number < nextSequence, "Instance allocator sequence would reuse an identity.");
    }

    private static bool FiniteNonnegative(double value) => double.IsFinite(value) && value >= 0;
    private static void Check([DoesNotReturnIf(false)] bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
}
