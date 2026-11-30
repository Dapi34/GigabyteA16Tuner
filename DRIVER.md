# Base driver / service (required)

Gigabyte a16 Tuner does not talk to the hardware directly. It uses the WMI class **`GB_WMIACPI`** (namespace `root\wmi`), which is created by Gigabyte's own ACPI/WMI driver and notebook service. Without it the app shows `GB_WMIACPI not found`.

## 1. Check whether you already have it

Run in PowerShell:

```powershell
Get-CimInstance -Namespace root\wmi -ClassName GB_WMIACPI_Get
```

- Output with an instance: the driver is installed, you are ready.
- Error "Invalid class" / "Not found": install the driver (next step).

## 2. Install it

Get it only from Gigabyte:

1. Open the official support page for your model: <https://www.gigabyte.com/Laptop/GIGABYTE-GAMING-A16-3VH/support> (pick your exact model if it differs).
2. Download the Gigabyte notebook driver package / GiMATE package from the *Utility* and *Driver* sections.
3. Install the base service. In the package used for testing it was `GBT_NbSrv_26.07.29.02.exe` (Gigabyte NB service), installed together with the other base drivers of the package.
4. Reboot, then run the check from step 1 again.

You can keep GiMATE installed too, but do not run it at the same time as this tool: both write fan settings.

## Why the driver is not in this repository

The files are proprietary Gigabyte software, so they are not redistributed here. Download them from the official site.
