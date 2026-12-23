# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

PcGraph is a small Windows Forms app (.NET Framework 4.8, x64, C#) that graphs hardware sensors to answer "why is my PC slow?". It is a public GPL-3.0 project. `README.md` describes the features and levels for users; update it when they change.

## Commands

Requires the .NET SDK 10 or later, and PowerShell 7 for `pack.ps1`.

```powershell
# Full verification: build with warnings as errors, test, check the notices, create dist/PcGraph-<version>.zip
pwsh ./pack.ps1

dotnet build PcGraph.sln
dotnet test PcGraph.sln

# One test, or one class with FullyQualifiedName~RulesTests
dotnet test PcGraph.sln --filter "FullyQualifiedName~RulesTests.ShortensDeviceNames"
```

- `pack.ps1` builds in Release. It fails with MSB3021 while PcGraph is running from `PcGraph/bin/Release/net48`; the Debug commands above still work.
- The app requires administrator rights. A terminal that isn't elevated can start it (UAC), but can't click, capture or close its window.

## Releases

Pushing a tag such as `v1.0.0` runs `.github/workflows/release.yml`, which runs `pack.ps1` and publishes the ZIP. The tag must match `<Version>` in `PcGraph.csproj`, so change and commit that first. To test the workflow without releasing, run it by hand: `gh workflow run release.yml`.

## Architecture

Data flows one way: `Reader` → `Rules` → `MainForm.Post` → `History` → `Graph`.

- **`Reader`** owns the LibreHardwareMonitor `Computer`. Open, Update and Close all happen on its one background thread. It discards the first reading of each device, because some values are about the time since the previous one. It updates each drive only once per 60 readings, on different seconds, because the library reads the drive's health each time and that can take over a second.
- **`Native`** reads RAM and drive use from Windows. The library's memory part takes over 2 seconds to open, so keep `IsMemoryEnabled` off.
- **`Rules`** is the sensor table: which sensor goes on which `Card`, at which `Level`, with which label and preferred color. To add or change a sensor, start here. It turns library hardware, and the values from `Native`, into `Reading`s. Everything after it is independent of the library.
- **`MainForm.Post`** moves each reading to the UI thread. `History`, `Graph` and `MainForm` are only used there, so there are no locks.
- **`History`** keeps the last 60 minutes of every line in a ring of rows, matched by `Reading.Key`. `Fill` turns a line into points, with averages and peaks for long time ranges. It also gives each line its color slot, unique within the card.
- **`Graph`** is one card: it paints the title and values itself, and hosts an OxyPlot `PlotView` below.
- **`Look`** holds the light and dark colors, and the Windows calls for the title bar and scrollbars. Controls read `Look.Current` when they paint, so don't store colors in constructors.

### Rules that span files

- All levels are always collected. The level and the time only filter what is drawn, so switching never loses history.
- `NaN` means a gap, never 0. Some sensors read 0 when nothing is connected or the PawnIO driver is missing: `HideZero` hides those lines until they read something else.
- The CPU and the first GPU keep the same color on every card, through fixed color slots in `Rules`. The four line colors of each theme were chosen so that every pair is distinguishable for color blind people. Check again if you change one.
- Nothing is drawn while the window is minimized.
- Sizes painted by hand are scaled with `DeviceDpi`. PerMonitorV2 is set in `App.config`, so `PcGraph.exe.config` must ship in the ZIP.

### Tests

The tests use `internal` members through `InternalsVisibleTo`, and `Fakes.cs` replaces the hardware. `FormTests` creates the real form, so its tests need `[STATestMethod]`. The Windows app mode is passed to `MainForm` as a function, so that tests can fake it.

## Project limits

- Stay on LibreHardwareMonitorLib 0.9.6 (no 0.9.7 prereleases) and OxyPlot.WindowsForms 2.2.0. Avoid other packages. `pack.ps1` fails if the DLLs in the output don't match `THIRD-PARTY-NOTICES.txt`.
- Never bundle or download the PawnIO driver. The app must work without it.
- Out of scope: tray icon, logging, fan control, installer, auto-update, and settings other than level, time and theme.
- Use short, simple names. The only personal data allowed in files is the GitHub handle `joaomariok`.
