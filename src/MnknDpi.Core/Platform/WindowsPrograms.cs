using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace MnknDpi.Core.Platform;

/// <summary>The programs in the start menu and on the desktop.</summary>
/// <param name="folders">Where to look for shortcuts instead, and whether to look in subfolders.</param>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WindowsPrograms(IReadOnlyList<(string Path, bool Recursive)>? folders = null) : IProgramCatalog
{
    private sealed record Target(string File, string Arguments, string Folder);

    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\";

    private readonly IReadOnlyList<(string Path, bool Recursive)> _folders = folders ??
    [
        (Environment.GetFolderPath(Environment.SpecialFolder.Programs), true),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), true),
        // People keep whole projects on the desktop, so only what is directly on it.
        (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), false),
    ];

    public IReadOnlyList<ProgramEntry> FindInstalled() => OnShellThread(() =>
    {
        var found = new Dictionary<string, ProgramEntry>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var (folder, recursive) in _folders.Where(f => Directory.Exists(f.Path)))
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = recursive };
            foreach (var shortcut in Directory.EnumerateFiles(folder, "*.lnk", options))
            {
                var name = Path.GetFileNameWithoutExtension(shortcut);
                if (!found.ContainsKey(name) && ReadShortcut(shortcut) is { } target && IsOfInterest(name, target))
                    found[name] = new(name, shortcut);
            }
        }
        return found.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    });

    public ProgramEntry? Describe(string path) =>
        OnShellThread(() => Resolve(path)) is null ? null : new(Path.GetFileNameWithoutExtension(path), path);

    public ProgramStart Open(string path, IPEndPoint proxy)
    {
        if (OnShellThread(() => Resolve(path)) is not { } target)
            return ProgramStart.Missing;
        var start = new ProcessStartInfo(target.File)
        {
            Arguments = target.Arguments,
            WorkingDirectory = Directory.Exists(target.Folder) ? target.Folder : Path.GetDirectoryName(target.File)!,
        };
        return ProxiedProcess.Start(start, [ProcessName(target.File, target.Arguments)], proxy);
    }

    /// <summary>Discord and others are started by an updater, which is told the name of the program.</summary>
    internal static string ProcessName(string file, string arguments)
    {
        var started = StartedByUpdater().Match(arguments);
        return Path.GetFileNameWithoutExtension(started.Success ? started.Groups[1].Value : file);
    }

    private static bool IsOfInterest(string name, Target target) =>
        !target.File.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase)
        && !target.File.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
        && !Uninstaller().IsMatch(name) && !Uninstaller().IsMatch(Path.GetFileName(target.File));

    private static Target? Resolve(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".exe" when File.Exists(path) => new(path, "", ""),
        ".lnk" when File.Exists(path) => ReadShortcut(path),
        _ => null,
    };

    /// <summary>Null if the shortcut leads to something else than a program that exists.</summary>
    private static Target? ReadShortcut(string path)
    {
        const int capacity = 32 * 1024;
        var link = (IShellLink)new ShellLink();
        try
        {
            ((IPersistFile)link).Load(path, 0);
            var buffer = new char[capacity];
            fixed (char* text = buffer)
            {
                link.GetPath(text, capacity, 0, 0);
                var file = Environment.ExpandEnvironmentVariables(new string(text));
                if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                    return null;
                link.GetArguments(text, capacity);
                var arguments = new string(text);
                link.GetWorkingDirectory(text, capacity);
                return new(file, arguments, Environment.ExpandEnvironmentVariables(new string(text)));
            }
        }
        catch (Exception exception) when (exception is COMException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null; // damaged
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    /// <summary>The shell only works on threads of this kind.</summary>
    private static T OnShellThread<T>(Func<T> read)
    {
        T result = default!;
        var thread = new Thread(() => result = read()) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    [GeneratedRegex(@"--processStart(?:AndWait)?[ =]+""?([^""\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex StartedByUpdater();

    [GeneratedRegex(@"^unins|uninstall|kaldır|deinstall|удалить|удаление", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Uninstaller();

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    // Only the beginning of the interface; the order matters.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath(char* file, int capacity, nint data, int flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription(char* text, int capacity);
        void SetDescription(char* text);
        void GetWorkingDirectory(char* folder, int capacity);
        void SetWorkingDirectory(char* folder);
        void GetArguments(char* arguments, int capacity);
    }
}
