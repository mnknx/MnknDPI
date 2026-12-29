#if DEBUG
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MnknDpi.App.ViewModels;
using MnknDpi.App.Views;
using MnknDpi.Core.Engine;
using MnknDpi.Core.Windows;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// With --demo the app runs without touching the Windows proxy setting or the internet:
/// example sites are "visited" through the real engine, and answered from here.
/// </summary>
internal sealed class DemoSite : ISystemProxy
{
    private static readonly string[] Hosts = ["example.com", "news.example.org", "cdn.example.net", "video.example.com", "example.org"];
    private readonly TcpListener _site = new(IPAddress.Loopback, 0);
    private MnknEngine? _engine;
    private CancellationTokenSource? _visits;

    public static MnknEngine CreateEngine()
    {
        var demo = new DemoSite();
        demo._site.Start();
        _ = demo.AnswerAsync();
        return demo._engine = new MnknEngine(demo, 0, (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]));
    }

    public void Apply(Uri script)
    {
        Restore();
        _visits = new CancellationTokenSource();
        _ = VisitAsync(new IPEndPoint(IPAddress.Loopback, script.Port), _visits.Token);
    }

    public void Restore() => _visits?.Cancel();

    private async Task AnswerAsync()
    {
        while (true)
        {
            using var socket = await _site.AcceptSocketAsync();
            await socket.ReceiveAsync(new byte[4096]);
            await socket.SendAsync("HTTP/1.1 204 No Content\r\n\r\n"u8.ToArray());
        }
    }

    private async Task VisitAsync(IPEndPoint proxy, CancellationToken cancellationToken)
    {
        for (var i = 0; !cancellationToken.IsCancellationRequested; i++)
        {
            await Task.Delay(i < 12 ? 60 : 1500, CancellationToken.None);
            using var client = new TcpClient();
            try
            {
                await client.ConnectAsync(proxy, cancellationToken);
                var url = $"http://{Hosts[i * 3 % Hosts.Length]}:{((IPEndPoint)_site.LocalEndpoint).Port}/";
                await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"GET {url} HTTP/1.1\r\n\r\n"), cancellationToken);
                await client.GetStream().CopyToAsync(Stream.Null, cancellationToken);
            }
            catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException)
            {
                // Turned off in the middle of a visit.
            }
        }
    }
}

/// <summary>Renders the documentation images: MnknDPI.exe --screenshots folder</summary>
internal static class Screenshots
{
    public static async Task TakeAsync(string folder, MainViewModel main, SettingsStore store)
    {
        Directory.CreateDirectory(folder);
        var window = new MainWindow { DataContext = main, ShowInTaskbar = false, Left = -5000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual };
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
        window.Show();

        store.Current.Sites = ["discord.com"];
        foreach (var language in new[] { "tr", "en" })
        {
            Texts.Apply(language);
            foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
            {
                ThemeManager.Apply(theme);
                main.Page = Page.Home;
                await SaveAsync($"home-off-{theme}-{language}");
                await main.Connection.TurnOnAsync();
                await Task.Delay(2500);
                await SaveAsync($"home-on-{theme}-{language}");
                foreach (var page in new[] { Page.Sites, Page.Activity, Page.Settings })
                {
                    main.Page = page;
                    await SaveAsync($"{page}-{theme}-{language}");
                }
                await main.Connection.TurnOffAsync();
            }
        }
        Application.Current.Shutdown();

        async Task SaveAsync(string name)
        {
            await Task.Delay(400);
            var content = (FrameworkElement)window.Content;
            const double scale = 1.5;
            var image = new RenderTargetBitmap((int)(content.ActualWidth * scale), (int)(content.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            image.Render(content);
            var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
            await using var file = File.Create(Path.Combine(folder, name.ToLowerInvariant() + ".png"));
            encoder.Save(file);
        }
    }
}
#endif
