using System.Net;
using System.Net.Sockets;
using MnknDpi.Core.Dns;
using MnknDpi.Core.Engine;

namespace MnknDpi.Core.Proxy;

/// <summary>Looks up the addresses of a site.</summary>
public delegate Task<IPAddress[]> Resolve(string host, CancellationToken cancellationToken);

/// <summary>Everything a connection needs to know. Replaced as a whole when options change.</summary>
internal sealed record ProxyConfiguration(MnknOptions Options, SiteFilter Filter, MethodMemory Memory, Resolve ResolveAsync, string Script);

/// <summary>An HTTP proxy that only programs on this computer can reach.</summary>
public sealed class MnknProxyServer : IDisposable
{
    private readonly Socket _listener;
    private readonly Resolve? _resolve;
    private readonly CancellationTokenSource _stop = new();
    private readonly MnknStatistics _statistics = new();
    private volatile ProxyConfiguration _configuration;

    /// <param name="preferredPort">Another port is used when this one is taken. Zero means any port.</param>
    /// <param name="resolve">Replaces the DNS server of the options.</param>
    public MnknProxyServer(MnknOptions options, int preferredPort = 0, Resolve? resolve = null)
    {
        _resolve = resolve;
        _listener = Listen(preferredPort);
        EndPoint = (IPEndPoint)_listener.LocalEndPoint!;
        _configuration = Configure(options, null);
        _ = AcceptAsync();
    }

    /// <summary>Raised on a pool thread when a request to a host was processed.</summary>
    public event Action<string>? HostProcessed;

    public IPEndPoint EndPoint { get; }
    public StatisticsSnapshot Statistics => _statistics.Snapshot();

    /// <summary>Applies to new connections; open ones are not interrupted.</summary>
    public void Apply(MnknOptions options) => _configuration = Configure(options, _configuration);

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Dispose();
    }

    private ProxyConfiguration Configure(MnknOptions options, ProxyConfiguration? previous)
    {
        var resolve = _resolve
            ?? (previous?.Options.Dns == options.Dns ? previous.ResolveAsync : new NameResolver(options.Dns, onQuery: _statistics.CountDnsQuery).ResolveAsync);
        var memory = previous is not null && previous.Options.Methods.SequenceEqual(options.Methods)
            ? previous.Memory
            : new MethodMemory(options.Methods, TimeProvider.System);
        return new(options, new SiteFilter(options.SiteMode, options.Sites), memory, resolve,
            AutoConfigScript.Build(EndPoint.Port, options.SiteMode, options.Sites));
    }

    private static Socket Listen(int preferredPort)
    {
        try
        {
            return Bind(preferredPort);
        }
        catch (SocketException) when (preferredPort != 0)
        {
            return Bind(0);
        }

        static Socket Bind(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true };
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                socket.Listen();
                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var client = await _listener.AcceptAsync(_stop.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
            catch (SocketException)
            {
                // The program gave up before we got to it.
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task ServeAsync(Socket client)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                await new MnknTunnel(_configuration, _statistics, host => HostProcessed?.Invoke(host)).RunAsync(client, _stop.Token);
            }
            catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException or ObjectDisposedException)
            {
                // Closed connections are part of normal browsing.
            }
        }
    }
}
