using Avalonia;
using Avalonia.Styling;

namespace MnknDpi.App.Infrastructure;

public static class ThemeManager
{
    public static void Apply(ThemeChoice choice) => Application.Current!.RequestedThemeVariant = choice switch
    {
        ThemeChoice.Light => ThemeVariant.Light,
        ThemeChoice.Dark => ThemeVariant.Dark,
        // Follows the desktop, also when it changes.
        _ => ThemeVariant.Default,
    };
}
