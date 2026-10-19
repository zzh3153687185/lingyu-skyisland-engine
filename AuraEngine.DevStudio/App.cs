using System.Globalization;
using System.Resources;
using System.Windows;

namespace AuraEngine.DevStudio;

internal static class StudioText
{
    private static readonly ResourceManager Strings = new("AuraEngine.DevStudio.Strings", typeof(StudioText).Assembly);
    public static string Get(string key) => Strings.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}

internal sealed class StudioApp : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        var index = Array.IndexOf(args, "--repo");
        var root = index >= 0 && index + 1 < args.Length ? args[index + 1] : Environment.CurrentDirectory;
        var app = new StudioApp();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/AuraEngine.DevStudio;component/Theme.xaml", UriKind.Relative) });
        app.DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.ToString(), StudioText.Get("Error"));
            e.Handled = true;
        };
        app.Run(new MainWindow(Path.GetFullPath(root)));
    }
}
