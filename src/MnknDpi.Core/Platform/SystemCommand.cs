using System.ComponentModel;
using System.Diagnostics;

namespace MnknDpi.Core.Platform;

/// <summary>Runs a program and returns what it printed, or null if it is missing or failed.</summary>
public delegate string? RunCommand(string program, params string[] arguments);

/// <summary>Talks to the desktop through the small programs every distribution brings along.</summary>
public static class SystemCommand
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static string? Run(string program, params string[] arguments) => Run(null, program, arguments);

    /// <param name="environment">Variables to add for this program only.</param>
    public static string? Run(IReadOnlyDictionary<string, string>? environment, string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
            start.Environment[name] = value;
        try
        {
            using var process = Process.Start(start)!;
            // Both are read at the same time, because a program waits when one of them is full.
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }
            return process.ExitCode == 0 && output.Wait(Timeout) ? output.Result.TrimEnd('\r', '\n') : null;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
