using System.ComponentModel;
using System.Diagnostics;
using System.Net;

namespace MnknDpi.Core.Platform;

/// <param name="Path">
/// The shortcut where there is one, because it keeps pointing to the program when an update moves it.
/// </param>
public sealed record ProgramEntry(string Name, string Path);

public enum ProgramStart
{
    Started,
    /// <summary>Most programs only bring their open window to the front then, which does not use the proxy.</summary>
    AlreadyRunning,
    Missing,
    NeedsAdministrator,
    Failed,
}

/// <summary>Finds the programs on this computer, and opens them so that they use the proxy.</summary>
public interface IProgramCatalog
{
    /// <summary>The programs in the application menu, sorted by name.</summary>
    IReadOnlyList<ProgramEntry> FindInstalled();

    /// <summary>The browsers among them. Only needed where browsers do not follow the setting of the system.</summary>
    IReadOnlyList<ProgramEntry> FindBrowsers() => [];

    /// <summary>Null if the file is not a program or a shortcut to one.</summary>
    ProgramEntry? Describe(string path);

    ProgramStart Open(string path, IPEndPoint proxy);
}

/// <summary>
/// Many programs ignore the proxy setting of the system but follow these variables, for example
/// everything built on libcurl. They are only set for the program itself and what it starts, since
/// a setting for the whole system would cut off other programs as soon as the proxy stops.
/// </summary>
internal static class ProxiedProcess
{
    private const string LocalAddresses = "localhost,127.0.0.1,::1";
    private const int FileNotFound = 2, PathNotFound = 3, ElevationRequired = 740;

    /// <param name="processNames">What to look for to see whether the program is running, if that is known.</param>
    /// <param name="proxy">Null if the program is told in another way.</param>
    public static ProgramStart Start(ProcessStartInfo start, IEnumerable<string> processNames, IPEndPoint? proxy)
    {
        start.UseShellExecute = false;
        if (proxy is not null)
            SetProxy(start.Environment, proxy);
        var wasRunning = processNames.Any(IsRunning);
        try
        {
            using var process = Process.Start(start);
        }
        catch (Win32Exception exception)
        {
            return exception.NativeErrorCode switch
            {
                FileNotFound or PathNotFound => ProgramStart.Missing,
                ElevationRequired when OperatingSystem.IsWindows() => ProgramStart.NeedsAdministrator,
                _ => ProgramStart.Failed,
            };
        }
        return wasRunning ? ProgramStart.AlreadyRunning : ProgramStart.Started;
    }

    internal static void SetProxy(IDictionary<string, string?> environment, IPEndPoint proxy)
    {
        // Linux programs differ in which spelling they read. On Windows both are the same variable.
        foreach (var name in new[] { "https_proxy", "HTTPS_PROXY", "http_proxy", "HTTP_PROXY" })
            environment[name] = $"http://{proxy}";
        foreach (var name in new[] { "no_proxy", "NO_PROXY" })
            environment[name] = LocalAddresses;
    }

    private static bool IsRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        foreach (var process in processes)
            process.Dispose();
        return processes.Length > 0;
    }
}
