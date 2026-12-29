#if DEBUG
using System.Net;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

/// <summary>Example programs for --demo. Nothing is opened.</summary>
internal sealed class DemoPrograms : IProgramCatalog
{
    private static readonly string[] Names = ["Blender", "Discord", "Epic Games Launcher", "GIMP", "Minecraft Launcher", "Roblox Player", "Spotify", "Steam", "Telegram", "VLC"];

    public IReadOnlyList<ProgramEntry> FindInstalled() => [.. Names.Select(n => new ProgramEntry(n, n))];
    public IReadOnlyList<ProgramEntry> FindBrowsers() => [new("Firefox", "Firefox"), new("Google Chrome", "Google Chrome")];
    public ProgramEntry? Describe(string path) => new(System.IO.Path.GetFileNameWithoutExtension(path), path);
    public ProgramStart Open(string path, IPEndPoint proxy) => path == "Discord" ? ProgramStart.AlreadyRunning : ProgramStart.Started;
}
#endif
