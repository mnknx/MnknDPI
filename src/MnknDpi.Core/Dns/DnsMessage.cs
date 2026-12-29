using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace MnknDpi.Core.Dns;

public enum DnsRecordType : ushort
{
    A = 1,
    Aaaa = 28,
}

/// <param name="Lifetime">How long the answer may be reused.</param>
public readonly record struct DnsAnswer(IReadOnlyList<IPAddress> Addresses, TimeSpan Lifetime);

/// <summary>The small part of the DNS wire format needed to look up addresses.</summary>
public static class DnsMessage
{
    private const int HeaderSize = 12;

    public static byte[] BuildQuery(string host, DnsRecordType type)
    {
        // The ID stays zero, as RFC 8484 recommends, and recursion is requested.
        List<byte> message = [0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0];
        foreach (var label in host.TrimEnd('.').Split('.'))
        {
            if (label.Length is 0 or > 63)
                throw new FormatException("Invalid host name.");
            message.Add((byte)label.Length);
            message.AddRange(Encoding.ASCII.GetBytes(label));
        }
        message.AddRange([0, 0, (byte)type, 0, 1]);
        return [.. message];
    }

    /// <exception cref="FormatException">The message is damaged or reports a server failure.</exception>
    public static DnsAnswer ParseAnswer(ReadOnlySpan<byte> message, DnsRecordType type)
    {
        if (message.Length < HeaderSize)
            throw new FormatException("DNS message is too short.");
        // 0 is success and 3 means that the name does not exist, which is an answer as well.
        if ((message[3] & 0x0F) is not (0 or 3))
            throw new FormatException("DNS server reported a failure.");

        var questions = BinaryPrimitives.ReadUInt16BigEndian(message[4..]);
        var answers = BinaryPrimitives.ReadUInt16BigEndian(message[6..]);
        var position = HeaderSize;
        for (var i = 0; i < questions; i++)
            position = SkipName(message, position) + 4;

        List<IPAddress> addresses = [];
        var lifetime = uint.MaxValue;
        for (var i = 0; i < answers; i++)
        {
            position = SkipName(message, position);
            if (position + 10 > message.Length)
                throw new FormatException("DNS message is damaged.");
            var recordType = BinaryPrimitives.ReadUInt16BigEndian(message[position..]);
            var recordLifetime = BinaryPrimitives.ReadUInt32BigEndian(message[(position + 4)..]);
            var length = BinaryPrimitives.ReadUInt16BigEndian(message[(position + 8)..]);
            position += 10;
            if (position + length > message.Length)
                throw new FormatException("DNS message is damaged.");
            if (recordType == (ushort)type && length == (type == DnsRecordType.A ? 4 : 16))
            {
                addresses.Add(new IPAddress(message.Slice(position, length)));
                lifetime = Math.Min(lifetime, recordLifetime);
            }
            position += length;
        }
        return new(addresses, addresses.Count == 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(lifetime));
    }

    private static int SkipName(ReadOnlySpan<byte> message, int position)
    {
        while (position < message.Length)
        {
            var length = message[position];
            if (length == 0)
                return position + 1;
            if ((length & 0xC0) == 0xC0) // a pointer to an earlier name ends this one
                return position + 2;
            position += 1 + length;
        }
        throw new FormatException("DNS message is damaged.");
    }
}
