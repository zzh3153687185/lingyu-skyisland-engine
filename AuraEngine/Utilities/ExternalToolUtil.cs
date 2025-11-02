using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AuraEngine.Utilities;

public static class ExternalToolUtil
{
    public static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = GetBrowserCommand(),
                Arguments = GetBrowserArguments(url),
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Cannot open browser: {ex.Message}");
        }
    }

    private static string GetBrowserCommand()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return "cmd";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return "open";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return "xdg-open";
        }

        throw new PlatformNotSupportedException("We temporarily do not support your platform.");
    }

    private static string GetBrowserArguments(string url)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return $"/c start {url}";
        }
        else
        {
            return url;
        }
    }
}
