using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AuraEngine.Utilities;

public static class ExternalToolUtil
{
    private static Process? TryAllLinuxManagers(string path)
    {
        string[] managers = {
                $"nautilus --select \"{path}\"",  // GNOME
                $"dolphin --select \"{path}\"",  // KDE
                $"thunar \"{path}\"",            // XFCE
                $"pcmanfm \"{path}\"",           // LXDE
                $"konqueror --select \"{path}\"",// KDE old version
                $"xdg-open \"{Path.GetDirectoryName(path)}\""
            };

        foreach (var cmd in managers)
        {
            try
            {
                string[] parts = cmd.Split([' '], 2);
                Process? proc = Process.Start(parts[0], parts.Length > 1 ? parts[1] : "");
                if (proc != null) return proc;
            }
            catch { /* ignore exception and try next. */ }
        }
        return null;
    }
    private static void OpenLinuxFileManager(string path)
    {
        // Detect the desktop environment using XDG_CURRENT_DESKTOP environment variable
        string desktopEnv = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")?.ToUpper() ?? "";

        try
        {
            Process? proc = null;
            switch (desktopEnv)
            {
                case "GNOME":
                case "UNITY":
                case "XFCE":
                    // Nautilus/Thunar 
                    proc = Process.Start("dbus-send", $"--print-reply --dest=org.freedesktop.FileManager1 " +
                        $"/org/freedesktop/FileManager1 org.freedesktop.FileManager1.ShowItems " +
                        $"array:string:\"file://{Uri.EscapeDataString(Path.GetFullPath(path))}\" " +
                        $"string:\"\"");
                    break;

                case "KDE":
                    // Dolphin 
                    _ = Process.Start("dolphin", $"--select \"{path}\"") ?? TryAllLinuxManagers(path);
                    break;

                default:
                    TryAllLinuxManagers(path);
                    break;
            }
        }
        catch
        {
            Process.Start("xdg-open", Path.GetDirectoryName(path) ?? throw new DirectoryNotFoundException("Cannot found path: " + path));
        }
    }
    public static void OpenFolder(string path)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            OpenLinuxFileManager(path);
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            Process.Start("open", $"-R \"{path}\"");
        else
            throw new NotSupportedException($"Unsupported platform: {RuntimeInformation.OSDescription}, architecture {RuntimeInformation.OSArchitecture}.");
    }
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
