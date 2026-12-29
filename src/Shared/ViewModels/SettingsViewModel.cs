using System.Reflection;
using System.Runtime.CompilerServices;
using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Dns;
using MnknDpi.Core.Engine;

namespace MnknDpi.App.ViewModels;

public sealed class SettingsViewModel : Observable
{
    private readonly SettingsStore _store;
    private bool _startsWithWindows;

    public SettingsViewModel(SettingsStore store)
    {
        _store = store;
        _startsWithWindows = StartupEntry.Exists();
        store.EngineOptionsChanged += () => Raise(nameof(IsCustomProfile));
        UseCustomCommand = new Command(() => Change(s => s.Profile = ProfileId.Custom, true, nameof(IsCustomProfile)));
    }

    private MnknSettings Current => _store.Current;

    public IReadOnlyList<Choice<ThemeChoice>> Themes { get; } =
        [new(ThemeChoice.System, "Theme.System"), new(ThemeChoice.Light, "Theme.Light"), new(ThemeChoice.Dark, "Theme.Dark")];

    // The names have no translation, so they are shown as they are.
    public IReadOnlyList<Choice<string>> Languages { get; } =
        [new(Texts.System, "Language.System"), .. Texts.Languages.Select(l => new Choice<string>(l.Code, l.Name))];

    public IReadOnlyList<Choice<string>> DnsServers { get; } =
        [.. DnsPresets.All.Select(p => new Choice<string>(p.Id, "Dns." + p.Id, $"Dns.{p.Id}.Detail"))];

    public Command UseCustomCommand { get; }
    public bool IsCustomProfile => Current.Profile == ProfileId.Custom;
    public string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    public bool StartsWithWindows
    {
        get => _startsWithWindows;
        set
        {
            if (StartupEntry.TrySet(value))
                _startsWithWindows = value;
            Raise();
        }
    }

    public bool ConnectOnLaunch { get => Current.ConnectOnLaunch; set => Change(s => s.ConnectOnLaunch = value); }
    public bool KeepInTray { get => Current.KeepInTray; set => Change(s => s.KeepInTray = value); }

    public Choice<ThemeChoice> Theme
    {
        get => Themes.First(t => t.Value == Current.Theme);
        set
        {
            // Lists report null for a moment while they are being built or taken away.
            if (value is null)
                return;
            Change(s => s.Theme = value.Value);
            ThemeManager.Apply(value.Value);
        }
    }

    public Choice<string> Language
    {
        get => Languages.FirstOrDefault(l => l.Value == Current.Language) ?? Languages[0];
        set
        {
            if (value is null)
                return;
            Change(s => s.Language = value.Value);
            Texts.Apply(value.Value);
        }
    }

    public Choice<string> Dns
    {
        get => DnsServers.First(d => d.Value == DnsPresets.Get(Current.Dns).Id);
        set
        {
            if (value is not null)
                Change(s => s.Dns = value.Value, true);
        }
    }

    public int SplitPosition { get => Current.SplitPosition; set => Change(s => s.SplitPosition = Math.Clamp(value, 0, 1000), true); }
    public bool SplitInsideHostName { get => Current.SplitInsideHostName; set => Change(s => s.SplitInsideHostName = value, true); }
    public bool ReverseOrder { get => Current.ReverseOrder; set => Change(s => s.ReverseOrder = value, true); }
    public bool SplitTlsRecord { get => Current.SplitTlsRecord; set => Change(s => s.SplitTlsRecord = value, true); }

    private void Change(Action<MnknSettings> change, bool affectsEngine = false, [CallerMemberName] string? name = null)
    {
        _store.Update(change, affectsEngine);
        Raise(name);
    }
}
