# Gigabyte a16 Tuner

[English version](README.md)

Маленькая утилита для ноутбуков **Gigabyte Gaming A16**, без установщика и сторонних зависимостей. Управляет режимом вентиляторов, лимитами процессора и некоторыми системными настройками через штатный WMI-интерфейс ноутбука, без тяжёлого официального ПО.

> **Статус: BETA, неофициальная.** Проверено только на **Gigabyte Gaming A16 3VH** (Ryzen 7 260 + RTX 5060 Laptop, BIOS FB0C). На других ревизиях и версиях BIOS/EC может не работать. Используйте на свой риск. Полный официальный функционал даёт GiMATE.

## Скриншоты

| Охлаждение | Питание и ЦП | Система |
|---|---|---|
| ![Охлаждение](docs/screenshots/cooling.png) | ![Питание и ЦП](docs/screenshots/power-cpu.png) | ![Система](docs/screenshots/system.png) |

## Возможности

**Охлаждение**
- Температура CPU / GPU, обороты вентиляторов и шкалы нагрузки в реальном времени
- Три режима: **Тихий**, **Турбо** (около 6300 RPM) и **Auto** (штатное управление BIOS/EC)
- Защита: в тихом режиме программа возвращает Auto, если CPU или GPU нагрелись выше вашего порога (50–85 °C) или пропали данные датчиков
- Auto восстанавливается при закрытии или падении программы

**Питание и ЦП**
- Создаёт свою схему электропитания Windows (на базе «Высокая производительность») и включает её
- Максимальная частота ЦП отдельно для сети (AC) и батареи (DC)
- Turbo Boost вкл/выкл
- Настройки сохраняются и применяются заново

**Система**
- Информация о CPU, RAM, GPU, ОС и BIOS
- Переключение частоты обновления экрана
- Автозапуск с Windows (задача планировщика с высшими правами)

Ещё: тёмный интерфейс, переключатель RU / EN, один экземпляр программы.

## Требования

- Windows 10 / 11 с .NET Framework 4.x (входит в Windows)
- Права администратора (программа сама запросит повышение)
- **Базовый драйвер / сервис Gigabyte, который создаёт WMI-класс `GB_WMIACPI`**, см. [DRIVER.md](DRIVER.md)

Без него в программе будет надпись `GB_WMIACPI не найден`.

## Установка

1. Установите базовый драйвер Gigabyte (см. [DRIVER.md](DRIVER.md)).
2. Скачайте `FanSwitch.exe` из [Releases](../../releases) или соберите сами (ниже).
3. Запустите и подтвердите запрос UAC.

## Сборка из исходников

Visual Studio не нужна. В Windows запустите:

```bat
build.bat
```

Это то же самое, что:

```bat
csc.exe /target:winexe /win32icon:app.ico /resource:app.ico,app.ico /resource:ico.png,ico.png /resource:github-light.png,github-light.png /r:System.Management.dll,System.Drawing.dll,System.Windows.Forms.dll FanSwitch.cs
```

## Как это работает

- Вентиляторы: методы `GB_WMIACPI_Get` / `GB_WMIACPI_Set` в `root\wmi` (`getCpuTemp`, `getGpuTemp1`, `getRpm1`, `getRpm2`, `SetFixedFanStatus`, `SetStepFanStatus`, `SetAutoFanStatus`)
- Питание: стандартный `powercfg` (макс. частота процессора и режим boost)
- Экран: Win32 `EnumDisplaySettings` / `ChangeDisplaySettingsEx`
- Настройки: `HKCU\SOFTWARE\GigabyteA16Tuner`

## Отказ от ответственности

Проект не связан с GIGABYTE. Принудительное управление вентиляторами и питанием влияет на температуры, шум и время работы от батареи. Автор не отвечает за возможный ущерб.

## Автор

[Dapi34](https://github.com/Dapi34)
