using System.Globalization;
using System.Windows;

namespace MnknDpi.App.Infrastructure;

/// <summary>Translations are resource dictionaries, so XAML can use them with DynamicResource.</summary>
public static class Texts
{
    public const string System = "system";

    private static ResourceDictionary? _current;

    public static event Action? Changed;

    public static void Apply(string language)
    {
        if (language == System)
            language = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
        // Languages without a translation fall back to English.
        var file = language == "tr" ? "tr" : "en";
        _current = ResourceSwap.Replace(_current, $"Strings/{file}.xaml");
        Changed?.Invoke();
    }

    public static string Get(string key) => Application.Current.TryFindResource("T." + key) as string ?? key;

    public static string Format(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, Get(key), values);
}

internal static class ResourceSwap
{
    public static ResourceDictionary Replace(ResourceDictionary? old, string path)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var fresh = new ResourceDictionary { Source = new Uri($"/MnknDPI;component/{path}", UriKind.Relative) };
        // Add before removing, so lookups never hit a gap.
        dictionaries.Add(fresh);
        if (old is not null)
            dictionaries.Remove(old);
        return fresh;
    }
}
