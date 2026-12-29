using System.Text.Json;
using MnknDpi.Core.Proxy;

namespace MnknDpi.Core.Platform;

/// <summary>
/// Changes the proxy setting of the Linux desktop for the current user, which needs no root rights.
/// Should the app disappear without cleaning up, programs cannot load the script any more and connect directly.
/// </summary>
public sealed class LinuxProxy : ISystemProxy
{
    private readonly string _backupPath;
    private readonly IReadOnlyList<DesktopProxyStore> _stores;
    private readonly string[] _desktops;

    /// <param name="backupPath">Where the original setting is kept while ours is active.</param>
    /// <param name="desktop">The value of XDG_CURRENT_DESKTOP, such as "ubuntu:GNOME".</param>
    /// <param name="run">Replaces the way programs are run; used by tests.</param>
    public LinuxProxy(string backupPath, string? desktop, RunCommand? run = null)
    {
        _backupPath = backupPath;
        _desktops = (desktop ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries);
        run ??= SystemCommand.Run;
        _stores = [new GnomeProxyStore(run), new KdeProxyStore(run, _desktops)];
    }

    public bool ReachesBrowsers { get; private set; }

    public void Apply(Uri script)
    {
        var available = _stores.Where(s => s.IsAvailable).ToList();
        if (!File.Exists(_backupPath))
        {
            // Ours without a backup is a leftover, not something to return to.
            var original = available.ToDictionary(s => s.Name, s => s.Read() is var values && IsOurs(values) ? s.Default : values);
            Directory.CreateDirectory(Path.GetDirectoryName(_backupPath)!);
            File.WriteAllText(_backupPath, JsonSerializer.Serialize(original));
        }

        // The programs report success even if nothing was saved, for example without a desktop session.
        var accepted = available.Where(store =>
        {
            var values = store.For(script);
            store.Write(values);
            return store.Read() == values;
        }).ToList();
        if (accepted.Count == 0 && available.Any(s => s.IsUsedBy(_desktops)))
            throw new IOException("The desktop did not accept the proxy setting.");
        ReachesBrowsers = accepted.Any(s => s.IsUsedBy(_desktops));
    }

    public void Restore()
    {
        if (!File.Exists(_backupPath))
            return;
        var original = ReadBackup();
        foreach (var store in _stores.Where(s => s.IsAvailable))
        {
            // Leave the setting alone if the user or another program has changed it since.
            if (!IsOurs(store.Read()))
                continue;
            store.Write(original.GetValueOrDefault(store.Name) ?? store.Default);
            if (IsOurs(store.Read()))
                throw new IOException("The desktop did not take the original proxy setting back.");
        }
        File.Delete(_backupPath);
    }

    private Dictionary<string, ProxyValues> ReadBackup()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, ProxyValues>>(File.ReadAllText(_backupPath)) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsOurs(ProxyValues values) => AutoConfigScript.IsLocalAddress(values.Script);
}
