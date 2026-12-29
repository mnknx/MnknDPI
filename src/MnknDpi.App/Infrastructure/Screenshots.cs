#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MnknDpi.App.ViewModels;
using MnknDpi.App.Views;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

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
                await Task.Delay(2500);
                await SaveAsync($"home-on-{theme}-{language}");
                foreach (var page in new[] { Page.Sites, Page.Programs, Page.Activity, Page.Settings })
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
