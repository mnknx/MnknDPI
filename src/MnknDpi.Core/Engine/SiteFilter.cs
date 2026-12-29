using System.Globalization;

namespace MnknDpi.Core.Engine;

/// <summary>Decides which host names are processed. An entry also covers its subdomains.</summary>
public sealed class SiteFilter
{
    private readonly SiteMode _mode;
    private readonly HashSet<string> _sites;

    public SiteFilter(SiteMode mode, IEnumerable<string> sites)
    {
        _mode = mode;
        _sites = [.. sites.Select(Normalize).OfType<string>()];
    }

    public bool ShouldProcess(string host)
    {
        // Hosts we could not read are processed: skipping them would look like a random failure.
        if (_mode == SiteMode.All || host.Length == 0)
            return true;
        return Contains(host) == (_mode == SiteMode.OnlyListed);
    }

    private bool Contains(string host)
    {
        var lookup = _sites.GetAlternateLookup<ReadOnlySpan<char>>();
        var rest = host.AsSpan().TrimEnd('.');
        while (true)
        {
            if (lookup.Contains(rest))
                return true;
            var dot = rest.IndexOf('.');
            if (dot < 0)
                return false;
            rest = rest[(dot + 1)..];
        }
    }

    /// <summary>The readable form of a host name: "xn--rnek-4qa.com" becomes "örnek.com".</summary>
    public static string ToDisplay(string host)
    {
        try
        {
            return new IdnMapping().GetUnicode(host);
        }
        catch (ArgumentException)
        {
            return host;
        }
    }

    /// <summary>Turns user input such as "https://www.Örnek.com/page" into a host name, or null.</summary>
    public static string? Normalize(string input)
    {
        var text = input.Trim();
        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            text = text[(scheme + 3)..];
        var end = text.IndexOfAny(['/', '?', '#', ':']);
        if (end >= 0)
            text = text[..end];
        if (text.StartsWith("*.", StringComparison.Ordinal))
            text = text[2..];
        if (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            text = text[4..];
        text = text.Trim('.');

        if (text.Length == 0 || !text.Contains('.'))
            return null;
        try
        {
            text = new IdnMapping().GetAscii(text).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
        return Uri.CheckHostName(text) == UriHostNameType.Dns ? text : null;
    }
}
