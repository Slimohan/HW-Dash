## HW Dash 1.0.1

Fixes CPU temperature, power and clock readings not showing.

- The installer now installs the **PawnIO** sensor driver if it's missing or out of date. HW Dash's sensor library (LibreHardwareMonitor) needs it to read CPU temperatures, package power, core clocks and motherboard sensors.
- If the driver is missing, HW Dash shows a banner with an **Install driver** button that installs it and restarts the app.

**Install:** download and run `HWDash-Setup-1.0.1.exe` (Windows 10/11 x64, no .NET needed). Unsigned: if SmartScreen appears choose More info -> Run anyway.

SHA-256: `D938FFD348CD0D880086D218FEA0477A728F7327CD9B5A27699B453E587E2FA0`
