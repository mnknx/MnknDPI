using System.Buffers.Binary;
using System.Text;

namespace MnknDpi.Core.Packets;

/// <summary>Position of a host name inside a payload.</summary>
public readonly record struct HostSpan(int Offset, int Length)
{
    public bool Found => Length > 0;
    public string Read(ReadOnlySpan<byte> payload) =>
        Found ? Encoding.ASCII.GetString(payload.Slice(Offset, Length)).ToLowerInvariant() : string.Empty;
}

public static class TlsClientHello
{
    private const int RecordHeader = 5;
    private const int HandshakeHeader = 4;

    public static bool IsClientHello(ReadOnlySpan<byte> payload) =>
        payload.Length > RecordHeader + HandshakeHeader
        && payload[0] == 0x16 && payload[1] == 0x03 && payload[RecordHeader] == 0x01;

    /// <summary>The number of bytes in the first record including its header, or null if it is not known yet.</summary>
    public static int? RecordSize(ReadOnlySpan<byte> payload) =>
        payload.Length < RecordHeader ? null : RecordHeader + BinaryPrimitives.ReadUInt16BigEndian(payload[3..]);

    /// <summary>Finds the SNI host name.</summary>
    public static HostSpan FindHost(ReadOnlySpan<byte> payload)
    {
        var position = RecordHeader + HandshakeHeader + 2 + 32;
        if (!Skip8(payload, ref position)            // session id
            || !Skip16(payload, ref position)        // cipher suites
            || !Skip8(payload, ref position))        // compression methods
            return default;

        position += 2; // total extensions length
        while (position + 4 <= payload.Length)
        {
            var type = BinaryPrimitives.ReadUInt16BigEndian(payload[position..]);
            var length = BinaryPrimitives.ReadUInt16BigEndian(payload[(position + 2)..]);
            if (type == 0)
                return TryReadServerName(payload, position, out var host) ? host : default;
            position += 4 + length;
        }
        return default;
    }

    private static bool TryReadServerName(ReadOnlySpan<byte> payload, int extension, out HostSpan host)
    {
        host = default;
        if (extension + 9 >= payload.Length)
            return false;

        var extensionLength = BinaryPrimitives.ReadUInt16BigEndian(payload[(extension + 2)..]);
        var listLength = BinaryPrimitives.ReadUInt16BigEndian(payload[(extension + 4)..]);
        var nameType = payload[extension + 6];
        var nameLength = BinaryPrimitives.ReadUInt16BigEndian(payload[(extension + 7)..]);
        var start = extension + 9;
        if (extensionLength != listLength + 2 || listLength != nameLength + 3 || nameType != 0
            || nameLength is < 1 or > 253 || start + nameLength > payload.Length)
            return false;

        foreach (var c in payload.Slice(start, nameLength))
        {
            if (!char.IsAsciiLetterOrDigit((char)c) && c is not ((byte)'.' or (byte)'-' or (byte)'_'))
                return false;
        }

        host = new HostSpan(start, nameLength);
        return true;
    }

    private static bool Skip8(ReadOnlySpan<byte> payload, ref int position)
    {
        if (position >= payload.Length)
            return false;
        position += 1 + payload[position];
        return true;
    }

    private static bool Skip16(ReadOnlySpan<byte> payload, ref int position)
    {
        if (position + 2 > payload.Length)
            return false;
        position += 2 + BinaryPrimitives.ReadUInt16BigEndian(payload[position..]);
        return true;
    }
}
