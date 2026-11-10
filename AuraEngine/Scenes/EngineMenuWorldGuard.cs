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
            notify(IsChinese ? "无法读取世界设置，原存档未改动。" : "World settings could not be read; the save was not changed.");
            return false;
        }
        if (string.Equals(settings.DemoId, "dawn", StringComparison.Ordinal))
        {
            notify(IsChinese ? "晨岛存档请使用 Start-Dawn.cmd 启动。" : "Open this Dawn save using Start-Dawn.cmd.");
            return false;
        }
        open();
        return true;
    }

    private static bool IsChinese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
}
