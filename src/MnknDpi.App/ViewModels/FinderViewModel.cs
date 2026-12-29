using System.Collections.ObjectModel;
using System.Net.Sockets;
using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Diagnostics;
using MnknDpi.Core.Engine;

namespace MnknDpi.App.ViewModels;

/// <summary>One line of the search: null while it is being tested.</summary>
public sealed record FinderLine(string Title, bool? Succeeded);

public sealed class FinderViewModel : Observable
{
    private readonly ConnectionViewModel _connection;
    private readonly SettingsStore _store;
    private CancellationTokenSource? _cancellation;
    private string _site;
    private string? _message;

    public FinderViewModel(ConnectionViewModel connection, SettingsStore store)
    {
        _connection = connection;
        _store = store;
        _site = store.Current.TestSite;
        StartCommand = new Command(() => _ = RunAsync(), () => !IsRunning && _connection.State != ConnectionState.Busy);
        CancelCommand = new Command(() => _cancellation?.Cancel());
    }

    public ObservableCollection<FinderLine> Lines { get; } = [];
    public Command StartCommand { get; }
    public Command CancelCommand { get; }
    public bool IsRunning => _cancellation is not null;

    public string Site { get => _site; set => Set(ref _site, value); }
    public string? Message { get => _message; private set => Set(ref _message, value); }

    public async Task RunAsync()
    {
        if (IsRunning)
            return;
        if (SiteFilter.Normalize(Site) is not { } host)
        {
            Message = Texts.Get("Finder.InvalidSite");
            return;
        }
        Site = host;
        _store.Update(s => s.TestSite = host);

        Lines.Clear();
        Message = null;
        _cancellation = new CancellationTokenSource();
        Raise(nameof(IsRunning));
        try
        {
            var result = await _connection.FindAsync(host, new Progress<FinderProgress>(Show), _cancellation.Token);
            Message = Describe(result, host);
        }
        catch (OperationCanceledException)
        {
            Lines.Clear();
        }
        catch (SocketException)
        {
            Lines.Clear();
            Message = Texts.Get("Error.PortUnavailable");
        }
        finally
        {
            _cancellation.Dispose();
            _cancellation = null;
            Raise(nameof(IsRunning));
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    private static string Describe(FinderResult result, string host)
    {
        var message = result.Outcome switch
        {
            FinderOutcome.AlreadyReachable => Texts.Format("Finder.AlreadyReachable", host),
            FinderOutcome.Unstable => Texts.Format("Finder.Unstable", host),
            FinderOutcome.Found => Texts.Format("Finder.Found", Texts.Get("Profile." + result.Profile)),
            _ => Texts.Format("Finder.NotFound", host),
        };
        if (result.HttpStatus is >= 400 and var status)
            message += "\n\n" + Texts.Format("Finder.SiteError", status);
        if (result is { Outcome: FinderOutcome.NotFound, IsHeldBack: true })
            message += "\n\n" + Texts.Get("Error.HeldBack");
        return message;
    }

    private void Show(FinderProgress progress)
    {
        // Progress is delivered asynchronously and may arrive after a cancelled search.
        if (_cancellation is not { IsCancellationRequested: false })
            return;
        var title = Texts.Get(progress.Step switch
        {
            FinderStep.Baseline => "Finder.Baseline",
            FinderStep.Confirmation => "Finder.Confirmation",
            _ => "Profile." + progress.Profile,
        });
        var line = new FinderLine(title, progress.Succeeded);
        if (progress.Succeeded is null)
            Lines.Add(line);
        else if (Lines.Count > 0)
            Lines[^1] = line;
    }
}
