using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using MnknDpi.Core.Proxy;

namespace MnknDpi.Core.Windows;

public interface ISystemProxy
{
    /// <summary>
    /// Points Windows at the proxy that serves this script. Browsers follow the script; programs that
    /// only know the classic setting, such as the Discord updater, use the proxy for everything.
    /// </summary>
    /// <exception cref="Win32Exception">Windows did not accept the setting.</exception>
    void Apply(Uri script);

    /// <summary>Brings back the setting from before the first <see cref="Apply"/>, also after a crash. Does nothing otherwise.</summary>
    void Restore();
}

/// <summary>Changes the proxy setting of the current user, which needs no administrator rights.</summary>
/// <param name="backupPath">Where the original setting is kept while ours is active.</param>
/// <param name="connection">Null for the setting that networks normally use; tests use a name of their own.</param>
public sealed unsafe partial class SystemProxy(string backupPath, string? connection = null) : ISystemProxy
{
    private const int PerConnectionOption = 75, SettingsChanged = 39, Refresh = 37;
    private const int Flags = 1, ProxyServer = 2, ProxyBypass = 3, AutoConfigUrl = 4, FlagsWithAutoDetect = 10;
    private const int Direct = 1, Proxy = 2, AutoConfig = 4;
    private const string LocalAddresses = "<local>;localhost;127.0.0.1;127.*;10.*;192.168.*;169.254.*;*.local;*.lan;*.home;*.internal";

    private static readonly State Default = new(Direct, null, null, null);

    internal sealed record State(int Flags, string? Script, string? Server, string? Bypass);

    public void Apply(Uri script)
    {
        if (!File.Exists(backupPath))
        {
            var original = Read();
            // Ours without a backup is a leftover, not something to return to.
            if (IsOurs(original))
                original = Default;
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
            File.WriteAllText(backupPath, JsonSerializer.Serialize(original));
        }
        Write(new(Direct | Proxy | AutoConfig, script.AbsoluteUri, script.Authority, LocalAddresses));
    }

    public void Restore()
    {
        if (!File.Exists(backupPath))
            return;
        // Leave the setting alone if the user or another program has changed it since.
        if (IsOurs(Read()))
            Write(ReadBackup());
        File.Delete(backupPath);
    }

    private State ReadBackup()
    {
        try
        {
            return JsonSerializer.Deserialize<State>(File.ReadAllText(backupPath)) ?? Default;
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    private static bool IsOurs(State state) =>
        Uri.TryCreate(state.Script, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.AbsolutePath == AutoConfigScript.Path;

    internal State Read()
    {
        const int count = 4;
        var options = stackalloc Option[count]
        {
            new() { Id = FlagsWithAutoDetect }, new() { Id = AutoConfigUrl }, new() { Id = ProxyServer }, new() { Id = ProxyBypass },
        };
        fixed (char* name = connection)
        {
            var list = new OptionList { Size = sizeof(OptionList), Connection = name, Count = count, Options = options };
            var size = sizeof(OptionList);
            if (!InternetQueryOption(0, PerConnectionOption, &list, &size))
                throw new Win32Exception();
        }
        return new((int)options[0].Value, TakeText(options[1]), TakeText(options[2]), TakeText(options[3]));

        static string? TakeText(Option option)
        {
            var text = Marshal.PtrToStringUni(option.Value);
            Marshal.FreeHGlobal(option.Value);
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }

    private void Write(State state)
    {
        const int count = 4;
        fixed (char* name = connection, script = state.Script ?? "", server = state.Server ?? "", bypass = state.Bypass ?? "")
        {
            var options = stackalloc Option[count]
            {
                new() { Id = Flags, Value = state.Flags }, new() { Id = AutoConfigUrl, Value = (nint)script },
                new() { Id = ProxyServer, Value = (nint)server }, new() { Id = ProxyBypass, Value = (nint)bypass },
            };
            var list = new OptionList { Size = sizeof(OptionList), Connection = name, Count = count, Options = options };
            if (!InternetSetOption(0, PerConnectionOption, &list, sizeof(OptionList)))
                throw new Win32Exception();
        }
        // Tells running programs to read the setting again.
        InternetSetOption(0, SettingsChanged, null, 0);
        InternetSetOption(0, Refresh, null, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Option
    {
        public int Id;
        public nint Value; // a union with an 8-byte FILETIME
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OptionList
    {
        public int Size;
        public char* Connection;
        public int Count;
        public int Error;
        public Option* Options;
    }

    [LibraryImport("wininet", EntryPoint = "InternetQueryOptionW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InternetQueryOption(nint internet, int option, void* buffer, int* length);

    [LibraryImport("wininet", EntryPoint = "InternetSetOptionW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InternetSetOption(nint internet, int option, void* buffer, int length);
}
