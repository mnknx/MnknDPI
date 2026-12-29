using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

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

internal sealed partial class ActivityPage : UserControl
{
    public ActivityPage() => InitializeComponent();
}

internal sealed partial class SettingsPage : UserControl
{
    public SettingsPage() => InitializeComponent();

    private async void OnCopyAddress(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(Address.Text);
    }
}
