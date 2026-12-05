# WMI and firmware requirements

At startup, Gigabyte a16 Tuner checks for the `GB_WMIACPI_Get` and
`GB_WMIACPI_Set` schemas in `root\wmi`. If the classes are missing, it
registers the method descriptions bundled with the app, using Windows'
`mofcomp.exe`. Existing fuller Gigabyte getter schemas are left intact.

This registration only tells Windows which ACPI-WMI methods to expose. It is
not a hardware driver and cannot add support missing from the laptop firmware.
Fan control, GPU mode and battery limit require a compatible Gigabyte A16 BIOS,
the Windows ACPI/WMI provider, and administrator permission. On another model
or BIOS revision, methods may be absent or behave differently.

## Verify WMI availability

After running the app once, check in PowerShell:

```powershell
Get-CimInstance -Namespace root\wmi -ClassName GB_WMIACPI_Get
```

If the class is still unavailable, install the base notebook driver/service
from the official support page for the exact laptop model, reboot, and check
again. The app cannot register firmware methods when the ACPI/WMI provider is
missing. Do not run GiMATE or another fan controller at the same time; both can
change fan settings.
