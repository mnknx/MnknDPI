using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using MnknDpi.App.ViewModels;

namespace MnknDpi.App.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    /// <summary>The app decides whether closing hides the window or exits.</summary>
    public event Action? CloseRequested;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (CloseRequested is null || Application.Current.Dispatcher.HasShutdownStarted)
            return;
        e.Cancel = true;
        // Shutting down is not allowed while the window is closing.
        Dispatcher.BeginInvoke(CloseRequested);
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}

/// <summary>True while the main view model shows the given page. Setting it to true navigates there.</summary>
public sealed class PageIsExtension(Page page) : MarkupExtension, IValueConverter
{
    public override object ProvideValue(IServiceProvider services) =>
        new Binding(nameof(MainViewModel.Page)) { Converter = this, Mode = BindingMode.TwoWay }.ProvideValue(services);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is Page current && current == page;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? page : Binding.DoNothing;
}

public sealed class PageVisibilityExtension(Page page) : MarkupExtension, IValueConverter
{
    // Pages have their own data context, so look the page up on the window.
    public override object ProvideValue(IServiceProvider services) =>
        new Binding("DataContext.Page") { Converter = this, RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Window), 1) }.ProvideValue(services);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Page current && current == page ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
