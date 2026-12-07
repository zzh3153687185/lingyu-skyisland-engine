using AuraEngine.Demo.Dawn.Runtime;
using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.DevStudio.Core;
using AuraEngine.Framework;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class DawnLaunchProtocolTests
{
    private string _root = null!;
    private string Studio => Path.Combine(_root, ".dev-studio");
    private string Profiles => Path.Combine(Studio, "sessions", "source", "runtime", "Profiles");

    internal static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "development", "versions.json"))) return folder.FullName;
        throw new DirectoryNotFoundException("Dawn repository root was not found.");
    }

    private static DawnCatalog Catalog() => DawnCatalog.LoadCsvDirectory(Path.Combine(RepositoryRoot(), "AuraEngine.Test", "Fixtures", "Dawn"));
    private static string Json(DawnPlaythroughState state) => JsonSerializer.Serialize(state);

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "DawnLaunchProtocol-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Profiles);
    }

    [TestCleanup]
    public void Cleanup()
    {
        string prefix = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "DawnLaunchProtocol-tests")) + Path.DirectorySeparatorChar;
        string absolute = Path.GetFullPath(_root);
        if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !Guid.TryParseExact(Path.GetFileName(absolute), "N", out _))
            throw new InvalidOperationException("Refusing to delete a directory not owned by this test.");
        if (Directory.Exists(absolute)) Directory.Delete(absolute, recursive: true);
    }

    [TestMethod]
    public void NormalOpeningRouteResumesWithTheSameGuideResourcesAndTool()
    {
        var catalog = DawnCatalog.LoadCsvDirectory(Path.Combine(RepositoryRoot(), "AuraEngine", "Content", "Demo", "Dawn", "Config"));
        var save = DawnLaunchState.CreateNew(catalog, developer: false);
        var sim = new DawnSimulation(catalog, new DawnInventory(catalog), save.Simulation);
        var file = new DawnSaveStore(DawnLaunchState.SavePathFor(Profiles, developer: false), catalog);
        string saveId = save.SaveId;
        Vector2f Position() => new((float)save.PlayerX, (float)save.PlayerY);
        DawnSession.OpeningGuide? Guide() => DawnSession.ResolveOpeningGuide(save, sim, catalog, Position());

        void ContinueFromDisk()
        {
            save.Simulation = sim.CaptureState();
            file.Save(save);
            save = DawnLaunchState.Continue(Profiles, catalog, developer: false, backup: false);
            sim = new(catalog, new DawnInventory(catalog), save.Simulation);
            Assert.AreEqual(saveId, save.SaveId);
            Assert.AreEqual("normal", save.RunKind);
            Assert.IsFalse(save.IsFixture);
        }

        void Visit(Vector2f position)
        {
            save.PlayerX = position.X;
            save.PlayerY = position.Y;
            DawnSession.RecordExplorationAt(save, sim, position);
        }

        string GatherAtMarker(string itemId)
        {
            var guide = Guide()!;
            Assert.AreEqual(itemId, guide.Icon);
            Assert.IsNotNull(guide.Target);
            Visit(guide.Target.Value);
            var node = save.ResourceNodes.Values.Single(n => n.ItemId == itemId && n.X == save.PlayerX && n.Y == save.PlayerY);
            string? target = node.Id;
            long before = node.Remaining;
            var (result, amount) = DawnGatherAction.Attempt(sim, node, ref target);
            Assert.IsTrue(result.Success, result.Code);
            Assert.AreEqual(before - amount, node.Remaining);
            return node.Id;
        }

        Assert.AreEqual("dawn.book", Guide()!.Icon);
        Visit(Guide()!.Target!.Value);
        Assert.IsTrue(Guide()!.BookInReach);
        Assert.IsTrue(sim.GrantKeyItem("dawn.book").Success);
        save.BookAcquired = true;
        ContinueFromDisk();
        Assert.AreEqual(1L, sim.Inventory.Count("dawn.book"));
        Assert.IsTrue(sim.State.CompletedQuests.Contains("dawn.quest.awaken"));
        Assert.AreEqual(Vector2f.Zero, Guide()!.Target!.Value);
        Visit(new(-7, 0)); // In the power region, outside the workshop's discovery bounds.
        Assert.AreEqual(0L, sim.EventCount("discovered", "dawn.homestead"));
        Visit(Guide()!.Target!.Value);
        Assert.AreEqual(1L, sim.EventCount("discovered", "dawn.homestead"));
        string woodId = GatherAtMarker("dawn.wood");
        long woodLeft = save.ResourceNodes[woodId].Remaining;
        long wood = sim.Inventory.Count("dawn.wood");
        Assert.IsFalse(sim.TryCraftHand("dawn.recipe.crude_tool").Success);
        ContinueFromDisk();
        Assert.AreEqual(woodLeft, save.ResourceNodes[woodId].Remaining);
        Assert.AreEqual(wood, sim.Inventory.Count("dawn.wood"));
        Assert.AreEqual(0L, sim.EventCount("crafted", "dawn.crude_tool"));
        GatherAtMarker("dawn.stone");
        Assert.AreEqual("dawn.crude_tool", Guide()!.Icon);
        var ore = save.ResourceNodes.Values.First(n => n.ItemId == "dawn.copper_ore");
        string? oreTarget = ore.Id;
        Assert.IsTrue(DawnGatherAction.MissingTool(ore, sim.Inventory.Count("dawn.crude_tool") > 0, ref oreTarget));
        Assert.IsNull(oreTarget);
        Assert.IsTrue(sim.TryCraftHand("dawn.recipe.crude_tool").Success);
        save.SelectedSlot = sim.Inventory.Capture().Slots.FindIndex(slot => slot?.ItemId == "dawn.crude_tool");
        var equipped = DawnEquipmentInspection.Project(sim.Inventory.Capture(), save.SelectedSlot);
        Assert.IsNotNull(equipped.HeldInstanceId);
        ContinueFromDisk();
        Assert.AreEqual(1L, sim.EventCount("crafted", "dawn.crude_tool"));
        Assert.IsTrue(sim.State.CompletedQuests.Contains("dawn.quest.tools"));
        Assert.IsNull(Guide());
        Assert.AreEqual(equipped, DawnEquipmentInspection.Project(sim.Inventory.Capture(), save.SelectedSlot));
        ore = save.ResourceNodes[ore.Id];
        oreTarget = ore.Id;
        Assert.IsFalse(DawnGatherAction.MissingTool(ore, sim.Inventory.Count("dawn.crude_tool") > 0, ref oreTarget));
        Assert.IsTrue(DawnGatherAction.Attempt(sim, ore, ref oreTarget).Result.Success);
        Assert.IsTrue(sim.Inventory.Count("dawn.copper_ore") > 0);
        Assert.IsFalse(File.Exists(DawnLaunchState.SavePathFor(Profiles, developer: true)));
    }

    [TestMethod]
    public void StudioManifestAndPackagedCheckpointTableExposeExactlyTheRuntimeEightNodes()
    {
        var manifest = StudioManifest.Read(Path.Combine(RepositoryRoot(), "development", "versions.json"));
        var dawn = manifest.Versions.Single(v => v.Id == "dawn");
        CollectionAssert.AreEquivalent(DawnCheckpoints.Ids.ToArray(), dawn.Nodes.Select(n => n.Id).ToArray());
        Assert.IsTrue(dawn.DevelopmentProtocol);
        CollectionAssert.Contains(dawn.Arguments, "--content-mode");
        CollectionAssert.Contains(dawn.Arguments, "dawn");
        var packaged = DawnCatalog.LoadCsvDirectory(Path.Combine(RepositoryRoot(), "AuraEngine", "Content", "Demo", "Dawn", "Config"));
        foreach (string id in DawnCheckpoints.Ids) _ = DawnCheckpoints.Create(id, packaged);
    }

    [TestMethod]
    public void IntegratedDawnDefaultsToThisRepositoryButAllowsExplicitLocalOverride()
    {
        var repository = RepositoryRoot();
        var manifest = StudioManifest.Read(Path.Combine(repository, "development", "versions.json"));
        var dawn = manifest.Versions.Single(v => v.Id == "dawn");
        Assert.AreEqual(".", dawn.SourceDirectory);
        Assert.AreEqual("origin/codex/dawn-r2-studio-combined-1126", dawn.GitRef);

        var store = new StudioLocalSources(Path.Combine(_root, "source-settings"));
        var defaultChoice = store.Choose(repository, dawn);
        Assert.AreEqual("manifest", defaultChoice.Kind);
        Assert.AreEqual(Path.GetFullPath(repository), defaultChoice.Directory);

        var local = Path.Combine(_root, "alternate-source");
        Directory.CreateDirectory(Path.Combine(local, "AuraEngine.DesktopGL"));
        File.WriteAllText(Path.Combine(local, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj"), "test");
        Directory.CreateDirectory(Path.Combine(local, ".git"));
        store.Set(dawn.Id, local);
        var overrideChoice = store.Choose(repository, dawn);
        Assert.AreEqual("local", overrideChoice.Kind);
        Assert.AreEqual(local, overrideChoice.Directory);
        store.Clear(dawn.Id);
        Assert.AreEqual(Path.GetFullPath(repository), store.Choose(repository, dawn).Directory);
    }

    [TestMethod]
    [DataRow("dawn.new_game")]
    [DataRow("dawn.first_ingot")]
    [DataRow("dawn.automation")]
    [DataRow("dawn.flight_ready")]
    [DataRow("dawn.guardian")]
    [DataRow("dawn.talisman")]
    [DataRow("dawn.crossing")]
    [DataRow("dawn.ending")]
    public void EveryFreshDeveloperNodeHasItsOwnIdentityAndCannotChangeTheNormalSaveOrWorld(string id)
    {
        var catalog = Catalog();
        var player = DawnLaunchState.CreateNew(catalog, developer: false);
        string playerPath = DawnLaunchState.SavePathFor(Profiles, false);
        new DawnSaveStore(playerPath, catalog).Save(player);
        byte[] playerBytes = File.ReadAllBytes(playerPath);
        string playerWorld = Path.Combine(Profiles, "Worlds", DawnWorldProfiles.DirectoryFor(player, false), "chunk.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(playerWorld)!);
        File.WriteAllBytes(playerWorld, new byte[] { 1, 4, 9, 16 });
        var prepared = DawnLaunchState.PrepareCheckpoint(id, Profiles, catalog, allowSnapshotResume: true);
        Assert.IsFalse(prepared.ResumesSnapshot);
        Assert.AreEqual(id, prepared.State.CheckpointId);
        Assert.AreEqual("developer", prepared.State.RunKind); Assert.IsTrue(prepared.State.IsFixture);
        Assert.AreNotEqual(player.SaveId, prepared.State.SaveId);
        Assert.AreNotEqual(DawnWorldProfiles.DirectoryFor(player, false), DawnWorldProfiles.DirectoryFor(prepared.State, true));
        string developerPath = DawnLaunchState.SavePathFor(Profiles, true);
        Assert.IsFalse(File.Exists(developerPath), "Preparing a fixture must not write a journey before the scene accepts it.");
        new DawnSaveStore(developerPath, catalog).Save(prepared.State);
        prepared.Accept();
        var second = DawnLaunchState.PrepareCheckpoint(id, Profiles, catalog, allowSnapshotResume: false);
        Assert.AreNotEqual(prepared.State.SaveId, second.State.SaveId);
        Assert.AreNotEqual(prepared.State.SessionId, second.State.SessionId);
        CollectionAssert.AreEqual(playerBytes, File.ReadAllBytes(playerPath));
        CollectionAssert.AreEqual(new byte[] { 1, 4, 9, 16 }, File.ReadAllBytes(playerWorld));
        Assert.ThrowsException<InvalidDataException>(() => DawnWorldProfiles.DirectoryFor(prepared.State, developer: false));
    }

    [TestMethod]
    public void StudioNewGameIsADeveloperEmptyRunAndPlayerNewGameRemainsNormal()
    {
        var catalog = Catalog();
        var developer = DawnLaunchState.CreateNew(catalog, true);
        var player = DawnLaunchState.CreateNew(catalog, false);
        Assert.AreEqual("dawn.new_game", developer.CheckpointId);
        Assert.IsTrue(developer.IsFixture); Assert.AreEqual("developer", developer.RunKind);
        Assert.IsFalse(player.IsFixture); Assert.AreEqual("normal", player.RunKind);
        Assert.AreEqual(0L, developer.Simulation.XP); Assert.AreEqual(0, developer.Simulation.Devices.Count);
        Assert.AreEqual(0L, player.Simulation.XP); Assert.AreEqual(0, player.Simulation.Devices.Count);
        StringAssert.StartsWith(DawnWorldProfiles.DirectoryFor(developer, true), "dawn-developer-");
        StringAssert.StartsWith(DawnWorldProfiles.DirectoryFor(player, false), "dawn-player-");
    }

    [TestMethod]
    public void ActualStudioSnapshotResumesAllChangedDataThenExplicitNavigationCreatesAFreshFixture()
    {
        var catalog = Catalog();
        var original = DawnCheckpoints.Create("dawn.flight_ready", catalog);
        original.PlayerHP = 68; original.SelectedSlot = 3; original.GameSeconds = 42.5;
        original.Simulation.BatteryEnergy = 47;
        original.Simulation.Devices["home.furnace"].Durability = 63.75;
        original.ResourceNodes.Values.First().Remaining -= 4;
        original.EnemyStates.Values.First().HP = 7;
        original.Grave = new() { RegionId = "dawn.homestead", X = 0, Y = 0, Items = new() { ["dawn.wood"] = 3 } };
        string sourceSave = DawnLaunchState.SavePathFor(Profiles, true);
        new DawnSaveStore(sourceSave, catalog).Save(original);
        byte[] saveBytes = File.ReadAllBytes(sourceSave);
        string worldFile = Path.Combine(Profiles, "Worlds", DawnWorldProfiles.DirectoryFor(original, true), "terrain.chk");
        Directory.CreateDirectory(Path.GetDirectoryName(worldFile)!);
        byte[] chunk = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        File.WriteAllBytes(worldFile, chunk);
        var snapshots = new SnapshotStore(Studio);
        snapshots.Capture("dawn", "changed_flight", Profiles, "source-commit");
        string restored = Path.Combine(Studio, "sessions", "restored", "runtime", "Profiles");
        snapshots.Restore("dawn", "changed_flight", restored);
        string marker = Path.Combine(restored, DawnLaunchState.ResumeMarkerName);
        File.WriteAllText(marker, DawnLaunchState.SnapshotResumeMarker);
        var resume = DawnLaunchState.PrepareCheckpoint("dawn.ending", restored, catalog, true);
        Assert.IsTrue(resume.ResumesSnapshot);
        Assert.AreEqual(Json(original), Json(resume.State), "Snapshot continue must not replace progress with the selected fixture.");
        Assert.IsTrue(File.Exists(marker), "Preparing/loading is not yet an accepted scene transition.");
        resume.Accept(); resume.Accept();
        Assert.IsFalse(File.Exists(marker));
        CollectionAssert.AreEqual(chunk, File.ReadAllBytes(Path.Combine(restored, "Worlds", DawnWorldProfiles.DirectoryFor(resume.State, true), "terrain.chk")));
        var fresh = DawnLaunchState.PrepareCheckpoint("dawn.ending", restored, catalog, false);
        Assert.IsFalse(fresh.ResumesSnapshot); Assert.AreEqual("dawn.ending", fresh.State.CheckpointId);
        Assert.AreNotEqual(original.SaveId, fresh.State.SaveId);
        Assert.AreNotEqual(original.SessionId, fresh.State.SessionId);
        Assert.AreEqual(100.0, fresh.State.PlayerHP);
        Assert.AreEqual("xuanhuang.arrival", fresh.State.RegionId);
        CollectionAssert.AreEqual(saveBytes, File.ReadAllBytes(sourceSave));
        string snapshotSave = Path.Combine(Studio, "snapshots", "dawn", "changed_flight", "Profiles", "Dawn", "developer", "journey.json");
        CollectionAssert.AreEqual(saveBytes, File.ReadAllBytes(snapshotSave));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("snapshot-resume-v2")]
    [DataRow("snapshot-resume-v1\n")]
    public void UnknownResumeProtocolPreservesTheMarkerAndSave(string content)
    {
        var catalog = Catalog();
        string main = DawnLaunchState.SavePathFor(Profiles, true);
        new DawnSaveStore(main, catalog).Save(DawnCheckpoints.Create("dawn.automation", catalog));
        byte[] bytes = File.ReadAllBytes(main);
        string marker = Path.Combine(Profiles, DawnLaunchState.ResumeMarkerName);
        File.WriteAllText(marker, content);
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.PrepareCheckpoint("dawn.new_game", Profiles, catalog, true));
        Assert.AreEqual(content, File.ReadAllText(marker));
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(main));
    }

    [TestMethod]
    public void FailedResumeNeverFallsBackToTheSelectedFixtureOrConsumesItsIntent()
    {
        var catalog = Catalog();
        string marker = Path.Combine(Profiles, DawnLaunchState.ResumeMarkerName);
        File.WriteAllText(marker, DawnLaunchState.SnapshotResumeMarker);
        Assert.ThrowsException<FileNotFoundException>(() => DawnLaunchState.PrepareCheckpoint("dawn.ending", Profiles, catalog, true));
        string main = DawnLaunchState.SavePathFor(Profiles, true);
        new DawnSaveStore(main, catalog).Save(DawnCheckpoints.CreateNormal(catalog)); // Valid JSON, wrong mode.
        byte[] wrongMode = File.ReadAllBytes(main);
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.PrepareCheckpoint("dawn.ending", Profiles, catalog, true));
        CollectionAssert.AreEqual(wrongMode, File.ReadAllBytes(main));
        File.WriteAllText(main, "{broken main");
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.PrepareCheckpoint("dawn.ending", Profiles, catalog, true));
        Assert.AreEqual("{broken main", File.ReadAllText(main));
        Assert.AreEqual(DawnLaunchState.SnapshotResumeMarker, File.ReadAllText(marker));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ContinueRefusesWrongModeBackupBeforeItCanReplaceTheMain(bool developer)
    {
        var catalog = Catalog();
        string path = DawnLaunchState.SavePathFor(Profiles, developer);
        var main = DawnLaunchState.CreateNew(catalog, developer);
        new DawnSaveStore(path, catalog).Save(main);
        new DawnSaveStore(path + ".bak", catalog).Save(DawnLaunchState.CreateNew(catalog, !developer));
        byte[] before = File.ReadAllBytes(path), backupBefore = File.ReadAllBytes(path + ".bak");
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, developer, backup: true));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(backupBefore, File.ReadAllBytes(path + ".bak"));
        Assert.IsFalse(File.Exists(path + ".tmp"));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ExplicitContinueRecoveryPreservesCorruptMainAndTheGoodBackupInEachMode(bool developer, bool nullRegion)
    {
        var catalog = Catalog();
        string path = DawnLaunchState.SavePathFor(Profiles, developer);
        var store = new DawnSaveStore(path, catalog);
        var state = DawnLaunchState.CreateNew(catalog, developer);
        store.Save(state); state.PlayerHP = 79; store.Save(state);
        byte[] goodBackup = File.ReadAllBytes(store.BackupPath);
        string broken = "{broken current";
        if (nullRegion)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            node["RegionId"] = null;
            broken = node.ToJsonString();
        }
        File.WriteAllText(path, broken);
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, developer, backup: false));
        Assert.AreEqual(broken, File.ReadAllText(path));
        var recovered = DawnLaunchState.Continue(Profiles, catalog, developer, backup: true);
        Assert.AreEqual(100.0, recovered.PlayerHP);
        Assert.AreEqual(state.SaveId, recovered.SaveId);
        Assert.AreEqual(100.0, new DawnSaveStore(path, catalog).Load().PlayerHP);
        CollectionAssert.AreEqual(goodBackup, File.ReadAllBytes(store.BackupPath));
        string archive = Directory.GetFiles(Path.GetDirectoryName(path)!, "journey.json.corrupt-*").Single();
        Assert.AreEqual(broken, File.ReadAllText(archive));
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod]
    [DataRow(false, "grave_region")]
    [DataRow(true, "grave_region")]
    [DataRow(false, "stack_item")]
    [DataRow(true, "stack_item")]
    [DataRow(false, "technology")]
    [DataRow(true, "technology")]
    [DataRow(false, "quest")]
    [DataRow(true, "quest")]
    [DataRow(false, "unique_key")]
    [DataRow(true, "unique_key")]
    public void NullNestedReferencesPermitExplicitRecoveryWithoutLosingBackup(bool developer, string defect)
    {
        var catalog = Catalog();
        string path = DawnLaunchState.SavePathFor(Profiles, developer);
        var store = new DawnSaveStore(path, catalog);
        var state = DawnLaunchState.CreateNew(catalog, developer);
        state.Grave = new DawnGraveState { RegionId = "dawn.cave", X = -18, Y = -12, Items = new() { ["dawn.wood"] = 1 } };
        state.Simulation.Inventory.Slots[0] = new DawnItemStack { ItemId = "dawn.wood", Amount = 1 };
        store.Save(state); state.PlayerHP = 79; store.Save(state);
        byte[] backup = File.ReadAllBytes(store.BackupPath);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var simulation = node["Simulation"]!;
        if (defect == "grave_region") node["Grave"]!["RegionId"] = null;
        else if (defect == "stack_item") simulation["Inventory"]!["Slots"]![0]!["ItemId"] = null;
        else
        {
            string field = defect == "technology" ? "UnlockedTech" : defect == "quest" ? "CompletedQuests" : "GrantedUniqueKeys";
            ((System.Text.Json.Nodes.JsonArray)simulation[field]!).Add((System.Text.Json.Nodes.JsonNode?)null);
        }
        string broken = node.ToJsonString(); File.WriteAllText(path, broken);
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, developer, backup: false));
        Assert.AreEqual(broken, File.ReadAllText(path));
        var recovered = DawnLaunchState.Continue(Profiles, catalog, developer, backup: true);
        Assert.AreEqual(100.0, recovered.PlayerHP);
        Assert.AreEqual(state.SaveId, recovered.SaveId);
        CollectionAssert.AreEqual(backup, File.ReadAllBytes(store.BackupPath));
        string archive = Directory.GetFiles(Path.GetDirectoryName(path)!, "journey.json.corrupt-*").Single();
        Assert.AreEqual(broken, File.ReadAllText(archive));
        Assert.AreEqual(100.0, new DawnSaveStore(path, catalog).Load().PlayerHP);
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod]
    [DataRow(false, "device_type")]
    [DataRow(true, "device_type")]
    [DataRow(false, "device_region")]
    [DataRow(true, "device_region")]
    [DataRow(false, "link_source")]
    [DataRow(true, "link_source")]
    [DataRow(false, "link_target")]
    [DataRow(true, "link_target")]
    [DataRow(false, "link_item")]
    [DataRow(true, "link_item")]
    [DataRow(false, "buffer_item")]
    [DataRow(true, "buffer_item")]
    public void NullDeviceLinkAndNonemptyBufferReferencesPermitExplicitRecovery(bool developer, string defect)
    {
        var catalog = Catalog();
        // Seed a complete, validated device network as a fault-injection fixture in each profile mode.
        var state = DawnCheckpoints.Create("dawn.flight_ready", catalog);
        if (!developer)
        {
            state.RunKind = "normal";
            state.IsFixture = false;
            state.CheckpointId = "dawn.new_game";
        }
        var buffer = state.Simulation.Links["home.link.ore"].Buffer;
        buffer.ItemId = "dawn.copper_ore";
        buffer.Lots.Add(new DawnMaterialLot { Amount = 1 });
        string path = DawnLaunchState.SavePathFor(Profiles, developer);
        var store = new DawnSaveStore(path, catalog);
        store.Save(state); state.PlayerHP = 79; store.Save(state);
        byte[] backup = File.ReadAllBytes(store.BackupPath);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var simulation = node["Simulation"]!;
        var device = simulation["Devices"]!["home.furnace"]!;
        var link = simulation["Links"]!["home.link.ore"]!;
        switch (defect)
        {
            case "device_type": device["TypeId"] = null; break;
            case "device_region": device["RegionId"] = null; break;
            case "link_source": link["SourceId"] = null; break;
            case "link_target": link["TargetId"] = null; break;
            case "link_item": link["ItemId"] = null; break;
            case "buffer_item": link["Buffer"]!["ItemId"] = null; break;
            default: throw new ArgumentOutOfRangeException(nameof(defect));
        }
        string broken = node.ToJsonString();
        File.WriteAllText(path, broken);
        byte[] brokenBytes = File.ReadAllBytes(path);
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, developer, backup: false));
        CollectionAssert.AreEqual(brokenBytes, File.ReadAllBytes(path));
        var recovered = DawnLaunchState.Continue(Profiles, catalog, developer, backup: true);
        Assert.AreEqual(100.0, recovered.PlayerHP);
        Assert.AreEqual(state.SaveId, recovered.SaveId);
        CollectionAssert.AreEqual(backup, File.ReadAllBytes(store.BackupPath));
        string archive = Directory.GetFiles(Path.GetDirectoryName(path)!, "journey.json.corrupt-*").Single();
        CollectionAssert.AreEqual(brokenBytes, File.ReadAllBytes(archive));
        Assert.AreEqual(100.0, new DawnSaveStore(path, catalog).Load().PlayerHP);
        Assert.IsFalse(File.Exists(store.TempPath));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EmptyBufferMayStillHaveNullItemId(bool developer)
    {
        var catalog = Catalog();
        var state = DawnCheckpoints.Create("dawn.flight_ready", catalog);
        if (!developer)
        {
            state.RunKind = "normal";
            state.IsFixture = false;
            state.CheckpointId = "dawn.new_game";
        }
        var buffer = state.Simulation.Links["home.link.ore"].Buffer;
        Assert.AreEqual(0L, buffer.Amount);
        buffer.ItemId = null!;
        var store = new DawnSaveStore(DawnLaunchState.SavePathFor(Profiles, developer), catalog);
        store.Save(state);
        var loaded = DawnLaunchState.Continue(Profiles, catalog, developer, backup: false);
        Assert.IsNull(loaded.Simulation.Links["home.link.ore"].Buffer.ItemId);
    }

    [TestMethod]
    public void BothCorruptFilesAreRetainedAndCannotProduceAnAutomaticNewJourney()
    {
        var catalog = Catalog();
        string path = DawnLaunchState.SavePathFor(Profiles, false);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{broken main"); File.WriteAllText(path + ".bak", "{broken backup");
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, false, false));
        Assert.ThrowsException<InvalidDataException>(() => DawnLaunchState.Continue(Profiles, catalog, false, true));
        Assert.AreEqual("{broken main", File.ReadAllText(path));
        Assert.AreEqual("{broken backup", File.ReadAllText(path + ".bak"));
        Assert.IsFalse(File.Exists(path + ".tmp"));
        Assert.AreEqual(2, Directory.GetFiles(Path.GetDirectoryName(path)!).Length);
    }
}
