# MnknDPI

[Türkçe](README.tr.md)

A simple Windows app against sites being blocked by deep packet inspection (DPI) or DNS. There is one switch. No driver, no administrator rights, no command line.

![MnknDPI home screen](docs/images/home-en.png)

## Features

- **One switch.** Turn it off and your previous settings are back.
- **Finds the method by itself.** If a connection is cut, it tries the next method and remembers what worked for that site.
- **Encrypts DNS queries** (DNS over HTTPS), so your provider cannot answer them with a wrong address.
- **You choose the sites:** all of them, only your list, or all except your list.
- **Runs in the tray**, and starts with Windows if you like. Light and dark themes. English, German, Russian and Turkish, chosen to match Windows.

## Install

1. Download `MnknDPI-…-win-x64.zip` from the Releases page and extract it to a folder.
2. Open `MnknDPI.exe` and flip the switch.

Needs 64-bit Windows 10 or 11.

## What it covers

It works for programs that use the Windows proxy setting: Chrome, Edge, Opera and many desktop apps. In Firefox, choose “Use system proxy settings”. Programs that ignore the setting, most games, and voice calls (UDP) are not covered. Restart a program that was already open, so that it notices the setting.

## Good to know

- **It is not a VPN.** It does not encrypt your traffic or hide your IP address, and it cannot open sites blocked by IP address.
- **It does not work against every filter.** Which method helps depends on your provider, and sometimes none does.
- **Antivirus software can undo the splitting.** Some products collect requests on your computer before sending them. MnknDPI notices this and tells you; excluding `MnknDPI.exe` from network traffic scanning may help. DNS blocks are not affected.
- **VPN and proxy programs** may change the same Windows setting. Use one at a time.
- Following the rules that apply where you live is up to you.

## How it works

MnknDPI runs a small proxy on your own computer (`127.0.0.1`) and points Windows at it with a configuration script. Your data does not go through anyone else's server. Programs that only know the classic proxy setting, such as the Discord updater, are pointed at it as well. If the app is killed, a small waiting copy of it restores your previous setting.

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
dotnet run --project src/MnknDpi.App -- --demo
```

`--demo` (Debug builds only) shows the interface with example sites, without changing the Windows proxy setting.

- `src/MnknDpi.Core`: proxy, splitting methods, encrypted DNS, method search. Independent of the interface.
- `src/MnknDpi.App`: the WPF interface. To add a language, translate `Strings/en.xaml` and list it in `Texts.cs`.

When reporting a problem, please mention your provider, your antivirus, the method you tried and your DNS choice.

## Credits and license

Thanks to [GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) and [ByeDPI](https://github.com/hufrea/byedpi), which made these techniques widely known. MnknDPI contains no code from them. [MIT](LICENSE) licensed.
