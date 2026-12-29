#if DEBUG
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// With --demo the app runs without touching the proxy setting of the system or the internet:
/// example sites are "visited" through the real engine, and answered from here.
/// </summary>
internal sealed class DemoSite : ISystemProxy
{
    private static readonly string[] Hosts = ["example.com", "news.example.org", "cdn.example.net", "video.example.com", "example.org"];
    private readonly TcpListener _site = new(IPAddress.Loopback, 0);
    private MnknEngine? _engine;
    private CancellationTokenSource? _visits;

    /// <summary>Set XDG_CURRENT_DESKTOP to "none" to see the guide for desktops without a proxy setting.</summary>
    public bool ReachesBrowsers => Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") != "none";

    public static MnknEngine CreateEngine()
    {
        var demo = new DemoSite();
        demo._site.Start();
        _ = demo.AnswerAsync();
        return demo._engine = new MnknEngine(demo, 0, (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]));
    }

    public void Apply(Uri script)
    {
        Restore();
        _visits = new CancellationTokenSource();
        _ = VisitAsync(new IPEndPoint(IPAddress.Loopback, script.Port), _visits.Token);
    }

    public void Restore() => _visits?.Cancel();

    private async Task AnswerAsync()
    {
        while (true)
        {
            using var socket = await _site.AcceptSocketAsync();
            await socket.ReceiveAsync(new byte[4096]);
            await socket.SendAsync("HTTP/1.1 204 No Content\r\n\r\n"u8.ToArray());
        }
    }

    private async Task VisitAsync(IPEndPoint proxy, CancellationToken cancellationToken)
    {
        for (var i = 0; !cancellationToken.IsCancellationRequested; i++)
        {
            await Task.Delay(i < 12 ? 60 : 1500, CancellationToken.None);
            using var client = new TcpClient();
            try
            {
                await client.ConnectAsync(proxy, cancellationToken);
                var url = $"http://{Hosts[i * 3 % Hosts.Length]}:{((IPEndPoint)_site.LocalEndpoint).Port}/";
                await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"GET {url} HTTP/1.1\r\n\r\n"), cancellationToken);
                await client.GetStream().CopyToAsync(Stream.Null, cancellationToken);
            }
            catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException)
            {
                // Turned off in the middle of a visit.
            }
        }
    }
}
#endif
