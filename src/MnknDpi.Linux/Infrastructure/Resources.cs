using System.Reflection;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;

namespace MnknDpi.App.Infrastructure;

public static partial class Texts
{
    private static readonly Dictionary<string, string> Entries = [];
    private static ResourceDictionary? _current;

    /// <summary>Works without a window too, because the console mode uses the same texts.</summary>
    private static partial void Load(string language)
    {
        foreach (var file in new[] { $"Shared/{language}", $"Linux/{language}" })
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(file)!;
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            foreach (var entry in XDocument.Load(stream).Root!.Elements())
                Entries[entry.Attribute(x + "Key")!.Value] = entry.Value;
        }

        if (Application.Current is not { } app)
            return;
        var fresh = new ResourceDictionary();
        foreach (var (key, value) in Entries)
            fresh[key] = value;
        // Add before removing, so lookups never hit a gap.
        app.Resources.MergedDictionaries.Add(fresh);
        if (_current is not null)
            app.Resources.MergedDictionaries.Remove(_current);
        _current = fresh;
    }

    private static partial string? Find(string key) => Entries.GetValueOrDefault(key);
}
