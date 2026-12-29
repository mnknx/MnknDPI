using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MnknDpi.Core.Dns;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

public enum ThemeChoice { System, Light, Dark }

public sealed class MnknSettings
{
    public string Language { get; set; } = Texts.System;
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;
    public bool ConnectOnLaunch { get; set; }
    public bool KeepInTray { get; set; } = true;
    public bool TrayHintShown { get; set; }

    public ProfileId Profile { get; set; } = ProfileId.Auto;
    public string Dns { get; set; } = DnsPresets.Default;
    public SiteMode SiteMode { get; set; } = SiteMode.All;
    public List<string> Sites { get; set; } = [];
    public List<ProgramEntry> Programs { get; set; } = [];
    public string TestSite { get; set; } = "discord.com";

    // Used by ProfileId.Custom only.
    public int SplitPosition { get; set; } = 2;
    public bool SplitInsideHostName { get; set; } = true;
    public bool ReverseOrder { get; set; }
    public bool SplitTlsRecord { get; set; }

    public MnknOptions ToMnknOptions() => new()
    {
        Methods = MnknProfiles.Methods(Profile, new SplitMethod
        {
            SplitPosition = Math.Clamp(SplitPosition, 0, 1000),
            SplitInsideHostName = SplitInsideHostName,
            ReverseOrder = ReverseOrder,
            SplitTlsRecord = SplitTlsRecord,
        }),
        Dns = DnsPresets.Get(Dns),
        SiteMode = SiteMode,
        Sites = Sites.ToArray(),
    };
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string? _path;

    private SettingsStore(string? path, MnknSettings settings) => (_path, Current) = (path, settings);

    public MnknSettings Current { get; }

    /// <summary>Raised when a change requires a running engine to restart.</summary>
    public event Action? EngineOptionsChanged;

    /// <summary>Where the app keeps its files.</summary>
    public static string Folder { get; } = Path.Combine(ApplicationData, "MnknDPI");

    /// <summary>The settings of all programs of the user. On a new Linux system the folder may not exist yet.</summary>
    public static string ApplicationData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);

    public static SettingsStore Load()
    {
        var path = Path.Combine(Folder, "settings.json");
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<MnknSettings>(File.ReadAllText(path), Json) is { } settings)
                return new(path, settings);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged file must not keep the app from starting; it is replaced on the next save.
        }
        return new(path, new MnknSettings());
    }

    /// <summary>Settings that are never written to disk.</summary>
    public static SettingsStore InMemory(MnknSettings settings) => new(null, settings);

    public void Update(Action<MnknSettings> change, bool affectsEngine = false)
    {
        change(Current);
        Save();
        if (affectsEngine)
            EngineOptionsChanged?.Invoke();
    }

    private void Save()
    {
        if (_path is null)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(Current, Json));
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The setting still applies to this session.
        }
    }
}
