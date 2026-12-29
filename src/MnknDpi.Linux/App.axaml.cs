using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MnknDpi.App.Infrastructure;
using MnknDpi.App.ViewModels;
using MnknDpi.App.Views;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Platform;

namespace MnknDpi.App;

internal sealed class App(LaunchArguments arguments, SingleInstance? instance) : Application
{
    private IClassicDesktopStyleApplicationLifetime _desktop = null!;
    private SettingsStore _store = null!;
    private ConnectionViewModel _connection = null!;
    private MainViewModel _main = null!;
    private MainWindow? _window;
    private bool _isExiting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        _desktop = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
        _store = arguments.Demo ? SettingsStore.InMemory(new MnknSettings()) : SettingsStore.Load();
        Texts.Apply(_store.Current.Language);
        ThemeManager.Apply(_store.Current.Theme);

        var engine = CreateEngine();
        _connection = new ConnectionViewModel(engine, _store);
        _main = new MainViewModel(_connection, new SitesViewModel(_store), new ProgramsViewModel(_connection, _store, CreateCatalog()), new SettingsViewModel(_store));

#if DEBUG
        if (arguments.ScreenshotFolder is { } folder)
        {
            _ = Screenshots.TakeAsync(folder, _main, _desktop);
            return;
        }
#endif

        var tray = new Tray(ShowWindow, () => _connection.ToggleCommand.Execute(null), Exit);
        _connection.IsOnChanged += tray.SetState;
        var termination = Program.OnTermination(() => Dispatcher.UIThread.Post(Exit));
        _desktop.Exit += (_, _) =>
        {
            termination.Dispose();
            tray.Dispose();
            // Restores the proxy setting.
            engine.Dispose();
        };
        if (instance is not null)
            instance.ShowRequested += () => Dispatcher.UIThread.Post(ShowWindow);

        if (!arguments.Background)
            ShowWindow();
        if (arguments.Connect || _store.Current.ConnectOnLaunch)
            _ = _connection.TurnOnAsync();
    }

    private MnknEngine CreateEngine()
    {
#if DEBUG
        if (arguments.Demo)
            return DemoSite.CreateEngine();
#endif
        var engine = new MnknEngine(DesktopProxy.Create());
        // Brings the original proxy setting back if the last run ended without doing so.
        engine.Stop();
        return engine;
    }

    private IProgramCatalog CreateCatalog()
    {
#if DEBUG
        if (arguments.Demo)
            return new DemoPrograms();
#endif
        return new LinuxPrograms();
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow { DataContext = _main };
            _window.Closing += OnWindowClosing;
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        // Never hold up the end of the session.
        if (_isExiting || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown)
            return;
        e.Cancel = true;
        if (!_connection.IsOn || !_store.Current.KeepInTray)
        {
            // The window cannot be closed for good while it is asking.
            Dispatcher.UIThread.Post(Exit);
            return;
        }
        _window!.Hide();
        if (!_store.Current.TrayHintShown)
        {
            _store.Update(s => s.TrayHintShown = true);
            Tray.ShowHint();
        }
    }

    private void Exit()
    {
        if (_isExiting)
            return;
        _isExiting = true;
        _desktop.Shutdown();
    }
}
