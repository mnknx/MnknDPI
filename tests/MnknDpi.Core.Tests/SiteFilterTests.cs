using MnknDpi.Core.Engine;

namespace MnknDpi.Core.Tests;

public class SiteFilterTests
{
    [Theory]
    [InlineData(SiteMode.OnlyListed, "cdn.discord.com", true)]
    [InlineData(SiteMode.OnlyListed, "notdiscord.com", false)]
    [InlineData(SiteMode.AllExceptListed, "discord.com", false)]
    [InlineData(SiteMode.AllExceptListed, "example.org", true)]
    [InlineData(SiteMode.All, "example.org", true)]
    public void SiteListIsRespected(SiteMode mode, string host, bool expected) =>
        Assert.Equal(expected, new SiteFilter(mode, ["discord.com"]).ShouldProcess(host));

    [Theory]
    [InlineData("https://www.Discord.com/app?x=1", "discord.com")]
    [InlineData("*.example.org", "example.org")]
    [InlineData("örnek.com.tr", "xn--rnek-4qa.com.tr")]
    [InlineData("example.org:8443", "example.org")]
    [InlineData("localhost", null)]
    [InlineData("bad host.com", null)]
    [InlineData("", null)]
    public void SiteInputIsNormalized(string input, string? expected) => Assert.Equal(expected, SiteFilter.Normalize(input));

    [Theory]
    [InlineData("xn--rnek-4qa.com", "örnek.com")]
    [InlineData("discord.com", "discord.com")]
    [InlineData("xn--.com", "xn--.com")]
    public void HostNamesAreReadable(string host, string expected) => Assert.Equal(expected, SiteFilter.ToDisplay(host));
}
