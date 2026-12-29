using Microsoft.Win32;
using MnknDpi.Core.Windows;

namespace MnknDpi.Core.Tests;

/// <summary>Uses a connection name of its own, so the proxy setting of the computer is not touched.</summary>
public sealed class SystemProxyTests : IDisposable
{
    private const string Connection = "MnknDPI test";
    private static readonly Uri Ours = new("http://127.0.0.1:8881/mnkn.pac?v=1");
    private readonly string _folder = Directory.CreateTempSubdirectory("mnkndpi").FullName;

    private string Backup => Path.Combine(_folder, "sub", "proxy.json");
    private SystemProxy Create() => new(Backup, Connection);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings\Connections", writable: true);
        key?.DeleteValue(Connection, throwOnMissingValue: false);
    }

    [Fact]
    public void OriginalSettingComesBackEvenAfterACrash()
    {
        var original = Create().Read();
        Create().Apply(Ours);
        Create().Apply(new Uri(Ours, "/mnkn.pac?v=2"));
        var active = Create().Read();
        Assert.EndsWith("v=2", active.Script);
        // Without this, programs that ignore the script would not use the proxy.
        Assert.Equal("127.0.0.1:8881", active.Server);
        Assert.Equal(1 | 2 | 4, active.Flags);

        // A new instance, as after a restart of the program.
        Create().Restore();
        Assert.Equal(original, Create().Read());
        Assert.False(File.Exists(Backup));
    }

    [Fact]
    public void SettingChangedBySomeoneElseIsLeftAlone()
    {
        Create().Apply(Ours);
        new SystemProxy(Path.Combine(_folder, "other.json"), Connection).Apply(new Uri("http://proxy.example.com/company.pac"));
        Create().Restore();
        Assert.Equal("http://proxy.example.com/company.pac", Create().Read().Script);
        // And a script that was there before us is brought back.
        Create().Apply(Ours);
        Create().Restore();
        Assert.Equal("http://proxy.example.com/company.pac", Create().Read().Script);
    }

    [Fact]
    public void RestoreWithoutApplyDoesNothing()
    {
        var before = Create().Read();
        Create().Restore();
        Assert.Equal(before, Create().Read());
    }
}
