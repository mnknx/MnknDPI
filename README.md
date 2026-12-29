# MnknDPI

[Türkçe](README.tr.md)

A simple app for Windows and Linux against sites being blocked by deep packet inspection (DPI) or DNS. There is one switch. No driver, no administrator rights, no command line.

![MnknDPI home screen](docs/images/home-en.png)

## Features

- **One switch.** Turn it off and your previous settings are back.
- **Finds the method by itself.** If a connection is cut, it tries the next method and remembers what worked for that site.
- **Encrypts DNS queries** (DNS over HTTPS), so your provider cannot answer them with a wrong address.
- **You choose the sites:** all of them, only your list, or all except your list.
- **Opens programs through itself.** Some programs ignore the proxy setting of the system. Open them from the Programs page.
- **Runs in the tray**, and starts with the computer if you like. Light and dark themes. English, German, Russian and Turkish, chosen to match your system.

## Install

Download from the [Releases page](https://github.com/mnknx/MnknDPI/releases).

**Windows** (64-bit Windows 10 or 11)

1. Extract `MnknDPI-…-win-x64.zip` to a folder.
2. Open `MnknDPI.exe` and flip the switch.

**Ubuntu, Debian, Mint** (64-bit)

1. Install the package: `sudo apt install ./mnkndpi_…_amd64.deb`
2. Open MnknDPI from the application menu and flip the switch.

**Other Linux distributions** (64-bit)

1. Extract `MnknDPI-…-linux-x64.tar.gz`.
2. Run `./install.sh` in the folder. It installs for your user only; `./install.sh --remove` undoes it.

## What it covers

It works for programs that use the proxy setting of the system: Chrome, Edge, Opera and many desktop apps. In Firefox, choose “Use system proxy settings”. Restart a program that was already open, so that it notices the setting.

Some programs ignore the setting. Add them on the **Programs** page and open them there. MnknDPI then tells only that program about the proxy, through the variables `HTTPS_PROXY` and `HTTP_PROXY`. Many programs follow these, but not all. Close the program completely first, also its icon next to the clock.

Voice calls and the connection to game servers usually use UDP, which MnknDPI does not handle.

On Linux, the setting is changed on GNOME, Cinnamon, Unity, Budgie, Pantheon, Deepin and KDE Plasma. Firefox follows that setting on other desktops too, if the GNOME settings are installed. Chrome and similar browsers do not, for example on Xfce or LXQt. MnknDPI shows a guide on the home page there:

1. Close the browser completely.
2. Press **Open** next to its name in MnknDPI.
3. The sites you visit now appear on the Activity page.

To do it by hand, start the browser with the address from the Settings page:

```sh
google-chrome --proxy-pac-url=http://127.0.0.1:8881/mnkn.pac
```

Without a desktop, MnknDPI runs in the terminal. `mnkndpi --help` lists the options.

```sh
mnkndpi --console --method records
```

## Good to know

- **It is not a VPN.** It does not encrypt your traffic or hide your IP address, and it cannot open sites blocked by IP address.
- **It does not work against every filter.** Which method helps depends on your provider, and sometimes none does.
- **Antivirus software can undo the splitting.** Some products collect requests on your computer before sending them. MnknDPI notices this and tells you; excluding `MnknDPI.exe` from network traffic scanning may help. DNS blocks are not affected.
- **VPN and proxy programs** may change the same setting. Use one at a time.
- Following the rules that apply where you live is up to you.

## How it works

MnknDPI runs a small proxy on your own computer (`127.0.0.1`) and points the system at it with a configuration script. Your data does not go through anyone else's server. Programs that only know the classic proxy setting, such as the Discord updater, are pointed at it as well. If the app is killed on Windows, a small waiting copy of it restores your previous setting. On Linux, programs connect directly then, and the next start restores the setting.

Filters usually look at the site name in the first request of a connection. MnknDPI only changes how that request is sent, then copies data without touching it. HTTPS stays encrypted between your browser and the site.

| Technique | Light | Balanced | Record split | Strong |
| --- | :-: | :-: | :-: | :-: |
| Split the request into TCP segments, also in the middle of the site name | ✓ | ✓ | | ✓ |
| Let the pieces arrive in reverse order | | ✓ | | ✓ |
| Split the TLS record | | | ✓ | ✓ |

*Automatic* tries them from left to right.

## Development

Requires the .NET 10 SDK.

```powershell
dotnet build src/MnknDpi.App
dotnet test tests/MnknDpi.Core.Tests
dotnet run --project src/MnknDpi.App -- --demo     # Windows
dotnet run --project src/MnknDpi.Linux -- --demo   # Linux
```

`--demo` (Debug builds only) shows the interface with example sites, without changing the proxy setting. The Linux interface also runs on Windows this way.

- `src/MnknDpi.Core`: proxy, splitting methods, encrypted DNS, method search. Independent of the interface.
- `src/MnknDpi.App`: the Windows interface (WPF).
- `src/MnknDpi.Linux`: the Linux interface (Avalonia) and the terminal mode.
- `src/Shared`: view models, settings and translations of both. To add a language, translate `Shared/Strings/en.xaml` and `MnknDpi.Linux/Strings/en.xaml` and list it in `Texts.cs`.
- `packaging/linux`: builds the Linux packages and tests them.

When reporting a problem, please mention your system, your provider, your antivirus, the method you tried and your DNS choice.

## Credits and license

Thanks to [GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) and [ByeDPI](https://github.com/hufrea/byedpi), which made these techniques widely known. MnknDPI contains no code from them. The Linux interface uses [Avalonia](https://avaloniaui.net). [MIT](LICENSE) licensed.
