using System.Text;

namespace MnknDpi.Core.Proxy;

/// <summary>The first request a program sends to the proxy.</summary>
/// <param name="Forward">For plain HTTP, the request as the destination expects it. Null for a tunnel.</param>
public sealed record ProxyRequest(string Host, int Port, byte[]? Forward)
{
    private const string Scheme = "http://";

    /// <param name="head">Everything up to and including the empty line.</param>
    public static ProxyRequest? Parse(ReadOnlySpan<byte> head)
    {
        // Latin-1 keeps every byte as it is.
        var lines = Encoding.Latin1.GetString(head).Split("\r\n");
        if (lines[0].Split(' ') is not [var method, var target, var version] || !version.StartsWith("HTTP/1.", StringComparison.Ordinal))
            return null;

        if (method == "CONNECT")
            return ParseAuthority(target, 443) is var (host, port) ? new(host, port, null) : null;

        if (!target.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
            return null;
        var rest = target[Scheme.Length..];
        var end = rest.IndexOfAny(['/', '?']);
        var authority = end < 0 ? rest : rest[..end];
        var path = end < 0 ? "/" : rest[end] == '?' ? "/" + rest[end..] : rest[end..];
        if (ParseAuthority(authority[(authority.LastIndexOf('@') + 1)..], 80) is not var (name, number))
            return null;

        var isUpgrade = lines.Any(l => IsHeader(l, "Upgrade"));
        var text = new StringBuilder($"{method} {path} {version}\r\n");
        foreach (var line in lines.Skip(1).TakeWhile(l => l.Length > 0))
        {
            if (!IsHeader(line, "Proxy-Connection") && !IsHeader(line, "Proxy-Authorization") && (isUpgrade || !IsHeader(line, "Connection")))
                text.Append(line).Append("\r\n");
        }
        // The next request on this connection could be for another site, so each one gets its own.
        if (!isUpgrade)
            text.Append("Connection: close\r\n");
        return new(name, number, Encoding.Latin1.GetBytes(text.Append("\r\n").ToString()));
    }

    /// <summary>The path when a program asks the proxy itself for something, as for the configuration script.</summary>
    public static string? ParseLocalPath(ReadOnlySpan<byte> head) =>
        head.StartsWith("GET /"u8) && head[4..].IndexOfAny((byte)' ', (byte)'?') is > 0 and var length
            ? Encoding.Latin1.GetString(head.Slice(4, length))
            : null;

    private static bool IsHeader(string line, string name) =>
        line.Length > name.Length && line[name.Length] == ':' && line.StartsWith(name, StringComparison.OrdinalIgnoreCase);

    private static (string Host, int Port)? ParseAuthority(string authority, int defaultPort)
    {
        var port = defaultPort;
        var colon = authority.LastIndexOf(':');
        // The colons of an IPv6 address are inside brackets.
        if (colon > authority.LastIndexOf(']'))
        {
            if (!int.TryParse(authority[(colon + 1)..], out port) || port is < 1 or > 65535)
                return null;
            authority = authority[..colon];
        }
        var host = authority.Trim('[', ']').ToLowerInvariant();
        return Uri.CheckHostName(host) == UriHostNameType.Unknown ? null : (host, port);
    }
}
