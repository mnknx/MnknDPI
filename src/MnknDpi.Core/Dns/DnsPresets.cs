using System.Net;

namespace MnknDpi.Core.Dns;

/// <param name="Servers">DNS over HTTPS servers, addressed by IP so that no name has to be looked up first. Empty means the Windows setting.</param>
public sealed record DnsPreset(string Id, IReadOnlyList<IPAddress> Servers);

public static class DnsPresets
{
    public const string None = "none";
    public const string Default = "cloudflare";

    public static IReadOnlyList<DnsPreset> All { get; } =
    [
        Create(Default, "1.1.1.1", "1.0.0.1"),
        Create("quad9", "9.9.9.9", "149.112.112.112"),
        Create("google", "8.8.8.8", "8.8.4.4"),
        Create("adguard", "94.140.14.14", "94.140.15.15"),
        Create(None),
    ];

    public static DnsPreset Get(string? id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];

    private static DnsPreset Create(string id, params string[] servers) => new(id, [.. servers.Select(IPAddress.Parse)]);
}
