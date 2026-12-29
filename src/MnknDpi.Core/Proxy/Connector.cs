using System.Net;
using System.Net.Sockets;

namespace MnknDpi.Core.Proxy;

/// <summary>Opens a connection to the first address that answers.</summary>
internal static class Connector
{
    private static readonly TimeSpan HeadStart = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <exception cref="SocketException">No address could be reached.</exception>
    public static async Task<Socket> ConnectAsync(IReadOnlyList<IPAddress> addresses, int port, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        List<Task<Socket>> running = [];
        Socket? winner = null;
        try
        {
            var next = 0;
            while (winner is null && (next < addresses.Count || running.Count > 0))
            {
                if (next < addresses.Count)
                    running.Add(ConnectAsync(addresses[next++], port, limit.Token));
                // The next address gets its turn when this one fails or takes long.
                var finished = await Task.WhenAny([.. running, .. next < addresses.Count ? [Pause(limit.Token)] : Array.Empty<Task>()]);
                if (finished is Task<Socket> attempt)
                {
                    running.Remove(attempt);
                    if (attempt.IsCompletedSuccessfully)
                        winner = attempt.Result;
                }
            }
        }
        finally
        {
            foreach (var late in running)
                _ = late.ContinueWith(t => t.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
            await limit.CancelAsync();
        }
        cancellationToken.ThrowIfCancellationRequested();
        return winner ?? throw new SocketException((int)SocketError.HostUnreachable);
    }

    private static async Task Pause(CancellationToken cancellationToken) =>
        await Task.Delay(HeadStart, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    private static async Task<Socket> ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            // Without this, the system would join the pieces of the first request again.
            socket.NoDelay = true;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
