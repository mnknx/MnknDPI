using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using MnknDpi.Core.Proxy;
using MnknDpi.Core.Platform;

namespace MnknDpi.Core.Engine;

public enum EngineError
{
    /// <summary>The system did not let us open a local port.</summary>
    PortUnavailable,
    /// <summary>The system did not accept the proxy setting, or the original could not be saved.</summary>
    SettingRejected,
}

public sealed class EngineException(EngineError error, Exception inner) : Exception(error.ToString(), inner)
{
    public EngineError Error => error;
}

/// <summary>Runs the local proxy and points the system at it. Start and Stop may be called repeatedly.</summary>
/// <param name="resolve">Replaces the DNS server of the options.</param>
public sealed class MnknEngine(ISystemProxy systemProxy, int port = MnknEngine.DefaultPort, Resolve? resolve = null) : IDisposable
{
    public const int DefaultPort = 8881;

    private readonly Lock _gate = new();
    private MnknProxyServer? _server;
    private int _version;

    /// <summary>Raised on a pool thread when a request to a host was processed.</summary>
    public event Action<string>? HostProcessed;

    public StatisticsSnapshot Statistics => _server?.Statistics ?? default;
    public IPEndPoint? EndPoint => _server?.EndPoint;

    /// <inheritdoc cref="ISystemProxy.ReachesBrowsers"/>
    public bool ReachesBrowsers => systemProxy.ReachesBrowsers;

    /// <summary>Starts the bypass, or applies new options without interrupting open connections.</summary>
    /// <exception cref="EngineException">The bypass could not be started.</exception>
    public void Start(MnknOptions options)
    {
        lock (_gate)
        {
            try
            {
                if (_server is null)
                {
                    _server = new MnknProxyServer(options, port, resolve);
                    _server.HostProcessed += host => HostProcessed?.Invoke(host);
                }
                else
                {
                    _server.Apply(options);
                }
                // A new address makes programs load the script again.
                systemProxy.Apply(new Uri($"http://{_server.EndPoint}{AutoConfigScript.Path}?v={Environment.ProcessId}-{++_version}"));
            }
            catch (Exception exception) when (exception is SocketException or Win32Exception or IOException or UnauthorizedAccessException)
            {
                StopCore();
                throw new EngineException(exception is SocketException ? EngineError.PortUnavailable : EngineError.SettingRejected, exception);
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
            StopCore();
    }

    public void Dispose() => Stop();

    private void StopCore()
    {
        try
        {
            systemProxy.Restore();
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            // The backup is still there, so the next start tries again.
        }
        _server?.Dispose();
        _server = null;
    }
}
