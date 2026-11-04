using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;
using System.Text.Json;

namespace AuraEngine.Test;

/// <summary>Exercises real entity creation and disk saves without creating graphics resources.</summary>
[TestClass, TestCategory("CI"), DoNotParallelize]
public sealed class EntityPersistenceTests
{
    private string _root = null!, _previousDirectory = null!;
    private GlobalProfile? _previousGlobal;
    private object? _previousAssemblies;
    private PropertyInfo _assembliesProperty = null!;
    private World? _world;

    [TestInitialize]
    public void Setup()
    {
        _previousDirectory = Environment.CurrentDirectory;
        _previousGlobal = GlobalProfile.Instance;
        _assembliesProperty = GameStates.InitializeData.GetType().GetProperty(nameof(GameStates.IInitializeData.LoadedAssemblies))!;
        _previousAssemblies = _assembliesProperty.GetValue(GameStates.InitializeData);
        _root = Path.Combine(Path.GetTempPath(), "AuraEntityPersistence-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Environment.CurrentDirectory = _root;
        GlobalProfile.Instance = new GlobalProfile();
        _assembliesProperty.SetValue(GameStates.InitializeData, new Assembly[] { typeof(World).Assembly });
    }

    [TestCleanup]
    public void Cleanup()
    {
        try { _world?.Dispose(); }
        finally
        {
            _assembliesProperty.SetValue(GameStates.InitializeData, _previousAssemblies);
            GlobalProfile.Instance = _previousGlobal!;
            Environment.CurrentDirectory = _previousDirectory;
            // Only this test's GUID directory is removed; no repository or user profile is touched.
            if (Directory.Exists(_root) && (_world is null || _world.GameTicks.Stop(TimeSpan.FromSeconds(2))))
                Directory.Delete(_root, true);
        }
    }

    private World CreateWorld() => _world = new World(new WorldSettings("persistence-test"));
    private static string EntityDirectory(World world) => Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, world.Settings.DirectoryName, WorldBuffer.ENTITY_DAT_DIRECTORY);
    private static string MetadataPath(World world) => Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, world.Settings.DirectoryName, "Metadata", "ebuf.dat");
    private static Guid[] SavedEntityIds(World world)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(MetadataPath(world)));
        return document.RootElement.GetProperty("TemplateIds").EnumerateArray().Select(pair => pair.GetProperty("Key").GetGuid()).ToArray();
    }
    private static void Save(World world) => Assert.AreEqual(0, world.Files.SaveAll().Count(), "A production profile save failed.");

    [TestMethod]
    public void TransientEntityStaysLiveButNeverWritesEntityFileOrMetadataEvenOnDispose()
    {
        World world = CreateWorld();
        var template = new TransientTemplate();
        var entity = world.DataBuffers.Entities.Create<PersistenceData>(template);
        entity.Data.Marker = "transient visual only";
        Assert.IsFalse(template.Persistent);
        Assert.AreEqual(1, world.DataBuffers.Entities.GetIn(new RectangleI(-1, -1, 3, 3)).Length, "Transient must remain available to runtime queries.");
        Save(world);
        Assert.AreEqual(0, SavedEntityIds(world).Length);
        Assert.AreEqual(0, Directory.GetFiles(EntityDirectory(world), "*.dat").Length);
        entity.Dispose();
        entity.Dispose();
        Assert.IsTrue(entity.Disposed);
        Save(world);
        world.Dispose();
        Assert.AreEqual(0, SavedEntityIds(world).Length);
        Assert.AreEqual(0, Directory.GetFiles(EntityDirectory(world), "*.dat").Length);
    }

    [TestMethod]
    public void DefaultPersistentEntityStillWritesDataAndMetadataBesideTransientEntity()
    {
        World world = CreateWorld();
        var template = new PersistentTemplate();
        Assert.IsTrue(template.Persistent, "Templates that do not override the new property must remain persistent.");
        var persistent = world.DataBuffers.Entities.Create<PersistenceData>(template);
        persistent.Data.Marker = "saved on disk";
        var transient = world.DataBuffers.Entities.Create<PersistenceData>(new TransientTemplate());
        transient.Data.Marker = "must not be saved";
        Save(world);
        CollectionAssert.AreEquivalent(new[] { persistent.Id }, SavedEntityIds(world));
        string entityFile = Path.Combine(EntityDirectory(world), $"{persistent.Id:N}.dat");
        CollectionAssert.AreEquivalent(new[] { entityFile }, Directory.GetFiles(EntityDirectory(world), "*.dat"));
        using (JsonDocument data = JsonDocument.Parse(File.ReadAllBytes(entityFile)))
            Assert.AreEqual("saved on disk", data.RootElement.GetProperty(nameof(PersistenceData.Marker)).GetString());
        persistent.Data.Marker = "updated before world shutdown";
        world.Dispose();
        using (JsonDocument data = JsonDocument.Parse(File.ReadAllBytes(entityFile)))
            Assert.AreEqual("updated before world shutdown", data.RootElement.GetProperty(nameof(PersistenceData.Marker)).GetString());
        CollectionAssert.AreEquivalent(new[] { persistent.Id }, SavedEntityIds(world));
        Assert.IsFalse(File.Exists(Path.Combine(EntityDirectory(world), $"{transient.Id:N}.dat")));
    }

    [TestMethod]
    public void RealWorldClockPausesForThreeTicksResumesAndTimeFlowReadsHaveNoSideEffects()
    {
        World world = CreateWorld();
        ITimeInteracter clock = world.GlobalData.TimeManager;
        // The production manager constructor only binds world adapters. Do not Initialize
        // it: that would attach UI objects and require a graphics context.
        Type managerType = typeof(WorldScene).GetNestedType("SinglePlayerInteractManager", BindingFlags.NonPublic)!;
        object manager = Activator.CreateInstance(managerType, [world])!;
        PropertyInfo managerFlow = managerType.GetProperty("TimeFlow")!;
        using ManualResetEventSlim completed = new();
        List<double> pausedSamples = [];
        double pausedAt = 0, resumedAt = 0;
        bool pausedReadsPure = false, resumedReadsPure = false;
        int phase = 0;
        Exception? callbackFailure = null;
        world.GameTicks.Register(_ =>
        {
            if (phase == 3) return;
            try
            {
                if (phase == 0)
                {
                    world.GlobalData.TimeFlow = false;
                    pausedAt = clock.StandardTimeTicks;
                    pausedReadsPure = !clock.TimeFlow && !(bool)managerFlow.GetValue(manager)!
                        && !world.GlobalData.TimeFlow;
                    phase = 1;
                }
                else if (phase == 1)
                {
                    // This callback runs after the real WorldTimeUpdate callback.
                    pausedSamples.Add(clock.StandardTimeTicks);
                    if (pausedSamples.Count != 3) return;
                    world.GlobalData.TimeFlow = true;
                    resumedReadsPure = clock.TimeFlow && (bool)managerFlow.GetValue(manager)!
                        && world.GlobalData.TimeFlow;
                    phase = 2;
                }
                else
                {
                    resumedAt = clock.StandardTimeTicks;
                    phase = 3;
                    completed.Set();
                }
            }
            catch (Exception failure) { callbackFailure = failure; phase = 3; completed.Set(); }
        }, TickEventRegistery.GameTickGroup.EveryTick);
        try
        {
            Assert.IsTrue(completed.Wait(TimeSpan.FromSeconds(3)), "The real world tick did not complete the pause/resume sequence.");
            Assert.IsNull(callbackFailure, callbackFailure?.ToString());
            Assert.IsTrue(pausedReadsPure, "Reading a paused time switch changed it.");
            Assert.IsTrue(resumedReadsPure, "Reading an enabled time switch disabled it.");
            Assert.AreEqual(3, pausedSamples.Count);
            foreach (double sample in pausedSamples) Assert.AreEqual(pausedAt, sample, "World time advanced during a paused tick.");
            Assert.IsTrue(resumedAt > pausedAt, "World time did not resume on the next real tick.");
        }
        finally
        {
            Assert.IsTrue(world.GameTicks.Stop(TimeSpan.FromSeconds(3)), "The test tick worker failed to stop.");
        }
    }

    public sealed class PersistenceData : EntityData
    {
        public string Marker { get; set; } = "";
    }
    public class PersistentTemplate : EntityTemplate
    {
        public PersistentTemplate()
        {
            EntityDataType = typeof(PersistenceData);
            NamespaceIdentifier = "tests:persistent-entity";
        }
        public override EntityData CreateEntityData(World world) => new PersistenceData { TemplateId = GetId(world.WorldTables) };
        public override void Behave(IWorldEntity self, World world) { }
        public override void UIUpdate(IWorldEntity self, IUIUpdateArgs args) { }
        public override void Delete(IWorldEntity self) { }
    }
    public sealed class TransientTemplate : PersistentTemplate
    {
        public TransientTemplate() => NamespaceIdentifier = "tests:transient-entity";
        public override bool Persistent => false;
    }
}
