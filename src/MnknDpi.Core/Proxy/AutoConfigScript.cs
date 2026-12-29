using System.Text.Json;
using MnknDpi.Core.Engine;

namespace MnknDpi.Core.Proxy;

/// <summary>
/// The script that tells browsers which sites use the proxy. "DIRECT" at the end lets
/// programs that cannot reach the proxy, such as Store apps, connect without it.
/// </summary>
public static class AutoConfigScript
{
    public const string Path = "/mnkn.pac";
    public const string ContentType = "application/x-ns-proxy-autoconfig";

    /// <summary>Whether this is the address of a script that was served by MnknDPI on this computer.</summary>
    public static bool IsLocalAddress(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.AbsolutePath == Path;

    public static string Build(int port, SiteMode mode, IEnumerable<string> sites)
    {
        // Written in old JavaScript on purpose, because Windows runs it with an old engine.
        var list = JsonSerializer.Serialize(sites.Select(SiteFilter.Normalize).OfType<string>().Distinct().ToDictionary(s => s, _ => 1));
        var condition = mode switch
        {
            SiteMode.OnlyListed => "!listed(host)",
            SiteMode.AllExceptListed => "listed(host)",
            _ => "false",
        };
        return $$"""
            var sites = {{list}};
            function listed(host) {
              while (true) {
                if (sites.hasOwnProperty(host)) return true;
                var dot = host.indexOf(".");
                if (dot < 0) return false;
                host = host.substring(dot + 1);
              }
            }
            function FindProxyForURL(url, host) {
              host = host.toLowerCase().replace(/\.$/, "");
              if (host.indexOf(".") < 0 || /^[0-9.]+$/.test(host) || host.indexOf(":") >= 0 || /\.(local|localhost|lan|home|internal)$/.test(host)) return "DIRECT";
              if ({{condition}}) return "DIRECT";
              return "PROXY 127.0.0.1:{{port}}; DIRECT";
            }
            """;
    }
}
