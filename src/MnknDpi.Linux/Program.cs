using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using MnknDpi.App.Infrastructure;

namespace MnknDpi.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (LaunchArguments.Parse(args) is not { } arguments)
        {
            Console.WriteLine(LaunchArguments.Help);
            return args.Contains("--help") ? 0 : 2;
        }
        if (arguments.Console)
            return ConsoleMode.Run(arguments);

        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            Texts.Apply(Texts.System);
            Console.Error.WriteLine(Texts.Get("Console.NoDisplay"));
            return 1;
        }

        using var instance = arguments.Demo ? null : SingleInstance.Claim();
        // The copy that is already running shows its window.
        if (!arguments.Demo && instance is null)
            return 0;
        return AppBuilder.Configure(() => new App(arguments, instance))
            .UsePlatformDetect()
            .WithInterFont()
            .StartWithClassicDesktopLifetime([], ShutdownMode.OnExplicitShutdown);
    }

    /// <summary>
    /// Calls back when the system or a terminal asks the program to end, so that the proxy setting
    /// can be restored first.
    /// </summary>
    public static IDisposable OnTermination(Action stop)
    {
        PosixSignal[] signals = [PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP];
        var registrations = signals.Select(signal => PosixSignalRegistration.Create(signal, context =>
        {
            context.Cancel = true;
            stop();
        })).ToArray();
        return new Registrations(registrations);
    }

    private sealed class Registrations(IDisposable[] items) : IDisposable
    {
        public void Dispose()
        {
            foreach (var item in items)
                item.Dispose();
        }
    }
}
