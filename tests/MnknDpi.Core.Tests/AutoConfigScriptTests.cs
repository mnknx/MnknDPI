using System.ComponentModel;
using System.Runtime.InteropServices;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Proxy;

namespace MnknDpi.Core.Tests;

/// <summary>Lets Windows itself load the script from a running proxy and decide with it.</summary>
public unsafe partial class AutoConfigScriptTests
{
    private const string Direct = "DIRECT";

    private static string[] Decide(SiteMode mode, string[] sites, params string[] hosts)
    {
        using var server = new MnknProxyServer(new MnknOptions { SiteMode = mode, Sites = sites });
        var session = WinHttpOpen("MnknDPI test", 1, 0, 0, 0);
        try
        {
            fixed (char* script = $"http://{server.EndPoint}{AutoConfigScript.Path}?v={Guid.NewGuid()}")
            {
                var options = new AutoProxyOptions { Flags = 2, ConfigUrl = script };
                var decisions = new List<string>();
                foreach (var host in hosts)
                {
                    if (!WinHttpGetProxyForUrl(session, $"https://{host}/", &options, out var info))
                        throw new Win32Exception();
                    var proxy = info.AccessType == 1 ? Direct : Marshal.PtrToStringUni(info.Proxy)!;
                    decisions.Add(proxy.StartsWith(server.EndPoint.ToString(), StringComparison.Ordinal) ? "proxy" : proxy);
                }
                return [.. decisions];
            }
        }
        finally
        {
            WinHttpCloseHandle(session);
        }
    }

    [WindowsFact]
    public void LocalAddressesAreNeverProxied() => Assert.Equal(
        ["proxy", "proxy", Direct, Direct, Direct, Direct, Direct],
        Decide(SiteMode.All, [], "discord.com", "WWW.Example.ORG", "printer", "nas.local", "127.0.0.1", "192.168.1.1", "[::1]"));

    [WindowsFact]
    public void ListIncludesSubdomains()
    {
        string[] hosts = ["discord.com", "CDN.discord.com", "notdiscord.com", "toString.example.com"];
        Assert.Equal(["proxy", "proxy", Direct, Direct], Decide(SiteMode.OnlyListed, ["https://discord.com/app"], hosts));
        Assert.Equal([Direct, Direct, "proxy", "proxy"], Decide(SiteMode.AllExceptListed, ["discord.com"], hosts));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AutoProxyOptions
    {
        public int Flags, AutoDetectFlags;
        public char* ConfigUrl;
        public nint Reserved;
        public int Reserved2, AutoLogon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProxyInfo
    {
        public int AccessType;
        public nint Proxy, Bypass;
    }

    [LibraryImport("winhttp", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint WinHttpOpen(string agent, int accessType, nint proxy, nint bypass, int flags);

    [LibraryImport("winhttp", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinHttpGetProxyForUrl(nint session, string url, AutoProxyOptions* options, out ProxyInfo info);

    [LibraryImport("winhttp")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinHttpCloseHandle(nint handle);
}
