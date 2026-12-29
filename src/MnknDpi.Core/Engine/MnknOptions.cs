using MnknDpi.Core.Dns;

namespace MnknDpi.Core.Engine;

/// <summary>One way of sending the first request so that a filter does not see the site name in one piece.</summary>
public sealed record SplitMethod
{
    /// <summary>Splits requests after this many bytes. Zero disables it.</summary>
    public int SplitPosition { get; init; }
    public bool SplitInsideHostName { get; init; }
    /// <summary>Makes the pieces arrive in reverse order: all but the last are lost on the way and sent again by Windows.</summary>
    public bool ReverseOrder { get; init; }
    /// <summary>Splits the TLS record itself, for filters that put TCP segments back together.</summary>
    public bool SplitTlsRecord { get; init; }
}

public enum SiteMode
{
    All,
    OnlyListed,
    AllExceptListed,
}

public sealed record MnknOptions
{
    /// <summary>Tried in this order for each site until one gets an answer.</summary>
    public IReadOnlyList<SplitMethod> Methods { get; init; } = MnknProfiles.Methods(ProfileId.Auto);
    public DnsPreset Dns { get; init; } = DnsPresets.Get(DnsPresets.Default);
    public SiteMode SiteMode { get; init; } = SiteMode.All;
    public IReadOnlyCollection<string> Sites { get; init; } = [];
}
