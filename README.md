# Gigabyte A16 Tuner

Unofficial Windows utility for Gigabyte Gaming A16 laptops. Control cooling, CPU power, graphics mode, charge limit, and keyboard lighting from one lightweight app.

Неофициальная утилита для ноутбуков Gigabyte Gaming A16. Управление охлаждением, питанием процессора, режимом графики, лимитом заряда и подсветкой клавиатуры.

![Gigabyte A16 Tuner — Cooling tab](docs/screenshots/cooling.png)

## English

### Features

- **Cooling:** Quiet, Balanced, Auto, and Turbo presets with live CPU/GPU temperatures and fan RPM.
- **Power & CPU:** separate CPU frequency limits for AC and battery, Turbo Boost control, and Windows power profiles.
- **Device:** Hybrid / NVIDIA-only MUX mode for the next boot, battery charge limit, and optional MSI Afterburner profile per cooling preset.
- **Keyboard:** color and brightness controls, rainbow effect, lights off, and built-in firmware mode on supported HID LampArray keyboards.
- **System:** hardware and storage details, battery information, display refresh rate, Windows autostart, tray controls, and color themes.
- Russian and English interface; settings are saved between launches.

### Requirements

- Windows 10 or 11 and administrator permission.
- Compatible Gigabyte Gaming A16 firmware with a working ACPI/WMI interface.
- MSI Afterburner is only needed for its optional GPU profiles.

The app registers missing `GB_WMIACPI` WMI schemas on startup. This adds method descriptions to Windows; it does not install or replace Gigabyte drivers and does not modify the BIOS. Hardware controls depend on methods exposed by the laptop firmware. See [WMI and firmware notes](DRIVER.md).

### Run or build

Run the single-file portable `GigabyteA16Tuner.exe` and approve the Windows administrator prompt. To build from source, install the .NET SDK, keep the `.mof` files and image assets beside `build.bat`, then run:

```bat
build.bat
```

The portable executable is created at `portable\GigabyteA16Tuner.exe`. Icons and WMI schemas are embedded in the executable; no sidecar asset files or installer are needed.

## Русская версия

### Возможности

- **Охлаждение:** режимы «Тихий», «Баланс», «Авто» и «Турбо», температура CPU/GPU и обороты вентиляторов в реальном времени.
- **Питание и ЦП:** отдельные лимиты частоты процессора от сети и батареи, управление Turbo Boost и схемами питания Windows.
- **Устройство:** режим MUX «Гибридный / Только NVIDIA» для следующей загрузки, ограничение заряда батареи и необязательный профиль MSI Afterburner для каждого режима охлаждения.
- **Клавиатура:** выбор цвета и яркости подсветки, эффект радуги, выключение света и встроенный режим клавиатуры на совместимых HID LampArray устройствах.
- **Система:** сведения об оборудовании и дисках, информация о батарее, частота обновления экрана, автозапуск Windows, управление из трея и цветовые темы.
- Русский и английский интерфейс; настройки сохраняются между запусками.

### Требования

- Windows 10 или 11 и права администратора.
- Совместимая прошивка Gigabyte Gaming A16 с работающим интерфейсом ACPI/WMI.
- MSI Afterburner нужен только для необязательной загрузки его профилей видеокарты.

При запуске программа регистрирует недостающие WMI-схемы `GB_WMIACPI`. Это добавляет в Windows описания методов, но не устанавливает и не заменяет драйверы Gigabyte и не меняет BIOS. Работа управления зависит от методов, предоставляемых прошивкой ноутбука. Подробности — в [заметках об WMI и прошивке](DRIVER.md).

### Запуск и сборка

Запусти `GigabyteA16Tuner.exe` и подтверди запрос Windows на права администратора. Для сборки исходников установи .NET SDK, оставь `.mof`-файлы и графические ресурсы рядом с `build.bat`, затем запусти:

```bat
build.bat
```

После сборки portable-файл находится в `portable\GigabyteA16Tuner.exe`. Иконки и WMI-схемы встроены в exe, отдельные файлы ресурсов и установщик не нужны.

## Credits and license

Created by [Dapi34](https://github.com/Dapi34). Not affiliated with GIGABYTE. The project is distributed under the MIT License. Third-party MIT notices are included in `THIRD-PARTY-MIT-LICENSE.txt`.
