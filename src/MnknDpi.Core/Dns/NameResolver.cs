using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using SystemDns = System.Net.Dns;

namespace MnknDpi.Core.Dns;

/// <summary>
/// Looks names up with DNS over HTTPS. Falls back to the resolver of the system, which also knows
/// names that only exist in the local network.
/// </summary>
public sealed class NameResolver(DnsPreset preset, HttpMessageHandler? handler = null, Action? onQuery = null)
{
    private const int MaximumEntries = 4096;
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(30);
    private static readonly MediaTypeHeaderValue MessageType = new("application/dns-message");

    private readonly ConcurrentDictionary<string, (IPAddress[] Addresses, long Expires)> _cache = new();
    // The proxy must not be used here: it is this program, and it needs the answer to connect.
    private readonly HttpClient _http = new(handler ?? new SocketsHttpHandler
    {
        UseProxy = false,
        ConnectTimeout = QueryTimeout,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
    })
    {
        DefaultRequestVersion = HttpVersion.Version20,
        DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        Timeout = QueryTimeout,
    };
    private int _server;
    private long _pausedUntil;

    public DnsPreset Preset => preset;

    /// <exception cref="SocketException">The name could not be resolved.</exception>
    public async Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var literal))
            return [literal];
        if (_cache.TryGetValue(host, out var entry) && Environment.TickCount64 < entry.Expires)
            return entry.Addresses;

        if (host.Contains('.') && Environment.TickCount64 >= Interlocked.Read(ref _pausedUntil))
        {
            for (var attempt = 0; attempt < preset.Servers.Count; attempt++)
            {
                var index = _server;
                try
                {
                    var answer = await QueryAsync(preset.Servers[index], host, cancellationToken);
                    if (answer.Addresses.Count == 0)
                        break;
                    var addresses = answer.Addresses.ToArray();
                    Store(host, addresses, answer.Lifetime);
                    return addresses;
                }
                catch (Exception exception) when (IsQueryFailure(exception, cancellationToken))
                {
                    _server = (index + 1) % preset.Servers.Count;
                    if (attempt == preset.Servers.Count - 1)
                        Interlocked.Exchange(ref _pausedUntil, Environment.TickCount64 + (long)PauseAfterFailure.TotalMilliseconds);
                }
            }
        }
        return await SystemDns.GetHostAddressesAsync(host, cancellationToken);
    }

    private async Task<DnsAnswer> QueryAsync(IPAddress server, string host, CancellationToken cancellationToken)
    {
        onQuery?.Invoke();
        var v4 = QueryAsync(server, host, DnsRecordType.A, cancellationToken);
        var v6 = QueryAsync(server, host, DnsRecordType.Aaaa, cancellationToken);
        await Task.WhenAll(v4, v6);
        // IPv4 first: many home connections announce IPv6 without it working well.
        var (first, second) = (await v4, await v6);
        IPAddress[] addresses = [.. first.Addresses, .. second.Addresses];
        TimeSpan[] lifetimes = [.. new[] { first, second }.Where(a => a.Addresses.Count > 0).Select(a => a.Lifetime)];
        return new(addresses, lifetimes.Length == 0 ? TimeSpan.Zero : lifetimes.Min());
    }

    private async Task<DnsAnswer> QueryAsync(IPAddress server, string host, DnsRecordType type, CancellationToken cancellationToken)
    {
        using var content = new ByteArrayContent(DnsMessage.BuildQuery(host, type));
        content.Headers.ContentType = MessageType;
        using var response = await _http.PostAsync($"https://{server}/dns-query", content, cancellationToken);
        response.EnsureSuccessStatusCode();
        return DnsMessage.ParseAnswer(await response.Content.ReadAsByteArrayAsync(cancellationToken), type);
    }

    private void Store(string host, IPAddress[] addresses, TimeSpan lifetime)
    {
        if (_cache.Count >= MaximumEntries)
            _cache.Clear();
        var milliseconds = (long)Math.Clamp(lifetime.TotalMilliseconds, 30_000, 600_000);
        _cache[host] = (addresses, Environment.TickCount64 + milliseconds);
    }

    private static bool IsQueryFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or FormatException or IOException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
