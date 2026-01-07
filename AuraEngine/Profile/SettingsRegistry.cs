using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Profile;

// ============================================================================
// MOD SETTINGS GUIDE
// ============================================================================
//
// This system allows mods to add their own settings to the game's settings UI.
// Settings are defined using attributes on properties and automatically appear
// in the settings panel alongside built-in options.
//
// ============================================================================
// STEP 1: Create a Settings Class
// ============================================================================
//
// Create a class with public properties for each setting:
//
//     public class MyModSettings
//     {
//         // Toggle option (bool) - displays as On/Off
//         [SettingOption("UISettingsCategoryGameplay", 50, "MyMod_EnableFeature", 100,
//             new[] { "UISettingsOff", "UISettingsOn" })]
//         public bool EnableFeature { get; set; } = true;
//
//         // Multi-value option (int) - displays as selectable values
//         [SettingOption("UISettingsCategoryVideo", 20, "MyMod_Quality", 100,
//             new[] { "UISettingsQualityLow", "UISettingsQualityMedium", "UISettingsQualityHigh" })]
//         public int QualityIndex { get; set; } = 1;
//
//         // Key binding (Keys) - displays key rebind UI
//         [SettingKeyBind("UISettingsCategoryKeyboard", 40, "MyMod_SpecialAction", 100)]
//         public Keys SpecialActionKey { get; set; } = Keys.F;
//     }
//
// ============================================================================
// STEP 2: Understand Attribute Parameters
// ============================================================================
//
// SettingOptionAttribute(categoryKey, categoryOrder, nameKey, order, valueKeys):
//   - categoryKey:   Localization key for category name (e.g., "UISettingsCategoryAudio")
//   - categoryOrder: Category sort order (0-99 = built-in, 100+ = mod categories)
//   - nameKey:       Localization key for setting name (add to your mod's localization)
//   - order:         Sort order within category (use 100+ to appear after built-in)
//   - valueKeys:     Array of localization keys for each value option
//
// SettingKeyBindAttribute(categoryKey, categoryOrder, nameKey, order):
//   - Same as above, but for key bindings (no valueKeys needed)
//
// ============================================================================
// STEP 3: Add Localization Entries
// ============================================================================
//
// Add localization entries to your mod's resource files:
//
//   <!-- In your mod's localization file -->
//   <data name="MyMod_EnableFeature"><value>Enable My Feature</value></data>
//   <data name="MyMod_Quality"><value>My Mod Quality</value></data>
//   <data name="MyMod_SpecialAction"><value>Special Action</value></data>
//
// Or for a new category:
//   <data name="MyMod_Category"><value>My Mod Settings</value></data>
//
// You can reuse built-in value keys like:
//   - "UISettingsOff" / "UISettingsOn" - Off/On toggle
//   - "UISettingsQualityLow/Medium/High/Ultra" - Quality levels
//   - "UISettingsPercent0/25/50/75/100" - Percentages
//
// ============================================================================
// STEP 4: Register Settings on Mod Load
// ============================================================================
//
// In your mod's initialization code:
//
//     public void OnModLoad()
//     {
//         // Register settings - returns the settings instance
//         _settings = (MyModSettings)SettingsRegistry.RegisterModSettings(
//             "MyModDirectoryName",
//             typeof(MyModSettings)
//         );
//     }
//
//     public void OnModUnload()
//     {
//         // Unregister when mod is disabled
//         SettingsRegistry.UnregisterModSettings("MyModDirectoryName");
//     }
//
// ============================================================================
// STEP 5: Use Settings in Your Mod
// ============================================================================
//
// Access your settings instance:
//
//     if (_settings.EnableFeature)
//     {
//         // Feature is enabled
//     }
//
//     int quality = _settings.QualityIndex;
//     Keys actionKey = _settings.SpecialActionKey;
//
// Settings are automatically saved to: Mods/MyModDirectoryName/settings.json
//
// ============================================================================
// CATEGORY ORDER GUIDELINES
// ============================================================================
//
// Built-in category orders (do not use these for new categories):
//   - General:       0
//   - Audio:        10
//   - Video:        20
//   - Controls:     30
//   - Keyboard:     40
//   - Gameplay:     50
//   - Accessibility:60
//   - Others:       70
//
// For mod categories, use 100+ to ensure they appear after built-in categories.
// For adding to existing categories, use order 100+ for individual settings.
//
// ============================================================================

/// <summary>
/// Registry for discovering and managing settings from attributes.
/// Settings can be registered from GlobalSettings or mod settings classes.
/// </summary>
public static class SettingsRegistry
{
    private static readonly List<SettingCategoryInfo> _categories = new();
    private static readonly Dictionary<string, object> _modSettingsInstances = new();

    /// <summary>
    /// All discovered setting categories, sorted by order.
    /// </summary>
    public static IReadOnlyList<SettingCategoryInfo> Categories => _categories;

    /// <summary>
    /// Initialize the registry by registering GlobalSettings.
    /// Called automatically via GameInitializer before GlobalSettings.Initialize.
    /// </summary>
    [GameInitializer(3)]
    public static void Initialize()
    {
        // GlobalSettings.Instance may not exist yet, so we pass null initially
        // and update the instance reference after GlobalSettings.Initialize
    }

    /// <summary>
    /// Register GlobalSettings after it has been initialized.
    /// Call this after GlobalSettings.Initialize().
    /// </summary>
    public static void RegisterGlobalSettings()
    {
        RegisterSettingsType(typeof(GlobalSettings), GlobalSettings.Instance);
        SortCategories();
    }

    /// <summary>
    /// Register a mod's settings type. Creates or loads the settings instance.
    /// </summary>
    /// <param name="modDirectoryName">The mod's directory name (used for settings file path)</param>
    /// <param name="settingsType">The type containing setting attributes</param>
    /// <returns>The settings instance (newly created or loaded from file)</returns>
    public static object RegisterModSettings(string modDirectoryName, Type settingsType)
    {
        // Load or create settings instance
        object instance = LoadOrCreateModSettings(modDirectoryName, settingsType);
        _modSettingsInstances[modDirectoryName] = instance;

        // Register the settings
        RegisterSettingsType(settingsType, instance);
        SortCategories();

        return instance;
    }

    /// <summary>
    /// Unregister a mod's settings (e.g., when mod is disabled).
    /// </summary>
    public static void UnregisterModSettings(string modDirectoryName)
    {
        if (!_modSettingsInstances.TryGetValue(modDirectoryName, out object? instance))
            return;

        // Remove all options/keybinds that reference this instance
        foreach (SettingCategoryInfo category in _categories)
        {
            category.Options.RemoveAll(o => o.SettingsInstance == instance);
            category.KeyBinds.RemoveAll(k => k.SettingsInstance == instance);
        }

        // Remove empty categories
        _categories.RemoveAll(c => c.Options.Count == 0 && c.KeyBinds.Count == 0);

        _modSettingsInstances.Remove(modDirectoryName);
    }

    /// <summary>
    /// Save a mod's settings to its settings.json file.
    /// </summary>
    public static void SaveModSettings(string modDirectoryName)
    {
        if (!_modSettingsInstances.TryGetValue(modDirectoryName, out object? instance))
            return;

        try
        {
            string modPath = Path.Combine(FileBuffer.ProfileDirectory, "Mods", modDirectoryName);
            string settingsPath = Path.Combine(modPath, "settings.json");

            JsonSerializerOptions options = new()
            {
                WriteIndented = true
            };
            string json = JsonSerializer.Serialize(instance, instance.GetType(), options);
            File.WriteAllText(settingsPath, json);
        }
        catch (Exception)
        {
            // Silently fail if unable to save
        }
    }

    /// <summary>
    /// Rebuild the category list. Call after registering new settings.
    /// </summary>
    public static void RebuildCategories()
    {
        SortCategories();
    }

    /// <summary>
    /// Register settings from a type by scanning for attributes.
    /// </summary>
    private static void RegisterSettingsType(Type type, object instance)
    {
        PropertyInfo[] properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (PropertyInfo property in properties)
        {
            // Check for SettingOptionAttribute
            SettingOptionAttribute? optionAttr = property.GetCustomAttribute<SettingOptionAttribute>();
            if (optionAttr != null)
            {
                SettingCategoryInfo category = GetOrCreateCategory(optionAttr.CategoryKey, optionAttr.CategoryOrder);
                category.Options.Add(new SettingOptionInfo
                {
                    NameKey = optionAttr.NameKey,
                    Order = optionAttr.Order,
                    ValueKeys = optionAttr.ValueKeys,
                    Property = property,
                    SettingsInstance = instance
                });
                continue;
            }

            // Check for SettingKeyBindAttribute
            SettingKeyBindAttribute? keyBindAttr = property.GetCustomAttribute<SettingKeyBindAttribute>();
            if (keyBindAttr != null)
            {
                if (property.PropertyType != typeof(Keys))
                {
                    throw new InvalidImplementationException(
                        $"Property {property.Name} has SettingKeyBindAttribute but is not of type Keys");
                }

                SettingCategoryInfo category = GetOrCreateCategory(keyBindAttr.CategoryKey, keyBindAttr.CategoryOrder);
                category.KeyBinds.Add(new SettingKeyBindInfo
                {
                    NameKey = keyBindAttr.NameKey,
                    Order = keyBindAttr.Order,
                    Property = property,
                    SettingsInstance = instance
                });
            }
        }
    }

    private static SettingCategoryInfo GetOrCreateCategory(string categoryKey, int categoryOrder)
    {
        SettingCategoryInfo? existing = _categories.FirstOrDefault(c => c.CategoryKey == categoryKey);
        if (existing != null)
        {
            // Update order if this is a lower (higher priority) value
            if (categoryOrder < existing.Order)
            {
                existing.Order = categoryOrder;
            }
            return existing;
        }

        SettingCategoryInfo newCategory = new SettingCategoryInfo
        {
            CategoryKey = categoryKey,
            Order = categoryOrder
        };
        _categories.Add(newCategory);
        return newCategory;
    }

    private static void SortCategories()
    {
        // Sort categories by order
        _categories.Sort((a, b) => a.Order.CompareTo(b.Order));

        // Sort options and keybinds within each category
        foreach (SettingCategoryInfo category in _categories)
        {
            category.Options.Sort((a, b) => a.Order.CompareTo(b.Order));
            category.KeyBinds.Sort((a, b) => a.Order.CompareTo(b.Order));
        }
    }

    private static object LoadOrCreateModSettings(string modDirectoryName, Type settingsType)
    {
        try
        {
            string modPath = Path.Combine(FileBuffer.ProfileDirectory, "Mods", modDirectoryName);
            string settingsPath = Path.Combine(modPath, "settings.json");

            if (File.Exists(settingsPath))
            {
                string json = File.ReadAllText(settingsPath);
                object? loaded = JsonSerializer.Deserialize(json, settingsType);
                if (loaded != null)
                    return loaded;
            }
        }
        catch (Exception)
        {
            // Fall through to create new instance
        }

        // Create new instance with default values
        return Activator.CreateInstance(settingsType)
            ?? throw new InvalidOperationException($"Cannot create instance of {settingsType.Name}");
    }
}

/// <summary>
/// Information about a setting category discovered from attributes.
/// </summary>
public class SettingCategoryInfo
{
    /// <summary>
    /// The localization key for the category name.
    /// </summary>
    public required string CategoryKey { get; init; }

    /// <summary>
    /// The display order for this category.
    /// </summary>
    public int Order { get; set; }

    /// <summary>
    /// All option settings in this category.
    /// </summary>
    public List<SettingOptionInfo> Options { get; } = new();

    /// <summary>
    /// All key binding settings in this category.
    /// </summary>
    public List<SettingKeyBindInfo> KeyBinds { get; } = new();
}

/// <summary>
/// Information about a setting option discovered from attributes.
/// </summary>
public class SettingOptionInfo
{
    /// <summary>
    /// The localization key for the option name.
    /// </summary>
    public required string NameKey { get; init; }

    /// <summary>
    /// The display order within the category.
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// Localization keys for the value options.
    /// </summary>
    public required string[] ValueKeys { get; init; }

    /// <summary>
    /// The property this setting is bound to.
    /// </summary>
    public required PropertyInfo Property { get; init; }

    /// <summary>
    /// The settings instance containing the property.
    /// </summary>
    public required object SettingsInstance { get; init; }

    /// <summary>
    /// Gets the current value as an index (0-based).
    /// For bool properties: false=0, true=1
    /// For int properties: the value itself
    /// </summary>
    public int GetValueIndex()
    {
        object? value = this.Property.GetValue(this.SettingsInstance);
        if (value is bool b)
            return b ? 1 : 0;
        if (value is int i)
            return i;
        return 0;
    }

    /// <summary>
    /// Sets the value from an index.
    /// For bool properties: 0=false, 1=true
    /// For int properties: sets the index directly
    /// </summary>
    public void SetValueIndex(int index)
    {
        if (this.Property.PropertyType == typeof(bool))
        {
            this.Property.SetValue(this.SettingsInstance, index == 1);
        }
        else if (this.Property.PropertyType == typeof(int))
        {
            this.Property.SetValue(this.SettingsInstance, index);
        }
    }
}

/// <summary>
/// Information about a key binding setting discovered from attributes.
/// </summary>
public class SettingKeyBindInfo
{
    /// <summary>
    /// The localization key for the key binding name.
    /// </summary>
    public required string NameKey { get; init; }

    /// <summary>
    /// The display order within the category.
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// The property this key binding is bound to.
    /// </summary>
    public required PropertyInfo Property { get; init; }

    /// <summary>
    /// The settings instance containing the property.
    /// </summary>
    public required object SettingsInstance { get; init; }

    /// <summary>
    /// Gets the current bound key.
    /// </summary>
    public Keys GetKey()
    {
        object? value = this.Property.GetValue(this.SettingsInstance);
        return value is Keys k ? k : Keys.None;
    }

    /// <summary>
    /// Sets the bound key.
    /// </summary>
    public void SetKey(Keys key)
    {
        this.Property.SetValue(this.SettingsInstance, key);
    }
}
