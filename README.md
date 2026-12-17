# Paro Tray

[Русский](docs/README.ru.md) · [Download the latest release](https://github.com/sappheirous/paro-tray/releases/latest) · [User guide](docs/usage.md) · [Changelog](CHANGELOG.md)

<img align="right" src="docs/images/menu.png" alt="Paro Tray settings for the active mouse profile" width="244">

**Paro Tray** shows the battery level of a **LAMZU Paro Aurora** mouse in the Windows notification area. Hover over the icon to see the active profile, DPI, performance mode and polling rate. Left-click or right-click to change settings.

![Battery and profile details](docs/images/hover.png)

### Getting started

1. Download `paro-tray.exe` from [Releases](https://github.com/sappheirous/paro-tray/releases/latest) and keep it in a permanent folder.
2. Run the file on Windows 10 or 11 with .NET Framework 4.8 or later. No installer or administrator privileges are required.
3. Look for the battery icon next to the clock. If Windows hides it, open **∧** and drag the icon onto the taskbar.

Enable **Show percentage** for a numeric indicator or **Start with Windows** to launch the app at sign-in. Both are off by default. Before moving or removing the executable, disable startup and select **Exit**.

<br clear="right">

## Mouse settings

The app communicates directly with the mouse over USB HID. It works offline. Clicking the battery row opens [LAMZU Aurora](https://www.lamzu.net/#/project/items) in your browser.

- Switch between three onboard profiles and select a DPI stage.
- Set the active stage to 100–30,000 DPI in steps of 50. Split axes can be adjusted independently.
- Change the performance mode, polling rate, debounce time, lift-off distance and sleep timer.
- Toggle Motion Sync, Ripple Control and Angle Snap.

Settings are written to the active profile. Wait for the new value to replace the ellipsis before making another change. If the menu shows **No signal**, wake the mouse and reopen the menu. A dim icon shows the last known reading.

See the [user guide](docs/usage.md) for details on menu options and icon colors.

## Compatibility

| Connection | USB ID | Hardware verification |
| --- | --- | --- |
| Paro 8K Receiver | `37B0:000E` | Battery, profile switching, reading and writing settings |
| USB data cable | `37B0:0007` | Detection and battery readings. Settings writes are untested |
| 1K receiver | `37B0:000D` | Implemented but untested on hardware |

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows. From the repository root, run

```powershell
.\build.cmd
```

The script restores packages from NuGet, builds the .NET Framework 4.8 Windows Forms app, runs the offline NUnit tests and writes `paro-tray.exe` and `SHA256SUMS.txt` to `artifacts\`. Only the EXE is needed to run the app.

The [solution](ParoTray.sln) includes the [app](src/ParoTray) and [NUnit tests](tests/ParoTray.Tests). For development and release instructions, see the [build guide](docs/build.md).

## License

[MIT](LICENSE). Paro Tray is an independent project with no affiliation to LAMZU.
