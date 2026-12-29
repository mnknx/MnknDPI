using System.Text;
using MnknDpi.Core.Diagnostics;
using MnknDpi.Core.Engine;

namespace MnknDpi.Core.Tests;

public class MnknProfileFinderTests
{
    private readonly List<ProfileId?> _probed = [];

    /// <param name="isReachable">Gets the active profile and the number of the probe, starting at 1.</param>
    private async Task<FinderResult> RunAsync(Func<ProfileId?, int, bool> isReachable, int status = 200)
    {
        var finder = new MnknProfileFinder((profile, _, _) =>
        {
            _probed.Add(profile);
            return Task.FromResult(isReachable(profile, _probed.Count)
                ? new ProbeResult(ProbeOutcome.Reachable, default, status)
                : new ProbeResult(ProbeOutcome.ConnectionBlocked, default));
        });
        return await finder.RunAsync("x.com", null, default);
    }

    [Fact]
    public async Task PicksTheMildestWorkingProfile() =>
        Assert.Equal(new(FinderOutcome.Found, ProfileId.Records, 200), await RunAsync((active, _) => active >= ProfileId.Records));

    [Fact]
    public async Task ReportsWhenNothingWorks() =>
        Assert.Equal(new(FinderOutcome.NotFound), await RunAsync((_, _) => false));

    [Fact]
    public async Task DoesNotTryProfilesWhenTheSiteIsNotBlocked()
    {
        Assert.Equal(new(FinderOutcome.AlreadyReachable, null, 200), await RunAsync((_, _) => true));
        Assert.Single(_probed);
    }

    [Fact]
    public async Task ShortOutageIsNotMistakenForABlock()
    {
        Assert.Equal(FinderOutcome.Unstable, (await RunAsync((_, probe) => probe > 1)).Outcome);
        Assert.All(_probed, Assert.Null);
    }

    [Fact]
    public async Task ProfileGetsNoCreditWhenTheOutageEndsWhileItIsTested()
    {
        // 3 baseline probes and 2 for the first profile fail, then the network recovers.
        var result = await RunAsync((_, probe) => probe > 5);
        Assert.Equal(new(FinderOutcome.Unstable, null, 200), result);
        Assert.Contains(ProfileId.Balanced, _probed);
    }

    [Fact]
    public async Task OneFailedAttemptDoesNotRejectAProfile() =>
        Assert.Equal(ProfileId.Light, (await RunAsync((active, probe) => active is not null && probe != 4)).Profile);

    [Fact]
    public async Task ErrorOfTheSiteItselfIsPassedOn() =>
        Assert.Equal(new(FinderOutcome.Found, ProfileId.Light, 403), await RunAsync((active, _) => active is not null, status: 403));

    [Theory]
    [InlineData("HTTP/1.1 403", 403)]
    [InlineData("HTTP/1.0 200", 200)]
    [InlineData("HTTP/1.1", null)]
    [InlineData("SSH-2.0-abcd", null)]
    [InlineData("", null)]
    public void StatusLineIsParsed(string line, int? expected) => Assert.Equal(expected, SiteProbe.ParseStatus(Encoding.ASCII.GetBytes(line)));
}
