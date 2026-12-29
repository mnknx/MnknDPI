using System.Windows;
using Microsoft.Win32;

namespace MnknDpi.App.Infrastructure;

public enum ThemeChoice { System, Light, Dark }

public static class ThemeManager
{
    private static ResourceDictionary? _current;
    private static ThemeChoice _choice;

    public static void Initialize(ThemeChoice choice)
    {
        Apply(choice);
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _choice == ThemeChoice.System)
                Application.Current?.Dispatcher.BeginInvoke(() => Apply(_choice));
        };
    }

    public static void Apply(ThemeChoice choice)
    {
        _choice = choice;
        var light = choice == ThemeChoice.Light || (choice == ThemeChoice.System && SystemUsesLightTheme());
        _current = ResourceSwap.Replace(_current, light ? "Themes/Light.xaml" : "Themes/Dark.xaml");
    }

    private static bool SystemUsesLightTheme() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;
}
