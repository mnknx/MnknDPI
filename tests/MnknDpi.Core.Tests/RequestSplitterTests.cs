using System.Text;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Packets;

namespace MnknDpi.Core.Tests;

public class RequestSplitterTests
{
    private const string Host = "cdn.discord.com";

    private static SplitMethod Method(ProfileId profile) => MnknProfiles.Methods(profile).Single();
    private static byte[] Join(IEnumerable<ReadOnlyMemory<byte>> pieces) => [.. pieces.SelectMany(p => p.ToArray())];
    private static bool Contains(ReadOnlyMemory<byte> piece, string text) => piece.Span.IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    [Fact]
    public void HostIsFoundInARealHello()
    {
        var hello = TestSite.Hello(Host);
        Assert.True(TlsClientHello.IsClientHello(hello));
        Assert.Equal(Host, TlsClientHello.FindHost(hello).Read(hello));
    }

    [Theory]
    [InlineData(ProfileId.Light)]
    [InlineData(ProfileId.Balanced)]
    public void SegmentsHideTheHostWithoutChangingTheStream(ProfileId profile)
    {
        var hello = TestSite.Hello(Host);
        var pieces = RequestSplitter.Split(hello, Method(profile));
        Assert.Equal(3, pieces.Count);
        Assert.Equal(2, pieces[0].Length);
        Assert.DoesNotContain(pieces, p => Contains(p, Host));
        Assert.Equal(hello, Join(pieces));
    }

    [Theory]
    [InlineData(ProfileId.Records, 1)]
    [InlineData(ProfileId.Strong, 3)]
    public void RecordsHideTheHostWithoutChangingTheMessage(ProfileId profile, int expectedPieces)
    {
        byte[] hello = TestSite.Hello(Host);
        // Data after the hello, as in a resumed session, must stay in place.
        byte[] request = [.. hello, 0x14, 3, 3, 0, 1, 1];
        var pieces = RequestSplitter.Split(request, Method(profile));
        var sent = Join(pieces);
        Assert.Equal(expectedPieces, pieces.Count);
        Assert.False(Contains(sent, Host));
        Assert.Equal(3, TestSite.CountRecords(sent));
        Assert.Equal(TestSite.JoinRecords(request), TestSite.JoinRecords(sent));
    }

    [Fact]
    public void HttpHostIsSplitAndHeaderCaseChanged()
    {
        var request = Encoding.ASCII.GetBytes($"GET / HTTP/1.1\r\nHost: {Host}\r\n\r\n");
        var original = request.ToArray();
        var pieces = RequestSplitter.Split(request, Method(ProfileId.Light));
        Assert.DoesNotContain(pieces, p => Contains(p, Host));
        Assert.Equal($"GET / HTTP/1.1\r\nhoSt: {Host}\r\n\r\n", Encoding.ASCII.GetString(Join(pieces)));
        Assert.Equal(original, request);
    }

    [Fact]
    public void OtherProtocolsStayInOnePiece()
    {
        byte[] data = [.. "SSH-2.0-client\r\n"u8];
        Assert.Equal(data, Assert.Single(RequestSplitter.Split(data, Method(ProfileId.Strong))).ToArray());
    }

    [Fact]
    public void DamagedHellosNeverThrow()
    {
        var random = new Random(1);
        var hello = TestSite.Hello(Host);
        for (var i = 0; i < 5000; i++)
        {
            var damaged = hello[..random.Next(1, hello.Length + 1)];
            for (var j = 0; j < 4; j++)
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            foreach (var method in MnknProfiles.Methods(ProfileId.Auto))
                Assert.NotEmpty(RequestSplitter.Split(damaged, method));
        }
    }
}
