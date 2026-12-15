using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AuraEngine.Test;

[TestClass]
public sealed class DawnSaveStateTests
{
    [TestMethod, TestCategory("CI")]
    public void OversizedSavePreservesReadableMainAndBackup()
    {
        using var temp = new TempSave();
        var catalog = Catalog();
        var store = new DawnSaveStore(temp.SavePath, catalog);
        var state = DawnCheckpoints.Create("dawn.new_game", catalog);
        store.Save(state);
        state.GameSeconds = 1;
        store.Save(state);
        state.Simulation.EventCounts[new string('a', 16 * 1024 * 1024)] = 1;

        Assert.ThrowsException<InvalidDataException>(() => store.Save(state));
        Assert.AreEqual(1d, store.Load().GameSeconds);
        Assert.AreEqual(0d, store.LoadBackup().GameSeconds);
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod, TestCategory("CI")]
    [DataRow(1)]
    [DataRow(25)]
    public void InvalidInventorySizeRequiresExplicitBackupRecovery(int count)
    {
        using var temp = new TempSave();
        var catalog = Catalog();
        var store = new DawnSaveStore(temp.SavePath, catalog);
        var state = DawnCheckpoints.Create("dawn.new_game", catalog);
        store.Save(state);
        store.Save(state);
        var json = JsonNode.Parse(File.ReadAllText(store.MainPath))!;
        json["Simulation"]!["Inventory"]!["Slots"] = new JsonArray(new JsonNode?[count]);
        File.WriteAllText(store.MainPath, json.ToJsonString());

        Assert.ThrowsException<InvalidDataException>(() => store.Load());
        Assert.ThrowsException<InvalidDataException>(() => store.Save(state));
        store.Save(store.LoadBackup());
        Assert.AreEqual(24, store.Load().Simulation.Inventory.Slots.Count);
        Assert.IsTrue(File.Exists(store.LastRecoveryArchivePath));
    }

    private static DawnCatalog Catalog()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string path = Path.Combine(directory.FullName, "AuraEngine.Test", "Fixtures", "Dawn");
            if (File.Exists(Path.Combine(path, "checkpoints.csv"))) return DawnCatalog.LoadCsvDirectory(path);
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Dawn state fixtures not found.");
    }

    private sealed class TempSave : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "AuraEngineDawnTests-" + Guid.NewGuid().ToString("N"));
        public string SavePath => Path.Combine(this._directory, "playthrough.json");
        public TempSave() => Directory.CreateDirectory(this._directory);
        public void Dispose()
        {
            string full = Path.GetFullPath(this._directory);
            string root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root + "AuraEngineDawnTests-", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Refusing to clean a non-test directory.");
            Directory.Delete(full, recursive: true);
        }
    }

    private static string Normalized(DawnPlaythroughState state)
    {
        var json = JsonNode.Parse(JsonSerializer.Serialize(state))!.AsObject();
        json["SessionId"] = "fresh-session"; json["SaveId"] = "fresh-save";
        return json.ToJsonString();
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("dawn.new_game", 0, 0L)]
    [DataRow("dawn.first_ingot", 1, 1L)]
    [DataRow("dawn.automation", 4, 3L)]
    [DataRow("dawn.flight_ready", 5, 6L)]
    [DataRow("dawn.guardian", 5, 8L)]
    [DataRow("dawn.talisman", 5, 9L)]
    [DataRow("dawn.crossing", 5, 10L)]
    [DataRow("dawn.ending", 5, 11L)]
    public void AllEightCheckpointsConstructCompleteValidRestorableWorlds(string id, int deviceCount, long expectedPoints)
    {
        var catalog = Catalog();
        var state = DawnCheckpoints.Create(id, catalog);
        Assert.AreEqual(id, state.CheckpointId);
        Assert.AreEqual("developer", state.RunKind); Assert.IsTrue(state.IsFixture);
        Assert.AreEqual(deviceCount, state.Simulation.Devices.Count);
        Assert.AreEqual(expectedPoints, state.Simulation.TechPoints);
        Assert.AreEqual(24, state.Simulation.Inventory.Slots.Count);
        Assert.AreEqual(44, state.ResourceNodes.Count);
        Assert.AreEqual(4, state.EnemyStates.Count);
        Assert.IsTrue(state.ResourceNodes.Values.All(n => n.Remaining == n.MaxAmount && n.RespawnSeconds == 0));
        Assert.AreEqual(deviceCount >= 4 ? 100.0 : 0.0, state.Simulation.EnergyPools["dawn.main"].Stored);
        var allIds = state.Simulation.Inventory.Slots.Where(x => x?.InstanceId is not null).Select(x => x!.InstanceId!)
            .Concat(state.Simulation.Devices.Values.Select(d => d.EquipmentInstanceId)).ToArray();
        Assert.AreEqual(allIds.Length, allIds.Distinct(StringComparer.Ordinal).Count());
        Assert.IsTrue(allIds.All(x => x.StartsWith("fixture:" + id + ":", StringComparison.Ordinal)));
        // Real WorldScene movement reserves a 0.15-tile margin around buildings.
        // A checkpoint must start outside that margin, not merely outside the raw footprint.
        foreach (var device in state.Simulation.Devices.Values)
        {
            var type = catalog.Devices[device.TypeId];
            bool blocksSpawn = state.PlayerX > device.X - .15 && state.PlayerX < device.X + type.Width + .15
                && state.PlayerY > device.Y - .15 && state.PlayerY < device.Y + type.Height + .15;
            Assert.IsFalse(blocksSpawn, id + " starts inside the collision margin of " + device.Id);
        }
        const string chain = "dawn.device.miner>dawn.device.furnace>dawn.device.press";
        var simulation = new DawnSimulation(catalog, new DawnInventory(catalog), state.Simulation);
        Assert.AreEqual(deviceCount == 5, simulation.HasConnectedChain(chain));
        Assert.AreEqual(deviceCount == 5 ? 1L : 0L, simulation.EventCount("connected_chain", chain));
        using var temp = new TempSave();
        var store = new DawnSaveStore(temp.SavePath, catalog);
        store.Save(state);
        Assert.AreEqual(Normalized(state), Normalized(store.Load()));
    }

    [TestMethod, TestCategory("CI")]
    public void NormalNewGameHasNoDeveloperHistoryOrBookAndDoesNotReuseFixtureIdentity()
    {
        var c = Catalog();
        var normal = DawnCheckpoints.CreateNormal(c);
        Assert.AreEqual("normal", normal.RunKind); Assert.IsFalse(normal.IsFixture);
        Assert.AreEqual("dawn.new_game", normal.CheckpointId);
        Assert.IsFalse(normal.BookAcquired);
        Assert.AreEqual(0, normal.Simulation.EventCounts.Count);
        Assert.AreEqual(0, normal.Simulation.Inventory.KeyItems.Count);
        Assert.AreEqual(0L, normal.Simulation.XP);
        var fixture = DawnCheckpoints.Create("dawn.new_game", c);
        Assert.AreNotEqual(normal.SessionId, fixture.SessionId);
        Assert.AreNotEqual(normal.SaveId, fixture.SaveId);
    }

    [TestMethod, TestCategory("CI")]
    public void CheckpointResetRestoresEveryMutatedSubsystemAndIsDeterministic()
    {
        var c = Catalog();
        var original = DawnCheckpoints.Create("dawn.flight_ready", c);
        string expected = Normalized(original);
        original.PlayerHP = 7;
        original.PlayerX = 9;
        original.Simulation.BatteryEnergy = 2;
        original.Simulation.TechPoints = 999;
        original.Simulation.Devices["home.furnace"].Durability = 1;
        original.Simulation.Links["home.link.ore"].Buffer.ItemId = "dawn.copper_ore";
        original.Simulation.Links["home.link.ore"].Buffer.Lots.Add(new() { Amount = 32 });
        original.ResourceNodes.Values.First().Remaining = 0;
        original.EnemyStates.Values.First().HP = 1;
        original.Grave = new() { RegionId = "dawn.homestead", X = 0, Y = 0, Items = new() { ["dawn.wood"] = 999 } };
        var restored = DawnCheckpoints.Create("dawn.flight_ready", c);
        Assert.AreEqual(expected, Normalized(restored));
        Assert.AreEqual(expected, Normalized(DawnCheckpoints.Create("dawn.flight_ready", c)));
        Assert.IsNull(restored.Grave);
    }

    [TestMethod, TestCategory("CI")]
    public void CrossingAndEndingKeepSingleClaimedConsumedTalismanAndDefeatedGuardian()
    {
        var c = Catalog();
        var crossing = DawnCheckpoints.Create("dawn.crossing", c);
        Assert.IsTrue(crossing.SealOpen && crossing.GuardianKeyClaimed && crossing.TalismanClaimed && crossing.RidgeArrived);
        Assert.AreEqual(1L, crossing.Simulation.Inventory.KeyItems["dawn.ancient_talisman"]);
        Assert.IsFalse(crossing.TalismanConsumed);
        var ending = DawnCheckpoints.Create("dawn.ending", c);
        Assert.AreEqual("xuanhuang.arrival", ending.RegionId);
        Assert.IsTrue(ending.ChapterComplete && ending.TalismanConsumed && !ending.EndingShown);
        Assert.IsFalse(ending.Simulation.Inventory.KeyItems.ContainsKey("dawn.ancient_talisman"));
        Assert.IsTrue(ending.Simulation.GrantedUniqueKeys.Contains("dawn.ancient_talisman"));
        Assert.IsTrue(ending.EnemyStates["dawn.enemy.guardian"].Defeated && ending.EnemyStates["dawn.enemy.guardian"].DropClaimed);
        Assert.AreEqual(1L, ending.Simulation.EventCounts["consumed:dawn.ancient_talisman"]);
    }

    [TestMethod, TestCategory("CI")]
    public void SaveReplacesAtomicallyAndBackupContainsPreviousValidatedState()
    {
        var c = Catalog(); using var temp = new TempSave();
        var store = new DawnSaveStore(temp.SavePath, c);
        var state = DawnCheckpoints.CreateNormal(c);
        store.Save(state);
        Assert.IsFalse(File.Exists(store.BackupPath));
        state.PlayerHP = 75; store.Save(state);
        Assert.AreEqual(75.0, store.Load().PlayerHP);
        Assert.AreEqual(100.0, store.LoadBackup().PlayerHP);
        Assert.IsFalse(File.Exists(store.TempPath));
        File.WriteAllText(store.TempPath, "{interrupted temporary write");
        Assert.AreEqual(75.0, store.Load().PlayerHP, "An incomplete temp file must never replace a valid main file during load.");
    }

    [TestMethod, TestCategory("CI")]
    public void PreviousSaveAddsSceneryTreesAndKeepsExistingGatherProgress()
    {
        var catalog = Catalog();
        using var temp = new TempSave();
        var store = new DawnSaveStore(temp.SavePath, catalog);
        var state = DawnCheckpoints.CreateNormal(catalog);
        var oldTree = state.ResourceNodes["dawn.resource.wood.01"];
        oldTree.Remaining = 0;
        oldTree.RespawnSeconds = 12;
        var legacy = JsonSerializer.SerializeToNode(state)!.AsObject();
        legacy["SaveVersion"] = 1;
        var legacyResources = legacy["ResourceNodes"]!.AsObject();
        foreach (string id in DawnTrees.Placements.Keys.Concat(DawnHerbs.Placements.Keys)) legacyResources.Remove(id);
        string original = legacy.ToJsonString();
        File.WriteAllText(temp.SavePath, original);

        var upgraded = store.Load();
        Assert.AreEqual(original, File.ReadAllText(temp.SavePath));
        Assert.AreEqual(DawnPlaythroughState.CurrentSaveVersion, upgraded.SaveVersion);
        Assert.AreEqual(state.SaveId, upgraded.SaveId);
        Assert.AreEqual(0L, upgraded.ResourceNodes[oldTree.Id].Remaining);
        Assert.AreEqual(12d, upgraded.ResourceNodes[oldTree.Id].RespawnSeconds);
        var addedTree = upgraded.ResourceNodes["dawn.resource.tree.home.grove.01"];
        Assert.AreEqual(oldTree.MaxAmount, addedTree.Remaining);

        addedTree.Remaining -= addedTree.YieldPerGather;
        store.Save(upgraded);
        Assert.AreEqual(original, File.ReadAllText(store.BackupPath));
        Assert.AreEqual(addedTree.Remaining, store.Load().ResourceNodes[addedTree.Id].Remaining);
    }

    [TestMethod, TestCategory("CI")]
    public void VersionTwoSaveKeepsTreeAndHerbProgressWhileAddingBlueFlowers()
    {
        var catalog = Catalog();
        using var temp = new TempSave();
        var state = DawnCheckpoints.CreateNormal(catalog);
        const string treeId = "dawn.resource.tree.home.grove.01";
        const string herbId = "dawn.resource.herb.01";
        state.ResourceNodes[treeId].Remaining = 7;
        state.ResourceNodes[herbId].Remaining = 0;
        state.ResourceNodes[herbId].RespawnSeconds = 21;
        var legacy = JsonSerializer.SerializeToNode(state)!.AsObject();
        legacy["SaveVersion"] = 2;
        foreach (string id in DawnHerbs.Placements.Keys) legacy["ResourceNodes"]!.AsObject().Remove(id);
        File.WriteAllText(temp.SavePath, legacy.ToJsonString());

        var loaded = new DawnSaveStore(temp.SavePath, catalog).Load();
        Assert.AreEqual(DawnPlaythroughState.CurrentSaveVersion, loaded.SaveVersion);
        Assert.AreEqual(7L, loaded.ResourceNodes[treeId].Remaining);
        Assert.AreEqual(0L, loaded.ResourceNodes[herbId].Remaining);
        Assert.AreEqual(21d, loaded.ResourceNodes[herbId].RespawnSeconds);
        Assert.IsTrue(DawnHerbs.Placements.Keys.All(id => loaded.ResourceNodes[id].Remaining == 6));
    }

    [TestMethod, TestCategory("CI")]
    [DataRow(true)]
    [DataRow(false)]
    public void UpgradeDoesNotRestoreMissingNodesInDamagedSaves(bool legacy)
    {
        var catalog = Catalog();
        using var temp = new TempSave();
        var state = JsonSerializer.SerializeToNode(DawnCheckpoints.CreateNormal(catalog))!.AsObject();
        var nodes = state["ResourceNodes"]!.AsObject();
        if (legacy)
        {
            state["SaveVersion"] = 1;
            foreach (string id in DawnTrees.Placements.Keys.Concat(DawnHerbs.Placements.Keys)) nodes.Remove(id);
            nodes.Remove("dawn.resource.wood.01");
        }
        else nodes.Remove("dawn.resource.herb.home.flowers.01");
        string damaged = state.ToJsonString();
        File.WriteAllText(temp.SavePath, damaged);

        var store = new DawnSaveStore(temp.SavePath, catalog);
        Assert.ThrowsException<InvalidDataException>(() => store.Load());
        Assert.AreEqual(damaged, File.ReadAllText(temp.SavePath));
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("unknown_version")]
    [DataRow("truncated_json")]
    [DataRow("missing_version")]
    [DataRow("array_root")]
    [DataRow("null_region")]
    public void CorruptMainIsPreservedAndRecoveryRequiresExplicitValidatedBackupChoice(string corruption)
    {
        var c = Catalog(); using var temp = new TempSave();
        var store = new DawnSaveStore(temp.SavePath, c);
        var state = DawnCheckpoints.CreateNormal(c);
        store.Save(state); state.PlayerHP = 80; store.Save(state);
        var node = JsonNode.Parse(File.ReadAllText(store.MainPath))!.AsObject();
        string broken;
        if (corruption == "unknown_version") { node["SaveVersion"] = 900; broken = node.ToJsonString(); }
        else if (corruption == "missing_version") { node.Remove("SaveVersion"); broken = node.ToJsonString(); }
        else if (corruption == "null_region") { node["RegionId"] = null; broken = node.ToJsonString(); }
        else broken = corruption == "array_root" ? "[]" : "{\"SaveVersion\":";
        File.WriteAllText(store.MainPath, broken);
        Assert.ThrowsException<InvalidDataException>(() => store.Load());
        Assert.ThrowsException<InvalidDataException>(() => store.Save(state));
        Assert.AreEqual(broken, File.ReadAllText(store.MainPath));
        Assert.IsNull(store.LastRecoveryArchivePath);
        var recovered = store.LoadBackup(); // Explicit user recovery selection.
        Assert.AreEqual(100.0, recovered.PlayerHP);
        store.Save(recovered);
        Assert.AreEqual(100.0, store.Load().PlayerHP);
        Assert.IsNotNull(store.LastRecoveryArchivePath);
        Assert.AreEqual(broken, File.ReadAllText(store.LastRecoveryArchivePath));
        Assert.AreEqual(100.0, store.LoadBackup().PlayerHP, "The good backup must not be replaced by the corrupt main file.");
    }

    [TestMethod, TestCategory("CI")]
    [DataRow("point_balance")]
    [DataRow("player_position")]
    [DataRow("nan_health")]
    [DataRow("resource_remaining")]
    [DataRow("missing_node")]
    [DataRow("guardian_duplicate")]
    public void InvalidPlaythroughCannotOverwriteGoodMainOrCreateTemp(string defect)
    {
        var c = Catalog(); using var temp = new TempSave();
        var store = new DawnSaveStore(temp.SavePath, c);
        var state = DawnCheckpoints.CreateNormal(c); store.Save(state);
        string before = File.ReadAllText(store.MainPath);
        switch (defect)
        {
            case "point_balance": state.Simulation.TechPoints = 1; break;
            case "player_position": state.PlayerX = 150; break;
            case "nan_health": state.PlayerHP = double.NaN; break;
            case "resource_remaining": state.ResourceNodes.Values.First().Remaining = -1; break;
            case "missing_node": state.ResourceNodes.Remove(state.ResourceNodes.Keys.First()); break;
            case "guardian_duplicate": state.GuardianKeyClaimed = true; break;
        }
        Assert.ThrowsException<InvalidDataException>(() => store.Save(state));
        Assert.AreEqual(before, File.ReadAllText(store.MainPath));
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod, TestCategory("CI")]
    public void BadCheckpointAndUnknownAnchorNeverFallBackToNormalSpawn()
    {
        Assert.ThrowsException<InvalidDataException>(() => DawnCheckpoints.Create("dawn.cave", Catalog()));
        Assert.ThrowsException<InvalidDataException>(() => DawnCheckpoints.Create("../normal", Catalog()));
        Assert.ThrowsException<InvalidDataException>(() => DawnMapAnchors.Get("missing.anchor"));
    }
}
