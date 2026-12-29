using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// If the app is killed, Windows would keep pointing at a proxy that no longer exists. A second,
/// waiting copy of the app restores the setting then. After a power cut, the next sign-in does it.
/// </summary>
internal sealed class GuardedSystemProxy : ISystemProxy
{
    public const string RestoreArgument = "--restore-proxy";
    private const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
    private const string RunOnceName = "MnknDPI";

    private readonly WindowsProxy _proxy = Create();
    private Process? _guard;

    private static WindowsProxy Create() => new(Path.Combine(SettingsStore.Folder, "original-proxy.json"));

    public void Apply(Uri script)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunOnceKey))
            key.SetValue(RunOnceName, $"\"{Environment.ProcessPath}\" {RestoreArgument}");
        StartGuard();
        _proxy.Apply(script);
    }

    public void Restore()
    {
        _proxy.Restore();
        using var key = Registry.CurrentUser.OpenSubKey(RunOnceKey, writable: true);
        key?.DeleteValue(RunOnceName, throwOnMissingValue: false);
    }

    /// <param name="processId">The app to wait for, or null to restore at once.</param>
    public static void RestoreAfterExit(int? processId)
    {
        if (processId is { } id)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                process.WaitForExit();
            }
            catch (ArgumentException)
            {
                // It has already exited.
            }
        }
        // A copy that is running takes care of the setting itself.
        if (Mutex.TryOpenExisting(App.InstanceName, out var instance))
        {
            instance.Dispose();
            return;
        }
        try
        {
            Create().Restore();
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            // The next start of the app tries again.
        }
    }

    private void StartGuard()
    {
        if (_guard is { HasExited: false })
            return;
        try
        {
            _guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [RestoreArgument, Environment.ProcessId.ToString()]) { UseShellExecute = false });
        }
        catch (Win32Exception)
        {
            // Blocked by security software. The next start or sign-in still restores the setting.
        }
    }
}
