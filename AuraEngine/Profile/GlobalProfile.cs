using AuraEngine.Framework.Initialize;
using System;
using System.Collections.Generic;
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

        }
    }

    public string? LastPlayedWorld { get; set; } = string.Empty;
}
