using System.Buffers.Binary;
using MnknDpi.Core.Packets;

namespace MnknDpi.Core.Engine;

/// <summary>Cuts the first request of a connection into the pieces a method asks for.</summary>
public static class RequestSplitter
{
    private const int RecordHeader = 5;

    /// <summary>Returns the pieces in stream order. Data that is neither TLS nor HTTP stays in one piece.</summary>
    public static IReadOnlyList<ReadOnlyMemory<byte>> Split(byte[] request, SplitMethod method)
    {
        int middle;
        if (TlsClientHello.IsClientHello(request))
        {
            middle = Middle(TlsClientHello.FindHost(request));
            if (method.SplitTlsRecord)
                request = SplitRecord(request, ref middle);
        }
        else if (HttpRequest.IsRequest(request))
        {
            middle = Middle(HttpRequest.FindHost(request));
            request = [.. request];
            HttpRequest.ObfuscateHostHeader(request);
        }
        else
        {
            return [request];
        }

        SortedSet<int> cuts = [];
        if (method.SplitPosition > 0 && method.SplitPosition < request.Length)
            cuts.Add(method.SplitPosition);
        if (method.SplitInsideHostName && middle > 0)
            cuts.Add(middle);

        List<ReadOnlyMemory<byte>> pieces = [];
        var start = 0;
        foreach (var cut in cuts)
        {
            pieces.Add(request.AsMemory(start..cut));
            start = cut;
        }
        pieces.Add(request.AsMemory(start..));
        return pieces;
    }

    private static int Middle(HostSpan host) => host.Found ? host.Offset + host.Length / 2 : 0;

    /// <summary>Turns the first record into two, cut inside the site name. <paramref name="middle"/> moves to the new boundary.</summary>
    private static byte[] SplitRecord(byte[] request, ref int middle)
    {
        var length = BinaryPrimitives.ReadUInt16BigEndian(request.AsSpan(3));
        var end = RecordHeader + length;
        var cut = middle > 0 ? middle : RecordHeader + length / 2;
        if (cut <= RecordHeader || cut >= end || end > request.Length)
            return request;

        middle = cut;
        return
        [
            .. request.AsSpan(0, 3), .. Length(cut - RecordHeader), .. request.AsSpan(RecordHeader..cut),
            .. request.AsSpan(0, 3), .. Length(end - cut), .. request.AsSpan(cut..),
        ];

        static byte[] Length(int value) => [(byte)(value >> 8), (byte)value];
    }
}
