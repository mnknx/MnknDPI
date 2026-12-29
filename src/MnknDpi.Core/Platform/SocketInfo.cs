using System.Net.Sockets;

namespace MnknDpi.Core.Platform;

internal static class SocketInfo
{
    private const int TcpInfo = unchecked((int)0xD8000027); // SIO_TCP_INFO
    private const int InfoSize = 88;                        // TCP_INFO_v0
    private const int BytesOutOffset = 48;

    /// <summary>
    /// The number of bytes Windows has really put on the network. Security software can accept data
    /// from a program and keep it, which the program cannot see in any other way.
    /// Null if the system cannot tell; there is no such software to look for outside Windows.
    /// </summary>
    public static ulong? BytesOut(Socket socket)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            var info = new byte[InfoSize];
            return socket.IOControl(TcpInfo, new byte[4], info) >= BytesOutOffset + sizeof(ulong)
                ? BitConverter.ToUInt64(info, BytesOutOffset)
                : null;
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
