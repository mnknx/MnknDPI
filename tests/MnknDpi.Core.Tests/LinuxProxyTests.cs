using MnknDpi.Core.Platform;

namespace MnknDpi.Core.Tests;

public sealed class LinuxProxyTests : IDisposable
{
    private static readonly Uri Script = new("http://127.0.0.1:8881/mnkn.pac?v=1");

    private readonly string _folder = Directory.CreateTempSubdirectory("mnkndpi-test").FullName;
    private readonly FakeDesktop _desktop = new();

    private string Backup => Path.Combine(_folder, "original-proxy.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LinuxProxy Create(string desktop) => new(Backup, desktop, _desktop.Run);

    [Fact]
    public void GnomeSettingIsChangedAndRestored()
    {
        _desktop.Gnome = new() { ["mode"] = "'manual'", ["autoconfig-url"] = "'http://proxy.example/a.pac'" };
        var proxy = Create("ubuntu:GNOME");

        proxy.Apply(Script);
        proxy.Apply(new Uri(Script, "?v=2"));

        Assert.True(proxy.ReachesBrowsers);
        Assert.Equal("'auto'", _desktop.Gnome["mode"]);
        Assert.Equal("'http://127.0.0.1:8881/mnkn.pac?v=2'", _desktop.Gnome["autoconfig-url"]);

        // A new object, as after a crash.
        Create("ubuntu:GNOME").Restore();
        Assert.Equal("'manual'", _desktop.Gnome["mode"]);
        Assert.Equal("'http://proxy.example/a.pac'", _desktop.Gnome["autoconfig-url"]);
        Assert.False(File.Exists(Backup));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("6")]
    public void KdeSettingIsChangedAndRemovedAgain(string version)
    {
        _desktop.KdeVersion = version;
        var proxy = Create("KDE");

        proxy.Apply(Script);
        Assert.True(proxy.ReachesBrowsers);
        Assert.Equal("2", _desktop.Kde["ProxyType"]);
        Assert.Equal(Script.AbsoluteUri, _desktop.Kde["Proxy Config Script"]);

        proxy.Restore();
        Assert.Empty(_desktop.Kde);
    }

    [Fact]
    public void SettingChangedByTheUserIsLeftAlone()
    {
        _desktop.Gnome = new() { ["mode"] = "'none'", ["autoconfig-url"] = "''" };
        var proxy = Create("GNOME");
        proxy.Apply(Script);
        _desktop.Gnome["mode"] = "'manual'";
        _desktop.Gnome["autoconfig-url"] = "''";

        proxy.Restore();

        Assert.Equal("'manual'", _desktop.Gnome["mode"]);
    }

    [Fact]
    public void LeftoverOfOursIsNotRestored()
    {
        _desktop.Gnome = new() { ["mode"] = "'auto'", ["autoconfig-url"] = $"'{Script}'" };
        var proxy = Create("GNOME");

        proxy.Apply(Script);
        proxy.Restore();

        Assert.Equal("'none'", _desktop.Gnome["mode"]);
        Assert.Equal("''", _desktop.Gnome["autoconfig-url"]);
    }

    [Theory]
    [InlineData("XFCE", true)]
    [InlineData("", false)]
    public void DesktopWithoutASettingForBrowsersIsReported(string desktop, bool hasGnomeSettings)
    {
        if (hasGnomeSettings)
            _desktop.Gnome = new() { ["mode"] = "'none'", ["autoconfig-url"] = "''" };
        var proxy = Create(desktop);

        proxy.Apply(Script);

        Assert.False(proxy.ReachesBrowsers);
        proxy.Restore();
    }

    [Fact]
    public void RefusedSettingIsAnError()
    {
        _desktop.Gnome = new() { ["mode"] = "'none'", ["autoconfig-url"] = "''" };
        _desktop.IsReadOnly = true;

        Assert.Throws<IOException>(() => Create("GNOME").Apply(Script));
    }

    /// <summary>The real program, writing to a file of the test instead of the settings of the user.</summary>
    [GnomeFact]
    public void RealGnomeSettings()
    {
        var environment = new Dictionary<string, string> { ["GSETTINGS_BACKEND"] = "keyfile", ["XDG_CONFIG_HOME"] = _folder };
        string? Run(string program, params string[] arguments) => SystemCommand.Run(environment, program, arguments);
        var proxy = new LinuxProxy(Backup, "GNOME", Run);

        proxy.Apply(Script);
        Assert.True(proxy.ReachesBrowsers);
        Assert.Equal("'auto'", Run("gsettings", "get", "org.gnome.system.proxy", "mode"));
        Assert.Equal($"'{Script}'", Run("gsettings", "get", "org.gnome.system.proxy", "autoconfig-url"));

        proxy.Restore();
        Assert.Equal("'none'", Run("gsettings", "get", "org.gnome.system.proxy", "mode"));
    }

    /// <summary>Answers like gsettings, kreadconfig and kwriteconfig. A part that is null is not installed.</summary>
    private sealed class FakeDesktop
    {
        public Dictionary<string, string>? Gnome { get; set; }
        public string? KdeVersion { get; set; }
        public Dictionary<string, string> Kde { get; } = [];
        public bool IsReadOnly { get; set; }

        public string? Run(string program, params string[] arguments)
        {
            if (program == "gsettings" && Gnome is not null)
            {
                if (arguments[0] == "set" && !IsReadOnly)
                    Gnome[arguments[2]] = arguments[3];
                return arguments[0] == "get" ? Gnome[arguments[2]] : "";
            }
            if (KdeVersion is null || !program.EndsWith("config" + KdeVersion, StringComparison.Ordinal))
                return null;
            var key = arguments[5];
            if (program.StartsWith("kread", StringComparison.Ordinal))
                return Kde.GetValueOrDefault(key, "");
            if (arguments.Contains("--delete"))
                Kde.Remove(key);
            else
                Kde[key] = arguments[6];
            return "";
        }
    }
}
