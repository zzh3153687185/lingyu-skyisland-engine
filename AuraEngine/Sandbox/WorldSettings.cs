using AuraEngine.Framework;
using AuraEngine.Profile;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipelines;
using System.Security.AccessControl;
using System.Text.Json;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox;

public sealed class WorldSettings
{
    public WorldDifficulty Difficulty { get; init; }
    public WorldSeed Seeds { get; init; } = new WorldSeed();
    public string DisplayName { get; init; } = string.Empty;
    private string _directoryName = null!;
    public float GameTicksPerSecond { get; set; } = 20.0f;
    public TimeSpan LastSave { get; set; } = TimeSpan.Zero;
    public DateTime CreateAt { get; private init; } = DateTime.Now;
    public required string DirectoryName { get => this._directoryName; init => this._directoryName = value; }

    private const string SETTINGS_PATH = "world_settings.json";

    public static WorldSettings LoadFromFile(string directory)
    {
        string fileName = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directory, SETTINGS_PATH);
        if (!File.Exists(fileName))
            throw new FileNotFoundException($"World settings file not found: {fileName}");
        string data = File.ReadAllText(fileName);
        var result = JsonSerializer.Deserialize<WorldSettings>(data) ?? throw new ResourceFaultException("Failed to deserialize world settings.");
        result._directoryName = directory;
        return result;
    }
    public static IEnumerable<WorldSettings> GetAllWorldSettings()
    {
        string root = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory);
        foreach (string dir in Directory.GetDirectories(root))
        {
            string fileName = Path.Combine(dir, SETTINGS_PATH);
            if (!File.Exists(fileName)) continue;
            string data = File.ReadAllText(fileName);
            var result = JsonSerializer.Deserialize<WorldSettings>(data) ?? throw new ResourceFaultException($"Could not load world settings in {fileName}");
            result._directoryName = Path.GetRelativePath(root, dir);
            yield return result;
        }
    }
    public static async IAsyncEnumerable<WorldSettings> GetAllWorldSettingsAsync()
    {
        string root = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory);
        foreach (string dir in Directory.GetDirectories(root))
        {
            string fileName = Path.Combine(dir, SETTINGS_PATH);
            if(!File.Exists(fileName)) continue;
            var result = await JsonSerializer.DeserializeAsync<WorldSettings>(new FileStream(fileName, FileMode.Open, FileAccess.Read)) 
                ?? throw new ResourceFaultException($"Could not load world settings in {fileName}");
            result._directoryName = Path.GetRelativePath(root, dir);
            yield return result;
        }
    } 
    public void Save()
    {
        this.LastSave = new TimeSpan(DateTime.UtcNow.Ticks);
        string dir = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, this.DirectoryName);
        Directory.CreateDirectory(dir);
        string fileDir = Path.Combine(dir, SETTINGS_PATH);
        string data = JsonSerializer.Serialize(this);
        
        File.WriteAllText(fileDir, data);
    }
}

public readonly struct WorldSeed
{
    public SeedType ChunkSeed { get; init; }

    public WorldSeed()
    {
        this.ChunkSeed = (SeedType)Environment.TickCount;
    }
}