using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using MnknDpi.Core.Proxy;

namespace MnknDpi.Core.Platform;

/// <summary>The programs in the application menu, as described by the Desktop Entry specification.</summary>
/// <param name="folders">Where to look instead; the first folder wins.</param>
public sealed class LinuxPrograms(IReadOnlyList<string>? folders = null) : IProgramCatalog
{
    private const string Extension = ".desktop";

    /// <summary>These run other programs, so finding one of them says nothing.</summary>
    private static readonly HashSet<string> Launchers = ["env", "sh", "bash", "flatpak", "snap", "python", "python3", "java", "wine", "electron"];

    /// <param name="Mark">Found in the name of the program, or in the Flatpak ID.</param>
    /// <param name="FollowsScript">Whether it takes the script as an option, as everything built on Chromium does.</param>
    private sealed record Browser(string Mark, bool FollowsScript, params string[] ProcessNames);

    private static readonly Browser[] Browsers =
    [
        new("chromium", true, "chromium", "chromium-browser", "chrome"),
        new("chrome", true, "chrome"),
        new("brave", true, "brave", "brave-browser"),
        new("edge", true, "msedge"),
        new("vivaldi", true, "vivaldi-bin", "vivaldi"),
        new("opera", true, "opera"),
        new("firefox", false, "firefox", "firefox-bin", "firefox-esr"),
    ];

    private readonly IReadOnlyList<string> _folders = folders ?? DefaultFolders();

    public IReadOnlyList<ProgramEntry> FindInstalled() => Find(_ => true);

    public IReadOnlyList<ProgramEntry> FindBrowsers() => Find(IsBrowser);

    private List<ProgramEntry> Find(Predicate<Dictionary<string, string>> isWanted)
    {
        var seen = new HashSet<string>();
        List<ProgramEntry> found = [];
        foreach (var folder in _folders.Where(Directory.Exists))
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true };
            foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension, options))
            {
                // A file in an earlier folder replaces this one, also to hide it.
                if (!seen.Add(Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '-')) || Read(file) is not { } entry || !isWanted(entry))
                    continue;
                if (IsYes(entry, "Hidden") || IsYes(entry, "NoDisplay") || IsYes(entry, "Terminal") || ReadCommand(entry) is not [var program, ..])
                    continue;
                if (Path.GetFileName(program) != Path.GetFileName(Environment.ProcessPath))
                    found.Add(new(Name(entry, file), file));
            }
        }
        return found.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public ProgramEntry? Describe(string path)
    {
        if (path.EndsWith(Extension, StringComparison.Ordinal))
            return Read(path) is { } entry && ReadCommand(entry).Count > 0 ? new(Name(entry, path), path) : null;
        return IsExecutable(path) ? new(Path.GetFileNameWithoutExtension(path), path) : null;
    }

    public ProgramStart Open(string path, IPEndPoint proxy)
    {
        if (Prepare(path, proxy) is not { } launch)
            return ProgramStart.Missing;
        var start = new ProcessStartInfo(launch.Command[0], launch.Command.Skip(1))
        {
            WorkingDirectory = Directory.Exists(launch.Folder) ? launch.Folder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };
        return ProxiedProcess.Start(start, launch.ProcessNames, launch.FollowsScript ? null : proxy);
    }

    internal sealed record Launch(IReadOnlyList<string> Command, string? Folder, IReadOnlyList<string> ProcessNames, bool FollowsScript);

    internal static Launch? Prepare(string path, IPEndPoint proxy)
    {
        if (!path.EndsWith(Extension, StringComparison.Ordinal))
            return File.Exists(path) ? new([path], null, [Path.GetFileName(path)], false) : null;
        if (Read(path) is not { } entry || ReadCommand(entry) is not [var program, ..] command)
            return null;

        var folder = entry.GetValueOrDefault("Path");
        var name = Path.GetFileName(program);
        if (IsBrowser(entry) && Browsers.FirstOrDefault(b => command.Any(part => Path.GetFileName(part).Contains(b.Mark, StringComparison.OrdinalIgnoreCase))) is { } browser)
        {
            // With the script, the browser connects directly once the proxy has stopped.
            if (browser.FollowsScript)
                command.Add($"--proxy-pac-url=http://{proxy}{AutoConfigScript.Path}");
            return new(command, folder, browser.ProcessNames, browser.FollowsScript);
        }
        return new(command, folder, Launchers.Contains(name) ? [] : [name], false);
    }

    private static List<string> DefaultFolders()
    {
        static string? Variable(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var user = Variable("XDG_DATA_HOME") ?? Path.Combine(home, ".local/share");
        var system = (Variable("XDG_DATA_DIRS") ?? "/usr/local/share:/usr/share").Split(':', StringSplitOptions.RemoveEmptyEntries);
        // Not every login sets the variable so that it includes Flatpak and Snap.
        return
        [
            .. system.Prepend(user).Append(Path.Combine(user, "flatpak/exports/share")).Append("/var/lib/flatpak/exports/share").Append("/var/lib/snapd/desktop")
                .Select(folder => Path.Combine(folder, "applications")).Distinct(),
        ];
    }

    private static bool IsExecutable(string path) =>
        File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.OtherExecute)) != 0);

    private static bool IsBrowser(Dictionary<string, string> entry) =>
        entry.GetValueOrDefault("Categories")?.Split(';').Contains("WebBrowser") == true;

    private static bool IsYes(Dictionary<string, string> entry, string key) => entry.GetValueOrDefault(key) == "true";

    private static string Name(Dictionary<string, string> entry, string file)
    {
        var culture = CultureInfo.CurrentUICulture;
        return entry.GetValueOrDefault($"Name[{culture.Name.Replace('-', '_')}]")
            ?? entry.GetValueOrDefault($"Name[{culture.TwoLetterISOLanguageName}]")
            ?? entry.GetValueOrDefault("Name")
            ?? Path.GetFileNameWithoutExtension(file);
    }

    /// <summary>The main group of the file, or null if it does not describe a program.</summary>
    private static Dictionary<string, string>? Read(string file)
    {
        var entry = new Dictionary<string, string>();
        try
        {
            var isMain = false;
            foreach (var line in File.ReadLines(file).Select(l => l.Trim()))
            {
                if (line.StartsWith('['))
                    isMain = line == "[Desktop Entry]";
                else if (isMain && !line.StartsWith('#') && line.IndexOf('=') is > 0 and var middle)
                    entry.TryAdd(line[..middle].TrimEnd(), Unescape(line[(middle + 1)..].TrimStart()));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        return entry.GetValueOrDefault("Type") == "Application" ? entry : null;
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\'))
            return value;
        var text = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length)
            {
                text.Append(value[i]);
                continue;
            }
            text.Append(value[++i] switch { 's' => " ", 'n' => "\n", 't' => "\t", 'r' => "\r", '\\' => "\\", var other => "\\" + other });
        }
        return text.ToString();
    }

    /// <summary>Takes the Exec line apart, without the placeholders for files and icons.</summary>
    private static List<string> ReadCommand(Dictionary<string, string> entry)
    {
        List<string> command = [];
        var line = entry.GetValueOrDefault("Exec") ?? "";
        var part = new StringBuilder();
        bool isQuoted = false, hasPart = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                isQuoted = !isQuoted;
                hasPart = true;
            }
            else if (c == '\\' && isQuoted && i + 1 < line.Length)
            {
                part.Append(line[++i]);
            }
            else if (c == '%' && i + 1 < line.Length)
            {
                if (line[++i] is '%' or 'c')
                {
                    part.Append(line[i] == '%' ? "%" : entry.GetValueOrDefault("Name"));
                    hasPart = true;
                }
            }
            else if (c == ' ' && !isQuoted)
            {
                EndPart();
            }
            else
            {
                part.Append(c);
                hasPart = true;
            }
        }
        EndPart();
        return command;

        void EndPart()
        {
            if (hasPart)
                command.Add(part.ToString());
            part.Clear();
            hasPart = false;
        }
    }
}
