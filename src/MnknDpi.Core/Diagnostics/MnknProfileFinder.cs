using MnknDpi.Core.Engine;
using MnknDpi.Core.Proxy;

namespace MnknDpi.Core.Diagnostics;

public enum FinderStep
{
    /// <summary>Is the site blocked at all?</summary>
    Baseline,
    Profile,
    /// <summary>Is it still blocked without the profile that worked?</summary>
    Confirmation,
}

public enum FinderOutcome
{
    AlreadyReachable,
    /// <summary>The site opens without a bypass now and then, so no profile can take the credit.</summary>
    Unstable,
    Found,
    NotFound,
}

/// <param name="Succeeded">Null while the step is running.</param>
public readonly record struct FinderProgress(FinderStep Step, ProfileId? Profile, bool? Succeeded);

/// <param name="Profile">The mildest profile that works, if one was found.</param>
/// <param name="HttpStatus">What the site answered when it was reached.</param>
/// <param name="IsHeldBack">Software on this computer undid the splitting during the search.</param>
public readonly record struct FinderResult(FinderOutcome Outcome, ProfileId? Profile = null, int? HttpStatus = null, bool IsHeldBack = false);

/// <summary>Opens a site with a profile, or without MnknDPI if the profile is null.</summary>
public delegate Task<ProbeResult> ProfileProbe(ProfileId? profile, string host, CancellationToken cancellationToken);

/// <summary>Tries profiles from mild to strong until a blocked site becomes reachable.</summary>
public sealed class MnknProfileFinder(ProfileProbe probe)
{
    private const int BaselineAttempts = 3;
    private const int DecidingAttempts = 2;
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Probes through a proxy of its own, so nothing changes for other programs during the search.</summary>
    public static ProfileProbe LiveProbe(MnknOptions options) => async (profile, host, cancellationToken) =>
    {
        if (profile is not { } id)
            return await SiteProbe.RunAsync(host, null, ProbeTimeout, cancellationToken);
        using var server = new MnknProxyServer(options with { Methods = MnknProfiles.Methods(id), SiteMode = SiteMode.All });
        var result = await SiteProbe.RunAsync(host, server.EndPoint, ProbeTimeout, cancellationToken);
        return result with { IsHeldBack = server.Statistics.IsHeldBack };
    };

    public async Task<FinderResult> RunAsync(string host, IProgress<FinderProgress>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(new(FinderStep.Baseline, null, null));
        for (var attempt = 1; attempt <= BaselineAttempts; attempt++)
        {
            var result = await probe(null, host, cancellationToken);
            if (!result.IsReachable)
                continue;
            progress?.Report(new(FinderStep.Baseline, null, true));
            return new(attempt == 1 ? FinderOutcome.AlreadyReachable : FinderOutcome.Unstable, HttpStatus: result.HttpStatus);
        }
        progress?.Report(new(FinderStep.Baseline, null, false));

        var isHeldBack = false;
        foreach (var profile in MnknProfiles.Fixed)
        {
            progress?.Report(new(FinderStep.Profile, profile, null));
            var result = await ProbeReliablyAsync(profile, host, cancellationToken);
            isHeldBack |= result.IsHeldBack;
            progress?.Report(new(FinderStep.Profile, profile, result.IsReachable));
            if (!result.IsReachable)
                continue;

            // The block, or a network problem that looked like one, may simply have gone away.
            progress?.Report(new(FinderStep.Confirmation, null, null));
            var withoutBypass = await probe(null, host, cancellationToken);
            progress?.Report(new(FinderStep.Confirmation, null, withoutBypass.IsReachable));
            return withoutBypass.IsReachable
                ? new(FinderOutcome.Unstable, HttpStatus: withoutBypass.HttpStatus, IsHeldBack: isHeldBack)
                : new(FinderOutcome.Found, profile, result.HttpStatus, isHeldBack);
        }
        return new(FinderOutcome.NotFound, IsHeldBack: isHeldBack);
    }

    /// <summary>Two equal results decide, so a single lucky or unlucky attempt does not.</summary>
    private async Task<ProbeResult> ProbeReliablyAsync(ProfileId profile, string host, CancellationToken cancellationToken)
    {
        int successes = 0, failures = 0;
        while (true)
        {
            var result = await probe(profile, host, cancellationToken);
            if (result.IsReachable ? ++successes == DecidingAttempts : ++failures == DecidingAttempts)
                return result;
        }
    }
}
