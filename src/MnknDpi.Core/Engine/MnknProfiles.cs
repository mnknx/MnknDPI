namespace MnknDpi.Core.Engine;

public enum ProfileId
{
    /// <summary>Finds the method separately for each site.</summary>
    Auto,
    Light,
    Balanced,
    Records,
    Strong,
    Custom,
}

public static class MnknProfiles
{
    private static readonly SplitMethod Light = new() { SplitPosition = 2, SplitInsideHostName = true };
    private static readonly SplitMethod Balanced = Light with { ReverseOrder = true };
    private static readonly SplitMethod Records = new() { SplitTlsRecord = true };
    private static readonly SplitMethod Strong = Balanced with { SplitTlsRecord = true };

    /// <summary>Profiles with a single method, ordered from least to most intrusive.</summary>
    public static IReadOnlyList<ProfileId> Fixed { get; } =
        [ProfileId.Light, ProfileId.Balanced, ProfileId.Records, ProfileId.Strong];

    /// <param name="custom">The method used by <see cref="ProfileId.Custom"/>.</param>
    public static IReadOnlyList<SplitMethod> Methods(ProfileId profile, SplitMethod? custom = null) => profile switch
    {
        ProfileId.Light => [Light],
        ProfileId.Balanced => [Balanced],
        ProfileId.Records => [Records],
        ProfileId.Strong => [Strong],
        ProfileId.Custom => [custom ?? Light],
        _ => [Light, Balanced, Records, Strong],
    };
}
