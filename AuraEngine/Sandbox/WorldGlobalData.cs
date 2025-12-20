using AuraEngine.Framework;
using AuraEngine.Profile;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox;

public class WorldGlobalData
{
    private World _world;

    public WorldGlobalData(World world)
    {
        this._world = world;
        this.Initialize();
    }
    [Obsolete("For json serialize only")]
    public WorldGlobalData()
    {
        this._world = null!;
    }

    private void Initialize()
    {
        this._world.GameTicks.Register(this.WorldTimeUpdate, TickEventRegistery.GameTickGroup.EveryTick);
    }

    /// <summary>
    /// The global time of the world. Unit: frames.
    /// </summary>
    public double WorldStandardTime { get; set; }

    [JsonConverter(typeof(Vector2JsonConverter))]
    public vec2 WorldRespawnPoint { get; set; }

    [JsonIgnore]
    public bool TimeFlow { get; set; } = true;

    private void WorldTimeUpdate(IWorldEventArgs args)
    {
        this.WorldStandardTime += args.TimeElapsed;
    }

    private const string DATA_PATH = "world_globals.json";

    public static WorldGlobalData LoadFromFile(World world)
    {
        string directory = world.Settings.DirectoryName;
        string fileName = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directory, DATA_PATH);
        if (!File.Exists(fileName))
            throw new FileNotFoundException($"World data file not found: {fileName}");
        string data = File.ReadAllText(fileName);
        var result = JsonSerializer.Deserialize<WorldGlobalData>(data) ?? throw new ResourceFaultException("Failed to deserialize world data.");
        result._world = world;
        result.Initialize();
        return result;
    }

    private const string GLOBAL_DATA_FILENAME = "world_globals.json";

    public void Save()
    {
        string dir = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, this._world.Settings.DirectoryName);
        Directory.CreateDirectory(dir);
        string fileDir = Path.Combine(dir, GLOBAL_DATA_FILENAME);
        string data = JsonSerializer.Serialize(this);

        File.WriteAllText(fileDir, data);
    }
}
