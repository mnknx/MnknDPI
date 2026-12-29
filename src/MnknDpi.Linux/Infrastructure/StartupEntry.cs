namespace MnknDpi.App.Infrastructure;

/// <summary>Starts the app when the current user signs in, as described by the XDG autostart specification.</summary>
public static class StartupEntry
{
    private static readonly string Folder = Path.Combine(SettingsStore.ApplicationData, "autostart");
    private static readonly string FileName = Path.Combine(Folder, "mnkndpi.desktop");

    public static bool Exists() => File.Exists(FileName);

    public static bool TrySet(bool enabled)
    {
        try
        {
            if (enabled)
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FileName, $"""
                    [Desktop Entry]
                    Type=Application
                    Name=MnknDPI
                    Icon=mnkndpi
                    Exec={Quote(Environment.ProcessPath!)} --background --connect
                    X-GNOME-Autostart-enabled=true

                    """);
            }
            else
            {
                File.Delete(FileName);
            }
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>Quotes a path for an Exec line, where backslashes are read twice and % starts a placeholder.</summary>
    internal static string Quote(string path)
    {
        var quoted = string.Concat(path.Select(c => c switch
        {
            '"' or '`' or '$' => @"\\" + c,
            '\\' => @"\\\\",
            '%' => "%%",
            _ => c.ToString(),
        }));
        return $"\"{quoted}\"";
    }
}
