using Microsoft.Win32;

namespace MnknDpi.App.Infrastructure;

/// <summary>Starts the app when the current user signs in.</summary>
public static class StartupEntry
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "MnknDPI";

    public static bool Exists()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(Name) is not null;
    }

    public static bool TrySet(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (enabled)
                key.SetValue(Name, $"\"{Environment.ProcessPath}\" --background --connect");
            else
                key.DeleteValue(Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.IO.IOException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
