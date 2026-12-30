# ROCCAT Swarm Burst Switcher CLI

Switch the active profile of a **ROCCAT Burst Pro** mouse from the command line, as a
predictable alternative to the automatic profile switching in ROCCAT Swarm.

```console
> burstprofile
* 1 Desktop
  2 Gaming
  3 Office
  4 Default4
  5 Default5

> burstprofile gaming
2 Gaming
```

## Installation

Download `burstprofile.exe` from the [latest release](https://github.com/thojaw/roccat-swarm-burst-switcher-cli/releases/latest)
and put it in any folder in your `PATH`.

The executable is not code-signed, so Windows SmartScreen may show a warning.

## Usage

| Command | Effect |
| --- | --- |
| `burstprofile` | List all profiles (`*` = active) |
| `burstprofile 2` | Switch to a slot |
| `burstprofile gaming` | Switch to a profile by name (case-insensitive) |
| `burstprofile next` / `prev` | Switch to the next or previous slot |
| `burstprofile get` | Print the active profile |

The exit code is `0` on success and `1` on failure, so it works well in scripts, shortcuts and hotkeys.
For example, to use a profile only while a game is running:

```bat
burstprofile gaming
start /wait "" "C:\Games\Game.exe"
burstprofile desktop
```

### Shortcuts

Create a shortcut with a target like `C:\Tools\burstprofile.exe gaming` to switch with a double-click or a hotkey.
On Windows 11 24H2 or later, no console window appears. This also means that errors are not visible,
so try the command in a terminal first.

## Requirements

- Windows with .NET Framework 4.8 (included in Windows 11)
- ROCCAT Burst Pro (USB ID `1E7D:2DE1`), other models are not supported
- Profiles created in ROCCAT Swarm (tested with version 1.94)

Turn off automatic profile switching in Swarm, otherwise it may override your choice.

## Build

With a current [.NET SDK](https://dotnet.microsoft.com/download):

```console
dotnet build -c Release
```

The result is `bin\Release\net48\burstprofile.exe`.

## How it works

The mouse only holds the data of the active profile. Swarm keeps all five in
`%APPDATA%\ROCCAT\SWARM\setting\2DE1` and rewrites the mouse on every switch.
This tool does the same: it reads the current profiles from that file on each call,
so changes saved by Swarm are picked up automatically.

Profiles are sent as HID feature reports:

| Report | Content |
| --- | --- |
| `04` | Status of the last write: 1 = OK, 2 = error, 3 = busy |
| `05` | Active slot |
| `06` | DPI, lighting and other settings |
| `07` | Button assignments |
| `08` | Macro of a single button |

Macro buttons are implemented but have not been tested on a real device yet.

## Disclaimer

This is an unofficial project, not affiliated with ROCCAT or Turtle Beach. Use it at your own risk.

## License

[MIT](LICENSE)
