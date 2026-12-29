using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Net;
using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Diagnostics;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Proxy;

namespace MnknDpi.App.ViewModels;

public enum ConnectionState { Off, Busy, On }

/// <summary>Turns the engine on and off, and drives the home and activity pages.</summary>
public sealed class ConnectionViewModel : Observable
{
    private readonly MnknEngine _engine;
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _refresh;
    private readonly DispatcherTimer _restart;
    private readonly ConcurrentQueue<string> _processedHosts = new();
    private readonly Stopwatch _uptime = new();

    private ConnectionState _state;
    private string? _errorKey;
    private StatisticsSnapshot _statistics;
    private bool _heldBackShown;
    private bool _browserSetupDismissed;

    public ConnectionViewModel(MnknEngine engine, SettingsStore store)
    {
        _engine = engine;
        _store = store;

        Profiles =
        [
            new(ProfileId.Auto, "Profile.Auto", "Profile.Auto.Detail"),
            new(ProfileId.Light, "Profile.Light", "Profile.Light.Detail"),
            new(ProfileId.Balanced, "Profile.Balanced", "Profile.Balanced.Detail"),
            new(ProfileId.Records, "Profile.Records", "Profile.Records.Detail"),
            new(ProfileId.Strong, "Profile.Strong", "Profile.Strong.Detail"),
            new(ProfileId.Custom, "Profile.Custom", "Profile.Custom.Detail"),
        ];
        Finder = new FinderViewModel(this, store);
        ToggleCommand = new Command(() => _ = ToggleAsync(), () => State != ConnectionState.Busy && !Finder.IsRunning);
        DismissErrorCommand = new Command(() => SetError(null));
        DismissBrowserSetupCommand = new Command(() =>
        {
            _browserSetupDismissed = true;
            Raise(nameof(NeedsBrowserSetup));
        });
        ClearActivityCommand = new Command(Activity.Clear, () => Activity.Count > 0);
        Activity.CollectionChanged += (_, e) =>
        {
            if (Activity.Count == 0 || e.Action == NotifyCollectionChangedAction.Add)
                Command.Refresh();
        };

        _refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _refresh.Tick += (_, _) => Refresh();
        _restart = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _restart.Tick += (_, _) => RestartIfIdle();

        engine.HostProcessed += _processedHosts.Enqueue;
        store.EngineOptionsChanged += () =>
        {
            Raise(nameof(SelectedProfile));
            _restart.Stop();
            _restart.Start();
        };
        Texts.Changed += RaiseAll;
    }

    public event Action<bool>? IsOnChanged;

    public IReadOnlyList<Choice<ProfileId>> Profiles { get; }
    public FinderViewModel Finder { get; }
    public ObservableCollection<ActivityItem> Activity { get; } = [];
    public Command ToggleCommand { get; }
    public Command DismissErrorCommand { get; }
    public Command DismissBrowserSetupCommand { get; }
    public Command ClearActivityCommand { get; }

    public ConnectionState State => _state;
    public bool IsOn => _state == ConnectionState.On;
    public string Title => Texts.Get(_state switch
    {
        ConnectionState.On => "Status.On",
        ConnectionState.Busy => "Status.Busy",
        _ => "Status.Off",
    });
    public string Detail => Texts.Get(IsOn ? "Status.On.Detail" : "Status.Off.Detail");
    public string Uptime => _uptime.Elapsed.ToString(_uptime.Elapsed.TotalDays >= 1 ? @"d\.hh\:mm\:ss" : @"hh\:mm\:ss");
    public string? Error => _errorKey is null ? null : Texts.Get(_errorKey);
    public StatisticsSnapshot Statistics => _statistics;

    /// <summary>On some Linux desktops browsers do not follow any setting, so they have to be opened in a special way.</summary>
    public bool NeedsBrowserSetup => IsOn && !_engine.ReachesBrowsers && !_browserSetupDismissed;

    /// <summary>Null while MnknDPI is off.</summary>
    public IPEndPoint? ProxyAddress => _engine.EndPoint;

    /// <summary>What to enter in programs that do not follow the setting of the system.</summary>
    public string ScriptAddress => $"http://{_engine.EndPoint ?? new IPEndPoint(IPAddress.Loopback, MnknEngine.DefaultPort)}{AutoConfigScript.Path}";

    public Choice<ProfileId> SelectedProfile
    {
        get => Profiles.First(p => p.Value == _store.Current.Profile);
        set
        {
            if (value is not null && value.Value != _store.Current.Profile)
                _store.Update(s => s.Profile = value.Value, affectsEngine: true);
        }
    }

    public Task ToggleAsync() => IsOn ? TurnOffAsync() : TurnOnAsync();

    public async Task TurnOnAsync()
    {
        if (_state == ConnectionState.Busy)
            return;
        // New options do not interrupt anything, so the switch stays on while they are applied.
        if (!IsOn)
        {
            SetError(null);
            SetState(ConnectionState.Busy);
        }
        var options = _store.Current.ToMnknOptions();
        try
        {
            await Task.Run(() => _engine.Start(options));
            SetState(ConnectionState.On);
        }
        catch (EngineException exception)
        {
            SetState(ConnectionState.Off);
            SetError("Error." + exception.Error);
        }
    }

    public async Task TurnOffAsync()
    {
        if (!IsOn)
            return;
        SetState(ConnectionState.Busy);
        await Task.Run(_engine.Stop);
        SetState(ConnectionState.Off);
    }

    /// <summary>Searches next to the running connection, which keeps working in the meantime.</summary>
    internal async Task<FinderResult> FindAsync(string host, IProgress<FinderProgress> progress, CancellationToken cancellationToken)
    {
        var finder = new MnknProfileFinder(MnknProfileFinder.LiveProbe(_store.Current.ToMnknOptions()));
        var result = await Task.Run(() => finder.RunAsync(host, progress, cancellationToken), CancellationToken.None);
        if (result is { Outcome: FinderOutcome.Found, Profile: { } profile })
        {
            _store.Update(s => s.Profile = profile, affectsEngine: true);
            if (!IsOn)
                await TurnOnAsync();
        }
        return result;
    }

    private void RestartIfIdle()
    {
        if (_state == ConnectionState.Busy)
            return; // The timer keeps running and tries again.
        _restart.Stop();
        if (IsOn)
            _ = TurnOnAsync();
    }

    private void Refresh()
    {
        _statistics = _engine.Statistics;
        Raise(nameof(Statistics));
        Raise(nameof(Uptime));
        if (_statistics.IsHeldBack && !_heldBackShown)
        {
            _heldBackShown = true;
            SetError("Error.HeldBack");
        }

        while (_processedHosts.TryDequeue(out var host))
            ActivityItem.AddTo(Activity, host);
    }

    private void SetState(ConnectionState state)
    {
        if (state == _state)
            return;
        var wasOn = IsOn;
        _state = state;
        if (IsOn)
        {
            _uptime.Restart();
            _browserSetupDismissed = false;
            _refresh.Start();
        }
        else
        {
            _uptime.Reset();
            _refresh.Stop();
            _processedHosts.Clear();
        }
        Refresh();
        RaiseAll();
        if (wasOn != IsOn)
            IsOnChanged?.Invoke(IsOn);
        Command.Refresh();
    }

    private void SetError(string? key)
    {
        _errorKey = key;
        Raise(nameof(Error));
    }
}

public sealed class ActivityItem(string host) : Observable
{
    private const int MaximumItems = 100;

    private int _count = 1;
    private DateTime _lastSeen = DateTime.Now;

    public string Host { get; } = host;
    public string Title { get; } = SiteFilter.ToDisplay(host);
    public int Count => _count;
    public string LastSeen => _lastSeen.ToString("T");

    /// <summary>Newest first. A host that is already listed moves to the top.</summary>
    public static void AddTo(ObservableCollection<ActivityItem> items, string host)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Host != host)
                continue;
            items[i]._count++;
            items[i]._lastSeen = DateTime.Now;
            items[i].RaiseAll();
            if (i > 0)
                items.Move(i, 0);
            return;
        }
        items.Insert(0, new ActivityItem(host));
        if (items.Count > MaximumItems)
            items.RemoveAt(MaximumItems);
    }
}
