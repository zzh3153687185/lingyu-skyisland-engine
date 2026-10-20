using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Development;
using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using System;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public static class DawnModule
{
    public static DawnSession? Current { get; internal set; }
    public static DawnPlaythroughState? Pending { get; private set; }
    public static string SavePath => Path.GetFullPath(Path.Combine(FileBuffer.ProfileDirectory, "Dawn", DevelopmentRuntime.IsEnabled ? "developer" : "player", "journey.json"));
    public static DawnCatalog LoadCatalog() => DawnCatalog.LoadCsvDirectory(Path.Combine("Content", "Demo", "Dawn", "Config"));
    public static void Register()
    {
        DevelopmentRuntime.RegisterContentMode("dawn", () => GameStates.ChangeScene(new DawnTitleScene()));
        foreach (string node in new[] { "new_game", "first_ingot", "automation", "flight_ready", "guardian", "talisman", "crossing", "ending" })
        {
            string id = "dawn." + node;
            DevelopmentRuntime.RegisterNode(id, () => OpenCheckpoint(id), () => Current is { Initialized: true }, () => Current?.Save());
        }
        DevelopmentRuntime.RegisterInspector("dawn", () => Current?.Inspect());
        DevelopmentRuntime.RegisterInspector("input", () => GameStates.KeyInput.CaptureDiagnostics());
        DevelopmentRuntime.RegisterShutdownHandler(() => Current?.Save());
    }
    public static void OpenCheckpoint(string id)
    {
        DawnCatalog catalog = LoadCatalog();
        // A restored full-session snapshot resumes its saved state; explicit in-process navigation
        // replaces it with a fresh fixture. The workbench marks restore intent in the runtime directory.
        bool resume = Current is null && File.Exists(Path.Combine("Profiles", "dawn-resume.flag")) && File.Exists(SavePath);
        Pending = resume ? new DawnSaveStore(SavePath, catalog).Load() : DawnCheckpoints.Create(id, catalog);
        if (resume) File.Delete(Path.Combine("Profiles", "dawn-resume.flag"));
        OpenWorld();
    }
    public static void NewGame()
    {
        Pending = DawnCheckpoints.CreateNormal(LoadCatalog());
        // Keep every previous playthrough; starting a new game never destroys an old save.
        DawnWorldProfiles.ArchivePrevious(SavePath);
        OpenWorld();
    }
    public static void Continue(bool backup = false)
    {
        DawnSaveStore store = new(SavePath, LoadCatalog());
        Pending = backup ? store.LoadBackup() : store.Load();
        if (backup) store.Save(Pending); // Retain the explicit recovery decision on this store instance.
        OpenWorld();
    }
    private static void OpenWorld()
    {
        Current = null;
        string directory = DawnWorldProfiles.DirectoryFor(Pending??throw new InvalidOperationException("No Dawn playthrough is prepared."),DevelopmentRuntime.IsEnabled);
        string settingsPath = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directory, "world_settings.json");
        World world = File.Exists(settingsPath) ? new World(directory) : new World(new WorldSettings(directory)
        {
            DemoId = "dawn", DisplayName = DawnText.Get("Title"), Difficulty = WorldDifficulty.Balanced,
            Seeds = new WorldSeed { ChunkSeed = 73091, EntitySeed = 73091, LootSeed = 73091 }
        });
        if (world.Settings.DemoId != "dawn") { world.Dispose(); throw new InvalidDataException("The isolated Dawn world is not a Dawn profile."); }
        GameStates.ChangeScene(new WorldScene(world));
    }
}
