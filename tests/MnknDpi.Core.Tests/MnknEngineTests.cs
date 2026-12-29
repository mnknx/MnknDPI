using System.ComponentModel;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Proxy;
using MnknDpi.Core.Platform;

namespace MnknDpi.Core.Tests;

public class MnknEngineTests
{
    private sealed class FakeSystemProxy : ISystemProxy
    {
        public Uri? Script;
        public bool Fails;
        public void Apply(Uri script) => Script = Fails ? throw new Win32Exception(5) : script;
        public void Restore() => Script = null;
    }

    private static readonly Resolve Loopback = (host, _) =>
        host.EndsWith(".invalid", StringComparison.Ordinal) ? throw new SocketException((int)SocketError.HostNotFound) : Task.FromResult<IPAddress[]>([IPAddress.Loopback]);

    private readonly FakeSystemProxy _windows = new();

    private MnknEngine Start(ProfileId profile, SiteMode mode = SiteMode.All, params string[] sites)
    {
        var engine = new MnknEngine(_windows, 0, Loopback);
        engine.Start(new MnknOptions { Methods = MnknProfiles.Methods(profile), SiteMode = mode, Sites = sites });
        return engine;
    }

    private static async Task<string> SendAsync(MnknEngine engine, params byte[][] parts)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(engine.EndPoint!);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var stream = client.GetStream();
        foreach (var part in parts)
        {
            await stream.WriteAsync(part, limit.Token);
            await Task.Delay(30, limit.Token);
        }
        var received = new MemoryStream();
        try
        {
            await stream.CopyToAsync(received, limit.Token);
        }
        catch (IOException)
        {
            // Reset by the proxy because the site did so.
        }
        return Encoding.Latin1.GetString(received.ToArray());
    }

    private static byte[] Connect(string host, int port) => Encoding.ASCII.GetBytes($"CONNECT {host}:{port} HTTP/1.1\r\nHost: {host}\r\n\r\n");

    [Theory]
    [InlineData(ProfileId.Light, 1)]
    [InlineData(ProfileId.Balanced, 1)]
    [InlineData(ProfileId.Records, 2)]
    [InlineData(ProfileId.Strong, 2)]
    public async Task HelloArrivesComplete(ProfileId profile, int records)
    {
        using var site = new TestSite(_ => Reaction.Answer);
        using var engine = Start(profile);
        List<string> hosts = [];
        engine.HostProcessed += hosts.Add;
        var hello = TestSite.Hello("example.com");
        // Programs send large hellos in several parts.
        var answer = await SendAsync(engine, Connect("example.com", site.Port), hello[..100], hello[100..]);

        Assert.EndsWith("\r\n\r\n" + TestSite.Reply, answer);
        var received = Assert.Single(site.Requests);
        Assert.Equal(records, TestSite.CountRecords(received));
        Assert.Equal(TestSite.JoinRecords(hello), TestSite.JoinRecords(received));
        Assert.Equal(["example.com"], hosts);
        Assert.Equal(new StatisticsSnapshot(1, 0, 0, false), engine.Statistics);
    }

    [Theory]
    [InlineData(Reaction.Reset)]
    [InlineData(Reaction.Close)]
    [InlineData(Reaction.Silence)]
    public async Task AutoFindsTheMethodAndRemembersIt(object block)
    {
        // Like a filter that joins TCP segments but not TLS records.
        using var site = new TestSite(request => TestSite.CountRecords(request) > 1 ? Reaction.Answer : (Reaction)block);
        using var engine = Start(ProfileId.Auto);
        var hello = TestSite.Hello("example.com");
        Assert.EndsWith(TestSite.Reply, await SendAsync(engine, Connect("example.com", site.Port), hello));
        Assert.Equal(3, site.Requests.Count);
        Assert.Equal(2, engine.Statistics.Retries);

        // The same site, and another one, go straight to the method that worked.
        Assert.EndsWith(TestSite.Reply, await SendAsync(engine, Connect("example.com", site.Port), hello));
        Assert.EndsWith(TestSite.Reply, await SendAsync(engine, Connect("example.org", site.Port), hello));
        Assert.Equal(5, site.Requests.Count);
        Assert.Equal(2, engine.Statistics.Retries);
    }

    [Fact]
    public async Task AutoGivesUpForAWhileWhenNothingWorks()
    {
        using var site = new TestSite(_ => Reaction.Reset);
        using var engine = Start(ProfileId.Auto);
        var hello = TestSite.Hello("example.com");
        Assert.DoesNotContain(TestSite.Reply, await SendAsync(engine, Connect("example.com", site.Port), hello));
        Assert.Equal(4, site.Requests.Count);
        await SendAsync(engine, Connect("example.com", site.Port), hello);
        Assert.Equal(5, site.Requests.Count);
    }

    [Fact]
    public async Task SitesOutsideTheListAreForwardedUntouched()
    {
        using var site = new TestSite(_ => Reaction.Answer);
        using var engine = Start(ProfileId.Records, SiteMode.OnlyListed, "discord.com");
        var hello = TestSite.Hello("example.com");
        Assert.EndsWith(TestSite.Reply, await SendAsync(engine, Connect("example.com", site.Port), hello));
        Assert.Equal(hello, Assert.Single(site.Requests));
        Assert.Equal(0, engine.Statistics.Connections);
    }

    [Fact]
    public async Task PlainHttpIsForwarded()
    {
        using var site = new TestSite(_ => Reaction.Answer);
        using var engine = Start(ProfileId.Balanced);
        var request = Encoding.ASCII.GetBytes($"GET http://example.com:{site.Port}/a?b=http://c HTTP/1.1\r\nHost: example.com:{site.Port}\r\nProxy-Connection: keep-alive\r\nCookie: a=1\r\n\r\n");
        Assert.Equal(TestSite.Reply, await SendAsync(engine, request));
        Assert.Equal($"GET /a?b=http://c HTTP/1.1\r\nhoSt: example.com:{site.Port}\r\nCookie: a=1\r\nConnection: close\r\n\r\n",
            Encoding.ASCII.GetString(Assert.Single(site.Requests)));
    }

    [Fact]
    public async Task ServerMaySpeakFirst()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var serving = Task.Run(async () =>
        {
            using var socket = await listener.AcceptSocketAsync();
            await socket.SendAsync("220 ready\r\n"u8.ToArray());
            var buffer = new byte[100];
            var length = await socket.ReceiveAsync(buffer);
            await socket.SendAsync(buffer.AsMemory(0, length));
        });
        using var engine = Start(ProfileId.Auto);
        var answer = await SendAsync(engine, Connect("mail.example.com", ((IPEndPoint)listener.LocalEndpoint).Port), [], "echo"u8.ToArray());
        await serving;
        Assert.EndsWith("220 ready\r\necho", answer);
    }

    [Theory]
    [InlineData(ProfileId.Balanced)]
    [InlineData(ProfileId.Strong)]
    public async Task RealTlsWorksThroughTheProxyInBothDirections(ProfileId profile)
    {
        using var key = RSA.Create(2048);
        using var temporary = new CertificateRequest("CN=example.com", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
        using var certificate = X509CertificateLoader.LoadPkcs12(temporary.Export(X509ContentType.Pfx), null);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var data = RandomNumberGenerator.GetBytes(3_000_000);
        var serving = Task.Run(async () =>
        {
            using var socket = await listener.AcceptTcpClientAsync();
            await using var tls = new SslStream(socket.GetStream());
            await tls.AuthenticateAsServerAsync(certificate);
            var buffer = new byte[data.Length];
            await tls.ReadExactlyAsync(buffer);
            await tls.WriteAsync(buffer);
        });

        using var engine = Start(profile);
        using var client = new TcpClient();
        await client.ConnectAsync(engine.EndPoint!);
        await client.GetStream().WriteAsync(Connect("example.com", ((IPEndPoint)listener.LocalEndpoint).Port));
        await client.GetStream().ReadExactlyAsync(new byte["HTTP/1.1 200 Connection established\r\n\r\n".Length]);
        await using var secure = new SslStream(client.GetStream(), false, (_, _, _, _) => true);
        await secure.AuthenticateAsClientAsync("example.com");
        var sending = secure.WriteAsync(data);
        var received = new byte[data.Length];
        await secure.ReadExactlyAsync(received).AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        await sending;
        await serving;
        Assert.Equal(data, received);
    }

    [Fact]
    public async Task ProblemsAreReportedToTheProgram()
    {
        using var engine = Start(ProfileId.Light);
        Assert.StartsWith("HTTP/1.1 502", await SendAsync(engine, Connect("missing.invalid", 443)));
        Assert.StartsWith("HTTP/1.1 400", await SendAsync(engine, "GET / HTTP/1.1\r\nHost: 127.0.0.1\r\n\r\n"u8.ToArray()));
        Assert.StartsWith("HTTP/1.1 400", await SendAsync(engine, "nonsense\r\n\r\n"u8.ToArray()));
    }

    [Fact]
    public async Task WindowsIsPointedAtTheScriptWhileRunning()
    {
        using var engine = Start(ProfileId.Light, SiteMode.OnlyListed, "discord.com");
        var first = _windows.Script;
        Assert.Contains("\"discord.com\"", await new HttpClient(new HttpClientHandler { UseProxy = false }).GetStringAsync(first));

        engine.Start(new MnknOptions());
        Assert.NotEqual(first, _windows.Script);
        Assert.DoesNotContain("discord.com", await new HttpClient(new HttpClientHandler { UseProxy = false }).GetStringAsync(_windows.Script));

        var port = engine.EndPoint!;
        engine.Stop();
        engine.Stop();
        Assert.Null(_windows.Script);
        await Assert.ThrowsAsync<SocketException>(() => new TcpClient().ConnectAsync(port));
    }

    [Fact]
    public void FailureLeavesNothingRunning()
    {
        _windows.Fails = true;
        using var engine = new MnknEngine(_windows, 0, Loopback);
        Assert.Equal(EngineError.SettingRejected, Assert.Throws<EngineException>(() => engine.Start(new MnknOptions())).Error);
        Assert.Null(engine.EndPoint);
    }

    [Fact]
    public void AnotherPortIsUsedWhenTheUsualOneIsTaken()
    {
        using var first = new MnknEngine(_windows, 0, Loopback);
        first.Start(new MnknOptions());
        using var second = new MnknEngine(_windows, first.EndPoint!.Port, Loopback);
        second.Start(new MnknOptions());
        Assert.NotEqual(first.EndPoint, second.EndPoint);
    }
}
