using MnknDpi.App.Infrastructure;

namespace MnknDpi.App.ViewModels;

public enum Page { Home, Sites, Programs, Activity, Settings }

public sealed class MainViewModel(ConnectionViewModel connection, SitesViewModel sites, ProgramsViewModel programs, SettingsViewModel settings) : Observable
{
    private Page _page;

    public ConnectionViewModel Connection { get; } = connection;
    public SitesViewModel Sites { get; } = sites;
    public ProgramsViewModel Programs { get; } = programs;
    public SettingsViewModel Settings { get; } = settings;

    public Page Page
    {
        get => _page;
        set
        {
            if (Set(ref _page, value) && value == Page.Programs)
                _ = Programs.LoadAsync();
        }
    }
}
