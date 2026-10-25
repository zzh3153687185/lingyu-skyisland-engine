using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Simulation;

public sealed partial class DawnSimulation
{
    public void SetBatteryCharging(bool enabled, string areaId, double x, double y)
    {
        this.State.ChargingBattery = enabled;
        this.State.ChargingAreaId = areaId;
        this.State.ChargingX = x;
        this.State.ChargingY = y;
    }

    public double FlightEnergyCost => this.IsGliderFireTuned ? 36 : 30;

    /// <summary>Pure start check shared by the departure UI and the actual reservation.</summary>
    public DawnActionResult CheckFlightEnergy(bool requireReturnReserve = false)
    {
        if (this.Inventory.Count("dawn.glider") < 1 || this.Inventory.Count("dawn.spirit_battery") < 1)
            return DawnActionResult.Fail("missing_flight_equipment", "需要铜翼和随身灵力存储装置。");
        double cost = this.FlightEnergyCost;
        if (this.State.BatteryEnergy + 1e-9 < cost) return DawnActionResult.Fail("battery_empty", "装置储能不足，请先在塔旁充能。");
        if (requireReturnReserve && this.State.BatteryEnergy + 1e-9 < 2 * cost)
            return DawnActionResult.Fail("battery_return_reserve", "目的地没有充能塔，需要留足往返能量。");
        return DawnActionResult.Ok();
    }

    public DawnActionResult TryReserveFlightEnergy(bool requireReturnReserve = false)
    {
        var check = this.CheckFlightEnergy(requireReturnReserve);
        if (!check.Success) return check;
        this.State.BatteryEnergy = Math.Max(0, this.State.BatteryEnergy - this.FlightEnergyCost);
        this.State.ChargingBattery = false;
        return DawnActionResult.Ok();
    }

    /// <summary>
    /// Turning back costs no second fare, but landing at an unpowered departure
    /// must leave enough live energy to fly home again. This never reserves or refunds energy.
    /// </summary>
    public DawnActionResult CheckFlightAbortReturn(bool requireAnotherFlightAfterLanding)
    {
        if (requireAnotherFlightAfterLanding && this.State.BatteryEnergy + 1e-9 < this.FlightEnergyCost)
            return DawnActionResult.Fail("flight_abort_stranding", "折回风脊后将没有返家电量，请返回并继续当前回主岛航程。");
        return DawnActionResult.Ok();
    }

    /// <summary>
    /// A not-yet-landed flight saves its departure state, including only the current
    /// reservation. This detached snapshot never refunds the live battery and needs
    /// no refund marker on load, even when saved repeatedly or restored from backup.
    /// </summary>
    public DawnSimulationState CaptureInterruptedFlightState(double reservedEnergy)
    {
        if (!double.IsFinite(reservedEnergy)
            || (Math.Abs(reservedEnergy - 30) > 1e-9 && Math.Abs(reservedEnergy - 36) > 1e-9)
            || !double.IsFinite(this.State.BatteryEnergy) || this.State.BatteryEnergy < 0
            || this.State.BatteryEnergy + reservedEnergy > BatteryCapacity + 1e-9)
            throw new ArgumentOutOfRangeException(nameof(reservedEnergy), "A flight snapshot must restore exactly its actual one-way reservation within battery capacity.");
        var snapshot = this.CaptureState();
        snapshot.BatteryEnergy = Math.Min(BatteryCapacity, snapshot.BatteryEnergy + reservedEnergy);
        return snapshot;
    }

    public bool IsGliderFireTuned => this.Inventory.Capture().Slots.FirstOrDefault(s => s?.ItemId == "dawn.glider")?.Metadata?.TuningId == "dawn.tuning.fire";

    public DawnActionResult TryTuneGliderWithFire(string? instanceId = null)
    {
        if (this.Inventory.Count("dawn.glider") < 1) return DawnActionResult.Fail("missing_glider", "需要铜翼飞行器。");
        var before = this.Inventory.Capture();
        var wing = before.Slots.FirstOrDefault(s => s?.ItemId == "dawn.glider" && (instanceId is null || s.InstanceId == instanceId));
        if (wing is null) return DawnActionResult.Fail("missing_glider", "没有找到铜翼实例。");
        if (wing.Metadata?.TuningId is not null and not "dawn.tuning.none") return DawnActionResult.Fail("already_tuned", "该铜翼已完成调校。");
        var result = DawnInventory.TryPlanExchange(this._catalog, before, Amounts("dawn.spirit_crystal", 1), Empty, out var planned);
        if (!result.Success) return result;
        var target = planned!.Slots.First(s => s?.InstanceId == wing.InstanceId)!;
        target.Metadata ??= new();
        target.Metadata.TuningId = "dawn.tuning.fire";
        this.Inventory.Restore(planned);
        this.State.FireTunedGlider = true;
        return DawnActionResult.Ok();
    }

    private void Step(double seconds)
    {
        this.PumpLogistics();
        var ordered = this.State.Devices.Values.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        foreach (var device in ordered)
        {
            long cutoff = (long)Math.Floor(this.State.ElapsedSeconds - 60);
            device.RecentProduction.RemoveAll(x => x.Second <= cutoff);
            if (device.TypeId == "dawn.device.chest") device.Status = DawnDeviceStatus.Storage;
            else if (device.TypeId == "dawn.device.spirit_collector") device.Status = device.Durability > 0 ? DawnDeviceStatus.Collecting : DawnDeviceStatus.Broken;
        }
        var towers = ordered.Where(d => d.TypeId == "dawn.device.spirit_collector" && d.Durability > 0).ToList();
        var areas = ordered.Select(d => d.AreaId).Concat(this.State.EnergyPools.Keys).Append(this.State.ChargingAreaId)
            .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        foreach (string area in areas)
        {
            if (!this.State.EnergyPools.TryGetValue(area, out var pool)) this.State.EnergyPools.Add(area, pool = new());
            var localTowers = towers.Where(t => t.AreaId == area).ToList();
            pool.SupplyPerSecond = localTowers.Count == 0 ? 0 : localTowers.Max(t => this._catalog.Regions[t.RegionId].EnergySupplyPerSecond);
            pool.Stored = Math.Min(EnergyCapacity, pool.Stored + pool.SupplyPerSecond * seconds);
            var consumers = new List<DawnDeviceState?>();
            pool.DemandPerSecond = 0;
            foreach (var device in ordered.Where(d => d.AreaId == area && d.TypeId is not "dawn.device.chest" and not "dawn.device.spirit_collector"))
            {
                if (!this.CanWork(device, out var recipe)) continue;
                if (recipe!.EnergyPerSecond <= 0) { this.Work(device, recipe, seconds); continue; }
                var type = this._catalog.Devices[device.TypeId];
                if (!Covered(localTowers, device.X + type.Width / 2.0, device.Y + type.Height / 2.0, this._catalog))
                {
                    device.Status = DawnDeviceStatus.NoEnergy;
                    continue;
                }
                consumers.Add(device);
                pool.DemandPerSecond += recipe.EnergyPerSecond;
            }
            bool canCharge = this.State.ChargingBattery && this.State.ChargingAreaId == area && this.State.BatteryEnergy < BatteryCapacity
                && this.Inventory.Count("dawn.spirit_battery") > 0 && Covered(localTowers, this.State.ChargingX, this.State.ChargingY, this._catalog);
            if (canCharge) { consumers.Add(null); pool.DemandPerSecond += 12; }
            int firstConsumer = consumers.Count == 0 ? 0 : pool.RoundRobin % consumers.Count;
            for (int i = 0; i < consumers.Count; i++)
            {
                int index = (i + firstConsumer) % consumers.Count;
                var device = consumers[index];
                double cost = device is null ? Math.Min(12 * seconds, BatteryCapacity - this.State.BatteryEnergy)
                    : this._catalog.Recipes[device.RecipeId!].EnergyPerSecond * seconds;
                if (pool.Stored + 1e-9 < cost)
                {
                    // Preserve this waiter's place and accumulated energy. Skipping it for
                    // cheaper consumers would permanently starve a battery/high-power device.
                    pool.RoundRobin = index;
                    for (int waiting = i; waiting < consumers.Count; waiting++)
                    {
                        var paused = consumers[(waiting + firstConsumer) % consumers.Count];
                        if (paused is not null) paused.Status = DawnDeviceStatus.NoEnergy;
                    }
                    break;
                }
                pool.Stored = Math.Max(0, pool.Stored - cost);
                if (device is null) this.State.BatteryEnergy = Math.Min(BatteryCapacity, this.State.BatteryEnergy + cost);
                else this.Work(device, this._catalog.Recipes[device.RecipeId!], seconds);
                pool.RoundRobin = (index + 1) % consumers.Count;
            }
        }
        this.EvaluateQuests();
    }

    private bool CanWork(DawnDeviceState device, out DawnRecipeDefinition? recipe)
    {
        recipe = device.RecipeId is not null && this._catalog.Recipes.TryGetValue(device.RecipeId, out var selected) ? selected : null;
        if (device.Durability <= 0) { device.Status = DawnDeviceStatus.Broken; return false; }
        if (recipe is not null && (device.Output.Amount + recipe.OutputAmount > 64 || (device.Output.Amount > 0 && device.Output.ItemId != recipe.Output)))
        { device.Status = DawnDeviceStatus.OutputBlocked; return false; }
        if (!device.Continuous && device.RemainingBatches <= 0 && device.ProgressSeconds <= 0)
        { device.Status = DawnDeviceStatus.Paused; return false; }
        if (recipe is null || !this.RecipeUnlocked(recipe)) { device.Status = DawnDeviceStatus.NoRecipe; return false; }
        if (recipe.Inputs.Any(i => !device.Inputs.TryGetValue(i.Key, out var port) || port.Amount < i.Value))
        { device.Status = DawnDeviceStatus.MissingInputs; return false; }
        return true;
    }

    private void Work(DawnDeviceState device, DawnRecipeDefinition recipe, double seconds)
    {
        device.Status = DawnDeviceStatus.Working;
        double spent = recipe.EnergyPerSecond * seconds;
        device.TotalEnergySpent += spent;
        this.Sample(device, 0, spent);
        device.ProgressSeconds += seconds * this._catalog.Regions[device.RegionId].ProductionRateMultiplier * (device.EarthTuned ? 0.9 : 1);
        if (device.ProgressSeconds + 1e-9 < recipe.BaseSeconds) return;
        DawnMaterialTrace trace = DawnMaterialTrace.None;
        if (device.TypeId == "dawn.device.miner") trace = DawnMaterialTrace.Miner;
        else if (device.TypeId == "dawn.device.furnace" && recipe.Inputs.Count == 1 && recipe.Inputs.TryGetValue("dawn.copper_ore", out long ore)
            && device.Inputs["dawn.copper_ore"].CountWith(DawnMaterialTrace.Miner) >= ore)
            trace = DawnMaterialTrace.AutomatedIngot;
        else if (device.TypeId == "dawn.device.press" && recipe.Inputs.TryGetValue("dawn.copper_ingot", out long ingots)
            && device.Inputs["dawn.copper_ingot"].CountWith(DawnMaterialTrace.AutomatedIngot) >= ingots)
            trace = DawnMaterialTrace.AutomatedPlate;
        foreach (var material in recipe.Inputs) device.Inputs[material.Key].Take(material.Value);
        device.Output.Add(recipe.Output, recipe.OutputAmount, trace);
        device.ProgressSeconds = 0;
        device.TotalBatches++;
        device.Durability = Math.Max(0, device.Durability - this._catalog.Devices[device.TypeId].WearPerBatch);
        if (!device.Continuous) device.RemainingBatches = Math.Max(0, device.RemainingBatches - 1);
        this.Sample(device, recipe.OutputAmount, 0);
        if (recipe.EnergyPerSecond > 0) this.Increment("powered_device_batch", string.Empty, 1);
        this.RecordCraft(recipe.Output, recipe.OutputAmount, true, trace is DawnMaterialTrace.AutomatedIngot or DawnMaterialTrace.AutomatedPlate);
    }

    private void Sample(DawnDeviceState device, long produced, double energy)
    {
        long second = (long)Math.Floor(this.State.ElapsedSeconds);
        var sample = device.RecentProduction.LastOrDefault();
        if (sample is null || sample.Second != second) device.RecentProduction.Add(sample = new() { Second = second });
        sample.OutputUnits += produced;
        sample.EnergySpent += energy;
    }

    private static bool Covered(IReadOnlyList<DawnDeviceState> towers, double x, double y, DawnCatalog catalog) => towers.Any(t =>
    {
        var type = catalog.Devices[t.TypeId];
        double dx = t.X + type.Width / 2.0 - x;
        double dy = t.Y + type.Height / 2.0 - y;
        return dx * dx + dy * dy <= CollectorRadius * CollectorRadius;
    });
}
