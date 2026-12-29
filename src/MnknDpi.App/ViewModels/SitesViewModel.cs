using System.Collections.ObjectModel;
using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Engine;

namespace MnknDpi.App.ViewModels;

public sealed class SitesViewModel : Observable
{
    private readonly SettingsStore _store;
    private string _input = "";
    private bool _isInputInvalid;

    public SitesViewModel(SettingsStore store)
    {
        _store = store;
        Sites = new(store.Current.Sites);
        Modes =
        [
            new(SiteMode.All, "Sites.All", "Sites.All.Detail"),
            new(SiteMode.OnlyListed, "Sites.OnlyListed", "Sites.OnlyListed.Detail"),
            new(SiteMode.AllExceptListed, "Sites.AllExceptListed", "Sites.AllExceptListed.Detail"),
        ];
        AddCommand = new Command(Add);
        RemoveCommand = new Command(site => Remove((string)site!));
    }

    public IReadOnlyList<Choice<SiteMode>> Modes { get; }
    public ObservableCollection<string> Sites { get; }
    public Command AddCommand { get; }
    public Command RemoveCommand { get; }
    public bool UsesList => _store.Current.SiteMode != SiteMode.All;
    public bool IsInputInvalid { get => _isInputInvalid; private set => Set(ref _isInputInvalid, value); }

    public Choice<SiteMode> SelectedMode
    {
        get => Modes.First(m => m.Value == _store.Current.SiteMode);
        set
        {
            if (value is null || value.Value == _store.Current.SiteMode)
                return;
            _store.Update(s => s.SiteMode = value.Value, affectsEngine: true);
            Raise();
            Raise(nameof(UsesList));
        }
    }

    public string Input
    {
        get => _input;
        set
        {
            if (Set(ref _input, value))
                IsInputInvalid = false;
        }
    }

    private void Add()
    {
        // Accepts a whole pasted list at once.
        var entries = Input.Split([' ', ',', ';', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var valid = entries.Select(SiteFilter.Normalize).OfType<string>().ToList();
        if (valid.Count == 0)
        {
            IsInputInvalid = true;
            return;
        }
        foreach (var site in valid.Where(site => !Sites.Contains(site)))
            Sites.Insert(0, site);
        Input = "";
        Save();
    }

    private void Remove(string site)
    {
        Sites.Remove(site);
        Save();
    }

    private void Save() => _store.Update(s => s.Sites = [.. Sites], affectsEngine: UsesList);
}
