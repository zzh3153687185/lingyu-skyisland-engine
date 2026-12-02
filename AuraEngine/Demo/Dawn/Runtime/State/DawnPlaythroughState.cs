using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime.State;

public sealed class DawnPlaythroughState
{
    public int SaveVersion { get; set; } = 1;
    public string DemoVersion { get; set; } = DawnCatalog.Version;
    public string RunKind { get; set; } = "normal";
    public bool IsFixture { get; set; }
    public string CheckpointId { get; set; } = "dawn.new_game";
    public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
    public string SaveId { get; set; } = Guid.NewGuid().ToString("N");
    // Legacy copies keep their generated terrain and can still be opened in the previous build.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SouthQuarry { get; set; }
    // Absent on both pre-R3 map editions; their saved chunk files retain their original coast.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool WestTerraces { get; set; }
    public int Seed { get; set; } = 73091;
    public DawnSimulationState Simulation { get; set; } = new();
    public string RegionId { get; set; } = "dawn.cave";
    public double PlayerX { get; set; }
    public double PlayerY { get; set; }
    public double PlayerHP { get; set; } = 100;
    public int SelectedSlot { get; set; }
    public double FacingX { get; set; }
    public double FacingY { get; set; } = 1;
    public double InvulnerabilitySeconds { get; set; }
    public bool BookAcquired { get; set; }
    public bool SealOpen { get; set; }
    public bool GuardianKeyClaimed { get; set; }
    public bool TalismanClaimed { get; set; }
    public bool TalismanConsumed { get; set; }
    public bool RidgeArrived { get; set; }
    public bool ChapterComplete { get; set; }
    public bool EndingShown { get; set; }
    public double GameSeconds { get; set; }
    public Dictionary<string, DawnResourceNodeState> ResourceNodes { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, DawnEnemyState> EnemyStates { get; set; } = new(StringComparer.Ordinal);
    public DawnGraveState? Grave { get; set; }
}

public sealed class DawnResourceNodeState
{
    public string Id { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string RegionId { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public long MaxAmount { get; set; }
    public long Remaining { get; set; }
    public int YieldPerGather { get; set; } = 1;
    public double RespawnDelaySeconds { get; set; }
    public double RespawnSeconds { get; set; }
}

public sealed class DawnEnemyState
{
    public string Id { get; set; } = string.Empty;
    public string TypeId { get; set; } = string.Empty;
    public string RegionId { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public double SpawnX { get; set; }
    public double SpawnY { get; set; }
    public double HP { get; set; }
    public bool Defeated { get; set; }
    public bool DropClaimed { get; set; }
    public double RespawnSeconds { get; set; }
}

public sealed class DawnGraveState
{
    public string RegionId { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public Dictionary<string, long> Items { get; set; } = new(StringComparer.Ordinal);
}
