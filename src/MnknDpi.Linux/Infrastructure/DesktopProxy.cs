using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

internal static class DesktopProxy
{
    public static ISystemProxy Create() =>
        new LinuxProxy(Path.Combine(SettingsStore.Folder, "original-proxy.json"), Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"));
}
