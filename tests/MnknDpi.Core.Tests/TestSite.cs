using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using MnknDpi.Core.Packets;

namespace MnknDpi.Core.Tests;

internal enum Reaction { Answer, Reset, Close, Silence }

/// <summary>A server on this computer with a filter in front of it, which decides by the raw bytes of the first request.</summary>
internal sealed class TestSite : IDisposable
{
    public const string Reply = "hello from the site";
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<byte[], Reaction> _filter;

    public TestSite(Func<byte[], Reaction> filter)
    {
        _filter = filter;
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public List<byte[]> Requests { get; } = [];

    public void Dispose() => _listener.Dispose();

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
                _ = ServeAsync(await _listener.AcceptSocketAsync());
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
        }
    }

    private async Task ServeAsync(Socket socket)
    {
        using (socket)
        {
            var data = new byte[64 * 1024];
            var length = 0;
            while (!IsComplete(data.AsSpan(0, length)))
            {
                var read = await socket.ReceiveAsync(data.AsMemory(length));
                if (read == 0)
                    return;
                length += read;
            }
            var request = data[..length];
            lock (Requests)
                Requests.Add(request);
            switch (_filter(request))
            {
                case Reaction.Answer:
                    await socket.SendAsync(Encoding.ASCII.GetBytes(Reply));
                    socket.Shutdown(SocketShutdown.Send);
                    await socket.ReceiveAsync(data);
                    break;
                case Reaction.Reset:
                    socket.LingerState = new LingerOption(true, 0);
                    break;
                case Reaction.Silence:
                    await socket.ReceiveAsync(data);
                    break;
            }
        }
    }

    private static bool IsComplete(ReadOnlySpan<byte> data) =>
        data.StartsWith("GET "u8) ? data.IndexOf("\r\n\r\n"u8) >= 0 : JoinRecords(data) is { Length: >= 4 } hello
            && hello.Length >= 4 + BinaryPrimitives.ReadUInt16BigEndian(hello.AsSpan(2));

    public static int CountRecords(ReadOnlySpan<byte> data)
    {
        var count = 0;
        for (; TlsClientHello.RecordSize(data) is { } size && size <= data.Length; data = data[size..])
            count++;
        return count;
    }

    /// <summary>The handshake message without record headers, as a server puts it together.</summary>
    public static byte[] JoinRecords(ReadOnlySpan<byte> data)
    {
        List<byte> message = [];
        for (; TlsClientHello.RecordSize(data) is { } size && size <= data.Length; data = data[size..])
            message.AddRange(data[5..size]);
        return [.. message];
    }

    /// <summary>A real ClientHello as Windows writes it.</summary>
    public static byte[] Hello(string host)
    {
        var stream = new CaptureStream();
        using var tls = new SslStream(stream);
        Assert.ThrowsAny<IOException>(() => tls.AuthenticateAsClient(host));
        return stream.Written.ToArray();
    }

    private sealed class CaptureStream : Stream
    {
        public MemoryStream Written { get; } = new();
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => 0;
        public override long Position { get; set; }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => 0;
        public override void Write(byte[] buffer, int offset, int count) => Written.Write(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => 0;
        public override void SetLength(long value) { }
    }
}
