using AuraEngine.Profile;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.ExampleMod;

public class MyModSettings
{
    [SettingOption(
        categoryKey: "UISettingsCategoryVideo",
        categoryOrder: 20,
        nameKey: "TestMod_TestOption",
        order: 100,
        valueKeys: [
            "UISettingsPercent0",
            "UISettingsPercent25",
            "UISettingsPercent50",
            "UISettingsPercent75",
            "UISettingsPercent100", 
        ])]
    public int TestOption { get; set; } = 1;

    [SettingKeyBind(
        categoryKey: "UISettingsCategoryKeyboard",
        categoryOrder: 40,
        nameKey: "TestMod_TestKey",
        order: 100)]
    public Keys TestKey { get; set; } = Keys.F12;
}
