using System.Windows;

namespace MnknDpi.App.Infrastructure;

public static partial class Texts
{
    private static ResourceDictionary? _current;

    private static partial void Load(string language) => _current = ResourceSwap.Replace(_current, $"Strings/{language}.xaml");
    private static partial string? Find(string key) => Application.Current.TryFindResource(key) as string;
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
