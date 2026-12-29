using System.Globalization;
using System.Windows;

namespace MnknDpi.App.Infrastructure;

/// <summary>Translations are resource dictionaries, so XAML can use them with DynamicResource.</summary>
public static class Texts
{
    public const string System = "system";

    /// <summary>The file name in Strings, and what the language calls itself.</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
        [("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("ru", "Русский")];

    private static ResourceDictionary? _current;

    public static event Action? Changed;

    public static void Apply(string language)
    {
        if (language == System)
            language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        // Languages without a translation fall back to English.
        var file = Languages.Any(l => l.Code == language) ? language : "en";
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
