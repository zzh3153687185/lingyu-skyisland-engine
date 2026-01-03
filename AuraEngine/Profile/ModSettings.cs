using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AuraEngine.Profile;

/// <summary>
/// Data structure for individual mod information.
/// </summary>
public class ModSettings
{
    public const string ModDirectory = "Mods";
    private const string ModSettingsFileName = "mod.json";

    /// <summary>
    /// Unique folder name for the mod directory.
    /// </summary>
    public string DirectoryName { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable display name for the mod.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Version string (e.g., "1.0.0").
    /// </summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// Mod author name.
    /// </summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>
    /// Short description of the mod.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Whether the mod is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets the full path to the mods directory.
    /// </summary>
    public static string GetModsPath()
    {
        return Path.Combine(FileBuffer.ProfileDirectory, ModDirectory);
    }

    /// <summary>
    /// Gets all mod settings from disk.
    /// </summary>
    /// <returns>List of all available mods.</returns>
    public static List<ModSettings> GetAllModSettings()
    {
        List<ModSettings> mods = [];
        string modsPath = GetModsPath();

        if (!Directory.Exists(modsPath))
        {
            return mods;
        }

        foreach (string modDir in Directory.GetDirectories(modsPath))
        {
            string settingsPath = Path.Combine(modDir, ModSettingsFileName);
            if (!File.Exists(settingsPath))
            {
                continue;
            }

            try
            {
                string json = File.ReadAllText(settingsPath);
                ModSettings? mod = JsonSerializer.Deserialize<ModSettings>(json);
                if (mod != null)
                {
                    mod.DirectoryName = Path.GetFileName(modDir);
                    mods.Add(mod);
                }
            }
            catch
            {
                // Skip mods with invalid settings
            }
        }

        // Sort by display name
        mods.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        return mods;
    }

    /// <summary>
    /// Saves the enabled state for a mod.
    /// </summary>
    /// <param name="directoryName">The mod directory name.</param>
    /// <param name="enabled">The new enabled state.</param>
    public static void SaveModEnabled(string directoryName, bool enabled)
    {
        string modPath = Path.Combine(GetModsPath(), directoryName);
        string settingsPath = Path.Combine(modPath, ModSettingsFileName);

        if (!File.Exists(settingsPath))
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(settingsPath);
            ModSettings? mod = JsonSerializer.Deserialize<ModSettings>(json);
            if (mod != null)
            {
                mod.Enabled = enabled;
                string updatedJson = JsonSerializer.Serialize(mod, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(settingsPath, updatedJson);
            }
        }
        catch
        {
            // Failed to save
        }
    }

    /// <summary>
    /// Deletes a mod from disk.
    /// </summary>
    /// <param name="directoryName">The mod directory name to delete.</param>
    /// <returns>True if deletion was successful.</returns>
    public static bool DeleteMod(string directoryName)
    {
        string modPath = Path.Combine(GetModsPath(), directoryName);

        if (!Directory.Exists(modPath))
        {
            return false;
        }

        try
        {
            Directory.Delete(modPath, true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Creates a sample mod for testing purposes.
    /// </summary>
    public static void CreateSampleMod(string directoryName, string displayName, string version, string author, string description, bool enabled = true)
    {
        string modsPath = GetModsPath();
        Directory.CreateDirectory(modsPath);

        string modPath = Path.Combine(modsPath, directoryName);
        Directory.CreateDirectory(modPath);

        ModSettings mod = new()
        {
            DirectoryName = directoryName,
            DisplayName = displayName,
            Version = version,
            Author = author,
            Description = description,
            Enabled = enabled
        };

        string json = JsonSerializer.Serialize(mod, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(modPath, ModSettingsFileName), json);
    }
}
