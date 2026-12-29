using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using MnknDpi.Core.Platform;

namespace MnknDpi.App.Infrastructure;

/// <summary>
/// The icon in the panel. Some desktops do not show such icons; starting the app again brings the
/// window back there.
/// </summary>
internal sealed class Tray : IDisposable
{
    private readonly WindowIcon _onIcon = Load("app.png");
    private readonly WindowIcon _offIcon = Load("app-off.png");
    private readonly NativeMenuItem _open = new();
    private readonly NativeMenuItem _toggle = new();
    private readonly NativeMenuItem _exit = new();
    private readonly TrayIcon _icon;
    private bool _isOn;

    public Tray(Action open, Action toggle, Action exit)
    {
        _open.Click += (_, _) => open();
        _toggle.Click += (_, _) => toggle();
        _exit.Click += (_, _) => exit();
        _icon = new TrayIcon { Menu = new NativeMenu { Items = { _open, _toggle, new NativeMenuItemSeparator(), _exit } } };
        _icon.Clicked += (_, _) => open();
        Texts.Changed += Refresh;
        Refresh();
        TrayIcon.SetIcons(Application.Current!, [_icon]);
    }

    public static WindowIcon Load(string name) => new(AssetLoader.Open(new Uri($"avares://mnkndpi/Assets/{name}")));

    public void SetState(bool isOn)
    {
        _isOn = isOn;
        Refresh();
    }

    public static void ShowHint()
    {
        var text = Texts.Get("Tray.Hint");
        // Without this program there is simply no message.
        _ = Task.Run(() => SystemCommand.Run("notify-send", "--app-name=MnknDPI", "--icon=mnkndpi", "MnknDPI", text));
    }

    public void Dispose()
    {
        Texts.Changed -= Refresh;
        _icon.Dispose();
    }

    private void Refresh()
    {
        _icon.Icon = _isOn ? _onIcon : _offIcon;
        _icon.ToolTipText = $"MnknDPI – {Texts.Get(_isOn ? "Status.On" : "Status.Off")}";
        _open.Header = Texts.Get("Tray.Open");
        _toggle.Header = Texts.Get(_isOn ? "Tray.TurnOff" : "Tray.TurnOn");
        _exit.Header = Texts.Get("Tray.Exit");
    }
}
