using System.Net;
using System.Net.Sockets;
using System.Text;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Packets;
using MnknDpi.Core.Platform;

namespace MnknDpi.Core.Proxy;

/// <summary>Serves one connection from a program: connects to the site, sends the first request in pieces, then only copies data.</summary>
internal sealed class MnknTunnel(ProxyConfiguration configuration, MnknStatistics statistics, Action<string> onHost)
{
    private const int MaximumHead = 64 * 1024;
    private const int CopyBuffer = 16 * 1024;
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(3);

    public async Task RunAsync(Socket client, CancellationToken cancellationToken)
    {
        if (await ReadHeadAsync(client, cancellationToken) is not var (data, headLength))
            return;
        var head = data.AsMemory(0, headLength);
        byte[] rest = data[headLength..];

        if (ProxyRequest.Parse(head.Span) is not { } request)
        {
            await AnswerLocallyAsync(client, head, cancellationToken);
            return;
        }

        IPAddress[] addresses;
        Socket upstream;
        try
        {
            addresses = await configuration.ResolveAsync(request.Host, cancellationToken);
            upstream = await Connector.ConnectAsync(addresses, request.Port, cancellationToken);
        }
        catch (SocketException)
        {
            await RespondAsync(client, "502 Bad Gateway", "text/plain", "", cancellationToken);
            return;
        }

        try
        {
            Task<byte[]> firstRequest;
            if (request.Forward is { } forward)
            {
                firstRequest = Task.FromResult<byte[]>([.. forward, .. rest]);
            }
            else
            {
                await client.SendAsync("HTTP/1.1 200 Connection established\r\n\r\n"u8.ToArray(), cancellationToken);
                firstRequest = ReadFirstRequestAsync(client, rest, cancellationToken);
                // Some protocols let the server speak first; there is nothing to split then.
                if (await Task.WhenAny(firstRequest, WaitForDataAsync(upstream, cancellationToken)) != firstRequest)
                {
                    await RelayAsync(client, upstream, firstRequest, cancellationToken);
                    return;
                }
            }

            var payload = await firstRequest;
            if (configuration.Filter.ShouldProcess(request.Host))
                upstream = await SendProcessedAsync(upstream, addresses, request, payload, cancellationToken);
            else
                await upstream.SendAsync(payload, cancellationToken);
            await RelayAsync(client, upstream, null, cancellationToken);
        }
        finally
        {
            upstream.Dispose();
        }
    }

    /// <summary>Sends the first request, trying other methods until the site answers. Returns the connection to go on with.</summary>
    private async Task<Socket> SendProcessedAsync(Socket upstream, IPAddress[] addresses, ProxyRequest request, byte[] payload, CancellationToken cancellationToken)
    {
        var isTls = TlsClientHello.IsClientHello(payload);
        if (!isTls && !HttpRequest.IsRequest(payload))
        {
            await upstream.SendAsync(payload, cancellationToken);
            return upstream;
        }

        statistics.CountConnection();
        onHost(request.Host);
        var plan = configuration.Memory.Plan(request.Host);
        // Only a TLS hello can be sent twice without side effects.
        if (!isTls)
        {
            Send(upstream, payload, plan[0]);
            return upstream;
        }

        for (var i = 0; ; i++)
        {
            var answered = false;
            try
            {
                Send(upstream, payload, plan[i]);
                answered = plan.Count == 1 || await IsAnsweredAsync(upstream, cancellationToken);
            }
            catch (SocketException)
            {
                // Cut while sending.
            }
            if (answered)
            {
                if (plan.Count > 1)
                    configuration.Memory.Succeeded(request.Host, plan[i], afterFailure: i > 0);
                return upstream;
            }
            if (i == plan.Count - 1)
            {
                configuration.Memory.AllFailed(request.Host);
                return upstream;
            }

            statistics.CountRetry();
            upstream.Dispose();
            upstream = await Connector.ConnectAsync(addresses, request.Port, cancellationToken);
        }
    }

    private void Send(Socket socket, byte[] payload, SplitMethod method)
    {
        var pieces = RequestSplitter.Split(payload, method);
        var normalTtl = socket.Ttl;
        for (var i = 0; i < pieces.Count; i++)
        {
            var isLast = i == pieces.Count - 1;
            // A piece that expires at the first router is sent again by the system after the last one has arrived.
            if (method.ReverseOrder && pieces.Count > 1)
                socket.Ttl = isLast ? normalTtl : (short)1;
            socket.Send(pieces[i].Span);
            if (i == 0 && !isLast && SocketInfo.BytesOut(socket) == 0)
                statistics.ReportHeldBack();
        }
    }

    private static async Task<bool> IsAnsweredAsync(Socket upstream, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(AnswerTimeout);
        try
        {
            await upstream.ReceiveAsync(Memory<byte>.Empty, limit.Token);
            // Without data this is the end of the connection.
            return upstream.Available > 0;
        }
        catch (Exception exception) when (exception is SocketException || !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Completes when data arrives or the connection ends. Never fails.</summary>
    private static async Task WaitForDataAsync(Socket socket, CancellationToken cancellationToken)
    {
        try
        {
            await socket.ReceiveAsync(Memory<byte>.Empty, cancellationToken);
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }

    private static async Task<(byte[] Data, int HeadLength)?> ReadHeadAsync(Socket client, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        var length = 0;
        while (true)
        {
            var read = await client.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
            if (read == 0)
                return null;
            var searchFrom = Math.Max(0, length - 3);
            length += read;
            var end = buffer.AsSpan(searchFrom..length).IndexOf("\r\n\r\n"u8);
            if (end >= 0)
                return (buffer[..length], searchFrom + end + 4);
            if (length == buffer.Length)
            {
                if (length >= MaximumHead)
                    return null;
                Array.Resize(ref buffer, length * 2);
            }
        }
    }

    /// <summary>Reads what the program sends first. A TLS hello often arrives in several parts and is collected.</summary>
    private static async Task<byte[]> ReadFirstRequestAsync(Socket client, byte[] start, CancellationToken cancellationToken)
    {
        var buffer = new byte[Math.Max(start.Length, 5 + 16 * 1024)];
        start.CopyTo(buffer, 0);
        var length = start.Length;
        while (length == 0 || (buffer[0] == 0x16 && length < buffer.Length && !(TlsClientHello.RecordSize(buffer.AsSpan(0, length)) <= length)))
        {
            var read = await client.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
            if (read == 0)
                break;
            length += read;
        }
        return buffer[..length];
    }

    /// <param name="pending">Data from the program that is still being read.</param>
    private static async Task RelayAsync(Socket client, Socket upstream, Task<byte[]>? pending, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await using var clientStream = new NetworkStream(client);
        await using var upstreamStream = new NetworkStream(upstream);
        Task[] directions = [UploadAsync(), CopyAsync(upstreamStream, clientStream)];
        // One side closing normally leaves the other direction open; an error ends both.
        await Task.WhenAll(directions);

        async Task UploadAsync()
        {
            if (pending is not null)
            {
                try
                {
                    await upstreamStream.WriteAsync(await pending.WaitAsync(stop.Token), stop.Token);
                }
                catch
                {
                    await stop.CancelAsync();
                    throw;
                }
            }
            await CopyAsync(clientStream, upstreamStream);
        }

        async Task CopyAsync(NetworkStream from, NetworkStream to)
        {
            try
            {
                await from.CopyToAsync(to, CopyBuffer, stop.Token);
                to.Socket.Shutdown(SocketShutdown.Send);
            }
            catch
            {
                await stop.CancelAsync();
                throw;
            }
        }
    }

    private async Task AnswerLocallyAsync(Socket client, ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
    {
        if (ProxyRequest.ParseLocalPath(head.Span) == AutoConfigScript.Path)
            await RespondAsync(client, "200 OK", AutoConfigScript.ContentType, configuration.Script, cancellationToken);
        else
            await RespondAsync(client, "400 Bad Request", "text/plain", "", cancellationToken);
    }

    private static async Task RespondAsync(Socket client, string status, string type, string body, CancellationToken cancellationToken)
    {
        var response = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n{body}";
        await client.SendAsync(Encoding.UTF8.GetBytes(response), cancellationToken);
        client.Shutdown(SocketShutdown.Send);
    }
}
