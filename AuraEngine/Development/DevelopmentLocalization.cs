using System.Globalization;
using System.Resources;

namespace AuraEngine.Development;

/// <summary>Resource-backed text for startup and diagnostic errors, separate from game menus.</summary>
public static class DevelopmentLocalization
{
    private static readonly ResourceManager Resources = new("AuraEngine.Development.DevelopmentLocalization", typeof(DevelopmentLocalization).Assembly);
    public static string Get(string name) => Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
