using MnknDpi.Core.Engine;

namespace MnknDpi.App;

internal sealed record LaunchArguments
{
    public const string Help = """
        MnknDPI

          mnkndpi                  Open the window
          mnkndpi --background     Start without showing the window
          mnkndpi --connect        Turn on right away
          mnkndpi --console        Run in the terminal, without a window

        With --console:
          --method NAME            auto, light, balanced, records, strong or custom
                                   (default: the method selected in the window)
          --port NUMBER            Port of the proxy (default: 8881)
          --keep-settings          Do not change the proxy setting of the desktop
        """;

    public bool Background { get; private init; }
    public bool Connect { get; private init; }
    public bool Console { get; private init; }
    public ProfileId? Method { get; private init; }
    public int Port { get; private init; } = MnknEngine.DefaultPort;
    public bool KeepSettings { get; private init; }
    public bool Demo { get; private init; }
    public string? ScreenshotFolder { get; private init; }

    /// <summary>Returns null if the arguments are not understood or ask for help.</summary>
    public static LaunchArguments? Parse(string[] args)
    {
        var result = new LaunchArguments();
        for (var i = 0; i < args.Length; i++)
        {
            var value = i + 1 < args.Length ? args[i + 1] : null;
            switch (args[i])
            {
                case "--background":
                    result = result with { Background = true };
                    break;
                case "--connect":
                    result = result with { Connect = true };
                    break;
                case "--console":
                    result = result with { Console = true };
                    break;
                case "--keep-settings":
                    result = result with { KeepSettings = true };
                    break;
                case "--method" when !int.TryParse(value, out _) && Enum.TryParse<ProfileId>(value, ignoreCase: true, out var method):
                    result = result with { Method = method };
                    i++;
                    break;
                case "--port" when ushort.TryParse(value, out var port) && port > 0:
                    result = result with { Port = port };
                    i++;
                    break;
#if DEBUG
                case "--demo":
                    result = result with { Demo = true };
                    break;
                case "--screenshots" when value is not null:
                    result = result with { Demo = true, ScreenshotFolder = value };
                    i++;
                    break;
#endif
                default:
                    return null;
            }
        }
        return result;
    }
}
