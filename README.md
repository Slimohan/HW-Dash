# HW Dash

A clean, easy-to-read live hardware monitor for Windows, inspired by CPUID HWMonitor. Instead of one long tree of numbers, HW Dash gives you an at-a-glance dashboard of the critical components, and lets you drill into the full sensor data with one click.

**Website:** https://slimohan.github.io/HW-Dash/  ·  **Download:** [latest release](https://github.com/Slimohan/HW-Dash/releases/latest)

![Overview](docs/overview.png)

## Features

- **Overview dashboard**: one card per device (CPU, GPUs, memory, drives, network, battery, cooling) with a load/usage ring, headline temperature and key stats. Values turn amber/red as temperatures and loads climb.
- **Click any card** to open just that device's full sensor list. The **Hottest Sensor** card shows every temperature, hottest first; the **Status** card shows only sensors in the warning/critical range.
- **All sensors view**: every sensor with value, min, max, a usage bar and a history graph. Search by name or device, filter by sensor type.
- **Pin sensors** (star icon, or via Settings) to show them as live cards on the Overview.
- **Settings page**: choose which device cards and pinned sensors appear on the Overview.
- °C / °F, refresh rate (0.5-10 s), always-on-top, pause, reset min/max, and **record to CSV**.

![Hottest sensors](docs/hottest.png)
![Settings](docs/settings.png)

## Install

Download `HWDash-Setup-x.y.z.exe` from the [Releases](../../releases) page and run it. It is self-contained; no .NET install is needed. Windows 10/11, 64-bit.

HW Dash asks for administrator rights at launch (like HWMonitor) because CPU temperatures, voltages and fan speeds are read through a hardware driver. If you decline it still runs, with limited data.

CPU temperatures, power, clocks and motherboard sensors also need the free [PawnIO](https://pawnio.eu/) driver. The installer sets it up for you; if it's ever missing, HW Dash shows a banner with an **Install driver** button.

> The installer is not code-signed, so Windows SmartScreen may show "Windows protected your PC". Choose **More info -> Run anyway**. Some antivirus tools may also flag hardware-monitoring drivers; this is common for this type of software.

## Build from source

Requires the .NET 10 SDK on Windows.

```powershell
dotnet build HWDash -c Release
dotnet run --project HWDash            # add -- --no-elevate to skip the admin prompt
```

Build the installer (requires [Inno Setup](https://jrsoftware.org/isinfo.php)):

```powershell
powershell -ExecutionPolicy Bypass -File installer\get-pawnio.ps1
dotnet publish HWDash -c Release -r win-x64 --self-contained true -o publish-sc
iscc installer\HWDash.iss
```

Developer flag: `HWDash.exe --no-elevate --screenshot out.png [--page 0|1|2] [--open hottest|status|tile0]` renders the window to a PNG and exits.

## License

HW Dash is released under the [GNU General Public License v3.0](LICENSE).

## Credits

Sensor access is provided by [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0). HW Dash is an independent project and is not affiliated with CPUID or HWMonitor.