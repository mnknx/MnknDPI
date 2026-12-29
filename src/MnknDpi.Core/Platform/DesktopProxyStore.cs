namespace MnknDpi.Core.Platform;

/// <summary>One of the places where Linux desktops keep the proxy setting.</summary>
internal abstract class DesktopProxyStore
{
    /// <summary>Identifies the store in the backup file.</summary>
    public abstract string Name { get; }

    /// <summary>Whether the setting can be changed on this computer.</summary>
    public abstract bool IsAvailable { get; }

    /// <summary>Whether Chromium-based browsers read this store on the given desktop. Firefox reads the one of GNOME everywhere.</summary>
    /// <param name="desktops">The parts of XDG_CURRENT_DESKTOP.</param>
    public abstract bool IsUsedBy(IEnumerable<string> desktops);

    /// <summary>What the store contains when no proxy is set.</summary>
    public abstract ProxyValues Default { get; }

    public abstract ProxyValues Read();
    public abstract void Write(ProxyValues values);

    public ProxyValues For(Uri script) => new(AutoMode, script.AbsoluteUri);

    /// <summary>The mode that makes programs follow a script.</summary>
    protected abstract string AutoMode { get; }
}

/// <param name="Mode">Null if it was never set.</param>
/// <param name="Script">Null if it was never set.</param>
internal sealed record ProxyValues(string? Mode, string? Script);

/// <summary>GNOME and the desktops that share its settings.</summary>
internal sealed class GnomeProxyStore(RunCommand run) : DesktopProxyStore
{
    private const string Schema = "org.gnome.system.proxy", ModeKey = "mode", ScriptKey = "autoconfig-url";
    private static readonly string[] Desktops = ["GNOME", "Unity", "X-Cinnamon", "Cinnamon", "Pantheon", "Deepin", "UKUI", "Budgie", "COSMIC"];

    public override string Name => "gnome";
    public override bool IsAvailable => run("gsettings", "get", Schema, ModeKey) is not null;
    public override ProxyValues Default => new("none", "");
    protected override string AutoMode => "auto";

    public override bool IsUsedBy(IEnumerable<string> desktops) => desktops.Intersect(Desktops, StringComparer.OrdinalIgnoreCase).Any();
    public override ProxyValues Read() => new(Get(ModeKey), Get(ScriptKey));

    public override void Write(ProxyValues values)
    {
        // The address first: programs react to the mode and must not find an old address then.
        Set(ScriptKey, values.Script);
        Set(ModeKey, values.Mode);
    }

    // gsettings prints and expects texts in quotes. Neither a mode nor a web address contains one.
    private string? Get(string key) => run("gsettings", "get", Schema, key)?.Trim('\'');

    private void Set(string key, string? value)
    {
        if (value is null)
            run("gsettings", "reset", Schema, key);
        else
            run("gsettings", "set", Schema, key, $"'{value}'");
    }
}

/// <summary>KDE Plasma, version 5 and 6.</summary>
internal sealed class KdeProxyStore(RunCommand run, IReadOnlyList<string> desktops) : DesktopProxyStore
{
    private const string ModeKey = "ProxyType", ScriptKey = "Proxy Config Script";
    private const string Desktop = "KDE";
    private string? _version;

    public override string Name => "kde";
    // Nobody reads these files outside KDE, even if its programs are installed.
    public override bool IsAvailable => IsUsedBy(desktops) && Version is not "";
    public override ProxyValues Default => new(null, null);
    protected override string AutoMode => "2";

    private string Version => _version ??= new[] { "6", "5" }.FirstOrDefault(v => run("kreadconfig" + v, Select(ModeKey)) is not null) ?? "";

    public override bool IsUsedBy(IEnumerable<string> names) => names.Contains(Desktop, StringComparer.OrdinalIgnoreCase);
    public override ProxyValues Read() => new(Get(ModeKey), Get(ScriptKey));

    public override void Write(ProxyValues values)
    {
        Set(ScriptKey, values.Script);
        Set(ModeKey, values.Mode);
        // Tells running KDE programs to read the file again. Browsers watch it themselves.
        run("dbus-send", "--type=signal", "/KIO/Scheduler", "org.kde.KIO.Scheduler.reparseSlaveConfiguration", "string:");
    }

    private string? Get(string key) => run("kreadconfig" + Version, Select(key)) is { Length: > 0 } value ? value : null;

    private void Set(string key, string? value) =>
        run("kwriteconfig" + Version, value is null ? [.. Select(key), "--delete", ""] : [.. Select(key), value]);

    private static string[] Select(string key) => ["--file", "kioslaverc", "--group", "Proxy Settings", "--key", key];
}
