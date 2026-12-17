# Building and releasing Paro Tray

[Русский](build.ru.md) · [Back to the README](../README.md)

## Build on Windows

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to compile the project. The app itself runs on .NET Framework 4.8. The build downloads test dependencies and, if needed, .NET Framework reference assemblies from NuGet.

Run the build script from the repository root in PowerShell.

```powershell
.\build.cmd
```

The script finds the SDK on `PATH` or in `%USERPROFILE%\.dotnet`, builds [ParoTray.sln](../ParoTray.sln) in Release mode and runs the tests. If the tests pass, the script writes two files to `artifacts\`.

| File | Purpose |
| --- | --- |
| `paro-tray.exe` | Ready-to-run app with an embedded icon, manifest and license. |
| `SHA256SUMS.txt` | SHA-256 checksum for verifying the downloaded executable. |

Only one instance of Paro Tray can run per Windows session. Select **Exit** in the tray menu before launching another copy.

## Development

Open the solution in Visual Studio or run the commands below from the repository root. If you installed the SDK under your user account and `dotnet --list-sdks` shows no SDKs, add the installation directory to `PATH` for the current PowerShell session.

```powershell
$env:Path = "$HOME\.dotnet;$env:Path"
```

You can run the build, tests and formatting check separately.

```powershell
dotnet build ParoTray.sln -c Release
dotnet test ParoTray.sln -c Release --no-build
dotnet tool restore
dotnet csharpier check src tests
```

To apply the formatting, run `dotnet csharpier format src tests`. The [tool manifest](../.config/dotnet-tools.json) pins the CSharpier version.

## Testing

The default test suite runs without a mouse. It uses [SimulatedMouse](../tests/ParoTray.Tests/SimulatedMouse.cs) to test settings changes in memory. Menu tests cover several display scales and skip a scale if the menu cannot fit on the screen.

Two interactive tests run only when you select them by name. The first opens the hover card, menu and DPI editor on your desktop.

```powershell
dotnet test -c Release --filter "FullyQualifiedName~MenuAndHoverCardTransitions"
```

The second requires a connected, awake LAMZU Paro Aurora. It reads the battery level and profile settings without changing them.

```powershell
dotnet test -c Release --filter "FullyQualifiedName~ReadsProfileAndBatteryFromConnectedMouse"
```

## Publish a release

1. Set `Version` in [Directory.Build.props](../Directory.Build.props) to the new version, such as `1.0.1`. Update the changelog in [English](../CHANGELOG.md) and [Russian](CHANGELOG.ru.md).
2. Run `.\build.cmd`, commit the changes and push to `main`. Wait for the [GitHub Actions build](https://github.com/sappheirous/paro-tray/actions/workflows/build.yml) to pass.
3. Tag the commit that passed the checks and push the tag. This example uses version `1.0.1`.

   ```powershell
   git tag -a v1.0.1 -m "Paro Tray 1.0.1"
   git push origin v1.0.1
   ```

4. The [release workflow](../.github/workflows/build.yml) builds and tests the app on Windows and checks that the tag matches the executable version. After verifying the SHA-256 checksum, it creates a draft release with both files attached.
5. Open [Releases](https://github.com/sappheirous/paro-tray/releases), review the files, edit the release notes and select **Publish release**. GitHub adds the source archives automatically.
