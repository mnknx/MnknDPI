using System.Net.Sockets;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// Makes sure only one copy runs per user. A second copy connects to the socket of the first one,
/// which then shows its window.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Socket _listener;
    private readonly string _path;

    private SingleInstance(Socket listener, string path)
    {
        _listener = listener;
        _path = path;
        _ = AcceptAsync();
    }

    /// <summary>Raised on a pool thread when another copy was started.</summary>
    public event Action? ShowRequested;

    /// <summary>Returns null if another copy is running; it has been asked to show itself.</summary>
    public static SingleInstance? Claim()
    {
        var path = SocketPath();
        using (var client = NewSocket())
        {
            try
            {
                client.Connect(new UnixDomainSocketEndPoint(path));
                return null;
            }
            catch (SocketException)
            {
                // Nobody is listening. The file may be left from a crash.
                File.Delete(path);
            }
        }

        var listener = NewSocket();
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen();
        return new(listener, path);
    }

    public void Dispose()
    {
        _listener.Dispose();
        File.Delete(_path);
    }

    private static Socket NewSocket() => new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

    private static string SocketPath()
    {
        // Only the current user can write to either folder.
        var folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            folder = Directory.CreateDirectory(SettingsStore.Folder).FullName;
        return Path.Combine(folder, "mnkndpi.sock");
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                using var other = await _listener.AcceptAsync();
                ShowRequested?.Invoke();
            }
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
            // The app is closing.
        }
    }
}
