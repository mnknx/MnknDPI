using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;

namespace MnknDpi.Core.Diagnostics;

public enum ProbeOutcome
{
    Reachable,
    NameNotResolved,
    /// <summary>Someone else answered: typical for a provider's block page.</summary>
    CertificateMismatch,
    ConnectionBlocked,
}

/// <param name="HttpStatus">What the site answered, when it was reached.</param>
/// <param name="IsHeldBack">Software on this computer undid the splitting.</param>
public readonly record struct ProbeResult(ProbeOutcome Outcome, TimeSpan Elapsed, int? HttpStatus = null, bool IsHeldBack = false)
{
    /// <summary>The site was reached; it may still have answered with an error of its own.</summary>
    public bool IsReachable => Outcome == ProbeOutcome.Reachable;
}

/// <summary>Checks whether a site proves its identity over TLS and answers a request.</summary>
public static class SiteProbe
{
    /// <param name="proxy">Null connects the way programs do without MnknDPI.</param>
    public static async Task<ProbeResult> RunAsync(string host, IPEndPoint? proxy, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        var watch = Stopwatch.StartNew();
        var outcome = ProbeOutcome.ConnectionBlocked;
        int? status = null;
        try
        {
            using var client = new TcpClient();
            if (proxy is not null)
            {
                await client.ConnectAsync(proxy, limit.Token);
                if (!await OpenTunnelAsync(client.GetStream(), host, limit.Token))
                    return new(ProbeOutcome.ConnectionBlocked, watch.Elapsed);
            }
            else
            {
                IPAddress[] addresses;
                try
                {
                    addresses = await System.Net.Dns.GetHostAddressesAsync(host, limit.Token);
                }
                catch (SocketException)
                {
                    return new(ProbeOutcome.NameNotResolved, watch.Elapsed);
                }
                await client.ConnectAsync(addresses, 443, limit.Token);
            }
            await using var tls = new SslStream(client.GetStream());
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, limit.Token);
            // Some filters let the handshake pass and cut the connection afterwards.
            status = await RequestStatusAsync(tls, host, limit.Token);
            if (status is not null)
                outcome = ProbeOutcome.Reachable;
        }
        catch (AuthenticationException exception) when (exception.InnerException is null)
        {
            // Validation failures have no inner exception; aborted handshakes wrap an I/O or SSPI error.
            outcome = ProbeOutcome.CertificateMismatch;
        }
        catch (Exception exception) when (exception is AuthenticationException or IOException or SocketException)
        {
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        return new(outcome, watch.Elapsed, status);
    }

    private static async Task<bool> OpenTunnelAsync(Stream stream, string host, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"CONNECT {host}:443 HTTP/1.1\r\nHost: {host}:443\r\n\r\n"), cancellationToken);
        var response = new byte["HTTP/1.1 200 Connection established\r\n\r\n".Length];
        var read = await stream.ReadAtLeastAsync(response, response.Length, throwOnEndOfStream: false, cancellationToken);
        return ParseStatus(response.AsSpan(0, read)) == 200;
    }

    private static async Task<int?> RequestStatusAsync(Stream stream, string host, CancellationToken cancellationToken)
    {
        var request = $"GET / HTTP/1.1\r\nHost: {host}\r\nUser-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64)\r\nAccept: text/html,*/*\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request), cancellationToken);
        var buffer = new byte["HTTP/1.1 200".Length];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        return ParseStatus(buffer.AsSpan(0, read));
    }

    internal static int? ParseStatus(ReadOnlySpan<byte> statusLine) =>
        statusLine.Length >= 12 && statusLine.StartsWith("HTTP/1."u8) && int.TryParse(statusLine.Slice(9, 3), out var status) ? status : null;
}
