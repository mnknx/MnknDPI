using System.Windows;
using Forms = System.Windows.Forms;

namespace MnknDpi.App.Infrastructure;

public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();
    private readonly System.Drawing.Icon _onIcon = Load("app.ico");
    private readonly System.Drawing.Icon _offIcon = Load("app-off.ico");
    private readonly Forms.ToolStripMenuItem _open = new();
    private readonly Forms.ToolStripMenuItem _toggle = new();
    private readonly Forms.ToolStripMenuItem _exit = new();
    private bool _isOn;

    public TrayIcon(Action open, Action toggle, Action exit)
    {
        _open.Click += (_, _) => open();
        _open.Font = new System.Drawing.Font(_open.Font, System.Drawing.FontStyle.Bold);
        _toggle.Click += (_, _) => toggle();
        _exit.Click += (_, _) => exit();
        _icon.ContextMenuStrip = new Forms.ContextMenuStrip { Items = { _open, _toggle, new Forms.ToolStripSeparator(), _exit } };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                open();
        };
        _icon.BalloonTipClicked += (_, _) => open();
        Texts.Changed += Refresh;
        Refresh();
        _icon.Visible = true;
    }

    public void SetState(bool isOn)
    {
        _isOn = isOn;
        Refresh();
    }

    public void ShowHint() =>
        _icon.ShowBalloonTip(5000, "MnknDPI", Texts.Get("Tray.Hint"), Forms.ToolTipIcon.None);

    public void Dispose()
    {
        Texts.Changed -= Refresh;
        _icon.Visible = false;
        _icon.Dispose();
        _onIcon.Dispose();
        _offIcon.Dispose();
    }

    private void Refresh()
    {
        _icon.Icon = _isOn ? _onIcon : _offIcon;
        _icon.Text = $"MnknDPI – {Texts.Get(_isOn ? "Status.On" : "Status.Off")}";
        _open.Text = Texts.Get("Tray.Open");
        _toggle.Text = Texts.Get(_isOn ? "Tray.TurnOff" : "Tray.TurnOn");
        _exit.Text = Texts.Get("Tray.Exit");
    }

    private static System.Drawing.Icon Load(string name)
    {
        using var stream = Application.GetResourceStream(new Uri($"/MnknDPI;component/Assets/{name}", UriKind.Relative))!.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }
}
