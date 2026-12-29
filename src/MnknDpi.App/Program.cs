using MnknDpi.App.Infrastructure;

namespace MnknDpi.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Decided before WPF is loaded, because the guard waits in the background and should stay small.
        if (args is [GuardedSystemProxy.RestoreArgument, .. var rest])
        {
            GuardedSystemProxy.RestoreAfterExit(rest is [var id] && int.TryParse(id, out var process) ? process : null);
            return;
        }
        App.Main();
    }
}
