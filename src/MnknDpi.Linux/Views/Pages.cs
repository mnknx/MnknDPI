using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MnknDpi.App.ViewModels;

namespace MnknDpi.App.Views;

internal sealed partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();
}

internal sealed partial class HomePage : UserControl
{
    public HomePage() => InitializeComponent();
}

internal sealed partial class SitesPage : UserControl
{
    public SitesPage() => InitializeComponent();
}

internal sealed partial class ProgramsPage : UserControl
{
    public ProgramsPage() => InitializeComponent();

    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions());
        if (files is [var file] && file.TryGetLocalPath() is { } path)
            await ((ProgramsViewModel)DataContext!).AddFileAsync(path);
    }
}

internal sealed partial class ActivityPage : UserControl
{
    public ActivityPage() => InitializeComponent();
}

internal sealed partial class SettingsPage : UserControl
{
    public SettingsPage() => InitializeComponent();

    private void OnCopyAddress(object? sender, RoutedEventArgs e) => _ = Clipboards.CopyAsync(Address);
}

internal sealed partial class BrowserGuide : UserControl
{
    public BrowserGuide() => InitializeComponent();

    private void OnCopyAddress(object? sender, RoutedEventArgs e) => _ = Clipboards.CopyAsync(Address);
}

internal static class Clipboards
{
    public static Task CopyAsync(TextBlock text) => TopLevel.GetTopLevel(text)?.Clipboard?.SetTextAsync(text.Text) ?? Task.CompletedTask;
}
