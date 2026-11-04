using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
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
        this.LootingRNG = new(world.Settings.Seeds.LootSeed);
    }
    [Obsolete("For json serialize only")]
    public WorldGlobalData()
    {
        this._world = null!;
        this.TimeManager = new(this);
        this.LootingRNG = new(42);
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

        public float NormalizedTimeInDay()
        {
            var settings = self._world.Settings;
            int dayTime = settings.DayLengthTicks;
            return ((int)this.StandardTimeTicks % dayTime) * 1.0f / dayTime;
        }

        public float DayIntensityScale()
        {
            float g = this.NormalizedTimeInDay() * 4.0f;
            if (g >= 2.0f)
            {
                float v = g - 3.0f;
                v *= v; v *= v;
                return 1.0f - v * 0.5f;
            }
            else
            {
                float v = g - 1.0f;
                v *= v; v *= v;
                return v * 0.5f;
            } 
        }

        public vec4 LightmapBaseColor()
        {
            float scale = (float)this.DayIntensityScale();
            return new vec4(
                vec3.Lerp(
                    new(1.0f, 1.0f, 1.0f), 
                    new(
                        Lerp(1.0f, 0.6f, SmoothStep(0.45f, 0.98f, scale)),
                        Lerp(1.0f, 0.7f, SmoothStep(0.25f, 0.98f, scale)),
                        0.8f), 
                    scale)
                , 1.0f
            );
        }
        public vec3 ParallelLightDirection()
        {
            vec2 xoy = Polar((float)this.NormalizedTimeInDay() * 360.0f, 1.0f);
            float latitudeRad = (float)this.Latitude / 180f * MathF.PI;
            return vec3.Normalize(new(
                xoy.X * MathF.Cos(latitudeRad),
                xoy.Y * MathF.Cos(latitudeRad),
                xoy.Y * MathF.Sin(latitudeRad)
            ));
        }
        public vec4 ParallelShadowColor()
        {
            return new(vec3.Zero, 0.25f * MathF.Max(0.0f,
                MathF.Sin((float)(this.NormalizedTimeInDay() * 2.0 * Math.PI)) - 0.15f
            ));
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

    public RandomDevice LootingRNG { get; internal set; }

    private void WorldTimeUpdate(IWorldEventArgs args)
    {
        if(!this.TimeFlow)return;
        float scale = 1.0f;
#if DEBUG
        if (GameStates.KeyInput.Hold(Keys.RightControl)) scale = 60.0f;
#endif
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
