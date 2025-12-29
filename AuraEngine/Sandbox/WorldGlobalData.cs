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
        this.TimeManager = new(this);
    }
    [Obsolete("For json serialize only")]
    public WorldGlobalData()
    {
        this._world = null!;
        this.TimeManager = new(this);
    }

    private void Initialize()
    {
        this._world.GameTicks.Register(this.WorldTimeUpdate, TickEventRegistery.GameTickGroup.EveryTick);
    }

    public class WorldTimeManager(WorldGlobalData self) : ITimeInteracter
    {
        public bool TimeFlow => self.TimeFlow;
        public double StandardTimeTicks => self.WorldStandardTimeTicks;

        public double NormalizedTimeInDay()
        {
            var settings = self._world.Settings;
            double dayTime = settings.DayLengthTicks;
            return (this.StandardTimeTicks % dayTime) / dayTime;
        }

        public vec3 ParallelLightDirection()
        {
            return vec3.Normalize(new(1.0f, 1.0f, 1.0f));
        }
        public vec4 ParallelLightColor()
        {
            return new(vec3.Zero, 0.2f);
        }
    }
    public WorldTimeManager TimeManager { get; set; }

    /// <summary>
    /// The global time of the world. Unit: ticks.
    /// </summary>
    public double WorldStandardTimeTicks { get; set; }

    [JsonConverter(typeof(Vector2JsonConverter))]
    public vec2 WorldRespawnPoint { get; set; }

    [JsonIgnore]
    public bool TimeFlow { get; set; } = true;

    private void WorldTimeUpdate(IWorldEventArgs args)
    {
        this.WorldStandardTimeTicks += (args.TimeElapsed * 16.0f * 0.001f) / this._world.Settings.GameTicksPerSecond;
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
