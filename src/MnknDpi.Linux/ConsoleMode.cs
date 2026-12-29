using MnknDpi.App.Infrastructure;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Platform;
using MnknDpi.Core.Proxy;

namespace MnknDpi.App;

/// <summary>Runs the engine in a terminal or as a service, for computers without a desktop.</summary>
internal static class ConsoleMode
{
    public static int Run(LaunchArguments arguments)
    {
        var settings = SettingsStore.Load().Current;
        Texts.Apply(settings.Language);
        using var instance = SingleInstance.Claim();
        if (instance is null)
        {
            Console.Error.WriteLine(Texts.Get("Error.AlreadyRunning"));
            return 1;
        }

        settings.Profile = arguments.Method ?? settings.Profile;
        using var stop = new ManualResetEventSlim();
        using var termination = Program.OnTermination(stop.Set);
        using var engine = new MnknEngine(arguments.KeepSettings ? new UnchangedProxy() : DesktopProxy.Create(), arguments.Port);
        try
        {
            engine.Start(settings.ToMnknOptions());
        }
        catch (EngineException exception)
        {
            Console.Error.WriteLine(Texts.Get("Error." + exception.Error));
            return 1;
        }

        Console.WriteLine(Texts.Format("Console.On", $"http://{engine.EndPoint}"));
        Console.WriteLine(Texts.Format("Console.Script", $"http://{engine.EndPoint}{AutoConfigScript.Path}"));
        if (!engine.ReachesBrowsers)
            Console.WriteLine(Texts.Get("Console.Manual"));
        Console.WriteLine(Texts.Get("Console.Stop"));
        stop.Wait();
        return 0;
    }

    private sealed class UnchangedProxy : ISystemProxy
    {
        public bool ReachesBrowsers => false;
        public void Apply(Uri script) { }
        public void Restore() { }
    }
}
