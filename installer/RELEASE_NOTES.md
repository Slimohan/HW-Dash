## HW Dash 1.0.2

Fixes two wrong readings.

- **RAM card:** physical memory was being mixed up with virtual memory (RAM + page file), so a 32 GB PC could show about 64 GB and a wrong percentage. The card now shows real RAM in use and available, plus a separate virtual memory line.
- **False "critical" alerts:** drive and memory temperature *limit* entries (such as a drive's "Critical Temperature" of 87 C) were treated as live temperatures. They no longer count toward Hottest Sensor or the Status card, and no longer appear as stats on the cards.

**Install:** download and run `HWDash-Setup-1.0.2.exe` (Windows 10/11 x64, no .NET needed). It upgrades in place and keeps your settings. Unsigned: if SmartScreen appears choose More info -> Run anyway.

SHA-256: `3E31982538476412EC825B3FB35B539BF710EA4BD216416DCC70DE7C25482F48`