using System.ComponentModel;

namespace MnknDpi.Core.Platform;

/// <summary>The proxy setting that programs on this computer follow.</summary>
public interface ISystemProxy
{
    /// <summary>False if browsers on this desktop do not follow the setting and need to be told by hand.</summary>
    bool ReachesBrowsers => true;

    /// <summary>Points programs at the proxy that serves this script.</summary>
    /// <exception cref="Win32Exception">The system did not accept the setting.</exception>
    /// <exception cref="IOException">The system did not accept the setting, or the original could not be saved.</exception>
    void Apply(Uri script);

    /// <summary>Brings back the setting from before the first <see cref="Apply"/>, also after a crash. Does nothing otherwise.</summary>
    void Restore();
}
