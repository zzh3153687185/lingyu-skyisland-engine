using System;

namespace AuraEngine.Profile;

/// <summary>
/// Marks a property as a setting option that appears in the settings UI.
/// Supports both bool (On/Off toggle) and int (index-based selection) properties.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class SettingOptionAttribute : Attribute
{
    /// <summary>
    /// The category key for localization (e.g., "UISettingsCategoryGeneral").
    /// Settings with the same CategoryKey are grouped together.
    /// </summary>
    public string CategoryKey { get; }

    /// <summary>
    /// The category display order. Lower values appear first.
    /// Built-in categories use 0-99, mod categories should use 100+.
    /// </summary>
    public int CategoryOrder { get; }

    /// <summary>
    /// The localization key for the option name (e.g., "UISettingsLanguage").
    /// </summary>
    public string NameKey { get; }

    /// <summary>
    /// The display order within the category. Lower values appear first.
    /// </summary>
    public int Order { get; }

    /// <summary>
    /// Localization keys for the value options (e.g., ["UISettingsOff", "UISettingsOn"]).
    /// For bool properties, should have exactly 2 values: [Off, On].
    /// For int properties, the index corresponds to the selected value.
    /// </summary>
    public string[] ValueKeys { get; }

    /// <summary>
    /// Creates a new setting option attribute.
    /// </summary>
    /// <param name="categoryKey">Localization key for the category name</param>
    /// <param name="categoryOrder">Display order for the category (0-99 for built-in, 100+ for mods)</param>
    /// <param name="nameKey">Localization key for the option name</param>
    /// <param name="order">Display order within the category</param>
    /// <param name="valueKeys">Localization keys for the value options</param>
    public SettingOptionAttribute(string categoryKey, int categoryOrder, string nameKey, int order, string[] valueKeys)
    {
        this.CategoryKey = categoryKey;
        this.CategoryOrder = categoryOrder;
        this.NameKey = nameKey;
        this.Order = order;
        this.ValueKeys = valueKeys;
    }
}

/// <summary>
/// Marks a property as a key binding setting that appears in the settings UI.
/// The property must be of type Microsoft.Xna.Framework.Input.Keys.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class SettingKeyBindAttribute : Attribute
{
    /// <summary>
    /// The category key for localization (e.g., "UISettingsCategoryKeyboard").
    /// Settings with the same CategoryKey are grouped together.
    /// </summary>
    public string CategoryKey { get; }

    /// <summary>
    /// The category display order. Lower values appear first.
    /// Built-in categories use 0-99, mod categories should use 100+.
    /// </summary>
    public int CategoryOrder { get; }

    /// <summary>
    /// The localization key for the key binding name (e.g., "UISettingsMoveUp").
    /// </summary>
    public string NameKey { get; }

    /// <summary>
    /// The display order within the category. Lower values appear first.
    /// </summary>
    public int Order { get; }

    /// <summary>
    /// Creates a new key binding attribute.
    /// </summary>
    /// <param name="categoryKey">Localization key for the category name</param>
    /// <param name="categoryOrder">Display order for the category (0-99 for built-in, 100+ for mods)</param>
    /// <param name="nameKey">Localization key for the key binding name</param>
    /// <param name="order">Display order within the category</param>
    public SettingKeyBindAttribute(string categoryKey, int categoryOrder, string nameKey, int order)
    {
        this.CategoryKey = categoryKey;
        this.CategoryOrder = categoryOrder;
        this.NameKey = nameKey;
        this.Order = order;
    }
}
