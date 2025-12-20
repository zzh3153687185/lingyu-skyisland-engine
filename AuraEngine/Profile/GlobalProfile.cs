using AuraEngine.Framework.Initialize; 
using AuraEngine.Sandbox;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Text.Json;

namespace AuraEngine.Profile;

public class GlobalProfile
{
    public static GlobalProfile Instance { get; set; } = null!;
     
    public const string GLOBAL_PROFILE_NAME = "global_profile.json";

    [GameInitializer(3)]
    public static void Initialize()
    {
        Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory));
        try
        {
            string filePath = Path.Combine(FileBuffer.ProfileDirectory, GLOBAL_PROFILE_NAME); 
            if (File.Exists(filePath))
                Instance = JsonSerializer.Deserialize<GlobalProfile>(
                    new FileStream(filePath, FileMode.Open, FileAccess.Read)) ?? null!;
        }
        catch (Exception) { }
        if(Instance == null)
        {
            Instance = new();
            WorldSettings? latest = null;
            foreach(var settings in WorldSettings.GetAllWorldSettings())
            {
                if(settings.LastSave >= (latest?.LastSave ?? TimeSpan.Zero))
                {
                    latest = settings;
                }
            }
            Instance.LastPlayedWorld = latest?.DirectoryName ?? string.Empty;

            SaveInstance();
        }
    }

    public static void SaveInstance()
    {
        string filePath = Path.Combine(FileBuffer.ProfileDirectory, GLOBAL_PROFILE_NAME);
        string data = JsonSerializer.Serialize(Instance);
        File.WriteAllText(filePath, data);
    }
     
    /// <summary>
    /// The last played world directory name.
    /// </summary>
    public string? LastPlayedWorld { get; set; } = string.Empty;

    /// <summary>
    /// The display name of the player.
    /// </summary>
    public string? PlayerName { get; set; } = "Player Name";
}
