using MnknDpi.App.Infrastructure;

namespace MnknDpi.App.ViewModels;

public enum Page { Home, Sites, Activity, Settings }

public sealed class MainViewModel(ConnectionViewModel connection, SitesViewModel sites, SettingsViewModel settings) : Observable
{
    private Page _page;

    public ConnectionViewModel Connection { get; } = connection;
    public SitesViewModel Sites { get; } = sites;
    public SettingsViewModel Settings { get; } = settings;

    public Page Page { get => _page; set => Set(ref _page, value); }
}
