using System.Net;
using System.Net.Sockets;
using MnknDpi.Core.Dns;

namespace MnknDpi.Core.Tests;

public class NameResolverTests
{
    private sealed class FakeServer(Func<Uri, byte[], byte[]?> answer) : HttpMessageHandler
    {
        public List<Uri> Queries { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Queries)
                Queries.Add(request.RequestUri!);
            var data = answer(request.RequestUri!, await request.Content!.ReadAsByteArrayAsync(cancellationToken));
            return data is null ? new(HttpStatusCode.InternalServerError) : new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) };
        }
    }

    /// <summary>Answers a query with an alias followed by addresses, using name compression as real servers do.</summary>
    private static byte[] Answer(byte[] query, params string[] addresses)
    {
        var type = query[^3];
        var matching = addresses.Select(IPAddress.Parse).Where(a => a.AddressFamily == AddressFamily.InterNetwork == (type == 1)).ToArray();
        List<byte> message = [0, 0, 0x81, 0x80, 0, 1, 0, (byte)(matching.Length + 1), 0, 0, 0, 0, .. query[12..]];
        message.AddRange([0xC0, 12, 0, 5, 0, 1, 0, 0, 0, 5, 0, 4, 1, (byte)'a', 0xC0, 12]);
        foreach (var address in matching)
        {
            var bytes = address.GetAddressBytes();
            message.AddRange([1, (byte)'a', 0xC0, 12, 0, type, 0, 1, 0, 0, 1, 0x2C, 0, (byte)bytes.Length, .. bytes]);
        }
        return [.. message];
    }

    [Fact]
    public async Task AnswersAreParsedAndCached()
    {
        var server = new FakeServer((_, query) => Answer(query, "2606:4700::1", "162.159.1.2", "162.159.1.3"));
        var resolver = new NameResolver(DnsPresets.Get("quad9"), server);
        var expected = new[] { "162.159.1.2", "162.159.1.3", "2606:4700::1" }.Select(IPAddress.Parse);
        Assert.Equal(expected, await resolver.ResolveAsync("discord.com", default));
        Assert.Equal(expected, await resolver.ResolveAsync("discord.com", default));
        Assert.Equal(2, server.Queries.Count); // one for each address family
        Assert.All(server.Queries, q => Assert.Equal("https://9.9.9.9/dns-query", q.AbsoluteUri));
    }

    [Fact]
    public async Task SecondServerIsUsedWhenTheFirstFails()
    {
        var server = new FakeServer((uri, query) => uri.Host == "1.1.1.1" ? null : Answer(query, "192.0.2.1"));
        var resolver = new NameResolver(DnsPresets.Get("cloudflare"), server);
        Assert.Equal([IPAddress.Parse("192.0.2.1")], await resolver.ResolveAsync("a.example.com", default));
        await resolver.ResolveAsync("b.example.com", default);
        Assert.Equal(2, server.Queries.Count(q => q.Host == "1.1.1.1"));
    }

    [Fact]
    public async Task LocalNamesAndAddressesAreNotSentOut()
    {
        var server = new FakeServer((_, _) => null);
        var resolver = new NameResolver(DnsPresets.Get("cloudflare"), server);
        Assert.Contains(IPAddress.Loopback, await resolver.ResolveAsync("localhost", default));
        Assert.Equal([IPAddress.Parse("10.0.0.5")], await resolver.ResolveAsync("10.0.0.5", default));
        Assert.Empty(server.Queries);
    }

    [Fact]
    public void DamagedAnswersAreRejected()
    {
        var good = Answer(DnsMessage.BuildQuery("discord.com", DnsRecordType.A), "192.0.2.1");
        Assert.Single(DnsMessage.ParseAnswer(good, DnsRecordType.A).Addresses);
        for (var length = 0; length < good.Length; length++)
            Assert.Throws<FormatException>(() => DnsMessage.ParseAnswer(good.AsSpan(0, length), DnsRecordType.A));
        good[3] |= 2;
        Assert.Throws<FormatException>(() => DnsMessage.ParseAnswer(good, DnsRecordType.A));
    }
}
