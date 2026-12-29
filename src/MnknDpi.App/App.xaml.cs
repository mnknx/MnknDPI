using System.Windows;
using MnknDpi.App.Infrastructure;
using MnknDpi.App.ViewModels;
using MnknDpi.App.Views;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Platform;

namespace MnknDpi.App;

public partial class App : Application
{
    internal const string InstanceName = @"Local\MnknDPI.Instance";
    private const string ShowEventName = @"Local\MnknDPI.Show";

    private Mutex? _instance;
    private EventWaitHandle? _showRequest;
    private MnknEngine? _engine;
    private SettingsStore _store = null!;
    private ConnectionViewModel _connection = null!;
    private MainViewModel _main = null!;
    private MainWindow? _window;
    private TrayIcon? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var arguments = LaunchArguments.Parse(e.Args);
        _store = arguments.Demo ? SettingsStore.InMemory(new MnknSettings()) : SettingsStore.Load();
        Texts.Apply(_store.Current.Language);
        ThemeManager.Initialize(_store.Current.Theme);

        if (!arguments.Demo && !ClaimInstance())
        {
            Shutdown();
            return;
        }

#if DEBUG
        _engine = arguments.Demo ? DemoSite.CreateEngine() : CreateEngine();
#else
        _engine = CreateEngine();
#endif
        _connection = new ConnectionViewModel(_engine, _store);
        _main = new MainViewModel(_connection, new SitesViewModel(_store), new ProgramsViewModel(_connection, _store, CreateCatalog(arguments)), new SettingsViewModel(_store));

#if DEBUG
        if (arguments.ScreenshotFolder is { } folder)
        {
            _ = Screenshots.TakeAsync(folder, _main, _store);
            return;
        }
#endif

        _tray = new TrayIcon(ShowWindow, () => _connection.ToggleCommand.Execute(null), ExitApplication);
        _connection.IsOnChanged += _tray.SetState;

        if (!arguments.Background)
            ShowWindow();
        if (arguments.Connect || _store.Current.ConnectOnLaunch)
        {
            _ = _connection.TurnOnAsync();
        }
    }

    private static MnknEngine CreateEngine()
    {
        var engine = new MnknEngine(new GuardedSystemProxy());
        // Brings the original proxy setting back if the last run ended without doing so.
        engine.Stop();
        return engine;
    }

    private static IProgramCatalog CreateCatalog(LaunchArguments arguments)
    {
#if DEBUG
        if (arguments.Demo)
            return new DemoPrograms();
#endif
        return new WindowsPrograms();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _engine?.Dispose();
        _showRequest?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow { DataContext = _main };
            _window.CloseRequested += OnWindowCloseRequested;
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void OnWindowCloseRequested()
    {
        if (!_connection.IsOn || !_store.Current.KeepInTray)
        {
            ExitApplication();
            return;
        }
        _window!.Hide();
        if (!_store.Current.TrayHintShown)
        {
            _store.Update(s => s.TrayHintShown = true);
            _tray!.ShowHint();
        }
    }

    private void ExitApplication() => Shutdown();

    /// <summary>Makes sure only one copy runs. A second copy asks the first one to show itself.</summary>
    private bool ClaimInstance()
    {
        try
        {
            _instance = new Mutex(initiallyOwned: false, InstanceName, out var isFirst);
            _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            if (!isFirst)
            {
                _showRequest.Set();
                return false;
            }
        }
        catch (UnauthorizedAccessException)
        {
            // The running copy was started as administrator and cannot be signalled from here.
            MessageBox.Show(Texts.Get("Error.AlreadyRunning"), "MnknDPI", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        ThreadPool.RegisterWaitForSingleObject(_showRequest, (_, _) => Dispatcher.BeginInvoke(ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);
        return true;
    }
}

internal sealed record LaunchArguments(bool Connect, bool Background, bool Demo, string? ScreenshotFolder)
{
    public static LaunchArguments Parse(string[] args)
    {
        string? Value(string name)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        var screenshots = Value("--screenshots");
        return new(
            args.Contains("--connect"),
            args.Contains("--background"),
#if DEBUG
            args.Contains("--demo") || screenshots is not null,
#else
            false,
#endif
            screenshots);
    }
}
