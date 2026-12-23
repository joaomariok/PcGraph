# PcGraph

> **PcGraph is now part of [PcTools](https://github.com/joaomariok/PcTools)**, one app that also cleans your disk. This repository is archived, and gets no more updates.

A small, light Windows app that graphs the most important hardware sensors. Its main purpose is to answer one question: *why is my PC slow?*

- One reading per second, with the last 60 minutes in memory.
- One card for each part of the PC, all with the same time range: 1, 5, 10, 30 or 60 minutes.
- The solid line is the average, and the lighter area above it shows the peaks. At 1 minute, the line shows every reading.
- RAM and GPU memory also show the amount in use, such as *21.2 of 31.8 GB*.
- Three levels of detail. Changing the level or the time never clears the history.
- Light and dark themes. **System** follows Windows.

## Levels

Each level adds to the previous one. Sensors that your PC doesn't have are not shown.

| Level | Sensors |
|---|---|
| Basic | CPU, RAM, GPU and drive use, download and upload |
| Medium | Busiest CPU core, GPU memory, CPU and GPU temperature |
| Full | GPU hot spot and drive temperature, CPU and GPU power, CPU and GPU clock, fans |

## Requirements

- Windows 10 version 1903 or later, or Windows 11, 64-bit
- Administrator rights, which the sensors need
- The PawnIO driver for some Medium and Full sensors, such as CPU temperature. Basic doesn't need it.

## Install

1. Download the ZIP from the [releases page](https://github.com/joaomariok/PcGraph/releases) and extract it to a folder.
2. Run `PcGraph.exe`.

The app isn't signed, so Windows may show a warning the first time. To continue, select **More info**, then **Run anyway**.

The last level, time and theme are saved in `settings.ini`, next to the app. To uninstall, delete the folder.

### PawnIO

If the driver is missing, the Medium and Full levels show an **Install PawnIO** button.

1. Select the button, or go to [pawnio.eu](https://pawnio.eu).
2. Download and install the driver.
3. Close PcGraph and open it again. It looks for the driver only when it starts.

## Good to know

PcGraph reads the temperature of each drive once per minute, because some drives are slow to answer. This can still keep hard drives from going to sleep while the app is open.

## Build

You need the [.NET SDK](https://dotnet.microsoft.com/download) 10 or later.

```powershell
dotnet build PcGraph.sln -c Release
dotnet test PcGraph.sln -c Release
```

To build, test and create the release ZIP in the `dist` folder, use PowerShell 7:

```powershell
pwsh ./pack.ps1
```

## License

PcGraph is licensed under the [GNU General Public License v3.0](LICENSE). The libraries in the release ZIP have their own licenses, listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Credits

- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) reads the sensors.
- [OxyPlot](https://github.com/oxyplot/oxyplot) draws the graphs.
- [PawnIO](https://pawnio.eu) gives access to the hardware.

Made by [@joaomariok](https://github.com/joaomariok).
