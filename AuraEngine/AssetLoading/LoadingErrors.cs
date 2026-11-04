using System.Globalization;
using System.Resources;

namespace AuraEngine.AssetLoading;

internal static class LoadingErrors
{
    private static readonly ResourceManager Resources = new("AuraEngine.AssetLoading.LoadingErrors", typeof(LoadingErrors).Assembly);
    public static string Format(string name, params object[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name, arguments);
}
