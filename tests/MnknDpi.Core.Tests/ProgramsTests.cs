using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using MnknDpi.Core.Platform;

namespace MnknDpi.Core.Tests;

public sealed class ProgramsTests : IDisposable
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Loopback, 18881);
    private readonly string _folder = Directory.CreateTempSubdirectory("mnkndpi-programs-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, params string[] lines)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, lines);
        return path;
    }

    private static async Task<string[]> WaitForAsync(string file)
    {
        for (var i = 0; i < 100; i++)
        {
            await Task.Delay(100);
            try
            {
                if (File.Exists(file) && await File.ReadAllLinesAsync(file) is { Length: > 0 } lines && lines[^1] == "end")
                    return lines;
            }
            catch (IOException)
            {
                // Still being written.
            }
        }
        throw new TimeoutException();
    }

    [Fact]
    public void ProxyVariablesReplaceExistingOnes()
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["HTTPS_PROXY"] = "http://old:1", ["PATH"] = "x" };
        ProxiedProcess.SetProxy(environment, Proxy);
        Assert.Equal("http://127.0.0.1:18881", environment["https_proxy"]);
        Assert.Equal("http://127.0.0.1:18881", environment["HTTP_PROXY"]);
        Assert.Contains("localhost", environment["NO_PROXY"]);
        Assert.Equal("x", environment["PATH"]);
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public async Task WindowsShortcutsAreFoundAndOpenedWithTheProxy()
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var program = Path.Combine(_folder, "Örnek программа.exe");
        File.Copy(Path.Combine(system, "cmd.exe"), program);
        var output = Path.Combine(_folder, "output.txt");
        var menu = Path.Combine(_folder, "menu", "Sub");
        Directory.CreateDirectory(menu);
        CreateShortcut(Path.Combine(menu, "Örnek игра.lnk"), program, $"/d /c (set & cd & echo end) > \"{output}\"");
        CreateShortcut(Path.Combine(menu, "Uninstall Örnek.lnk"), program, "");
        CreateShortcut(Path.Combine(menu, "Gone.lnk"), Path.Combine(_folder, "gone.exe"), "");
        CreateShortcut(Path.Combine(menu, "System tool.lnk"), Path.Combine(system, "cmd.exe"), "");
        CreateShortcut(Path.Combine(menu, "Text.lnk"), Write("text.txt"), "");
        await File.WriteAllTextAsync(Path.Combine(menu, "Damaged.lnk"), "nothing");

        var catalog = new WindowsPrograms([(Path.Combine(_folder, "menu"), true)]);
        var entry = Assert.Single(catalog.FindInstalled());
        Assert.Equal("Örnek игра", entry.Name);
        Assert.Equal(entry, catalog.Describe(entry.Path));
        Assert.Equal("Örnek программа", catalog.Describe(program)?.Name);
        Assert.Null(catalog.Describe(Path.Combine(_folder, "text.txt")));

        Assert.Equal(ProgramStart.Started, catalog.Open(entry.Path, Proxy));
        var lines = await WaitForAsync(output);
        Assert.Contains("HTTPS_PROXY=http://127.0.0.1:18881", lines, StringComparer.OrdinalIgnoreCase);
        Assert.Contains(_folder, lines);
        Assert.Null(Environment.GetEnvironmentVariable("HTTPS_PROXY")); // This process stays as it was.

        Assert.Equal(ProgramStart.Missing, catalog.Open(Path.Combine(menu, "Gone.lnk"), Proxy));
        Assert.Equal(ProgramStart.Missing, catalog.Open(Path.Combine(menu, "Never there.lnk"), Proxy));
        Assert.Equal(ProgramStart.Failed, catalog.Open(CopyText("broken.exe"), Proxy));

        string CopyText(string name) => Write(name, "This is not a program.");
    }

    /// <summary>WScript.Shell would be shorter, but only accepts letters of the language that Windows is set to.</summary>
    [SupportedOSPlatform("windows")]
    private static void CreateShortcut(string path, string target, string arguments)
    {
        var link = (IShellLink)new ShellLink();
        link.SetPath(target);
        link.SetArguments(arguments);
        link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
        ((IPersistFile)link).Save(path, true);
        Marshal.ReleaseComObject(link);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    // The order matters; what is not used has no parameters.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath();
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription();
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments();
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation();
        void SetIconLocation();
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public void UpdatersAreRecognized()
    {
        Assert.Equal("Discord", WindowsPrograms.ProcessName(@"C:\Discord\Update.exe", "--processStart Discord.exe"));
        Assert.Equal("My App", WindowsPrograms.ProcessName(@"C:\My App.exe", ""));
    }

    [Fact]
    public void DesktopEntriesAreRead()
    {
        var game = Write("user/game.desktop", "[Desktop Entry]", "Type=Application", "Name=Game", "Exec=game %U", "[Desktop Action New]", "Name=Other", "Exec=other");
        Write("user/hidden.desktop", "[Desktop Entry]", "Type=Application", "Name=Hidden", "Hidden=true", "Exec=hidden");
        Write("system/hidden.desktop", "[Desktop Entry]", "Type=Application", "Name=Hidden", "Exec=hidden");
        Write("system/game.desktop", "[Desktop Entry]", "Type=Application", "Name=Old game", "Exec=game");
        Write("system/tool.desktop", "[Desktop Entry]", "Type=Application", "Name=Tool", "Terminal=true", "Exec=tool");
        Write("system/link.desktop", "[Desktop Entry]", "Type=Link", "Name=Link", "URL=https://example.com");
        Write("system/kde/app.desktop", "# comment", "[Desktop Entry]", "Type=Application", "Name = App", "Exec=\"/opt/my app/run\" --title %c %f");

        var catalog = new LinuxPrograms([Path.Combine(_folder, "user"), Path.Combine(_folder, "missing"), Path.Combine(_folder, "system")]);
        Assert.Equal(["App", "Game"], catalog.FindInstalled().Select(p => p.Name));
        Assert.Equal(new ProgramEntry("Game", game), catalog.Describe(game));
        Assert.Null(catalog.Describe(Path.Combine(_folder, "system", "link.desktop")));
        Assert.Equal(ProgramStart.Missing, catalog.Open(Path.Combine(_folder, "nothing.desktop"), Proxy));
        Assert.Equal(ProgramStart.Missing, catalog.Open(Path.Combine(_folder, "nothing"), Proxy));
    }

    [Theory]
    [InlineData("/usr/bin/google-chrome-stable %U", "chrome", true)]
    [InlineData("chromium %U", "chromium", true)]
    [InlineData("/usr/bin/flatpak run --command=brave com.brave.Browser @@u %U @@", "brave", true)]
    [InlineData("/usr/bin/microsoft-edge-stable %U", "msedge", true)]
    [InlineData("firefox-esr %u", "firefox-esr", false)]
    [InlineData("/usr/bin/epiphany %U", "epiphany", false)]
    public void BrowsersAreToldInTheWayTheyUnderstand(string command, string processName, bool followsScript)
    {
        var browser = Write("menu/browser.desktop", "[Desktop Entry]", "Type=Application", "Name=Browser", "Categories=Network;WebBrowser;", "Exec=" + command);
        Write("menu/other.desktop", "[Desktop Entry]", "Type=Application", "Name=Chrome cleaner", "Categories=Utility;", "Exec=chrome-cleaner");
        var catalog = new LinuxPrograms([Path.Combine(_folder, "menu")]);
        Assert.Equal("Browser", Assert.Single(catalog.FindBrowsers()).Name);
        Assert.Equal(2, catalog.FindInstalled().Count);

        var launch = LinuxPrograms.Prepare(browser, Proxy)!;
        Assert.Contains(processName, launch.ProcessNames);
        Assert.Equal(followsScript, launch.FollowsScript);
        Assert.Equal(followsScript, launch.Command[^1] == "--proxy-pac-url=http://127.0.0.1:18881/mnkn.pac");
        Assert.False(LinuxPrograms.Prepare(Path.Combine(_folder, "menu", "other.desktop"), Proxy)!.FollowsScript);
    }

    [LinuxFact]
    public async Task LinuxProgramsAreOpenedWithTheProxy()
    {
        var output = Path.Combine(_folder, "out put.txt");
        // Quoted twice: once for the file format and once for the command line in it.
        var entry = Write("run.desktop", "[Desktop Entry]", "Type=Application", "Name=Run", $"Path={_folder}",
            $"Exec=sh -c \"env > '{output}'; pwd >> '{output}'; echo \\\\\"\\\\$1\\\\\" 100%% >> '{output}'; echo end >> '{output}'\" sh \"a  b\" %U");
        Assert.Equal(ProgramStart.Started, new LinuxPrograms([]).Open(entry, Proxy));
        var lines = await WaitForAsync(output);
        Assert.Contains("https_proxy=http://127.0.0.1:18881", lines);
        Assert.Contains("HTTPS_PROXY=http://127.0.0.1:18881", lines);
        Assert.Contains(_folder, lines);
        Assert.Contains("a  b 100%", lines);
    }
}
