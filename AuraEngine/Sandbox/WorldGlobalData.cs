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

        public double Latitude { get; private set; } = -20.0;

        public double NormalizedTimeInDay()
        {
            var settings = self._world.Settings;
            double dayTime = settings.DayLengthTicks;
            return (this.StandardTimeTicks % dayTime) / dayTime;
        }

        private double ScaleGen()
        {
            double g = NormalizedTimeInDay() * 2.0 * Math.PI;
            g = Math.Sin(g);
            g = Math.Sign(g) * Math.Sqrt(Math.Sqrt(Math.Abs(g)));
            g = 0.5 - g * 0.5;
            return g;
        }

        public vec4 LightmapBaseColor()
        {
            return new vec4(
                vec3.Lerp(new(1.0f, 1.0f, 1.0f), new(0.6f, 0.7f, 0.8f), (float)ScaleGen())
                , 1.0f
            );
        }
        public vec3 ParallelLightDirection()
        { 
            vec2 xoy = Polar((float)NormalizedTimeInDay() * 360.0f, 1.0f);
            float latitudeRad = (float)Latitude / 180f * MathF.PI;
            return vec3.Normalize(new(
                xoy.X * MathF.Cos(latitudeRad),
                xoy.Y * MathF.Cos(latitudeRad), 
                xoy.Y * MathF.Sin(latitudeRad)
            ));
        }
        public vec4 ParallelShadowColor()
        { 
            return new(vec3.Zero, 0.2f * MathF.Max(0.0f, 
                MathF.Sin((float)(NormalizedTimeInDay() * 2.0 * Math.PI))));
        }
    }
    [JsonIgnore]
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
        float scale = 10.0f;
        this.WorldStandardTimeTicks += scale * (args.TimeElapsed * 16.0f * 0.001f) * this._world.Settings.GameTicksPerSecond;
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
