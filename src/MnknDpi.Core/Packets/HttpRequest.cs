using System.Text;

namespace MnknDpi.Core.Packets;

public static class HttpRequest
{
    private static readonly byte[][] Methods =
        [.. new[] { "GET ", "POST ", "HEAD ", "PUT ", "DELETE ", "OPTIONS ", "PATCH " }.Select(Encoding.ASCII.GetBytes)];

    public static bool IsRequest(ReadOnlySpan<byte> payload)
    {
        foreach (var method in Methods)
        {
            if (payload.StartsWith(method))
                return true;
        }
        return false;
    }

    public static HostSpan FindHost(ReadOnlySpan<byte> payload)
    {
        var header = IndexOfHostHeader(payload);
        if (header < 0)
            return default;

        var start = header + "Host:".Length;
        while (start < payload.Length && payload[start] == ' ')
            start++;
        var length = payload[start..].IndexOfAny((byte)'\r', (byte)':');
        return length <= 0 ? default : new HostSpan(start, length);
    }

    /// <summary>Changes the case of the header name; servers ignore it, naive filters do not.</summary>
    public static void ObfuscateHostHeader(Span<byte> payload)
    {
        var header = IndexOfHostHeader(payload);
        if (header >= 0)
            "hoSt"u8.CopyTo(payload[header..]);
    }

    private static int IndexOfHostHeader(ReadOnlySpan<byte> payload)
    {
        var index = payload.IndexOf("\r\nHost:"u8);
        if (index < 0)
            index = payload.IndexOf("\r\nhost:"u8);
        return index < 0 ? -1 : index + 2;
    }
}
