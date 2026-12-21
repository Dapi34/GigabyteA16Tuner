# Gigabyte A16 Tuner v1.3

## Added

- Added an AMD CPU Control tab with STAPM, PPT Fast, PPT Slow, and temperature limit controls. Values can be changed with sliders or entered directly.
- Added separate AMD limit profiles for Quiet, Balanced, Auto, and Turbo cooling modes.
- Added an option to apply the selected AMD profile when the cooling mode changes.
- Added optional limit checking and restoration with a configurable interval from 5 to 300 seconds. A RyzenAdj error stops checks for the current session without clearing the saved preference.
- Added a separate AMD log window. The log is cleared hourly and on startup when its last update is over one hour old.
- Widened the main window and AMD controls for improved spacing.

## Where settings and files are stored

- AMD checkboxes and check interval: `%LOCALAPPDATA%\GigabyteA16Tuner\amd-settings.ini` (also mirrored to `HKCU\SOFTWARE\GigabyteA16Tuner`).
- AMD per-mode limit values and other application settings: `HKCU\SOFTWARE\GigabyteA16Tuner`.
- RyzenAdj executable: `%LOCALAPPDATA%\GigabyteA16Tuner\RyzenAdj\ryzenadj.exe`.
- AMD log: `%LOCALAPPDATA%\GigabyteA16Tuner\power-limits.log`.

## Notes

- Applying AMD power limits requires administrator rights and a compatible AMD laptop/SMU.
- RyzenAdj is downloaded from its GitHub release when first needed.
