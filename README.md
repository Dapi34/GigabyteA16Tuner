# Gigabyte a16 Tuner

[Русская версия](README.ru.md)

A tiny, dependency-free Windows utility for **Gigabyte Gaming A16** laptops. It controls the fan mode, CPU power limits and a few system settings through the laptop's own WMI interface, without the heavy official suite.

> **Status: BETA, unofficial.** Tested only on **Gigabyte Gaming A16 3VH** (Ryzen 7 260 + RTX 5060 Laptop, BIOS FB0C). It may not work on other revisions or BIOS/EC versions. Use at your own risk. For full official functionality use GiMATE.

## Screenshots

| Cooling | Power & CPU | System |
|---|---|---|
| ![Cooling](docs/screenshots/new_cooling.png) | ![Power & CPU](docs/screenshots/power-cpu.png) | ![System](docs/screenshots/system.png) |

## Features

**Cooling**
- Live CPU / GPU temperature, fan RPM and fan duty bars
- Three modes: **Quiet**, **Turbo** (fans at about 6300 RPM) and **Auto** (stock BIOS/EC control)
- Safety fallback: in Quiet mode the app switches back to Auto if CPU or GPU gets hotter than your limit (50–85 °C), or if sensor data disappears
- Auto is restored when the app closes or crashes

**Power & CPU**
- Creates a custom Windows power plan (based on High performance) and selects it
- Max CPU clock separately for AC (plugged in) and battery (DC)
- Turbo Boost on/off
- Settings are saved and re-applied

**System**
- CPU, RAM, GPU(s), OS and BIOS info
- Display refresh rate switcher
- Autostart with Windows (scheduled task, highest privileges)

Also: dark UI, Russian / English switch, single instance, no installer.

## Requirements

- Windows 10 / 11 with .NET Framework 4.x (included in Windows)
- Administrator rights (the app asks for elevation itself)
- **The Gigabyte base driver / service that exposes the `GB_WMIACPI` WMI class**, see [DRIVER.md](DRIVER.md)

Without that driver the app shows `GB_WMIACPI not found`.

## Install

1. Install the Gigabyte base driver (see [DRIVER.md](DRIVER.md)).
2. Download `FanSwitch.exe` from [Releases](../../releases), or build it yourself (below).
3. Run it. Confirm the UAC prompt.

## Build from source

No Visual Studio needed. On Windows, run:

```bat
build.bat
```

which is equivalent to:

```bat
csc.exe /target:winexe /win32icon:app.ico /resource:app.ico,app.ico /resource:ico.png,ico.png /resource:github-light.png,github-light.png /r:System.Management.dll,System.Drawing.dll,System.Windows.Forms.dll FanSwitch.cs
```

## How it works

- Fans: calls `GB_WMIACPI_Get` / `GB_WMIACPI_Set` in `root\wmi` (`getCpuTemp`, `getGpuTemp1`, `getRpm1`, `getRpm2`, `SetFixedFanStatus`, `SetStepFanStatus`, `SetAutoFanStatus`)
- Power: standard `powercfg` (processor max frequency and boost mode)
- Display: Win32 `EnumDisplaySettings` / `ChangeDisplaySettingsEx`
- Settings: `HKCU\SOFTWARE\GigabyteA16Tuner`

## Disclaimer

Not affiliated with GIGABYTE. Forcing fan or power settings can affect temperatures, noise and battery life. The author is not responsible for any damage.

## Author

[Dapi34](https://github.com/Dapi34)
