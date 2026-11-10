using AuraEngine.Sandbox;
using System;
using System.Globalization;

namespace AuraEngine.Scenes;

/// <summary>Preflight for engine-menu world entries; never opens or changes a world itself.</summary>
internal static class EngineMenuWorldGuard
{
    internal static bool TryOpen(Func<WorldSettings> readSettings, Action open, Action<string> notify)
    {
        WorldSettings settings;
        try { settings = readSettings(); }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException or AuraEngine.Framework.ResourceFaultException)
        {
            notify(IsChinese ? "无法读取世界设置，未打开世界。" : "World settings could not be read; world not opened.");
            return false;
        }
        if (string.Equals(settings.DemoId, "dawn", StringComparison.Ordinal))
        {
            notify(IsChinese ? "晨岛：Start-Dawn.cmd 或 --content-mode dawn" : "Dawn: Start-Dawn.cmd or --content-mode dawn");
            return false;
        }
        open();
        return true;
    }

    internal static void ClearNoticeOnSelectionChange(int previous, int next, Action clear)
    {
        if (previous != next) clear();
    }

    private static bool IsChinese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
}
