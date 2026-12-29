namespace MnknDpi.Core.Tests;

/// <summary>A test of something that only Windows has.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() => Skip = OperatingSystem.IsWindows() ? null : "Needs Windows.";
}

/// <summary>A test that uses the settings program of a Linux desktop.</summary>
public sealed class GnomeFactAttribute : FactAttribute
{
    public GnomeFactAttribute() => Skip = Platform.SystemCommand.Run("gsettings", "get", "org.gnome.system.proxy", "mode") is null ? "Needs gsettings." : null;
}
