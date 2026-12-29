using System.Globalization;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// The translations in Shared/Strings. Both interfaces offer them as resources, so that XAML can
/// use them with DynamicResource; how they are loaded differs.
/// </summary>
public static partial class Texts
{
    public const string System = "system";

    /// <summary>The file name in Strings, and what the language calls itself.</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
        [("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("ru", "Русский")];

    public static event Action? Changed;

    public static void Apply(string language)
    {
        if (language == System)
            language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        // Languages without a translation fall back to English.
        var file = Languages.Any(l => l.Code == language) ? language : "en";
        Load(file);
        Changed?.Invoke();
    }

    public static string Get(string key) => Find("T." + key) ?? key;

    public static string Format(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, Get(key), values);

    private static partial void Load(string language);
    private static partial string? Find(string key);
}
