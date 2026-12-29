using System.Collections.ObjectModel;
using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.ViewModels;

/// <summary>Opens programs that ignore the proxy setting of the system so that they use MnknDPI anyway.</summary>
public sealed class ProgramsViewModel : Observable
{
    private readonly ConnectionViewModel _connection;
    private readonly SettingsStore _store;
    private readonly IProgramCatalog _catalog;
    private IReadOnlyList<ProgramEntry>? _installed;
    private IReadOnlyList<ProgramEntry>? _browsers;
    private string _search = "";
    private bool _isOpening;
    private (string Key, string Program)? _message;

    public ProgramsViewModel(ConnectionViewModel connection, SettingsStore store, IProgramCatalog catalog)
    {
        _connection = connection;
        _store = store;
        _catalog = catalog;
        Programs = new(store.Current.Programs);
        OpenCommand = new Command(program => _ = OpenAsync((ProgramEntry)program!), () => !_isOpening && _connection.State != ConnectionState.Busy);
        AddCommand = new Command(program => Add((ProgramEntry)program!));
        RemoveCommand = new Command(program => Remove((ProgramEntry)program!));
        connection.IsOnChanged += isOn =>
        {
            if (isOn && connection.NeedsBrowserSetup)
                _ = LoadBrowsersAsync();
        };
        Texts.Changed += () => Raise(nameof(Message));
    }

    /// <summary>What the user added.</summary>
    public ObservableCollection<ProgramEntry> Programs { get; }
    public Command OpenCommand { get; }
    public Command AddCommand { get; }
    public Command RemoveCommand { get; }

    /// <summary>What can be added, narrowed down by the search.</summary>
    public IReadOnlyList<ProgramEntry> Available =>
        [.. (_installed ?? []).Where(p => p.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase) && Programs.All(added => added.Path != p.Path))];

    public bool IsNothingFound => _installed is not null && Available.Count == 0;

    /// <summary>For the guide on the home page.</summary>
    public IReadOnlyList<ProgramEntry> Browsers => _browsers ?? [];
    public bool HasNoBrowser => _browsers is { Count: 0 };

    public string Search
    {
        get => _search;
        set
        {
            if (Set(ref _search, value ?? ""))
                RaiseAvailable();
        }
    }

    public string? Message => _message is { } message ? Texts.Format("Programs." + message.Key, message.Program) : null;

    /// <summary>Looks again every time the page is shown, because programs come and go.</summary>
    public async Task LoadAsync()
    {
        _installed = await Task.Run(_catalog.FindInstalled);
        RaiseAvailable();
    }

    private async Task LoadBrowsersAsync()
    {
        _browsers = await Task.Run(_catalog.FindBrowsers);
        Raise(nameof(Browsers));
        Raise(nameof(HasNoBrowser));
    }

    public async Task AddFileAsync(string path)
    {
        if (await Task.Run(() => _catalog.Describe(path)) is { } program)
            Add(program);
        else
            Show("Unsuitable", System.IO.Path.GetFileName(path));
    }

    private void Add(ProgramEntry program)
    {
        if (Programs.All(p => p.Path != program.Path))
            Programs.Add(program);
        Search = "";
        Show(null);
        Save();
    }

    private void Remove(ProgramEntry program)
    {
        Programs.Remove(program);
        Show(null);
        Save();
    }

    private void Save()
    {
        _store.Update(s => s.Programs = [.. Programs]);
        RaiseAvailable();
    }

    private async Task OpenAsync(ProgramEntry program)
    {
        _isOpening = true;
        Command.Refresh();
        Show(null);
        try
        {
            if (!_connection.IsOn)
                await _connection.TurnOnAsync();
            if (_connection.ProxyAddress is { } proxy)
                Show((await Task.Run(() => _catalog.Open(program.Path, proxy))).ToString(), program.Name);
            else
                Show("NotOn", program.Name);
        }
        finally
        {
            _isOpening = false;
            Command.Refresh();
        }
    }

    private void RaiseAvailable()
    {
        Raise(nameof(Available));
        Raise(nameof(IsNothingFound));
    }

    private void Show(string? key, string program = "")
    {
        _message = key is null ? null : (key, program);
        Raise(nameof(Message));
    }
}
