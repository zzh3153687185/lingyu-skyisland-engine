using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AuraEngine.Demo.Dawn.Simulation;

public readonly record struct DawnActionResult(bool Success, string Code, string Message, long Amount = 0)
{
    public static DawnActionResult Ok(long amount = 0) => new(true, "ok", string.Empty, amount);
    public static DawnActionResult Fail(string code, string message) => new(false, code, message);
}

public sealed record DawnItemDefinition(string Id, string Name, string Category, int StackLimit, bool Critical)
{
    public string Source { get; init; } = string.Empty;
    public string Effect { get; init; } = string.Empty;
}
public sealed record DawnRecipeDefinition(string Id, string Name, string Station,
    IReadOnlyDictionary<string, long> Inputs, string Output, int OutputAmount,
    double BaseSeconds, double EnergyPerSecond, string? RequiredTechnology);
public sealed record DawnDeviceDefinition(string Id, string ItemId, string Name, int Width, int Height,
    int InputPorts, int OutputPorts, double PowerPerSecond, double Durability, double WearPerBatch);
public sealed record DawnRegionDefinition(string Id, double EnergySupplyPerSecond, double ProductionRateMultiplier);
public sealed record DawnTechnologyDefinition(string Id, string Name, int Cost,
    IReadOnlyList<string> Prerequisites, IReadOnlyList<DawnCondition> Visibility)
{
    public string Effect { get; init; } = string.Empty;
}
public sealed record DawnQuestDefinition(string Id, string Name, string? Prerequisite,
    IReadOnlyList<DawnCondition> Conditions, int RewardTechPoints);
public sealed record DawnCondition(string EventKind, string Target, long Count);

public sealed class DawnItemStack
{
    public string ItemId { get; set; } = string.Empty;
    public long Amount { get; set; }
    public string? InstanceId { get; set; }
    public DawnInstanceMetadata? Metadata { get; set; }
}

public sealed class DawnInstanceMetadata
{
    public string TuningId { get; set; } = "dawn.tuning.none";
    public double Durability { get; set; } = 100;
    public double MaxDurability { get; set; } = 100;
    public DawnInstanceMetadata Clone() => new() { TuningId = this.TuningId, Durability = this.Durability, MaxDurability = this.MaxDurability };
}

public sealed class DawnInventorySnapshot
{
    public List<DawnItemStack?> Slots { get; set; } = new();
    public Dictionary<string, long> KeyItems { get; set; } = new(StringComparer.Ordinal);
    public long NextInstanceSequence { get; set; } = 1;
}

public interface IDawnInventory
{
    long Count(string itemId);
    DawnInventorySnapshot Capture();
    DawnActionResult TryExchange(IReadOnlyDictionary<string, long> consume, IReadOnlyDictionary<string, long> produce);
    void Restore(DawnInventorySnapshot snapshot);
}

[Flags]
public enum DawnMaterialTrace { None = 0, Miner = 1, AutomatedIngot = 2, AutomatedPlate = 4 }

public sealed class DawnMaterialLot
{
    public long Amount { get; set; }
    public DawnMaterialTrace Trace { get; set; }
    public string? InstanceId { get; set; }
    public DawnInstanceMetadata? Metadata { get; set; }
}

public sealed class DawnBufferState
{
    public string ItemId { get; set; } = string.Empty;
    public List<DawnMaterialLot> Lots { get; set; } = new();
    [JsonIgnore] public long Amount => this.Lots.Sum(x => x.Amount);
    public long CountWith(DawnMaterialTrace trace) => this.Lots.Where(x => x.Trace.HasFlag(trace)).Sum(x => x.Amount);

    internal void Add(string itemId, long amount, DawnMaterialTrace trace, string? instanceId = null, DawnInstanceMetadata? metadata = null)
    {
        if (amount <= 0) return;
        if (this.Amount > 0 && this.ItemId != itemId) throw new InvalidOperationException("Cannot mix item kinds in a port.");
        this.ItemId = itemId;
        if (instanceId is not null && amount != 1) throw new InvalidOperationException("An equipment identity must represent exactly one item.");
        var lot = instanceId is null && metadata is null ? this.Lots.FirstOrDefault(x => x.Trace == trace && x.InstanceId is null && x.Metadata is null) : null;
        if (lot is null) this.Lots.Add(new() { Amount = amount, Trace = trace, InstanceId = instanceId, Metadata = metadata?.Clone() });
        else lot.Amount = checked(lot.Amount + amount);
    }

    internal List<DawnMaterialLot> Take(long count)
    {
        var result = new List<DawnMaterialLot>();
        while (count > 0 && this.Lots.Count > 0)
        {
            var lot = this.Lots[0];
            long moved = Math.Min(count, lot.Amount);
            result.Add(new() { Amount = moved, Trace = lot.Trace, InstanceId = lot.InstanceId, Metadata = lot.Metadata?.Clone() });
            lot.Amount -= moved;
            count -= moved;
            if (lot.Amount == 0) this.Lots.RemoveAt(0);
        }
        if (this.Lots.Count == 0) this.ItemId = string.Empty;
        return result;
    }
}

public enum DawnDeviceStatus { Broken, OutputBlocked, NoEnergy, Paused, NoRecipe, MissingInputs, Working, Storage, Collecting }

public sealed class DawnProductionSample
{
    public long Second { get; set; }
    public long OutputUnits { get; set; }
    public double EnergySpent { get; set; }
}

public sealed class DawnDeviceState
{
    public string Id { get; set; } = string.Empty;
    public string TypeId { get; set; } = string.Empty;
    public string EquipmentInstanceId { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public string RegionId { get; set; } = string.Empty;
    public string AreaId { get; set; } = string.Empty;
    public string? RecipeId { get; set; }
    public Dictionary<string, DawnBufferState> Inputs { get; set; } = new(StringComparer.Ordinal);
    public DawnBufferState Output { get; set; } = new();
    public Dictionary<string, DawnBufferState> ChestStock { get; set; } = new(StringComparer.Ordinal);
    public string? ChestOutputFilter { get; set; }
    public double ProgressSeconds { get; set; }
    public double Durability { get; set; } = 100;
    public double MaxDurability { get; set; } = 100;
    public bool EarthTuned { get; set; }
    public bool Continuous { get; set; } = true;
    public long RemainingBatches { get; set; } = 1;
    public long TotalBatches { get; set; }
    public double TotalEnergySpent { get; set; }
    public int OutputRoundRobin { get; set; }
    public DawnDeviceStatus Status { get; set; }
    public List<DawnProductionSample> RecentProduction { get; set; } = new();
    [JsonIgnore] public long Last60SecondsOutput => this.RecentProduction.Sum(x => x.OutputUnits);
    [JsonIgnore] public double Last60SecondsEnergy => this.RecentProduction.Sum(x => x.EnergySpent);
}

public sealed class DawnLinkState
{
    public string Id { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public DawnBufferState Buffer { get; set; } = new();
}

public sealed class DawnEnergyPoolState
{
    public double Stored { get; set; }
    public double SupplyPerSecond { get; set; }
    public double DemandPerSecond { get; set; }
    public int RoundRobin { get; set; }
}

public sealed class DawnSimulationState
{
    public int SaveVersion { get; set; } = 1;
    public string DemoVersion { get; set; } = DawnCatalog.Version;
    public double ElapsedSeconds { get; set; }
    public double StepRemainder { get; set; }
    public DawnInventorySnapshot Inventory { get; set; } = new();
    public long XP { get; set; }
    public long TechPoints { get; set; }
    public HashSet<string> UnlockedTech { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> CompletedQuests { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> GrantedUniqueKeys { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, long> EventCounts { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnDeviceState> Devices { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnLinkState> Links { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnEnergyPoolState> EnergyPools { get; set; } = new(StringComparer.Ordinal);
    public double BatteryEnergy { get; set; }
    public bool FireTunedGlider { get; set; }
    public bool ChargingBattery { get; set; }
    public string ChargingAreaId { get; set; } = string.Empty;
    public double ChargingX { get; set; }
    public double ChargingY { get; set; }
}
