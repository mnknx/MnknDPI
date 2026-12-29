#if DEBUG
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using MnknDpi.App.ViewModels;
using MnknDpi.App.Views;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

/// <summary>Renders every page: mnkndpi --screenshots folder</summary>
internal static class Screenshots
{
    public static async Task TakeAsync(string folder, MainViewModel main, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Directory.CreateDirectory(folder);
        var window = new MainWindow { DataContext = main, ShowInTaskbar = false };
        window.Show();
        foreach (var program in new[] { "Roblox Player", "Steam" })
            main.Programs.AddCommand.Execute(new ProgramEntry(program, program));
        foreach (var (language, _) in Texts.Languages)
        {
            Texts.Apply(language);
            foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
            {
                ThemeManager.Apply(theme);
                main.Page = Page.Home;
                await SaveAsync($"home-off-{theme}-{language}");
                await main.Connection.TurnOnAsync();
                await Task.Delay(1500);
                await SaveAsync($"home-on-{theme}-{language}");
                foreach (var page in new[] { Page.Sites, Page.Programs, Page.Activity, Page.Settings })
                {
                    main.Page = page;
                    await SaveAsync($"{page}-{theme}-{language}");
                }
                await main.Connection.TurnOffAsync();
            }
        }
        desktop.Shutdown();

        async Task SaveAsync(string name)
        {
            await Task.Delay(400);
            const double scale = 1.5;
            var size = PixelSize.FromSize(window.ClientSize, scale);
            using var image = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
            image.Render(window);
            image.Save(Path.Combine(folder, name.ToLowerInvariant() + ".png"));
        }
    }
}
#endif
