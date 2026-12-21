using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.IO.Compression;
using System.Windows.Forms;
using Microsoft.Win32;

// Gigabyte a16 Tuner — компактная утилита управления охлаждением, питанием и системой.
// Встроенные ресурсы: app.ico, ico.png, github-light.png, cpu-tower.png, gpu.png (csc /resource:...).
class FanSwitch : Form
{
    const string GuidHighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    const string GuidBalanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    const string GuidCustomPlan = "a1a1a1a1-b2b2-c3c3-d4d4-e5e5e5e50001";
    const string SubProcessor = "54533251-82be-4824-96c1-47b60b740d00";
    const string SettingFreqMax = "75b0ae3f-bce0-45a7-8c89-c9611c25e100";
    const string SettingBoostMode = "be337238-0d82-4146-a960-4f3749d470c7";
    const string GitHubUrl = "https://github.com/Dapi34";
    const string AppRegKey = @"SOFTWARE\GigabyteA16Tuner";
    const string AppRegName = "GigabyteA16Tuner";

    struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int sz);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS m);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr lParam);

    static FanSwitch instance;
    ManagementObject getObj, setObj;
    ToolTip toolTip;
    NotifyIcon trayIcon;
    ContextMenuStrip trayMenu;
    ToolStripMenuItem trayOpenItem, trayExitItem;
    System.Windows.Forms.Timer timer;

    Label titleLabel, cpuLabel, gpuLabel, warnLabel;
    Label planLabel, acFreqTitle, acFreqDesc, dcFreqTitle, dcFreqDesc, powerStatusLabel;
    Label dispResTitle, dispResValue, dispHzTitle, sysStatusLabel;
    Label batteryInfoLabel;
    RoundedButton infoBtn, langBtn, ghBtn, tabFansBtn, tabPowerBtn, tabSysBtn, tabHwBtn, tabKeyboardBtn, tabAmdBtn;
    RoundedButton quietBtn, balanceBtn, turboBtn, autoBtn, createPlanBtn, applyPowerBtn, startupBtn, themeBtn;
    PictureBox cpuIconBox, gpuIconBox;
    GlassBar cpuDutyBar, gpuDutyBar;
    InlineNumericBadge acFreqBadge, dcFreqBadge;
    ModernSlider acFreqSlider, dcFreqSlider;
    GlassComboBox planCombo, hzCombo;
    CheckBox boostCheck;
    Panel fansPanel, powerPanel, sysPanel, hwPanel, keyboardPanel, amdPanel;
    GlassComboBox amdProfileCombo;
    ModernSlider[] amdSliders = new ModernSlider[4];
    InlineNumericBadge[] amdInputs = new InlineNumericBadge[4];
    InlineNumericBadge amdIntervalInput;
    CheckBox amdBindCheck, amdWatchCheck;
    RoundedButton amdApplyButton, amdLogButton;
    Label amdProfileLabel, amdNoteLabel, amdIntervalLabel;
    AmdLogForm amdLogForm;
    System.Windows.Forms.Timer amdWatchTimer;
    System.Windows.Forms.Timer amdLogResetTimer;
    bool amdLoading, amdBusy;
    int amdLoadedProfileIndex = 0;
    int[] amdQuiet = new[] { 35, 45, 35, 90 }, amdBalance = new[] { 45, 55, 45, 90 }, amdAuto = new[] { 45, 55, 45, 90 }, amdTurbo = new[] { 55, 65, 55, 90 };
    int amdHeight;
    string amdLogPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GigabyteA16Tuner", "power-limits.log");
    Label hwChargeStatus;
    RoundedPanel gpuDeviceCard, chargeDeviceCard, afterburnerCard;
    bool gpuControlHidden, chargeControlHidden;
    RoundedButton gpuHybridBtn, gpuDiscreteBtn, charge60Btn, charge80Btn, charge100Btn;
    CheckBox afterburnerCheck;
    InlineNumericBadge afterburnerQuietProfile, afterburnerBalanceProfile, afterburnerAutoProfile, afterburnerTurboProfile;
    Label afterburnerStatus;
    ModernSlider keyboardBrightness;
    CheckBox keyboardRainbow;
    Label keyboardStatus, keyboardPercent;
    RoundedButton keyboardCustomBtn, keyboardOffBtn, keyboardFirmwareBtn;
    Color keyboardColor = Color.White;
    bool keyboardAvailable;
    string afterburnerExe = "";
    bool afterburnerEnabled; int afterburnerQuiet = 1, afterburnerBalance = 2, afterburnerAuto = 3, afterburnerTurbo = 4;

    string lang = "ru", mode = "none", note = "", startMode = "balance";
    string lastPowerStatusKey = "", lastSysStatusKey = "";
    int lastPowerVal1, lastPowerVal2, lastSysVal;
    DateTime reapplyAt = DateTime.MinValue;
    int detectedMaxCpuMhz = 5400;
    int fansHeight, powerHeight, sysHeight, hwHeight, keyboardHeight;
    bool startupEnabled, applyingPower, hiddenToTray;
    int themeIndex;
    Color customAccent = Color.FromArgb(128, 209, 242);
    string currentTab = "fans";

    string laptopModelInfo = "Unknown model", cpuNameInfo = "Unknown CPU", ramInfo = "Unknown RAM", osInfo = "Windows", biosInfo = "Unknown BIOS";
    string diskInfo = "", thermalInfo = "", batteryInfo = "";
    int batteryCharge = -1, batteryCycles = -1, batteryWear = -1;
    List<string> gpuListInfo = new List<string>();
    List<int> availableHzList = new List<int>();

    static Color BgBase = Color.FromArgb(19, 23, 34);
    static Color BgCard = Color.FromArgb(218, 27, 35, 51);
    static Color BgPill = Color.FromArgb(190, 22, 29, 43);
    static Color BgCtrl = Color.FromArgb(185, 34, 44, 63);
    static Color BorderSoft = Color.FromArgb(58, 91, 112, 142);
    static Color DeepNavy = Color.FromArgb(230, 25, 55, 132);
    static Color SoftSky = Color.FromArgb(128, 209, 242);
    static Color SoftMint = Color.FromArgb(94, 204, 172);
    static Color SoftCoral = Color.FromArgb(214, 86, 94);

    static readonly Dictionary<string, Dictionary<string, string>> I18n = new Dictionary<string, Dictionary<string, string>>
    {
        ["ru"] = new Dictionary<string, string>
        {
            ["title"] = "Gigabyte a16 Tuner", ["tab_amd"] = "Упр. ЦП",
            ["tab_fans"] = "Охлаждение", ["tab_power"] = "Питание и ЦП", ["tab_sys"] = "Система",
            ["quiet"] = "\u0422\u0438\u0445\u0438\u0439", ["balance"] = "\u0411\u0430\u043B\u0430\u043D\u0441", ["turbo"] = "\u0422\u0443\u0440\u0431\u043E", ["auto"] = "\u0410\u0432\u0442\u043E",
            ["tip_info"] = "О программе", ["tip_gh"] = "GitHub автора",
            ["tip_quiet"] = "\u0422\u0438\u0445\u0438\u0439 \u0440\u0435\u0436\u0438\u043C, \u0434\u043E ~3500 RPM.",
            ["tip_balance"] = "\u0421\u0431\u0430\u043B\u0430\u043D\u0441\u0438\u0440\u043E\u0432\u0430\u043D\u043D\u044B\u0439 \u0440\u0435\u0436\u0438\u043C, \u0434\u043E ~4900 RPM.",
            ["tip_turbo"] = "\u041C\u0430\u043A\u0441\u0438\u043C\u0430\u043B\u044C\u043D\u043E\u0435 \u043E\u0445\u043B\u0430\u0436\u0434\u0435\u043D\u0438\u0435, \u0434\u043E ~6300 RPM.",
            ["tip_auto"] = "\u0410\u0432\u0442\u043E\u0443\u043F\u0440\u0430\u0432\u043B\u0435\u043D\u0438\u0435 BIOS/EC.",
            ["tip_boost"] = "Динамический авторазгон процессора.",
            ["tip_freq"] = "Кликните по значению для прямого ввода и нажмите Enter.",
            ["wmi_missing"] = "GB_WMIACPI не найден", ["gigabyte_only"] = "(только ноутбуки Gigabyte)",
            ["wmi_err"] = "Ошибка записи WMI",
            ["err_dialog"] = "Ошибка: {0}",
            ["info_title"] = "О программе — Gigabyte a16 Tuner",
            ["info_body"] = "Gigabyte a16 Tuner — лёгкая неофициальная утилита (BETA).\n\n• Работа не гарантируется на всех ревизиях и версиях BIOS/EC.\n• Исходный код открыт.\n• Для полного официального функционала используйте GiMATE.",
            ["plan_lbl"] = "Схема:", ["plan_custom"] = "Свой профиль (A16 Custom)",
            ["plan_high"] = "Высокая производительность", ["plan_bal"] = "Сбалансированная",
            ["create_plan"] = "Создать и выбрать свой профиль",
            ["boost_lbl"] = "Turbo Boost (авторазгон ЦП)",
            ["ac_freq"] = "Макс. частота от сети (AC)", ["ac_desc"] = "Кликните по МГц справа для ввода с клавиатуры",
            ["dc_freq"] = "Макс. частота от батареи (DC)", ["dc_desc"] = "Кликните по МГц справа для ввода с клавиатуры",
            ["apply_power"] = "Применить настройки питания",
            ["plan_created"] = "Свой профиль создан и активирован.",
            ["power_applied"] = "Применено и сохранено: {0} МГц (AC) / {1} МГц (DC).",
            ["power_err"] = "Ошибка powercfg (нужны права админа).",
            ["theme_btn"] = "\u0426\u0432\u0435\u0442\u043E\u0432\u0430\u044F \u0442\u0435\u043C\u0430",
            ["sys_temp"] = "\u0422\u0435\u043C\u043F\u0435\u0440\u0430\u0442\u0443\u0440\u044B Windows (ACPI)", ["sys_disks"] = "\u0424\u0438\u0437\u0438\u0447\u0435\u0441\u043A\u0438\u0435 \u0434\u0438\u0441\u043A\u0438", ["sys_battery"] = "\u0410\u043A\u043A\u0443\u043C\u0443\u043B\u044F\u0442\u043E\u0440",
            ["hw_model"] = "\u041C\u043E\u0434\u0435\u043B\u044C \u043D\u043E\u0443\u0442\u0431\u0443\u043A\u0430", ["hw_cpu"] = "Процессор (CPU)", ["hw_ram"] = "Память (RAM)", ["hw_gpu"] = "Видеокарты (GPU)",
            ["hw_os"] = "Операционная система", ["hw_bios"] = "BIOS / Прошивка",
            ["disp_res"] = "Разрешение экрана", ["disp_hz"] = "Частота обновления:",
            ["hz_applied"] = "Частота обновления: {0} Гц", ["hz_err"] = "Не удалось сменить частоту.",
            ["startup_off"] = "Автозапуск: выкл", ["startup_on"] = "Автозапуск: вкл",
            ["light_btn"] = "Подсветка клавиатуры",
            ["tip_light"] = "Цвет и яркость подсветки; поддерживается HID LampArray.",
            ["tab_hw"] = "\u0423\u0441\u0442\u0440\u043E\u0439\u0441\u0442\u0432\u043E", ["tab_keyboard"] = "\u041A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u0430", ["gpu_mode_title"] = "\u0420\u0435\u0436\u0438\u043C \u0432\u0438\u0434\u0435\u043E\u043A\u0430\u0440\u0442\u044B", ["gpu_hybrid"] = "\u0413\u0438\u0431\u0440\u0438\u0434\u043D\u044B\u0439", ["gpu_discrete"] = "\u0422\u043E\u043B\u044C\u043A\u043E NVIDIA",
            ["keyboard_title"] = "\u041F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u044B", ["keyboard_colors"] = "\u0426\u0432\u0435\u0442\u0430", ["keyboard_custom"] = "\u0414\u0440\u0443\u0433\u043E\u0439 \u0446\u0432\u0435\u0442...", ["keyboard_off"] = "\u0412\u044B\u043A\u043B\u044E\u0447\u0438\u0442\u044C", ["keyboard_brightness"] = "\u042F\u0440\u043A\u043E\u0441\u0442\u044C", ["keyboard_rainbow"] = "\u0420\u0430\u0434\u0443\u0436\u043D\u044B\u0439 \u044D\u0444\u0444\u0435\u043A\u0442", ["keyboard_firmware"] = "\u0412\u0441\u0442\u0440\u043E\u0435\u043D\u043D\u044B\u0439 \u0440\u0435\u0436\u0438\u043C (Fn+Space)", ["keyboard_found"] = "\u041F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u0434\u043E\u0441\u0442\u0443\u043F\u043D\u0430", ["keyboard_missing"] = "\u041F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u043F\u043E\u043A\u0430 \u043D\u0435 \u043D\u0430\u0439\u0434\u0435\u043D\u0430", ["keyboard_saved"] = "\u0421\u043E\u0445\u0440\u0430\u043D\u0435\u043D\u043E \u0432 \u0440\u0435\u0435\u0441\u0442\u0440\u0435, \u043F\u0440\u0438\u043C\u0435\u043D\u044F\u0435\u0442\u0441\u044F",
            ["ab_title"] = "\u041F\u0440\u043E\u0444\u0438\u043B\u0438 GPU / MSI Afterburner", ["ab_enabled"] = "\u0410\u0432\u0442\u043E\u0437\u0430\u0433\u0440\u0443\u0437\u043A\u0430 \u043F\u0440\u043E\u0444\u0438\u043B\u044F Afterburner \u0434\u043B\u044F \u043A\u0430\u0436\u0434\u043E\u0433\u043E \u043F\u0440\u0435\u0441\u0435\u0442\u0430", ["ab_not_found"] = "MSI Afterburner \u043D\u0435 \u043D\u0430\u0439\u0434\u0435\u043D", ["ab_found"] = "\u0414\u043B\u044F \u043A\u0430\u0436\u0434\u043E\u0433\u043E \u0440\u0435\u0436\u0438\u043C\u0430 \u0432\u044B\u0431\u0440\u0430\u043D \u0441\u0432\u043E\u0439 \u043F\u0440\u043E\u0444\u0438\u043B\u044C", ["ab_quiet"] = "\u0422\u0438\u0445\u0438\u0439", ["ab_balance"] = "\u0411\u0430\u043B\u0430\u043D\u0441", ["ab_auto"] = "\u0410\u0432\u0442\u043E", ["ab_turbo"] = "\u0422\u0443\u0440\u0431\u043E",
            ["gpu_reboot"] = "\u0421\u043C\u0435\u043D\u0430 \u0432\u0441\u0442\u0443\u043F\u0438\u0442 \u0432 \u0441\u0438\u043B\u0443 \u043F\u043E\u0441\u043B\u0435 \u043F\u0435\u0440\u0435\u0437\u0430\u0433\u0440\u0443\u0437\u043A\u0438.", ["gpu_hybrid_desc"] = "\u0413\u0438\u0431\u0440\u0438\u0434\u043D\u044B\u0439: \u0432\u0441\u0442\u0440\u043E\u0435\u043D\u043D\u0430\u044F + NVIDIA, \u044D\u043A\u043E\u043D\u043E\u043C\u0438\u044F \u0437\u0430\u0440\u044F\u0434\u0430.", ["gpu_discrete_desc"] = "\u0422\u043E\u043B\u044C\u043A\u043E NVIDIA: \u0434\u0438\u0441\u043A\u0440\u0435\u0442\u043D\u0430\u044F \u043A\u0430\u0440\u0442\u0430 \u0447\u0435\u0440\u0435\u0437 MUX.", ["charge_title"] = "\u041E\u0433\u0440\u0430\u043D\u0438\u0447\u0435\u043D\u0438\u0435 \u0437\u0430\u0440\u044F\u0434\u0430", ["charge_60"] = "60%", ["charge_80"] = "80%", ["charge_100"] = "100%",
            ["keys_title"] = "\u041A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u0430 \u0438 \u0442\u0430\u0447\u043F\u0430\u0434", ["fn_lock"] = "Fn Lock", ["win_lock"] = "\u0411\u043B\u043E\u043A\u0438\u0440\u043E\u0432\u043A\u0430 Win", ["touchpad"] = "\u0422\u0430\u0447\u043F\u0430\u0434",
            ["hw_on"] = "\u0412\u043A\u043B", ["hw_off"] = "\u0412\u044B\u043A\u043B", ["hw_unavailable"] = "\u0424\u0443\u043D\u043A\u0446\u0438\u044F \u043D\u0435 \u043E\u0442\u043A\u0440\u044B\u0442\u0430 \u0432 WMI \u0434\u0440\u0430\u0439\u0432\u0435\u0440\u0435.", ["hw_ready"] = "\u0414\u043E\u0441\u0442\u0443\u043F\u043D\u043E", ["hw_error"] = "\u041D\u0435 \u0443\u0434\u0430\u043B\u043E\u0441\u044C \u043F\u0440\u0438\u043C\u0435\u043D\u0438\u0442\u044C.",
            ["amd_profile"] = "Профиль охлаждения", ["amd_bind"] = "Применять лимиты при выборе режима охлаждения", ["amd_watch"] = "Проверять и восстанавливать", ["amd_interval"] = "Интервал проверки (сек.)", ["amd_apply"] = "Применить лимиты", ["amd_log"] = "Открыть журнал", ["amd_stapm"] = "STAPM (Вт)", ["amd_fast"] = "PPT Fast (Вт)", ["amd_slow"] = "PPT Slow (Вт)", ["amd_temp"] = "Темп. лимит (°C)", ["amd_note"] = "Требуются права администратора. Автопроверка выполняет чтение SMU."
        },
        ["eng"] = new Dictionary<string, string>
        {
            ["title"] = "Gigabyte a16 Tuner", ["tab_amd"] = "CPU Ctrl",
            ["tab_fans"] = "Cooling", ["tab_power"] = "Power & CPU", ["tab_sys"] = "System",
            ["quiet"] = "Quiet", ["balance"] = "Balanced", ["turbo"] = "Turbo", ["auto"] = "Auto",
            ["tip_info"] = "About", ["tip_gh"] = "Author GitHub",
            ["tip_quiet"] = "Eco — quiet mode, up to ~3500 RPM.",
            ["tip_balance"] = "Normal — balanced mode, up to ~4900 RPM.",
            ["tip_turbo"] = "Turbo — maximum cooling, up to ~6300 RPM.",
            ["tip_auto"] = "Automatic BIOS/EC control.",
            ["tip_boost"] = "CPU dynamic frequency boost.",
            ["tip_freq"] = "Click the value to type directly and press Enter.",
            ["wmi_missing"] = "GB_WMIACPI not found", ["gigabyte_only"] = "(Gigabyte laptops only)",
            ["wmi_err"] = "WMI write failed",
            ["err_dialog"] = "Error: {0}",
            ["info_title"] = "About — Gigabyte a16 Tuner",
            ["info_body"] = "Gigabyte a16 Tuner — lightweight unofficial utility (BETA).\n\n• Proper operation is not guaranteed across all revisions or BIOS/EC versions.\n• Source code is open.\n• For full official device control, use GiMATE.",
            ["plan_lbl"] = "Plan:", ["plan_custom"] = "Custom Profile (A16 Custom)",
            ["plan_high"] = "High Performance", ["plan_bal"] = "Balanced",
            ["create_plan"] = "Create & Select Custom Profile",
            ["boost_lbl"] = "Turbo Boost (CPU dynamic boost)",
            ["ac_freq"] = "Max Clock on AC Power", ["ac_desc"] = "Click MHz on the right for direct keyboard input",
            ["dc_freq"] = "Max Clock on Battery (DC)", ["dc_desc"] = "Click MHz on the right for direct keyboard input",
            ["apply_power"] = "Apply Power Settings",
            ["plan_created"] = "Custom profile created and active.",
            ["power_applied"] = "Applied & saved: {0} MHz (AC) / {1} MHz (DC).",
            ["power_err"] = "powercfg failed (admin rights required).",
            ["theme_btn"] = "Color theme", ["sys_temp"] = "Windows temperatures (ACPI)", ["sys_disks"] = "Physical disks", ["sys_battery"] = "Battery",
            ["hw_model"] = "Laptop model", ["hw_cpu"] = "Processor (CPU)", ["hw_ram"] = "Memory (RAM)", ["hw_gpu"] = "Graphics (GPU)",
            ["hw_os"] = "Operating System", ["hw_bios"] = "BIOS / Firmware",
            ["disp_res"] = "Display Resolution", ["disp_hz"] = "Refresh Rate:",
            ["hz_applied"] = "Refresh rate: {0} Hz", ["hz_err"] = "Failed to change refresh rate.",
            ["startup_off"] = "Autostart: OFF", ["startup_on"] = "Autostart: ON",
            ["light_btn"] = "Keyboard backlight",
            ["tip_light"] = "Set keyboard backlight color and brightness (HID LampArray).",
            ["tab_hw"] = "Device", ["tab_keyboard"] = "Keyboard", ["gpu_mode_title"] = "Graphics mode", ["gpu_hybrid"] = "Hybrid", ["gpu_discrete"] = "NVIDIA only",
            ["keyboard_title"] = "Keyboard backlight", ["keyboard_colors"] = "Colours", ["keyboard_custom"] = "Custom colour...", ["keyboard_off"] = "Turn off", ["keyboard_brightness"] = "Brightness", ["keyboard_rainbow"] = "Rainbow effect", ["keyboard_firmware"] = "Firmware mode (Fn+Space)", ["keyboard_found"] = "Keyboard lighting available", ["keyboard_missing"] = "Keyboard lighting not detected yet", ["keyboard_saved"] = "Saved to registry, applying",
            ["ab_title"] = "GPU profiles / MSI Afterburner", ["ab_enabled"] = "Load MSI Afterburner profile for each preset", ["ab_not_found"] = "MSI Afterburner not found", ["ab_found"] = "Each cooling preset loads its assigned profile", ["ab_quiet"] = "Quiet", ["ab_balance"] = "Balance", ["ab_auto"] = "Auto", ["ab_turbo"] = "Turbo",
            ["gpu_reboot"] = "Changes take effect after restart.", ["gpu_hybrid_desc"] = "Hybrid: integrated + NVIDIA graphics, saves battery.", ["gpu_discrete_desc"] = "NVIDIA only: direct discrete GPU mode via MUX.", ["charge_title"] = "Battery charge limit", ["charge_60"] = "60%", ["charge_80"] = "80%", ["charge_100"] = "100%",
            ["keys_title"] = "Keyboard and touchpad", ["fn_lock"] = "Fn Lock", ["win_lock"] = "Windows key lock", ["touchpad"] = "Touchpad",
            ["hw_on"] = "On", ["hw_off"] = "Off", ["hw_unavailable"] = "This function is not exposed by the WMI driver.", ["hw_ready"] = "Available", ["hw_error"] = "Could not apply this setting.",
            ["amd_profile"] = "Cooling profile", ["amd_bind"] = "Apply limits when changing cooling mode", ["amd_watch"] = "Check and restore limits", ["amd_interval"] = "Check interval (sec)", ["amd_apply"] = "Apply limits", ["amd_log"] = "Open log", ["amd_stapm"] = "STAPM (W)", ["amd_fast"] = "PPT Fast (W)", ["amd_slow"] = "PPT Slow (W)", ["amd_temp"] = "Temp limit (°C)", ["amd_note"] = "Administrator rights required. Auto-check reads the SMU."
        }
    };

    string T(string k) { return I18n[lang][k]; }

    static Label MakeLabel(int left, int top, int width, int height, Font font, Color fore, ContentAlignment align = ContentAlignment.MiddleLeft, bool ellipsis = false, string text = "", object tag = null)
    {
        return new Label
        {
            Left = left, Top = top, Width = width, Height = height,
            Font = font, ForeColor = fore, BackColor = Color.Transparent,
            TextAlign = align, AutoEllipsis = ellipsis, UseMnemonic = false,
            Text = text, Tag = tag
        };
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (!IsAdmin())
        {
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("Не удалось запустить программу с правами администратора.\r\n\r\n" + ex.Message, "Gigabyte a16 Tuner", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            return;
        }
        // On supported A16 firmware, register the ACPI-WMI method schema if
        // Gigabyte's software has not already registered it. This is metadata,
        // not a hardware driver; the firmware/Windows ACPI provider is still required.
        try { EnsureGigabyteWmiSchema(); } catch { }
        bool created;
        using (new System.Threading.Mutex(true, "GigabyteA16Tuner_single_instance", out created))
        {
            if (!created)
            {
                try { using (EventWaitHandle activate = EventWaitHandle.OpenExisting("GigabyteA16Tuner_activate")) activate.Set(); }
                catch { MessageBox.Show("Программа уже запущена. Проверьте значок Gigabyte a16 Tuner в области уведомлений рядом с часами.", "Gigabyte a16 Tuner", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                return;
            }
            using (EventWaitHandle activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "GigabyteA16Tuner_activate"))
            {
                Thread activationThread = new Thread(delegate()
                {
                    while (true)
                    {
                        try { activateEvent.WaitOne(); } catch { break; }
                        FanSwitch form = instance;
                        if (form == null || form.IsDisposed || !form.IsHandleCreated) continue;
                        try { form.BeginInvoke(new MethodInvoker(delegate { form.RestoreFromTray(); })); } catch { }
                    }
                });
                activationThread.IsBackground = true;
                activationThread.Start();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                if (instance != null) instance.SaveRegistryConfig();
                MessageBox.Show(string.Format(instance != null ? instance.T("err_dialog") : "{0}", e.Exception.Message), "Gigabyte a16 Tuner");
                Environment.Exit(1);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate { if (instance != null) instance.SaveRegistryConfig(); };
                try { Application.Run(new FanSwitch(args != null && Array.Exists(args, delegate(string a) { return string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase); }))); }
                catch (Exception ex) { MessageBox.Show("Программа завершилась при запуске.\r\n\r\n" + ex.ToString(), "Gigabyte a16 Tuner", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

    static bool IsAdmin() { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }

    FanSwitch(bool startInTray)
    {
        instance = this;
        if (startInTray) Shown += delegate { WindowState = FormWindowState.Minimized; };
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        TopMost = true;
        BackColor = BgBase;
        ForeColor = Color.FromArgb(226, 234, 246);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(488, 464);
        DoubleBuffered = true;

        toolTip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 7500, BackColor = DeepNavy, ForeColor = SoftSky };

        startupEnabled = CheckStartupEnabled();
        DetectHardware();
        LoadThemeSelection();
        ApplyThemePalette(false);
        BackColor = BgBase;
        LoadEmbeddedIcon();
        SetupTrayIcon();
        BuildTopAndTabs();
        BuildFansTab();
        BuildPowerTab();
        BuildSystemTab();
        BuildHardwareTab();
        BuildKeyboardTab();
        BuildAmdPowerTab();
        LoadSavedRegistryConfig();
        A16KeyboardLampArray.LoadAndApplySaved();
        SwitchTab("fans");

        getObj = First("GB_WMIACPI_Get");
        setObj = First("GB_WMIACPI_Set");
        if (getObj == null || setObj == null) quietBtn.Enabled = balanceBtn.Enabled = turboBtn.Enabled = autoBtn.Enabled = false;
        else { SetMode(startMode); if (mode != "none") SaveRegistryConfig(); }
        UpdateHardwareControls();

        SystemEvents.SessionEnding += delegate { SaveRegistryConfig(); };
        SystemEvents.PowerModeChanged += delegate(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) { reapplyAt = DateTime.Now.AddSeconds(4); A16KeyboardLampArray.ReapplySaved(); }
        };
        FormClosing += delegate
        {
            if (timer != null) timer.Stop();
            if (amdWatchTimer != null) amdWatchTimer.Stop();
            if (amdLogResetTimer != null) amdLogResetTimer.Stop();
            SaveAmdProfileInputs();
            SaveRegistryConfig();
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); trayIcon = null; }
            if (trayMenu != null) { trayMenu.Dispose(); trayMenu = null; }
        };

        ApplyLanguage();
        UpdateButtons();
        OnTimer();

        timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += delegate { OnTimer(); };
        timer.Start();
    }

    void SetupTrayIcon()
    {
        trayMenu = new ContextMenuStrip { BackColor = Color.FromArgb(30, 36, 50), ForeColor = Color.FromArgb(228, 236, 248), ShowImageMargin = false };
        trayOpenItem = new ToolStripMenuItem();
        trayExitItem = new ToolStripMenuItem();
        trayOpenItem.Click += delegate { RestoreFromTray(); };
        trayExitItem.Click += delegate { Close(); };
        trayMenu.Items.AddRange(new ToolStripItem[] { trayOpenItem, new ToolStripSeparator(), trayExitItem });
        trayIcon = new NotifyIcon
        {
            Icon = Icon ?? SystemIcons.Application,
            Text = TrayCaption(),
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        trayIcon.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) RestoreFromTray();
        };
    }

    string TrayCaption()
    {
        string caption = "Gigabyte a16 Tuner - " + laptopModelInfo;
        return caption.Length > 63 ? caption.Substring(0, 63) : caption;
    }

    void RestoreFromTray()
    {
        if (IsDisposed || Disposing) return;
        // Keep the minimize handler from hiding the form again while Windows restores it.
        hiddenToTray = true;
        WindowState = FormWindowState.Normal;
        ShowInTaskbar = true;
        if (!Visible) Show();
        hiddenToTray = false;
        BringToFront();
        Activate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized && trayIcon != null && !hiddenToTray)
        {
            hiddenToTray = true;
            ShowInTaskbar = false;
            Hide();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int style = GetWindowLong(Handle, -16);
            style = (style | 0x00020000) & ~0x00010000;
            SetWindowLong(Handle, -16, style);
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0020);
        }
        catch { }
        ApplyDwmGlass();
    }

    void ApplyDwmGlass()
    {
        try
        {
            int dark = 1, round = 2, cap = (BgBase.B << 16) | (BgBase.G << 8) | BgBase.R, backdrop = 2;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
            DwmSetWindowAttribute(Handle, 35, ref cap, 4);
            DwmSetWindowAttribute(Handle, 38, ref backdrop, 4);
            MARGINS m = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            DwmExtendFrameIntoClientArea(Handle, ref m);
        }
        catch { }
    }

    void LoadSavedRegistryConfig()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey, false))
            {
                if (k == null) return;
                object vMode = k.GetValue("FanMode");
                if (vMode != null) { string sm = vMode.ToString(); if (sm == "quiet" || sm == "balance" || sm == "turbo" || sm == "auto") startMode = sm; }
                object vLang = k.GetValue("Lang");
                if (vLang != null && (vLang.ToString() == "ru" || vLang.ToString() == "eng")) lang = vLang.ToString();
                object vAc = k.GetValue("AcFreq");
                if (vAc != null) { int a; if (int.TryParse(vAc.ToString(), out a)) { acFreqSlider.Value = a; acFreqBadge.Value = a; } }
                object vDc = k.GetValue("DcFreq");
                if (vDc != null) { int d; if (int.TryParse(vDc.ToString(), out d)) { dcFreqSlider.Value = d; dcFreqBadge.Value = d; } }
                object vBoost = k.GetValue("TurboBoost");
                if (vBoost != null) boostCheck.Checked = Convert.ToInt32(vBoost) != 0;
                object vPlan = k.GetValue("PlanIndex");
                if (vPlan != null) { int pl; if (int.TryParse(vPlan.ToString(), out pl) && pl >= 0 && pl <= 2) planCombo.SelectedIndex = pl; }
                object vAb = k.GetValue("AfterburnerEnabled"); if (vAb != null) afterburnerEnabled = Convert.ToInt32(vAb) != 0;
                object vAbQuiet = k.GetValue("AfterburnerQuietProfile"); int abQuiet; if (vAbQuiet != null && int.TryParse(vAbQuiet.ToString(), out abQuiet)) afterburnerQuiet = Math.Max(1, Math.Min(5, abQuiet));
                object vAbBalance = k.GetValue("AfterburnerBalanceProfile"); int abBalance; if (vAbBalance != null && int.TryParse(vAbBalance.ToString(), out abBalance)) afterburnerBalance = Math.Max(1, Math.Min(5, abBalance));
                object vAbAuto = k.GetValue("AfterburnerAutoProfile"); int abAuto; if (vAbAuto != null && int.TryParse(vAbAuto.ToString(), out abAuto)) afterburnerAuto = Math.Max(1, Math.Min(5, abAuto));
                object vAbTurbo = k.GetValue("AfterburnerTurboProfile"); int abTurbo; if (vAbTurbo != null && int.TryParse(vAbTurbo.ToString(), out abTurbo)) afterburnerTurbo = Math.Max(1, Math.Min(5, abTurbo));
                if (afterburnerCheck != null) afterburnerCheck.Checked = afterburnerEnabled;
                if (afterburnerQuietProfile != null) afterburnerQuietProfile.Value = afterburnerQuiet;
                if (afterburnerBalanceProfile != null) afterburnerBalanceProfile.Value = afterburnerBalance;
                if (afterburnerAutoProfile != null) afterburnerAutoProfile.Value = afterburnerAuto;
                if (afterburnerTurboProfile != null) afterburnerTurboProfile.Value = afterburnerTurbo;
                // Suppress persistence handlers while restoring AMD state. Otherwise
                // restoring the first checkbox can overwrite settings not read yet.
                amdLoading = true;
                int[][] amdProfiles = new[] { amdQuiet, amdBalance, amdAuto, amdTurbo };
                string[] amdPrefixes = new[] { "AmdQuiet", "AmdBalance", "AmdAuto", "AmdTurbo" };
                for (int p = 0; p < amdProfiles.Length; p++) for (int i = 0; i < 4; i++) { object saved = k.GetValue(amdPrefixes[p] + i); int n; if (saved != null && int.TryParse(saved.ToString(), out n)) amdProfiles[p][i] = Math.Max(i == 3 ? 60 : 8, Math.Min(i == 3 ? 105 : 125, n)); }
                object amdInterval = k.GetValue("AmdWatchIntervalSec"); int interval; if (amdInterval != null && int.TryParse(amdInterval.ToString(), out interval)) amdIntervalInput.Value = Math.Max(5, Math.Min(300, interval));
                object amdBind = k.GetValue("AmdBindToFanMode"); if (amdBind != null) amdBindCheck.Checked = Convert.ToInt32(amdBind) != 0;
                object amdWatch = k.GetValue("AmdWatchEnabled"); if (amdWatch != null) amdWatchCheck.Checked = Convert.ToInt32(amdWatch) != 0;
                amdLoading = false;
                if (amdWatchCheck.Checked)
                {
                    if (amdWatchTimer == null) { amdWatchTimer = new System.Windows.Forms.Timer(); amdWatchTimer.Tick += delegate { QueueAmdCheck(); }; }
                    amdWatchTimer.Interval = (int)amdIntervalInput.Value * 1000;
                    amdWatchTimer.Start();
                }
                if (amdProfileCombo != null) { amdLoading = true; amdProfileCombo.SelectedIndex = ModeIndex(startMode); amdLoading = false; LoadAmdProfile(ModeIndex(startMode)); }
            }
            ApplyPowerSettings(false);
        }
        catch { amdLoading = false; }
        // Read AMD preferences separately so an unrelated setting parse failure
        // cannot prevent these two checkboxes from being restored.
        LoadAmdOptions();
    }

    string AmdSettingsPath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GigabyteA16Tuner", "amd-settings.ini"); }
    }

    void SaveAmdOptions()
    {
        int bind = amdBindCheck != null && amdBindCheck.Checked ? 1 : 0;
        int watch = amdWatchCheck != null && amdWatchCheck.Checked ? 1 : 0;
        int interval = amdIntervalInput == null ? 15 : (int)amdIntervalInput.Value;
        try
        {
            string dir = Path.GetDirectoryName(AmdSettingsPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllLines(AmdSettingsPath, new[] { "bind=" + bind, "watch=" + watch, "interval=" + interval });
        }
        catch { }
        StoreHardwareValue("AmdBindToFanMode", bind);
        StoreHardwareValue("AmdWatchEnabled", watch);
        StoreHardwareValue("AmdWatchIntervalSec", interval);
    }

    void LoadAmdOptions()
    {
        try
        {
            int bindValue = -1, watchValue = -1, intervalValue = -1;
            try
            {
                if (File.Exists(AmdSettingsPath))
                    foreach (string line in File.ReadAllLines(AmdSettingsPath))
                    {
                        string[] pair = line.Split('='); int n;
                        if (pair.Length != 2 || !int.TryParse(pair[1].Trim(), out n)) continue;
                        if (pair[0].Trim() == "bind") bindValue = n;
                        else if (pair[0].Trim() == "watch") watchValue = n;
                        else if (pair[0].Trim() == "interval") intervalValue = n;
                    }
            }
            catch { }
            if (bindValue < 0 || watchValue < 0 || intervalValue < 0)
                using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey, false))
                    if (k != null)
                    {
                        if (bindValue < 0) { object v = k.GetValue("AmdBindToFanMode"); if (v != null) bindValue = Convert.ToInt32(v); }
                        if (watchValue < 0) { object v = k.GetValue("AmdWatchEnabled"); if (v != null) watchValue = Convert.ToInt32(v); }
                        if (intervalValue < 0) { object v = k.GetValue("AmdWatchIntervalSec"); if (v != null) intervalValue = Convert.ToInt32(v); }
                    }
            amdLoading = true;
            if (bindValue >= 0) amdBindCheck.Checked = bindValue != 0;
            if (watchValue >= 0) amdWatchCheck.Checked = watchValue != 0;
            if (intervalValue >= 0) amdIntervalInput.Value = Math.Max(5, Math.Min(300, intervalValue));
            amdLoading = false;
            if (amdWatchCheck.Checked)
            {
                if (amdWatchTimer == null) { amdWatchTimer = new System.Windows.Forms.Timer(); amdWatchTimer.Tick += delegate { QueueAmdCheck(); }; }
                amdWatchTimer.Interval = (int)amdIntervalInput.Value * 1000;
                amdWatchTimer.Start();
            }
            else if (amdWatchTimer != null) amdWatchTimer.Stop();
        }
        catch { amdLoading = false; }
    }

    void SaveRegistryConfig()
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey))
            {
                if (k == null) return;
                k.SetValue("Lang", lang);
                if (mode != "none") k.SetValue("FanMode", mode);
                k.SetValue("AcFreq", acFreqSlider.Value);
                k.SetValue("DcFreq", dcFreqSlider.Value);
                k.SetValue("TurboBoost", boostCheck.Checked ? 1 : 0);
                k.SetValue("PlanIndex", Math.Max(0, planCombo.SelectedIndex));
                k.SetValue("Theme", themeIndex);
                k.SetValue("ThemeColor", customAccent.ToArgb());
                k.SetValue("AfterburnerEnabled", afterburnerEnabled ? 1 : 0);
                k.SetValue("AfterburnerQuietProfile", afterburnerQuietProfile == null ? afterburnerQuiet : (int)afterburnerQuietProfile.Value);
                k.SetValue("AfterburnerBalanceProfile", afterburnerBalanceProfile == null ? afterburnerBalance : (int)afterburnerBalanceProfile.Value);
                k.SetValue("AfterburnerAutoProfile", afterburnerAutoProfile == null ? afterburnerAuto : (int)afterburnerAutoProfile.Value);
                k.SetValue("AfterburnerTurboProfile", afterburnerTurboProfile == null ? afterburnerTurbo : (int)afterburnerTurboProfile.Value);
                int[][] amdProfiles = new[] { amdQuiet, amdBalance, amdAuto, amdTurbo };
                string[] amdPrefixes = new[] { "AmdQuiet", "AmdBalance", "AmdAuto", "AmdTurbo" };
                for (int p = 0; p < amdProfiles.Length; p++) for (int i = 0; i < 4; i++) k.SetValue(amdPrefixes[p] + i, amdProfiles[p][i]);
                if (amdBindCheck != null) k.SetValue("AmdBindToFanMode", amdBindCheck.Checked ? 1 : 0);
                if (amdWatchCheck != null) k.SetValue("AmdWatchEnabled", amdWatchCheck.Checked ? 1 : 0);
                if (amdIntervalInput != null) k.SetValue("AmdWatchIntervalSec", (int)amdIntervalInput.Value);
            }
        }
        catch { }
    }

    void LoadThemeSelection()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey, false))
            {
                object v = k == null ? null : k.GetValue("Theme");
                int parsed;
                if (v != null && int.TryParse(v.ToString(), out parsed)) themeIndex = Math.Max(0, Math.Min(3, parsed));
                object vc = k == null ? null : k.GetValue("ThemeColor");
                int argb;
                if (vc != null && int.TryParse(vc.ToString(), out argb)) customAccent = Color.FromArgb(argb);
            }
        }
        catch { themeIndex = 0; }
    }

    string ThemeName()
    {
        if (themeIndex == 3) return lang == "eng" ? "Custom" : "\u0421\u0432\u043E\u044F";
        if (lang == "eng") return themeIndex == 1 ? "Purple" : (themeIndex == 2 ? "Green" : "Blue");
        return themeIndex == 1 ? "\u0424\u0438\u043E\u043B\u0435\u0442\u043E\u0432\u0430\u044F" : (themeIndex == 2 ? "\u0417\u0435\u043B\u0451\u043D\u0430\u044F" : "\u0421\u0438\u043D\u044F\u044F");
    }

    void ApplyThemePalette(bool refreshControls)
    {
        Color accent = themeIndex == 1 ? Color.FromArgb(190, 132, 255) : (themeIndex == 2 ? Color.FromArgb(88, 220, 155) : (themeIndex == 3 ? customAccent : Color.FromArgb(74, 164, 255)));
        SoftSky = Lighten(accent, 0.55f);
        DeepNavy = Color.FromArgb(240, accent.R, accent.G, accent.B);
        SoftMint = Lighten(accent, 0.22f);
        BgBase = Darken(accent, 0.14f);
        BgCard = Color.FromArgb(226, Darken(accent, 0.22f).R, Darken(accent, 0.22f).G, Darken(accent, 0.22f).B);
        BgPill = Color.FromArgb(200, Darken(accent, 0.12f).R, Darken(accent, 0.12f).G, Darken(accent, 0.12f).B);
        BgCtrl = Color.FromArgb(205, Darken(accent, 0.30f).R, Darken(accent, 0.30f).G, Darken(accent, 0.30f).B);
        BorderSoft = Color.FromArgb(75, Lighten(accent, 0.14f).R, Lighten(accent, 0.14f).G, Lighten(accent, 0.14f).B);
        SoftCoral = Color.FromArgb(255, 235, 105, 115);
        if (!refreshControls || titleLabel == null) return;
        BackColor = BgBase;
        ApplyDwmGlass();
        infoBtn.BaseColor = langBtn.BaseColor = ghBtn.BaseColor = BgCtrl;
        infoBtn.BorderColor = langBtn.BorderColor = ghBtn.BorderColor = BorderSoft;
        themeBtn.BaseColor = BgCtrl;
        themeBtn.BorderColor = BorderSoft;
        createPlanBtn.BaseColor = DeepNavy;
        applyPowerBtn.BaseColor = DeepNavy;
        acFreqBadge.AccentColor = acFreqSlider.ActiveColor = SoftSky;
        dcFreqBadge.AccentColor = dcFreqSlider.ActiveColor = SoftMint;
        planCombo.AccentColor = hzCombo.AccentColor = SoftSky;
        cpuDutyBar.FillColor = SoftSky; gpuDutyBar.FillColor = SoftMint;
        if (cpuIconBox != null) SetThemeIcon(cpuIconBox, "cpu-tower.png");
        if (gpuIconBox != null) SetThemeIcon(gpuIconBox, "gpu.png");
        if (afterburnerQuietProfile != null) afterburnerQuietProfile.SetPalette(BgCtrl, SoftSky);
        if (afterburnerBalanceProfile != null) afterburnerBalanceProfile.SetPalette(BgCtrl, SoftSky);
        if (afterburnerAutoProfile != null) afterburnerAutoProfile.SetPalette(BgCtrl, SoftSky);
        if (afterburnerTurboProfile != null) afterburnerTurboProfile.SetPalette(BgCtrl, SoftSky);
        if (keyboardBrightness != null) { keyboardBrightness.ActiveColor = SoftSky; keyboardBrightness.TrackColor = BgPill; keyboardBrightness.Invalidate(); }
        if (amdPanel != null)
        {
            amdPanel.BackColor = BgBase;
            if (amdProfileCombo != null) { amdProfileCombo.AccentColor = SoftSky; amdProfileCombo.BaseColor = BgCtrl; amdProfileCombo.BorderColor = BorderSoft; amdProfileCombo.Invalidate(); }
            if (amdSliders != null) foreach (ModernSlider slider in amdSliders) if (slider != null) { slider.ActiveColor = SoftSky; slider.TrackColor = BgPill; slider.Invalidate(); }
            if (amdInputs != null) foreach (InlineNumericBadge input in amdInputs) if (input != null) input.SetPalette(BgCtrl, SoftSky);
            if (amdApplyButton != null) { amdApplyButton.BaseColor = DeepNavy; amdApplyButton.BorderColor = BorderSoft; amdApplyButton.ForeColor = Color.White; }
            if (amdLogButton != null) { amdLogButton.BaseColor = BgCtrl; amdLogButton.BorderColor = BorderSoft; amdLogButton.ForeColor = SoftSky; }
            if (amdIntervalInput != null) amdIntervalInput.SetPalette(BgCtrl, SoftSky);
        }
        themeBtn.ForeColor = SoftSky;
        toolTip.BackColor = DeepNavy; toolTip.ForeColor = SoftSky;
        RefreshThemePanels(this);
        themeBtn.Text = T("theme_btn") + ": " + ThemeName();
        SwitchTab(currentTab);
        UpdateButtons();
        UpdateStartupBtn();
        UpdateHardwareControls();
    }

    static Color Darken(Color c, float factor)
    {
        return Color.FromArgb((int)(c.R * factor), (int)(c.G * factor), (int)(c.B * factor));
    }

    static Color Lighten(Color c, float amount)
    {
        return Color.FromArgb((int)(c.R + (255 - c.R) * amount), (int)(c.G + (255 - c.G) * amount), (int)(c.B + (255 - c.B) * amount));
    }

    public static Color ContrastText(Color background)
    {
        Func<byte, double> linear = delegate(byte value)
        {
            double c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        };
        double luminance = 0.2126 * linear(background.R) + 0.7152 * linear(background.G) + 0.0722 * linear(background.B);
        return luminance > 0.179 ? Color.FromArgb(18, 21, 29) : Color.FromArgb(248, 250, 255);
    }

    void OpenThemePalette()
    {
        using (var dialog = new ColorDialog
        {
            Color = themeIndex == 3 ? customAccent : SoftSky,
            AllowFullOpen = true,
            FullOpen = true,
            AnyColor = true,
            SolidColorOnly = true,
            CustomColors = new int[]
            {
                ColorTranslator.ToWin32(Color.FromArgb(74, 164, 255)),
                ColorTranslator.ToWin32(Color.FromArgb(190, 132, 255)),
                ColorTranslator.ToWin32(Color.FromArgb(88, 220, 155))
            }
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            customAccent = dialog.Color;
            themeIndex = 3;
            ApplyThemePalette(true);
            SaveRegistryConfig();
        }
    }

    void SetThemeIcon(PictureBox box, string resourceName)
    {
        Image previous = box.Image;
        box.Image = LoadTintedImg(resourceName, 26, SoftSky);
        if (previous != null) previous.Dispose();
    }

    void RefreshThemePanels(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            RoundedPanel panel = c as RoundedPanel;
            if (panel != null) { panel.FillColor = BgCard; panel.BorderColor = BorderSoft; panel.Invalidate(); }
            RefreshThemePanels(c);
        }
    }

    void DetectHardware()
    {
        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
            foreach (ManagementObject mo in s.Get())
            {
                string maker = CleanHw((mo["Manufacturer"] ?? "").ToString());
                string modelName = CleanHw((mo["Model"] ?? "").ToString());
                if (maker.IndexOf("Gigabyte", StringComparison.OrdinalIgnoreCase) >= 0) maker = "GIGABYTE";
                if (modelName.Length > 0 && maker.Length > 0 && modelName.IndexOf(maker, StringComparison.OrdinalIgnoreCase) >= 0) maker = "";
                laptopModelInfo = (maker + " " + modelName).Trim();
                if (laptopModelInfo.Length == 0) laptopModelInfo = "Unknown model";
                break;
            }
        }
        catch { }

        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Name, MaxClockSpeed FROM Win32_Processor"))
            foreach (ManagementObject mo in s.Get())
            {
                if (mo["Name"] != null) cpuNameInfo = CleanHw(mo["Name"].ToString());
                if (mo["MaxClockSpeed"] != null)
                {
                    int v = Math.Max(4800, Math.Min(6200, Convert.ToInt32(mo["MaxClockSpeed"]) + 1400));
                    detectedMaxCpuMhz = (int)(Math.Round(v / 25.0) * 25);
                }
                break;
            }
        }
        catch { }

        try
        {
            long bytes = 0; int speed = 0, smbios = 0, memT = 0;
            using (var s = new ManagementObjectSearcher("SELECT Capacity, Speed, SMBIOSMemoryType, MemoryType FROM Win32_PhysicalMemory"))
            foreach (ManagementObject mo in s.Get())
            {
                if (mo["Capacity"] != null) bytes += Convert.ToInt64(mo["Capacity"]);
                if (mo["Speed"] != null && speed == 0) speed = Convert.ToInt32(mo["Speed"]);
                if (mo["SMBIOSMemoryType"] != null && smbios == 0) smbios = Convert.ToInt32(mo["SMBIOSMemoryType"]);
                if (mo["MemoryType"] != null && memT == 0) memT = Convert.ToInt32(mo["MemoryType"]);
            }
            if (bytes > 0)
            {
                string ddr = DdrName(smbios, memT, speed);
                ramInfo = string.Format("{0} GB{1}{2}", Math.Round(bytes / 1073741824.0), ddr.Length > 0 ? " " + ddr : "", speed > 0 ? " @ " + speed + " MHz" : "");
            }
        }
        catch { }

        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
            foreach (ManagementObject mo in s.Get())
            {
                if (mo["Name"] != null)
                {
                    string g = CleanHw(mo["Name"].ToString());
                    if (g.Length > 0 && !gpuListInfo.Contains(g)) gpuListInfo.Add(g);
                }
            }
        }
        catch { }
        if (gpuListInfo.Count == 0) gpuListInfo.Add("Unknown GPU");

        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Caption, BuildNumber FROM Win32_OperatingSystem"))
            foreach (ManagementObject mo in s.Get())
            {
                osInfo = string.Format("{0} (Build {1})", CleanHw((mo["Caption"] ?? "Windows").ToString()), mo["BuildNumber"] ?? "");
                break;
            }
        }
        catch { }

        try
        {
            using (var s = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
            foreach (ManagementObject mo in s.Get())
            {
                string ver = (mo["SMBIOSBIOSVersion"] ?? "Unknown").ToString().Trim();
                string rawDate = (mo["ReleaseDate"] ?? "").ToString();
                string dt = rawDate.Length >= 8 ? rawDate.Substring(0, 4) + "-" + rawDate.Substring(4, 2) + "-" + rawDate.Substring(6, 2) : "";
                biosInfo = dt.Length > 0 ? ver + " (" + dt + ")" : ver;
                break;
            }
        }
        catch { }

        DetectPhysicalDisks();
        DetectBattery();
    }

    void DetectPhysicalDisks()
    {
        try
        {
            var found = new List<string>();
            using (var s = new ManagementObjectSearcher("SELECT Model, Size FROM Win32_DiskDrive"))
            foreach (ManagementObject mo in s.Get())
            {
                string modelName = CleanHw((mo["Model"] ?? "Disk drive").ToString());
                double size;
                string capacity = double.TryParse((mo["Size"] ?? "0").ToString(), out size) && size > 0
                    ? " (" + Math.Round(size / 1000000000000.0, 2) + " TB)" : "";
                found.Add(modelName + capacity);
            }
            diskInfo = found.Count > 0 ? string.Join("; ", found.ToArray()) : "No physical disks detected";
        }
        catch { diskInfo = "Physical disk information unavailable"; }
    }

    void DetectBattery()
    {
        int charge = -1; double design = 0, full = 0; bool found = false;
        try
        {
            using (var s = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining, DesignCapacity, FullChargeCapacity FROM Win32_Battery"))
            foreach (ManagementObject mo in s.Get())
            {
                found = true;
                if (mo["EstimatedChargeRemaining"] != null) charge = Convert.ToInt32(mo["EstimatedChargeRemaining"]);
                if (mo["DesignCapacity"] != null) design += Convert.ToDouble(mo["DesignCapacity"]);
                if (mo["FullChargeCapacity"] != null) full += Convert.ToDouble(mo["FullChargeCapacity"]);
            }
        }
        catch { }
        if (!found) { batteryInfo = ""; batteryCharge = batteryCycles = batteryWear = -1; return; }
        batteryCharge = charge;

        try
        {
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT DesignedCapacity FROM BatteryStaticData"))
            foreach (ManagementObject mo in s.Get())
                if (design <= 0 && mo["DesignedCapacity"] != null) design += Convert.ToDouble(mo["DesignedCapacity"]);
        }
        catch { }
        try
        {
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity"))
            foreach (ManagementObject mo in s.Get())
                if (full <= 0 && mo["FullChargedCapacity"] != null) full += Convert.ToDouble(mo["FullChargedCapacity"]);
        }
        catch { }
        try
        {
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT CycleCount FROM BatteryCycleCount"))
            foreach (ManagementObject mo in s.Get())
                if (batteryCycles < 0 && mo["CycleCount"] != null)
                {
                    int count = Convert.ToInt32(mo["CycleCount"]);
                    if (count > 0) batteryCycles = count;
                }
        }
        catch { }
        if (design > 0 && full > 0) batteryWear = Math.Max(0, Math.Min(100, (int)Math.Round((1.0 - full / design) * 100)));
        batteryInfo = FormatBatteryInfo();
    }

    string FormatBatteryInfo()
    {
        if (batteryCharge < 0 && batteryCycles < 0 && batteryWear < 0)
            return lang == "ru" ? "\u0414\u0430\u043D\u043D\u044B\u0435 \u0431\u0430\u0442\u0430\u0440\u0435\u0438 \u043D\u0435\u0434\u043E\u0441\u0442\u0443\u043F\u043D\u044B" : "Battery data unavailable";
        var parts = new List<string>();
        if (batteryCharge >= 0) parts.Add((lang == "ru" ? "\u0417\u0430\u0440\u044F\u0434 " : "Charge ") + batteryCharge + "%");
        if (batteryCycles >= 0) parts.Add((lang == "ru" ? "\u0426\u0438\u043A\u043B\u044B " : "Cycles ") + batteryCycles);
        else parts.Add(lang == "ru" ? "\u0426\u0438\u043A\u043B\u044B \u2014" : "Cycles n/a");
        if (batteryWear >= 0) parts.Add((lang == "ru" ? "\u0418\u0437\u043D\u043E\u0441 " : "Wear ") + batteryWear + "%");
        else parts.Add(lang == "ru" ? "\u0418\u0437\u043D\u043E\u0441 \u2014" : "Wear n/a");
        return string.Join("  |  ", parts.ToArray());
    }

    void DetectWindowsThermalZones()
    {
        try
        {
            var found = new List<string>();
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
            foreach (ManagementObject mo in s.Get())
            {
                if (mo["CurrentTemperature"] == null) continue;
                double celsius = Convert.ToDouble(mo["CurrentTemperature"]) / 10.0 - 273.15;
                if (celsius < 0 || celsius > 120) continue;
                string zone = (mo["InstanceName"] ?? "ACPI").ToString();
                int slash = zone.LastIndexOf('\\');
                if (slash >= 0) zone = zone.Substring(slash + 1);
                found.Add(zone + " " + Math.Round(celsius) + " °C");
            }
            thermalInfo = found.Count > 0 ? string.Join("; ", found.ToArray()) : "Windows thermal zones unavailable";
        }
        catch { thermalInfo = "Windows thermal zones unavailable"; }
    }

    static Color GpuManufacturerColor(string name)
    {
        if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return Color.FromArgb(110, 224, 122);
        if (name.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) return Color.FromArgb(255, 116, 116);
        return Color.FromArgb(228, 236, 248);
    }

    static string DdrName(int smbios, int legacy, int speed)
    {
        switch (smbios)
        {
            case 24: return "DDR3"; case 26: return "DDR4"; case 30: return "LPDDR4";
            case 34: return "DDR5"; case 35: return "LPDDR5";
        }
        if (legacy == 24) return "DDR3";
        if (legacy == 26) return "DDR4";
        return speed >= 4800 ? "DDR5" : (speed >= 2133 ? "DDR4" : "");
    }

    static string CleanHw(string s) { return s.Replace("(R)", "").Replace("(TM)", "").Replace("Microsoft ", "").Replace("CPU", "").Replace("  ", " ").Trim(); }

    bool RunSchTasks(string args)
    {
        try
        {
            using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false }))
            { p.WaitForExit(5000); return p.ExitCode == 0; }
        }
        catch { return false; }
    }

    bool CheckStartupEnabled()
    {
        return RunSchTasks("/Query /TN \"" + AppRegName + "\"");
    }

    void ToggleStartup()
    {
        if (startupEnabled)
        {
            if (RunSchTasks("/Delete /TN \"" + AppRegName + "\" /F"))
                startupEnabled = false;
        }
        else
        {
            string args = string.Format("/Create /TN \"{0}\" /TR \"\\\"{1}\\\" --tray\" /SC ONLOGON /RL HIGHEST /F", AppRegName, Application.ExecutablePath);
            if (RunSchTasks(args))
                startupEnabled = true;
        }
        UpdateStartupBtn();
    }

    void UpdateStartupBtn()
    {
        startupBtn.Text = startupEnabled ? T("startup_on") : T("startup_off");
        startupBtn.BaseColor = startupEnabled ? DeepNavy : BgCtrl;
        startupBtn.ForeColor = startupEnabled ? SoftSky : Color.FromArgb(218, 226, 240);
        startupBtn.BorderColor = Color.Transparent;
        startupBtn.Invalidate();
    }

    Stream OpenRes(string name)
    {
        foreach (string r in Assembly.GetExecutingAssembly().GetManifestResourceNames())
            if (r.Equals(name, StringComparison.OrdinalIgnoreCase) || r.EndsWith("." + name, StringComparison.OrdinalIgnoreCase))
                return Assembly.GetExecutingAssembly().GetManifestResourceStream(r);
        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
        return File.Exists(p) ? File.OpenRead(p) : null;
    }

    void LoadEmbeddedIcon()
    {
        try { using (var s = OpenRes("app.ico")) { if (s != null) { Icon = new Icon(s); return; } } Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { }
    }

    Image LoadEmbeddedImg(string name, int w, int h, bool lightInfo)
    {
        try
        {
            using (var s = OpenRes(name))
            {
                if (s == null) return null;
                using (var raw = Image.FromStream(s))
                {
                    var bmp = new Bitmap(w, h);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawImage(raw, 0, 0, w, h);
                    }
                    if (lightInfo)
                        for (int y = 0; y < bmp.Height; y++)
                            for (int x = 0; x < bmp.Width; x++)
                            {
                                Color p = bmp.GetPixel(x, y);
                                if (p.A > 0 && p.R < 90 && p.G < 90 && p.B < 90) bmp.SetPixel(x, y, Color.FromArgb(p.A, 128, 209, 242));
                            }
                    return bmp;
                }
            }
        }
        catch { return null; }
    }

    // Загружает встроенную PNG-иконку (cpu-tower.png / gpu.png) и окрашивает её в цвет акцента.
    Image LoadTintedImg(string name, int size, Color tint)
    {
        try
        {
            using (var st = OpenRes(name))
            {
                if (st == null) return null;
                using (var raw = Image.FromStream(st))
                {
                    var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawImage(raw, 0, 0, size, size);
                    }
                    bool hasAlpha = false;
                    for (int y = 0; y < size && !hasAlpha; y++)
                        for (int x = 0; x < size; x++)
                            if (bmp.GetPixel(x, y).A < 250) { hasAlpha = true; break; }
                    Color c0 = bmp.GetPixel(0, 0);
                    bool lightBg = (c0.R + c0.G + c0.B) / 3 > 128;
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            Color p = bmp.GetPixel(x, y);
                            int a = p.A;
                            if (!hasAlpha) { int lum = (p.R + p.G + p.B) / 3; a = lightBg ? 255 - lum : lum; }
                            bmp.SetPixel(x, y, Color.FromArgb(Math.Max(0, Math.Min(255, a)), tint));
                        }
                    return bmp;
                }
            }
        }
        catch { return null; }
    }

    void BuildTopAndTabs()
    {
        titleLabel = MakeLabel(18, 12, 282, 22, new Font("Segoe UI Variable Display", 11.5f, FontStyle.Bold), Color.FromArgb(232, 238, 248));
        titleLabel.Text = T("title");
        Controls.Add(titleLabel);

        infoBtn = new RoundedButton { Left = 328, Top = 9, Width = 32, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft };
        var infoImg = LoadEmbeddedImg("ico.png", 17, 17, true);
        if (infoImg != null) infoBtn.IconImage = infoImg; else { infoBtn.Text = "i"; infoBtn.ForeColor = SoftSky; infoBtn.Font = new Font("Segoe UI", 10f, FontStyle.Bold); }
        infoBtn.Click += delegate { MessageBox.Show(this, T("info_body"), T("info_title"), MessageBoxButtons.OK, MessageBoxIcon.Information); };
        Controls.Add(infoBtn);

        langBtn = new RoundedButton { Left = 366, Top = 9, Width = 54, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
        langBtn.Click += delegate { lang = lang == "ru" ? "eng" : "ru"; ApplyLanguage(); SaveRegistryConfig(); };
        Controls.Add(langBtn);

        ghBtn = new RoundedButton { Left = 426, Top = 9, Width = 44, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft };
        var ghImg = LoadEmbeddedImg("github-light.png", 18, 18, false);
        if (ghImg != null) ghBtn.IconImage = ghImg; else { ghBtn.Text = "GH"; ghBtn.ForeColor = SoftSky; ghBtn.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold); }
        ghBtn.Click += delegate { try { Process.Start(new ProcessStartInfo(GitHubUrl) { UseShellExecute = true }); } catch { } };
        Controls.Add(ghBtn);

        var pill = new RoundedPanel { Left = 18, Top = 48, Width = 452, Height = 38, Radius = 14, FillColor = BgPill, BorderColor = BorderSoft };
        Controls.Add(pill);

        int bw = 73;
        Font tabFont = new Font("Segoe UI", 7f, FontStyle.Bold);
        tabFansBtn = new RoundedButton { Left = 2, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_fans", Text = T("tab_fans") };
        tabPowerBtn = new RoundedButton { Left = 76, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_power", Text = T("tab_power") };
        tabSysBtn = new RoundedButton { Left = 150, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_sys", Text = T("tab_sys") };
        tabKeyboardBtn = new RoundedButton { Left = 224, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_keyboard", Text = T("tab_keyboard") };
        tabHwBtn = new RoundedButton { Left = 298, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_hw", Text = T("tab_hw") };
        tabAmdBtn = new RoundedButton { Left = 372, Top = 4, Width = bw, Height = 30, Radius = 9, Font = tabFont, Tag = "tab_amd", Text = T("tab_amd") };
        tabFansBtn.Click += delegate { SwitchTab("fans"); };
        tabPowerBtn.Click += delegate { SwitchTab("power"); };
        tabSysBtn.Click += delegate { SwitchTab("sys"); };
        tabKeyboardBtn.Click += delegate { SwitchTab("keyboard"); };
        tabHwBtn.Click += delegate { SwitchTab("hw"); };
        tabAmdBtn.Click += delegate { SwitchTab("amd"); };
        pill.Controls.AddRange(new Control[] { tabFansBtn, tabPowerBtn, tabSysBtn, tabKeyboardBtn, tabHwBtn, tabAmdBtn });
    }

    void SwitchTab(string t)
    {
        currentTab = t;
        fansPanel.Visible = t == "fans";
        powerPanel.Visible = t == "power";
        sysPanel.Visible = t == "sys";
        hwPanel.Visible = t == "hw";
        keyboardPanel.Visible = t == "keyboard";
        amdPanel.Visible = t == "amd";
        Panel activePanel = t == "fans" ? fansPanel : (t == "power" ? powerPanel : (t == "sys" ? sysPanel : (t == "keyboard" ? keyboardPanel : (t == "amd" ? amdPanel : hwPanel))));
        if (activePanel != null) activePanel.BringToFront();
        titleLabel.BringToFront();
        foreach (Control c in Controls) if (c is RoundedPanel && c.Top == 48) c.BringToFront();
        SetSeg(tabFansBtn, t == "fans");
        SetSeg(tabPowerBtn, t == "power");
        SetSeg(tabSysBtn, t == "sys");
        SetSeg(tabHwBtn, t == "hw");
        SetSeg(tabKeyboardBtn, t == "keyboard");
        SetSeg(tabAmdBtn, t == "amd");

        int contentH = t == "fans" ? fansHeight : (t == "power" ? powerHeight : (t == "sys" ? sysHeight : (t == "keyboard" ? keyboardHeight : (t == "amd" ? amdHeight : hwHeight))));
        ClientSize = new Size(ClientSize.Width, 96 + contentH + 14);
        PerformLayout();
    }

    void SetSeg(RoundedButton b, bool active)
    {
        if (b.Tag is string && I18n[lang].ContainsKey((string)b.Tag)) b.Text = T((string)b.Tag);
        b.BaseColor = active ? DeepNavy : Color.Transparent;
        b.ForeColor = active ? SoftSky : Color.FromArgb(166, 178, 198);
        b.BorderColor = Color.Transparent;
        b.Invalidate();
    }

    void BuildFansTab()
    {
        fansPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 284, BackColor = Color.Transparent };
        Controls.Add(fansPanel);

        Font mono = new Font("Consolas", 10.5f, FontStyle.Bold);
        Image cpuImg = LoadTintedImg("cpu-tower.png", 26, SoftSky);
        Image gpuImg = LoadTintedImg("gpu.png", 26, SoftSky);

        var cpuCard = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = 54, Radius = 13, FillColor = BgCard, BorderColor = BorderSoft };
        fansPanel.Controls.Add(cpuCard);
        if (cpuImg != null) { cpuIconBox = new PictureBox { Left = 14, Top = 13, Width = 26, Height = 26, Image = cpuImg, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent }; cpuCard.Controls.Add(cpuIconBox); }
        cpuLabel = MakeLabel(46, 8, 370, 20, mono, Color.FromArgb(228, 236, 248), ContentAlignment.MiddleCenter);
        cpuDutyBar = new GlassBar { Left = 48, Top = 35, Width = 336, Height = 5, FillColor = SoftSky };
        cpuCard.Controls.AddRange(new Control[] { cpuLabel, cpuDutyBar });

        var gpuCard = new RoundedPanel { Left = 18, Top = 60, Width = 432, Height = 54, Radius = 13, FillColor = BgCard, BorderColor = BorderSoft };
        fansPanel.Controls.Add(gpuCard);
        if (gpuImg != null) { gpuIconBox = new PictureBox { Left = 14, Top = 13, Width = 26, Height = 26, Image = gpuImg, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent }; gpuCard.Controls.Add(gpuIconBox); }
        gpuLabel = MakeLabel(46, 8, 370, 20, mono, Color.FromArgb(228, 236, 248), ContentAlignment.MiddleCenter);
        gpuDutyBar = new GlassBar { Left = 48, Top = 35, Width = 336, Height = 5, FillColor = SoftMint };
        gpuCard.Controls.AddRange(new Control[] { gpuLabel, gpuDutyBar });

        warnLabel = MakeLabel(18, 118, 432, 16, new Font("Segoe UI", 8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleCenter);
        fansPanel.Controls.Add(warnLabel);

        quietBtn = new RoundedButton { Left = 18, Top = 140, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold) };
        balanceBtn = new RoundedButton { Left = 240, Top = 140, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold) };
        autoBtn = new RoundedButton { Left = 18, Top = 212, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold) };
        turboBtn = new RoundedButton { Left = 240, Top = 212, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold) };
        quietBtn.IconImage = MakeModeIcon("quiet");
        balanceBtn.IconImage = MakeModeIcon("balance");
        autoBtn.IconImage = MakeModeIcon("auto");
        turboBtn.IconImage = MakeModeIcon("turbo");

        quietBtn.Click += delegate { note = ""; SetMode("quiet"); SaveRegistryConfig(); UpdateButtons(); };
        balanceBtn.Click += delegate { note = ""; SetMode("balance"); SaveRegistryConfig(); UpdateButtons(); };
        turboBtn.Click += delegate { note = ""; SetMode("turbo"); SaveRegistryConfig(); UpdateButtons(); };
        autoBtn.Click += delegate { note = ""; SetMode("auto"); SaveRegistryConfig(); UpdateButtons(); };
        fansPanel.Controls.AddRange(new Control[] { quietBtn, balanceBtn, turboBtn, autoBtn });

        fansHeight = 284;
        fansPanel.Height = fansHeight;
    }

    static Image MakeModeIcon(string modeName)
    {
        var bmp = new Bitmap(28, 28);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (modeName == "quiet")
            {
                using (var p = new GraphicsPath())
                {
                    p.AddBezier(4, 22, 1, 11, 9, 2, 23, 4);
                    p.AddBezier(23, 4, 25, 16, 16, 26, 4, 22);
                    using (var b = new LinearGradientBrush(new Rectangle(3, 3, 22, 22), Color.FromArgb(190, 255, 116), Color.FromArgb(34, 160, 82), 45f)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(20, 92, 48), 1.2f)) g.DrawPath(pen, p);
                    using (var vein = new Pen(Color.FromArgb(210, 255, 190), 1.2f)) g.DrawBezier(vein, 5, 21, 12, 17, 15, 11, 21, 5);
                }
            }
            else if (modeName == "balance")
            {
                using (var b = new SolidBrush(Color.FromArgb(57, 210, 190))) g.FillEllipse(b, 3, 3, 22, 22);
                using (var p = new Pen(Color.FromArgb(225, 255, 255, 255), 2f)) { g.DrawEllipse(p, 4, 4, 20, 20); g.DrawLine(p, 8, 14, 20, 14); }
                using (var b = new SolidBrush(Color.FromArgb(26, 90, 90))) g.FillEllipse(b, 11, 11, 6, 6);
            }
            else if (modeName == "turbo")
            {
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new Point[] { new Point(16, 1), new Point(6, 15), new Point(12, 15), new Point(10, 27), new Point(22, 11), new Point(16, 11) });
                    using (var b = new LinearGradientBrush(new Rectangle(5, 1, 18, 26), Color.FromArgb(255, 238, 92), Color.FromArgb(245, 112, 24), 45f)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(190, 82, 20), 1f)) g.DrawPath(pen, p);
                }
            }
            else
            {
                using (var p = new Pen(Color.FromArgb(95, 190, 255), 3f)) g.DrawArc(p, 4, 4, 20, 20, 35, 285);
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new Point[] { new Point(20, 3), new Point(26, 10), new Point(17, 10) });
                    using (var b = new SolidBrush(Color.FromArgb(95, 190, 255))) g.FillPath(b, p);
                }
            }
        }
        return bmp;
    }

    void BuildPowerTab()
    {
        powerPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 390, BackColor = Color.Transparent };
        Controls.Add(powerPanel);

        var card = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = 310, Radius = 15, FillColor = BgCard, BorderColor = BorderSoft };
        powerPanel.Controls.Add(card);

        planLabel = MakeLabel(18, 16, 70, 22, new Font("Segoe UI", 9f, FontStyle.Bold), Color.FromArgb(212, 222, 238));
        planCombo = new GlassComboBox { Left = 92, Top = 12, Width = 322, Height = 30, AccentColor = SoftSky };
        planCombo.SelectedIndexChanged += delegate
        {
            if (applyingPower) return;
            if (planCombo.SelectedIndex == 1) ActivatePlan(GuidHighPerf);
            else if (planCombo.SelectedIndex == 2) ActivatePlan(GuidBalanced);
        };

        createPlanBtn = new RoundedButton { Left = 18, Top = 50, Width = 396, Height = 34, Radius = 10, BaseColor = DeepNavy, BorderColor = Color.Transparent, ForeColor = SoftSky, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold) };
        createPlanBtn.Click += delegate { CreateOrSelectCustomPlan(); };

        boostCheck = new CheckBox { Left = 18, Top = 92, Width = 396, Height = 22, Checked = true, UseMnemonic = false, ForeColor = Color.FromArgb(228, 236, 248), BackColor = Color.Transparent, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };

        // Используем реальный максимум процессора (detectedMaxCpuMhz), если в реестре еще ничего нет
        int acDef = Math.Min(detectedMaxCpuMhz, detectedMaxCpuMhz), dcDef = Math.Min(3200, detectedMaxCpuMhz);
        
        // Пытаемся подтянуть сохраненные значения из реестра сразу при создании вкладки
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(AppRegKey, false))
            {
                if (k != null)
                {
                    object vAc = k.GetValue("AcFreq");
                    if (vAc != null) int.TryParse(vAc.ToString(), out acDef);
                    object vDc = k.GetValue("DcFreq");
                    if (vDc != null) int.TryParse(vDc.ToString(), out dcDef);
                }
            }
        }
        catch { }

        acFreqTitle = MakeLabel(18, 124, 276, 20, new Font("Segoe UI", 9f, FontStyle.Bold), Color.FromArgb(228, 236, 248));
        acFreqBadge = new InlineNumericBadge { Left = 306, Top = 121, Width = 108, Height = 26, Minimum = 1200, Maximum = detectedMaxCpuMhz, Step = 25, Value = acDef, AccentColor = SoftSky };
        acFreqDesc = MakeLabel(18, 148, 396, 16, new Font("Segoe UI", 7.8f), Color.FromArgb(152, 166, 188));
        acFreqSlider = new ModernSlider { Left = 18, Top = 169, Width = 396, Height = 22, Minimum = 1200, Maximum = detectedMaxCpuMhz, Step = 25, Value = acDef, ActiveColor = SoftSky };
        
        // При изменении сразу сохраняем в реестр
        acFreqBadge.ValueChanged += delegate { acFreqSlider.Value = acFreqBadge.Value; SaveRegistryConfig(); };
        acFreqSlider.ValueChanged += delegate { acFreqBadge.Value = acFreqSlider.Value; };

        dcFreqTitle = MakeLabel(18, 201, 276, 20, new Font("Segoe UI", 9f, FontStyle.Bold), Color.FromArgb(228, 236, 248));
        dcFreqBadge = new InlineNumericBadge { Left = 306, Top = 198, Width = 108, Height = 26, Minimum = 1200, Maximum = detectedMaxCpuMhz, Step = 25, Value = dcDef, AccentColor = SoftMint };
        dcFreqDesc = MakeLabel(18, 225, 396, 16, new Font("Segoe UI", 7.8f), Color.FromArgb(152, 166, 188));
        dcFreqSlider = new ModernSlider { Left = 18, Top = 246, Width = 396, Height = 22, Minimum = 1200, Maximum = detectedMaxCpuMhz, Step = 25, Value = dcDef, ActiveColor = SoftMint };
        
        // При изменении сразу сохраняем в реестр
        dcFreqBadge.ValueChanged += delegate { dcFreqSlider.Value = dcFreqBadge.Value; SaveRegistryConfig(); };
        dcFreqSlider.ValueChanged += delegate { dcFreqBadge.Value = dcFreqSlider.Value; };

        powerStatusLabel = MakeLabel(18, 278, 396, 22, new Font("Segoe UI", 8.2f), SoftMint);
        card.Controls.AddRange(new Control[] { planLabel, planCombo, createPlanBtn, boostCheck, acFreqTitle, acFreqBadge, acFreqDesc, acFreqSlider, dcFreqTitle, dcFreqBadge, dcFreqDesc, dcFreqSlider, powerStatusLabel });

        applyPowerBtn = new RoundedButton { Left = 18, Top = 320, Width = 432, Height = 54, Radius = 14, BaseColor = DeepNavy, BorderColor = BorderSoft, ForeColor = SoftSky, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        applyPowerBtn.Click += delegate { ApplyPowerSettings(true); };
        powerPanel.Controls.Add(applyPowerBtn);

        powerHeight = 374;
        powerPanel.Height = powerHeight;
    }

    void BuildSystemTab()
    {
        sysPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 450, BackColor = Color.Transparent };
        Controls.Add(sysPanel);

        bool twoGpu = gpuListInfo.Count > 1;
        int hwH = twoGpu ? 296 : 276;
        var hwCard = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = hwH, Radius = 15, FillColor = BgCard, BorderColor = BorderSoft };
        sysPanel.Controls.Add(hwCard);

        var tModel = SysTitle(hwCard, 10, "hw_model");
        SysVal(hwCard, 26, laptopModelInfo, SoftSky);
        var tCpu = SysTitle(hwCard, 49, "hw_cpu");
        SysVal(hwCard, 65, cpuNameInfo, SoftSky);
        var tRam = SysTitle(hwCard, 88, "hw_ram");
        SysVal(hwCard, 104, ramInfo, SoftMint);
        var tGpu = SysTitle(hwCard, 127, "hw_gpu");
        SysVal(hwCard, 143, twoGpu ? "1. " + gpuListInfo[0] : gpuListInfo[0], GpuManufacturerColor(gpuListInfo[0]));
        if (twoGpu) SysVal(hwCard, 163, "2. " + gpuListInfo[1], GpuManufacturerColor(gpuListInfo[1]));

        int yOff = twoGpu ? 188 : 168;
        var tOs = SysTitle(hwCard, yOff, "hw_os");
        SysVal(hwCard, yOff + 16, osInfo, Color.FromArgb(196, 208, 228));
        var tBios = SysTitle(hwCard, yOff + 41, "hw_bios");
        SysVal(hwCard, yOff + 57, biosInfo, Color.FromArgb(196, 208, 228));

        int healthTop = hwH + 8;
        int healthH = 112;
        var healthCard = new RoundedPanel { Left = 18, Top = healthTop, Width = 432, Height = healthH, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        sysPanel.Controls.Add(healthCard);
        var tDisks = SysTitle(healthCard, 8, "sys_disks");
        string[] drives = string.IsNullOrEmpty(diskInfo) ? new string[0] : diskInfo.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries);
        SysVal(healthCard, 23, drives.Length > 0 ? "1. " + drives[0] : "—", Color.FromArgb(208, 220, 238));
        SysVal(healthCard, 41, drives.Length > 1 ? "2. " + drives[1] : "", Color.FromArgb(208, 220, 238));
        var tBattery = SysTitle(healthCard, 65, "sys_battery");
        batteryInfoLabel = SysVal(healthCard, 80, batteryInfo, SoftMint);
        healthCard.Tag = new Label[] { tDisks, tBattery };

        int dispTop = healthTop + healthH + 8;
        int dispH = 96;
        var dispCard = new RoundedPanel { Left = 18, Top = dispTop, Width = 432, Height = dispH, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        sysPanel.Controls.Add(dispCard);

        dispResTitle = MakeLabel(18, 12, 184, 20, new Font("Segoe UI", 8.8f, FontStyle.Bold), Color.FromArgb(212, 222, 238));
        dispResValue = MakeLabel(206, 12, 208, 20, new Font("Consolas", 9.5f, FontStyle.Bold), Color.FromArgb(228, 236, 248), ContentAlignment.MiddleRight);
        dispHzTitle = MakeLabel(18, 41, 180, 26, new Font("Segoe UI", 8.8f, FontStyle.Bold), Color.FromArgb(212, 222, 238));
        hzCombo = new GlassComboBox { Left = 206, Top = 38, Width = 208, Height = 28, AccentColor = SoftSky };
        hzCombo.SelectedIndexChanged += delegate { ApplyRefreshRateAuto(); };
        sysStatusLabel = MakeLabel(18, 70, 396, 20, new Font("Segoe UI", 8f), SoftMint);
        dispCard.Controls.AddRange(new Control[] { dispResTitle, dispResValue, dispHzTitle, hzCombo, sysStatusLabel });

        int btnTop = dispTop + dispH + 8;
        startupBtn = new RoundedButton { Left = 18, Top = btnTop, Width = 432, Height = 44, Radius = 13, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold) };
        startupBtn.Click += delegate { ToggleStartup(); };
        sysPanel.Controls.Add(startupBtn);


        themeBtn = new RoundedButton { Left = 18, Top = btnTop + 52, Width = 432, Height = 44, Radius = 13, BaseColor = BgCtrl, BorderColor = BorderSoft, ForeColor = SoftSky, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold) };
        themeBtn.Click += delegate { OpenThemePalette(); };
        themeBtn.Text = T("theme_btn") + ": " + ThemeName();
        sysPanel.Controls.Add(themeBtn);

        hwCard.Tag = new Label[] { tModel, tCpu, tRam, tGpu, tOs, tBios };
        PopulateDisplayModes();

        sysHeight = btnTop + 52 + 44;
        sysPanel.Height = sysHeight;
    }

    void BuildKeyboardTab()
    {
        keyboardPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 316, BackColor = Color.Transparent, Visible = false };
        Controls.Add(keyboardPanel);
        var card = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = 306, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        keyboardPanel.Controls.Add(card);
        card.Controls.Add(MakeLabel(16, 10, 396, 18, new Font("Segoe UI", 8.8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleLeft, false, "", "keyboard_title"));
        Color savedColor; int savedBrightness; bool savedRainbow, savedEnabled;
        KeyboardLampService.ReadSettings(out savedColor, out savedBrightness, out savedRainbow, out savedEnabled);
        keyboardColor = savedColor;
        card.Controls.Add(MakeLabel(16, 38, 396, 18, new Font("Segoe UI", 8.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleLeft, false, "", "keyboard_colors"));
        Color[] colors = { Color.White, Color.Red, Color.FromArgb(255, 128, 0), Color.Lime, Color.Cyan, Color.FromArgb(0, 96, 255), Color.FromArgb(160, 32, 240), Color.FromArgb(255, 0, 170) };
        for (int i = 0; i < colors.Length; i++)
        {
            int index = i; var swatch = new RoundedButton { Left = 17 + i * 49, Top = 60, Width = 34, Height = 27, Radius = 8, BaseColor = colors[i], BorderColor = BorderSoft, ForeColor = ContrastText(colors[i]), Font = new Font("Segoe UI", 7f, FontStyle.Bold), Text = "" };
            swatch.Click += delegate { SetKeyboardColor(colors[index]); ApplyKeyboardLight(); }; card.Controls.Add(swatch);
        }
        keyboardCustomBtn = HwButton(16, 98, 192, 30, "keyboard_custom");
        keyboardOffBtn = HwButton(224, 98, 192, 30, "keyboard_off");
        keyboardCustomBtn.Click += delegate { ChooseKeyboardColor(); };
        keyboardOffBtn.Click += delegate { keyboardRainbow.Checked = false; keyboardBrightness.Value = 0; ApplyKeyboardLight(); };
        card.Controls.AddRange(new Control[] { keyboardCustomBtn, keyboardOffBtn });
        card.Controls.Add(MakeLabel(16, 137, 290, 18, new Font("Segoe UI", 8.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleLeft, false, "", "keyboard_brightness"));
        keyboardPercent = MakeLabel(350, 137, 66, 18, new Font("Segoe UI", 8.4f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleRight);
        keyboardBrightness = new ModernSlider { Left = 18, Top = 165, Width = 396, Height = 22, Minimum = 0, Maximum = 100, Step = 1, Value = Math.Max(0, Math.Min(100, savedBrightness)), ActiveColor = SoftSky, TrackColor = BgPill };
        keyboardPercent.Text = keyboardBrightness.Value + "%";
        keyboardBrightness.ValueChanged += delegate { keyboardPercent.Text = keyboardBrightness.Value + "%"; ApplyKeyboardLight(); };
        keyboardRainbow = new CheckBox { Left = 16, Top = 197, Width = 400, Height = 24, BackColor = Color.Transparent, ForeColor = Color.FromArgb(224, 233, 247), Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), Checked = savedEnabled && savedRainbow, Tag = "keyboard_rainbow" };
        keyboardRainbow.CheckedChanged += delegate { ApplyKeyboardLight(); };
        keyboardFirmwareBtn = HwButton(16, 227, 400, 30, "keyboard_firmware");
        keyboardFirmwareBtn.Click += delegate { RestoreKeyboardFirmware(); };
        keyboardStatus = MakeLabel(16, 265, 400, 24, new Font("Segoe UI", 7.7f), SoftMint, ContentAlignment.MiddleLeft, true, "");
        card.Controls.AddRange(new Control[] { keyboardPercent, keyboardBrightness, keyboardRainbow, keyboardFirmwareBtn, keyboardStatus });
        keyboardAvailable = false; try { keyboardAvailable = A16KeyboardLampArray.Available(); } catch { }
        UpdateKeyboardControls();
        keyboardHeight = 316;
    }

    void BuildAmdPowerTab()
    {
        ClearExpiredAmdLog();
        amdLogResetTimer = new System.Windows.Forms.Timer { Interval = 60 * 60 * 1000 };
        amdLogResetTimer.Tick += delegate { ResetAmdLog(); };
        amdLogResetTimer.Start();
        amdPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 436, BackColor = BgBase, Visible = false };
        Controls.Add(amdPanel);
        var card = new RoundedPanel { Left = 18, Top = 0, Width = 452, Height = 428, Radius = 13, FillColor = BgCard, BorderColor = BorderSoft };
        amdPanel.Controls.Add(card);
        amdProfileLabel = MakeLabel(16, 10, 130, 22, new Font("Segoe UI", 8.5f, FontStyle.Bold), Color.FromArgb(212, 222, 238), text: T("amd_profile"));
        card.Controls.Add(amdProfileLabel);
        amdProfileCombo = new GlassComboBox { Left = 150, Top = 7, Width = 285, Height = 28, ForeColor = Color.FromArgb(228, 236, 248), AccentColor = SoftSky, BaseColor = BgCtrl, BorderColor = BorderSoft, Font = new Font("Segoe UI", 8.5f) };
        card.Controls.Add(amdProfileCombo);
        amdProfileCombo.SelectedIndexChanged += delegate { if (!amdLoading) { SaveAmdProfileInputs(); LoadAmdProfile(amdProfileCombo.SelectedIndex); } };

        string[] labels = new[] { "amd_stapm", "amd_fast", "amd_slow", "amd_temp" };
        int[] mins = new[] { 8, 8, 8, 60 }, maxs = new[] { 125, 125, 125, 105 };
        for (int i = 0; i < 4; i++)
        {
            int row = i, top = 43 + i * 55;
            card.Controls.Add(MakeLabel(14, top + 8, 112, 22, new Font("Segoe UI", 8.2f, FontStyle.Bold), Color.FromArgb(212, 222, 238), text: T(labels[i])));
            var slider = new ModernSlider { Left = 122, Top = top + 5, Width = 228, Height = 30, Minimum = mins[i], Maximum = maxs[i], Step = 1, ActiveColor = SoftSky, TrackColor = BgPill };
            var input = new InlineNumericBadge { Left = 355, Top = top + 6, Width = 80, Height = 26, Minimum = mins[i], Maximum = maxs[i], Value = i == 3 ? 90 : 45, BaseColor = BgCtrl, AccentColor = SoftSky, ForeColor = Color.FromArgb(228, 236, 248), Font = new Font("Consolas", 9f, FontStyle.Bold) };
            slider.ValueChanged += delegate { if (amdLoading) return; amdLoading = true; input.Value = slider.Value; amdLoading = false; SaveAmdProfileInputs(); };
            input.ValueChanged += delegate { if (amdLoading) return; amdLoading = true; slider.Value = (int)input.Value; amdLoading = false; SaveAmdProfileInputs(); };
            amdSliders[i] = slider; amdInputs[i] = input; card.Controls.Add(slider); card.Controls.Add(input);
        }
        amdBindCheck = new CheckBox { Left = 15, Top = 250, Width = 420, Height = 22, ForeColor = Color.White, Text = T("amd_bind") };
        amdWatchCheck = new CheckBox { Left = 15, Top = 275, Width = 265, Height = 22, ForeColor = Color.White, Text = T("amd_watch") };
        card.Controls.Add(amdBindCheck); card.Controls.Add(amdWatchCheck);
        amdIntervalLabel = MakeLabel(15, 301, 145, 22, new Font("Segoe UI", 8f, FontStyle.Bold), Color.FromArgb(212, 222, 238), text: T("amd_interval"));
        card.Controls.Add(amdIntervalLabel);
        amdIntervalInput = new InlineNumericBadge { Left = 165, Top = 300, Width = 66, Height = 26, Minimum = 5, Maximum = 300, Step = 1, Value = 15, BaseColor = BgCtrl, AccentColor = SoftSky, ForeColor = Color.FromArgb(228, 236, 248), Font = new Font("Consolas", 9f, FontStyle.Bold) };
        card.Controls.Add(amdIntervalInput);
        amdApplyButton = new RoundedButton { Left = 15, Top = 328, Width = 200, Height = 38, Radius = 10, BaseColor = DeepNavy, BorderColor = BorderSoft, ForeColor = Color.White, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Text = T("amd_apply") };
        amdLogButton = new RoundedButton { Left = 225, Top = 328, Width = 210, Height = 38, Radius = 10, BaseColor = BgCtrl, BorderColor = BorderSoft, ForeColor = SoftSky, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Text = T("amd_log") };
        card.Controls.Add(amdApplyButton); card.Controls.Add(amdLogButton);
        amdNoteLabel = MakeLabel(15, 376, 420, 38, new Font("Segoe UI", 7.1f), Color.FromArgb(160, 174, 196), text: T("amd_note"));
        card.Controls.Add(amdNoteLabel);
        amdApplyButton.Click += delegate { QueueAmdApply("manual"); };
        amdLogButton.Click += delegate { ShowAmdLog(); };
        amdBindCheck.CheckedChanged += delegate { if (!amdLoading) { SaveAmdOptions(); SaveRegistryConfig(); } };
        amdIntervalInput.ValueChanged += delegate { if (amdWatchTimer != null) amdWatchTimer.Interval = (int)amdIntervalInput.Value * 1000; if (!amdLoading) { SaveAmdOptions(); SaveRegistryConfig(); } };
        amdWatchCheck.CheckedChanged += delegate
        {
            if (amdLoading) return;
            if (amdWatchCheck.Checked) { if (amdWatchTimer == null) { amdWatchTimer = new System.Windows.Forms.Timer(); amdWatchTimer.Tick += delegate { QueueAmdCheck(); }; } amdWatchTimer.Interval = (int)amdIntervalInput.Value * 1000; amdWatchTimer.Start(); AmdLog("Автопроверка включена: раз в " + amdIntervalInput.Value + " сек."); }
            else { if (amdWatchTimer != null) amdWatchTimer.Stop(); AmdLog("Автопроверка выключена."); }
            SaveAmdOptions();
            SaveRegistryConfig();
        };
        amdHeight = 436;
        FillAmdProfileNames();
        LoadAmdProfile(ModeIndex(mode));
    }

    int ModeIndex(string m) { return m == "quiet" ? 0 : (m == "balance" ? 1 : (m == "turbo" ? 3 : 2)); }
    int[] AmdProfile(int i) { return i == 0 ? amdQuiet : (i == 1 ? amdBalance : (i == 2 ? amdAuto : amdTurbo)); }
    void FillAmdProfileNames()
    {
        if (amdProfileCombo == null) return;
        amdLoading = true; amdProfileCombo.Items.Clear();
        amdProfileCombo.Items.AddRange(new[] { T("quiet"), T("balance"), T("auto"), T("turbo") });
        amdProfileCombo.SelectedIndex = Math.Max(0, Math.Min(3, ModeIndex(mode)));
        amdLoading = false;
    }
    void LoadAmdProfile(int index)
    {
        if (amdInputs[0] == null) return;
        amdLoadedProfileIndex = Math.Max(0, Math.Min(3, index));
        int[] values = AmdProfile(amdLoadedProfileIndex);
        amdLoading = true;
        for (int i = 0; i < 4; i++) { int v = Math.Max((int)amdInputs[i].Minimum, Math.Min((int)amdInputs[i].Maximum, values[i])); amdInputs[i].Value = v; amdSliders[i].Value = v; }
        amdLoading = false;
    }
    void SaveAmdProfileInputs()
    {
        if (amdLoading || amdProfileCombo == null || amdLoadedProfileIndex < 0 || amdInputs[0] == null) return;
        int[] values = AmdProfile(amdLoadedProfileIndex);
        for (int i = 0; i < 4; i++) values[i] = (int)amdInputs[i].Value;
        SaveRegistryConfig();
    }
    void SyncAmdProfileToMode()
    {
        if (amdProfileCombo == null) return;
        SaveAmdProfileInputs();
        int index = ModeIndex(mode);
        amdLoading = true; amdProfileCombo.SelectedIndex = index; amdLoading = false;
        LoadAmdProfile(index);
        if (amdBindCheck != null && amdBindCheck.Checked) QueueAmdApply("профиль " + mode);
    }

    string AmdToolPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GigabyteA16Tuner", "RyzenAdj", "ryzenadj.exe"); } }
    string AmdArgs(int[] v) { return "--stapm-limit=" + (v[0] * 1000) + " --fast-limit=" + (v[1] * 1000) + " --slow-limit=" + (v[2] * 1000) + " --tctl-temp=" + v[3] + " --info"; }
    void QueueAmdApply(string source)
    {
        if (amdBusy) { AmdLog("Команда пропущена: RyzenAdj уже выполняется."); return; }
        int[] values = (int[])AmdProfile(amdProfileCombo.SelectedIndex).Clone();
        amdBusy = true; amdApplyButton.Enabled = false;
        Task.Run(delegate
        {
            ProcessResult result = RunAmdTool(AmdArgs(values));
            AmdLog("Применение (" + source + "), код " + result.Code + ":\r\n" + result.Output);
            BeginInvoke(new MethodInvoker(delegate { amdBusy = false; amdApplyButton.Enabled = true; if (result.Code != 0 && amdWatchCheck.Checked) StopAmdWatchAfterError("Применение не удалось"); }));
        });
    }
    void StopAmdWatchAfterError(string reason)
    {
        // Keep the user's saved preference checked. A runtime RyzenAdj error should
        // stop retries for this session without silently clearing that preference.
        if (amdWatchTimer != null) amdWatchTimer.Stop();
        AmdLog("Автопроверка остановлена: " + reason + ". Галочка сохранена; повторный запуск будет при следующем старте.");
    }
    void QueueAmdCheck()
    {
        if (amdBusy || amdProfileCombo == null || amdProfileCombo.SelectedIndex < 0) return;
        int[] target = (int[])AmdProfile(amdProfileCombo.SelectedIndex).Clone();
        amdBusy = true;
        Task.Run(delegate
        {
            ProcessResult read = RunAmdTool("--info");
            decimal fast = 0, slow = 0, temp = 0;
            bool parsed = read.Code == 0 && TryAmdLimit(read.Output, "PPT LIMIT FAST", out fast) && TryAmdLimit(read.Output, "PPT LIMIT SLOW", out slow) && TryAmdLimit(read.Output, "THM LIMIT CORE", out temp);
            if (!parsed)
            {
                AmdLog("Автопроверка: чтение RyzenAdj не удалось (код " + read.Code + "): " + read.Output);
                BeginInvoke(new MethodInvoker(delegate { amdBusy = false; StopAmdWatchAfterError("не удалось прочитать лимиты"); })); return;
            }
            bool mismatch = Math.Abs(fast - target[1]) > 0.6m || Math.Abs(slow - target[2]) > 0.6m || Math.Abs(temp - target[3]) > 0.6m;
            if (mismatch)
            {
                AmdLog("Обнаружено изменение PPT/температурного лимита; повторяю заданный профиль.");
                Thread.Sleep(3000);
                ProcessResult write = RunAmdTool(AmdArgs(target));
                AmdLog("Автовосстановление, код " + write.Code + ":\r\n" + write.Output);
                if (write.Code != 0) BeginInvoke(new MethodInvoker(delegate { StopAmdWatchAfterError("RyzenAdj завершился с ошибкой"); }));
            }
            BeginInvoke(new MethodInvoker(delegate { amdBusy = false; }));
        });
    }
    bool TryAmdLimit(string output, string key, out decimal value)
    {
        value = 0;
        foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) continue;
            string[] cells = line.Split('|');
            return cells.Length > 2 && Decimal.TryParse(cells[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
        }
        return false;
    }
    ProcessResult RunAmdTool(string args)
    {
        try
        {
            if (!File.Exists(AmdToolPath))
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                string dir = Path.GetDirectoryName(AmdToolPath); Directory.CreateDirectory(dir);
                string zip = Path.Combine(dir, "ryzenadj-win64.zip");
                using (var wc = new WebClient()) wc.DownloadFile("https://github.com/FlyGoat/RyzenAdj/releases/download/v0.19.0/ryzenadj-win64.zip", zip);
                ZipFile.ExtractToDirectory(zip, dir); try { File.Delete(zip); } catch { }
                if (!File.Exists(AmdToolPath)) return new ProcessResult { Code = -1, Output = "В загруженном архиве нет ryzenadj.exe." };
                AmdLog("RyzenAdj 0.19.0 загружен из официального GitHub Releases.");
            }
            var start = new ProcessStartInfo { FileName = AmdToolPath, Arguments = args, WorkingDirectory = Path.GetDirectoryName(AmdToolPath), UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(start))
            {
                Task<string> stdout = Task.Factory.StartNew(delegate { return p.StandardOutput.ReadToEnd(); });
                Task<string> stderr = Task.Factory.StartNew(delegate { return p.StandardError.ReadToEnd(); });
                p.WaitForExit();
                return new ProcessResult { Code = p.ExitCode, Output = stdout.Result + stderr.Result };
            }
        }
        catch (Exception ex) { return new ProcessResult { Code = -1, Output = ex.Message }; }
    }
    sealed class ProcessResult { public int Code; public string Output; }
    void AmdLog(string message)
    {
        string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message;
        try { Directory.CreateDirectory(Path.GetDirectoryName(amdLogPath)); File.AppendAllText(amdLogPath, line + Environment.NewLine); } catch { }
        if (amdLogForm != null && !amdLogForm.IsDisposed) try { amdLogForm.Append(line); } catch { }
    }
    void ClearExpiredAmdLog()
    {
        try { if (File.Exists(amdLogPath) && DateTime.Now - File.GetLastWriteTime(amdLogPath) >= TimeSpan.FromHours(1)) ResetAmdLog(); } catch { }
    }
    void ResetAmdLog()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(amdLogPath)); File.WriteAllText(amdLogPath, ""); } catch { }
        if (amdLogForm != null && !amdLogForm.IsDisposed) try { amdLogForm.ClearLog(); } catch { }
    }
    void ShowAmdLog()
    {
        if (amdLogForm == null || amdLogForm.IsDisposed) amdLogForm = new AmdLogForm(amdLogPath);
        amdLogForm.Show(this); amdLogForm.BringToFront();
    }

    void UpdateKeyboardControls()
    {
        if (keyboardBrightness == null) return;
        keyboardStatus.Text = T(keyboardAvailable ? "keyboard_found" : "keyboard_missing");
        keyboardStatus.ForeColor = keyboardAvailable ? SoftMint : SoftCoral;
        // Keep controls usable when HID is temporarily unavailable; the worker retries writes.
        keyboardBrightness.Enabled = keyboardRainbow.Enabled = keyboardCustomBtn.Enabled = keyboardOffBtn.Enabled = true;
    }

    void SetKeyboardColor(Color color)
    {
        keyboardColor = color;
    }

    void ChooseKeyboardColor()
    {
        using (ColorDialog d = new ColorDialog { Color = keyboardColor, FullOpen = true, SolidColorOnly = true })
            if (d.ShowDialog(this) == DialogResult.OK) { SetKeyboardColor(d.Color); ApplyKeyboardLight(); }
    }

    void ApplyKeyboardLight()
    {
        if (keyboardBrightness == null) return;
        if (keyboardRainbow.Checked) A16KeyboardLampArray.SetRainbow(keyboardColor, keyboardBrightness.Value);
        else A16KeyboardLampArray.SetColor(keyboardColor, keyboardBrightness.Value);
        keyboardStatus.Text = T("keyboard_saved");
        keyboardStatus.ForeColor = SoftMint;
    }

    void RestoreKeyboardFirmware()
    {
        KeyboardLampService.Save(keyboardColor, keyboardBrightness.Value, false, false);
        A16KeyboardLampArray.FirmwareMode();
        keyboardRainbow.Checked = false;
        keyboardStatus.Text = T("keyboard_firmware");
        keyboardStatus.ForeColor = SoftMint;
    }
    void BuildHardwareTab()
    {
        hwPanel = new Panel { Left = 0, Top = 96, Width = ClientSize.Width, Height = 334, BackColor = Color.Transparent, Visible = false };
        Controls.Add(hwPanel);
        gpuDeviceCard = new RoundedPanel { Left = 18, Top = 148, Width = 432, Height = 76, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        chargeDeviceCard = new RoundedPanel { Left = 18, Top = 232, Width = 432, Height = 94, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        afterburnerCard = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = 140, Radius = 14, FillColor = BgCard, BorderColor = BorderSoft };
        hwPanel.Controls.AddRange(new Control[] { gpuDeviceCard, chargeDeviceCard, afterburnerCard });
        gpuDeviceCard.Controls.Add(MakeLabel(16, 8, 396, 18, new Font("Segoe UI", 8.8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleLeft, false, "", "gpu_mode_title"));
        gpuHybridBtn = HwButton(16, 31, 192, 34, "gpu_hybrid"); gpuDiscreteBtn = HwButton(224, 31, 192, 34, "gpu_discrete");
        gpuHybridBtn.Click += delegate { SetGpuMode(0); }; gpuDiscreteBtn.Click += delegate { SetGpuMode(1); };
        gpuDeviceCard.Controls.AddRange(new Control[] { gpuHybridBtn, gpuDiscreteBtn });
        toolTip.SetToolTip(gpuHybridBtn, T("gpu_hybrid_desc")); toolTip.SetToolTip(gpuDiscreteBtn, T("gpu_discrete_desc"));
        chargeDeviceCard.Controls.Add(MakeLabel(16, 8, 396, 18, new Font("Segoe UI", 8.8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleLeft, false, "", "charge_title"));
        charge60Btn = HwButton(16, 31, 120, 34, "charge_60"); charge80Btn = HwButton(156, 31, 120, 34, "charge_80"); charge100Btn = HwButton(296, 31, 120, 34, "charge_100");
        charge60Btn.Click += delegate { SetChargeLimit(60); }; charge80Btn.Click += delegate { SetChargeLimit(80); }; charge100Btn.Click += delegate { SetChargeLimit(100); };
        hwChargeStatus = MakeLabel(16, 67, 400, 18, new Font("Segoe UI", 7.6f), SoftMint, ContentAlignment.MiddleLeft, true, "");
        chargeDeviceCard.Controls.AddRange(new Control[] { charge60Btn, charge80Btn, charge100Btn, hwChargeStatus });
        afterburnerExe = FindAfterburnerExe();
        afterburnerCard.Controls.Add(MakeLabel(16, 8, 396, 18, new Font("Segoe UI", 8.8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleLeft, false, "", "ab_title"));
        afterburnerCheck = new CheckBox { Left = 16, Top = 30, Width = 400, Height = 24, BackColor = Color.Transparent, ForeColor = Color.FromArgb(224, 233, 247), Font = new Font("Segoe UI", 8.2f, FontStyle.Bold) };
        afterburnerStatus = MakeLabel(16, 53, 400, 18, new Font("Segoe UI", 7.4f), SoftMint, ContentAlignment.MiddleLeft, true, "");
        var abQuietLabel = MakeLabel(12, 81, 92, 20, new Font("Segoe UI", 7.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleCenter, false, "", "ab_quiet");
        var abBalanceLabel = MakeLabel(114, 81, 92, 20, new Font("Segoe UI", 7.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleCenter, false, "", "ab_balance");
        var abAutoLabel = MakeLabel(216, 81, 92, 20, new Font("Segoe UI", 7.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleCenter, false, "", "ab_auto");
        var abTurboLabel = MakeLabel(318, 81, 92, 20, new Font("Segoe UI", 7.4f, FontStyle.Bold), Color.FromArgb(205, 217, 236), ContentAlignment.MiddleCenter, false, "", "ab_turbo");
        afterburnerQuietProfile = ProfileBadge(16, afterburnerQuiet);
        afterburnerBalanceProfile = ProfileBadge(118, afterburnerBalance);
        afterburnerAutoProfile = ProfileBadge(220, afterburnerAuto);
        afterburnerTurboProfile = ProfileBadge(322, afterburnerTurbo);
        afterburnerCheck.CheckedChanged += delegate { if (afterburnerExe.Length > 0) afterburnerEnabled = afterburnerCheck.Checked; SaveRegistryConfig(); UpdateAfterburnerControls(); };
        afterburnerQuietProfile.ValueChanged += delegate { afterburnerQuiet = (int)afterburnerQuietProfile.Value; SaveRegistryConfig(); };
        afterburnerBalanceProfile.ValueChanged += delegate { afterburnerBalance = (int)afterburnerBalanceProfile.Value; SaveRegistryConfig(); };
        afterburnerAutoProfile.ValueChanged += delegate { afterburnerAuto = (int)afterburnerAutoProfile.Value; SaveRegistryConfig(); };
        afterburnerTurboProfile.ValueChanged += delegate { afterburnerTurbo = (int)afterburnerTurboProfile.Value; SaveRegistryConfig(); };
        afterburnerCard.Controls.AddRange(new Control[] { afterburnerCheck, afterburnerStatus, abQuietLabel, afterburnerQuietProfile, abBalanceLabel, afterburnerBalanceProfile, abAutoLabel, afterburnerAutoProfile, abTurboLabel, afterburnerTurboProfile });
        hwHeight = 334;
        UpdateAfterburnerControls();
    }

    InlineNumericBadge ProfileBadge(int left, int value)
    {
        var badge = new InlineNumericBadge { Left = left, Top = 103, Width = 84, Height = 26, Minimum = 1, Maximum = 5, Step = 1, Value = value, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        badge.SetPalette(BgCtrl, SoftSky);
        return badge;
    }

    static string FindAfterburnerExe()
    {
        string[] roots = { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) };
        foreach (string root in roots)
        {
            if (string.IsNullOrEmpty(root)) continue;
            string candidate = Path.Combine(root, "MSI Afterburner", "MSIAfterburner.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return "";
    }

    bool IsAfterburnerRunning()
    {
        try { return Process.GetProcessesByName("MSIAfterburner").Length > 0; } catch { return false; }
    }

    void UpdateAfterburnerControls()
    {
        if (afterburnerCheck == null) return;
        afterburnerCheck.Text = T("ab_enabled");
        afterburnerCheck.Checked = afterburnerEnabled;
        afterburnerCheck.Enabled = afterburnerExe.Length > 0;
        bool profileEnabled = afterburnerEnabled && afterburnerExe.Length > 0;
        afterburnerQuietProfile.Enabled = afterburnerBalanceProfile.Enabled = afterburnerAutoProfile.Enabled = afterburnerTurboProfile.Enabled = profileEnabled;
        afterburnerStatus.Text = afterburnerExe.Length > 0 ? T("ab_found") : T("ab_not_found");
        afterburnerStatus.ForeColor = afterburnerExe.Length > 0 ? SoftMint : SoftCoral;
    }

    void ApplyAfterburnerProfile(string selectedMode)
    {
        if (!afterburnerEnabled || afterburnerExe.Length == 0) return;
        int profile = selectedMode == "quiet" ? afterburnerQuiet : (selectedMode == "balance" ? afterburnerBalance : (selectedMode == "auto" ? afterburnerAuto : afterburnerTurbo));
        try { Process.Start(new ProcessStartInfo(afterburnerExe, "-Profile" + profile) { UseShellExecute = false, CreateNoWindow = true }); }
        catch { }
    }

    RoundedButton HwButton(int left, int top, int width, int height, string key)
    {
        return new RoundedButton { Left = left, Top = top, Width = width, Height = height, Radius = 11, BaseColor = BgCtrl, BorderColor = BorderSoft, ForeColor = Color.FromArgb(224, 233, 247), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Text = T(key), Tag = key };
    }

    bool HasMethod(ManagementObject obj, string method)
    {
        if (obj == null) return false;
        try { obj.GetMethodParameters(method); return true; } catch { return false; }
    }

    void UpdateHardwareControls()
    {
        if (hwPanel == null) return;
        bool gpuAvailable = !gpuControlHidden && HasMethod(setObj, "SetPEG2orSG2") && HasMethod(getObj, "GetPEG2orSG2");
        bool chargeAvailable = !chargeControlHidden && HasMethod(setObj, "SetChargePolicy") && HasMethod(setObj, "SetChargeStop") && HasMethod(getObj, "GetChargePolicy") && HasMethod(getObj, "GetChargeStop");
        int gpu = gpuAvailable ? Read("GetPEG2orSG2") : -1;
        gpuAvailable = gpuAvailable && (gpu == 0 || gpu == 1);
        gpuDeviceCard.Visible = gpuAvailable;
        if (!gpuAvailable) gpuControlHidden = true;
        gpuHybridBtn.Enabled = gpuDiscreteBtn.Enabled = gpuAvailable;
        gpuHybridBtn.Text = T("gpu_hybrid"); gpuDiscreteBtn.Text = T("gpu_discrete");
        SelectHwButton(gpuHybridBtn, gpu == 0); SelectHwButton(gpuDiscreteBtn, gpu == 1);

        bool chargeMethodsAvailable = chargeAvailable;
        int policy = chargeMethodsAvailable ? Read("GetChargePolicy") : -1;
        int rawLimit = chargeMethodsAvailable ? Read("GetChargeStop") : -1;
        // Policy 0 is the firmware's standard/unrestricted behavior. Policy 1
        // uses the stop threshold, including an explicit 100% threshold.
        int limit = policy == 0 ? 100 : (policy == 1 ? rawLimit : -1);
        bool recognizedLimit = policy == 0 || (policy == 1 && (rawLimit == 60 || rawLimit == 80 || rawLimit == 100));
        chargeDeviceCard.Visible = chargeMethodsAvailable;
        if (!chargeMethodsAvailable) chargeControlHidden = true;
        charge60Btn.Enabled = charge80Btn.Enabled = charge100Btn.Enabled = chargeMethodsAvailable;
        hwChargeStatus.Text = recognizedLimit ? T("hw_ready") + ": " + limit + "%" : T("hw_error");
        charge60Btn.Text = T("charge_60"); charge80Btn.Text = T("charge_80"); charge100Btn.Text = T("charge_100");
        SelectHwButton(charge60Btn, limit == 60); SelectHwButton(charge80Btn, limit == 80); SelectHwButton(charge100Btn, limit == 100);
    }

    void SelectHwButton(RoundedButton button, bool selected)
    {
        button.BaseColor = selected ? DeepNavy : BgCtrl; button.ForeColor = selected ? SoftSky : Color.FromArgb(224, 233, 247); button.BorderColor = BorderSoft; button.Invalidate();
    }

    void SetGpuMode(int raw)
    {
        bool ok = Write("SetPEG2orSG2", raw) && Read("GetPEG2orSG2") == raw;
        if (ok)
        {
            StoreHardwareValue("GpuMode", raw);
            RoundedButton source = raw == 0 ? gpuHybridBtn : gpuDiscreteBtn;
            toolTip.Show(T(raw == 0 ? "gpu_hybrid_desc" : "gpu_discrete_desc") + " " + T("gpu_reboot"), source, 4000);
        }
        else gpuControlHidden = true;
        UpdateHardwareControls();
    }

    void SetChargeLimit(int limit)
    {
        // On this A16 firmware the working sequence is the same for every
        // threshold: write the percentage, then enable the charge-stop policy.
        bool ok = Write("SetChargeStop", limit) && Write("SetChargePolicy", 1);
        int actualPolicy = Read("GetChargePolicy");
        int actualStop = Read("GetChargeStop");
        ok = ok && actualPolicy == 1 && actualStop == limit;
        if (ok) { StoreHardwareValue("ChargeLimit", limit); hwChargeStatus.Text = T("hw_ready") + ": " + limit + "%"; }
        else
        {
            // Keep the controls visible so a failed write can be retried and
            // diagnosed instead of making the feature disappear.
            hwChargeStatus.Text = T("hw_error");
        }
        UpdateHardwareControls();
    }

    void StoreHardwareValue(string name, int value)
    {
        try { using (var k = Registry.CurrentUser.CreateSubKey(AppRegKey)) if (k != null) k.SetValue(name, value); }
        catch { }
    }

    Label SysTitle(Control p, int top, string key)
    {
        var l = MakeLabel(18, top, 396, 15, new Font("Segoe UI", 7.8f, FontStyle.Bold), Color.FromArgb(150, 166, 190), ContentAlignment.MiddleLeft, false, "", key);
        p.Controls.Add(l);
        return l;
    }

    Label SysVal(Control p, int top, string text, Color col)
    {
        var l = MakeLabel(18, top, 396, 19, new Font("Segoe UI", 8.8f, FontStyle.Bold), col, ContentAlignment.MiddleLeft, true, text);
        p.Controls.Add(l);
        return l;
    }

    void PopulateDisplayModes()
    {
        DEVMODE cur = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
        if (!EnumDisplaySettings(null, -1, ref cur)) return;
        dispResValue.Text = string.Format("{0} x {1} ({2} Hz)", cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency);

        var freqs = new SortedSet<int>();
        DEVMODE m = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
        int idx = 0;
        while (EnumDisplaySettings(null, idx++, ref m))
            if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight && m.dmBitsPerPel == cur.dmBitsPerPel && m.dmDisplayFrequency > 1)
                freqs.Add(m.dmDisplayFrequency);

        availableHzList.Clear();
        hzCombo.Items.Clear();
        int sel = 0, i = 0;
        foreach (int hz in freqs) { availableHzList.Add(hz); hzCombo.Items.Add(hz + " Hz"); if (hz == cur.dmDisplayFrequency) sel = i; i++; }
        if (hzCombo.Items.Count > 0) hzCombo.SelectedIndex = sel;
    }

    void ApplyRefreshRateAuto()
    {
        if (hzCombo.SelectedIndex < 0 || hzCombo.SelectedIndex >= availableHzList.Count) return;
        int hz = availableHzList[hzCombo.SelectedIndex];
        DEVMODE dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
        if (!EnumDisplaySettings(null, -1, ref dm)) return;
        if (dm.dmDisplayFrequency == hz) return;

        dm.dmDisplayFrequency = hz;
        dm.dmFields = 0x400000;
        if (ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, 0x01, IntPtr.Zero) == 0)
        {
            lastSysStatusKey = "hz_applied"; lastSysVal = hz;
            sysStatusLabel.ForeColor = SoftMint;
            RefreshSysStatusText();
            PopulateDisplayModes();
        }
        else
        {
            lastSysStatusKey = "hz_err";
            sysStatusLabel.ForeColor = SoftCoral;
            sysStatusLabel.Text = T("hz_err");
        }
    }

    void RefreshPowerStatusText()
    {
        if (string.IsNullOrEmpty(lastPowerStatusKey)) return;
        powerStatusLabel.Text = lastPowerStatusKey == "power_applied"
            ? string.Format(T("power_applied"), lastPowerVal1, lastPowerVal2)
            : T(lastPowerStatusKey);
    }

    void RefreshSysStatusText()
    {
        if (string.IsNullOrEmpty(lastSysStatusKey)) return;
        sysStatusLabel.Text = lastSysStatusKey == "hz_applied"
            ? string.Format(T("hz_applied"), lastSysVal)
            : T(lastSysStatusKey);
    }

    void ApplyLanguage()
    {
        Text = laptopModelInfo;
        titleLabel.Text = T("title");
        langBtn.Text = lang == "ru" ? "ENG" : "РУС";
        trayOpenItem.Text = lang == "ru" ? "\u041E\u0442\u043A\u0440\u044B\u0442\u044C" : "Open";
        trayExitItem.Text = lang == "ru" ? "\u0412\u044B\u0445\u043E\u0434" : "Exit";
        trayIcon.Text = TrayCaption();
        tabFansBtn.Text = T("tab_fans"); tabPowerBtn.Text = T("tab_power"); tabSysBtn.Text = T("tab_sys"); tabHwBtn.Text = T("tab_hw"); tabKeyboardBtn.Text = T("tab_keyboard"); tabAmdBtn.Text = T("tab_amd");
        toolTip.SetToolTip(gpuHybridBtn, T("gpu_hybrid_desc")); toolTip.SetToolTip(gpuDiscreteBtn, T("gpu_discrete_desc"));
        quietBtn.Text = T("quiet"); balanceBtn.Text = T("balance"); turboBtn.Text = T("turbo"); autoBtn.Text = T("auto");

        string u = lang == "ru" ? " МГц" : " MHz";
        acFreqBadge.Suffix = dcFreqBadge.Suffix = u;

        toolTip.SetToolTip(infoBtn, T("tip_info")); toolTip.SetToolTip(ghBtn, T("tip_gh"));
        toolTip.SetToolTip(quietBtn, T("tip_quiet")); toolTip.SetToolTip(balanceBtn, T("tip_balance")); toolTip.SetToolTip(turboBtn, T("tip_turbo")); toolTip.SetToolTip(autoBtn, T("tip_auto"));
        toolTip.SetToolTip(boostCheck, T("tip_boost"));
        toolTip.SetToolTip(acFreqBadge, T("tip_freq")); toolTip.SetToolTip(dcFreqBadge, T("tip_freq"));

        applyingPower = true;
        int prev = Math.Max(0, planCombo.SelectedIndex);
        planCombo.Items.Clear();
        planCombo.Items.AddRange(new[] { T("plan_custom"), T("plan_high"), T("plan_bal") });
        planCombo.SelectedIndex = prev;
        applyingPower = false;

        planLabel.Text = T("plan_lbl"); createPlanBtn.Text = T("create_plan"); boostCheck.Text = T("boost_lbl");
        acFreqTitle.Text = T("ac_freq"); acFreqDesc.Text = T("ac_desc");
        dcFreqTitle.Text = T("dc_freq"); dcFreqDesc.Text = T("dc_desc");
        applyPowerBtn.Text = T("apply_power");
        if (amdPanel != null)
        {
            FillAmdProfileNames();
            LoadAmdProfile(ModeIndex(mode));
            amdProfileLabel.Text = T("amd_profile"); amdIntervalLabel.Text = T("amd_interval"); amdBindCheck.Text = T("amd_bind"); amdWatchCheck.Text = T("amd_watch"); amdApplyButton.Text = T("amd_apply"); amdLogButton.Text = T("amd_log"); amdNoteLabel.Text = T("amd_note");
            amdProfileCombo.AccentColor = SoftSky; amdProfileCombo.BaseColor = BgCtrl; amdProfileCombo.BorderColor = BorderSoft;
            foreach (ModernSlider slider in amdSliders) if (slider != null) { slider.ActiveColor = SoftSky; slider.TrackColor = BgPill; slider.Invalidate(); }
            string[] keys = new[] { "amd_stapm", "amd_fast", "amd_slow", "amd_temp" };
            Control card = amdPanel.Controls.Count > 0 ? amdPanel.Controls[0] : null;
            if (card != null) foreach (Control child in card.Controls) if (child is Label && child.Top >= 45 && child.Top <= 220) { int i = (child.Top - 51) / 55; if (i >= 0 && i < keys.Length) child.Text = T(keys[i]); }
        }

        foreach (Control c in sysPanel.Controls)
            if (c.Tag is Label[]) foreach (Label lbl in (Label[])c.Tag) if (lbl.Tag is string) lbl.Text = T((string)lbl.Tag);
        foreach (Control card in hwPanel.Controls)
            foreach (Control child in card.Controls)
                if (child.Tag is string && I18n[lang].ContainsKey((string)child.Tag)) child.Text = T((string)child.Tag);
        foreach (Control child in keyboardPanel.Controls[0].Controls)
            if (child.Tag is string && I18n[lang].ContainsKey((string)child.Tag)) child.Text = T((string)child.Tag);
        keyboardCustomBtn.Text = T("keyboard_custom"); keyboardOffBtn.Text = T("keyboard_off"); keyboardFirmwareBtn.Text = T("keyboard_firmware");
        UpdateKeyboardControls(); UpdateAfterburnerControls();

        dispResTitle.Text = T("disp_res"); dispHzTitle.Text = T("disp_hz");
        UpdateStartupBtn();
        if (batteryInfoLabel != null) batteryInfoLabel.Text = FormatBatteryInfo();
        themeBtn.Text = T("theme_btn") + ": " + ThemeName();
        RefreshPowerStatusText();
        RefreshSysStatusText();
        SwitchTab(currentTab);
        UpdateButtons();
        UpdateHardwareControls();
    }

    bool RunPowerCfg(string args)
    {
        try
        {
            using (var p = Process.Start(new ProcessStartInfo("powercfg.exe", args) { CreateNoWindow = true, UseShellExecute = false }))
            { p.WaitForExit(5000); return p.ExitCode == 0; }
        }
        catch { return false; }
    }

    void CreateOrSelectCustomPlan()
    {
        if (RunPowerCfg("/DUPLICATESCHEME " + GuidHighPerf + " " + GuidCustomPlan))
            RunPowerCfg("/CHANGENAME " + GuidCustomPlan + " \"" + (lang == "ru" ? "A16 Свой профиль" : "A16 Custom Profile") + "\"");
        if (RunPowerCfg("/SETACTIVE " + GuidCustomPlan))
        {
            applyingPower = true;
            planCombo.SelectedIndex = 0;
            applyingPower = false;
            lastPowerStatusKey = "plan_created";
            powerStatusLabel.ForeColor = SoftMint;
            RefreshPowerStatusText();
            SaveRegistryConfig();
        }
        else { lastPowerStatusKey = "power_err"; powerStatusLabel.ForeColor = SoftCoral; RefreshPowerStatusText(); }
    }

    void ActivatePlan(string guid)
    {
        if (RunPowerCfg("/SETACTIVE " + guid))
        {
            lastPowerStatusKey = "";
            powerStatusLabel.ForeColor = SoftMint;
            powerStatusLabel.Text = planCombo.Text;
            ApplyPowerSettings(false);
            SaveRegistryConfig();
        }
        else { lastPowerStatusKey = "power_err"; powerStatusLabel.ForeColor = SoftCoral; RefreshPowerStatusText(); }
    }

    void ApplyPowerSettings(bool saveToReg)
    {
        applyingPower = true;
        string g = planCombo.SelectedIndex == 0 ? GuidCustomPlan : (planCombo.SelectedIndex == 2 ? GuidBalanced : GuidHighPerf);
        if (planCombo.SelectedIndex == 0) RunPowerCfg("/DUPLICATESCHEME " + GuidHighPerf + " " + GuidCustomPlan);
        int ac = acFreqSlider.Value, dc = dcFreqSlider.Value, b = boostCheck.Checked ? 2 : 0;

        bool ok = SetPlanLimits(g, ac, dc, b)
                & SetPlanLimits(GuidHighPerf, ac, dc, b)
                & SetPlanLimits(GuidBalanced, ac, dc, b)
                & RunPowerCfg("/SETACTIVE " + g);
        applyingPower = false;

        if (ok)
        {
            if (saveToReg) SaveRegistryConfig();
            lastPowerStatusKey = "power_applied"; lastPowerVal1 = ac; lastPowerVal2 = dc; powerStatusLabel.ForeColor = SoftMint;
        }
        else { lastPowerStatusKey = "power_err"; powerStatusLabel.ForeColor = SoftCoral; }
        RefreshPowerStatusText();
    }

    bool SetPlanLimits(string guid, int ac, int dc, int boost)
    {
        return RunPowerCfg("/SETACVALUEINDEX " + guid + " " + SubProcessor + " " + SettingFreqMax + " " + ac)
             & RunPowerCfg("/SETDCVALUEINDEX " + guid + " " + SubProcessor + " " + SettingFreqMax + " " + dc)
             & RunPowerCfg("/SETACVALUEINDEX " + guid + " " + SubProcessor + " " + SettingBoostMode + " " + boost)
             & RunPowerCfg("/SETDCVALUEINDEX " + guid + " " + SubProcessor + " " + SettingBoostMode + " " + boost);
    }

    void UpdateButtons()
    {
        quietBtn.Text = T("quiet"); balanceBtn.Text = T("balance"); turboBtn.Text = T("turbo"); autoBtn.Text = T("auto");
        quietBtn.BaseColor = mode == "quiet" ? Color.FromArgb(20, 62, 56) : BgCard;
        quietBtn.BorderColor = mode == "quiet" ? Color.Transparent : BorderSoft;
        quietBtn.ForeColor = mode == "quiet" ? SoftMint : Color.FromArgb(218, 226, 240);

        balanceBtn.BaseColor = mode == "balance" ? Color.FromArgb(24, 48, 78) : BgCard;
        balanceBtn.BorderColor = mode == "balance" ? Color.Transparent : BorderSoft;
        balanceBtn.ForeColor = mode == "balance" ? SoftSky : Color.FromArgb(218, 226, 240);

        turboBtn.BaseColor = mode == "turbo" ? Color.FromArgb(68, 24, 34) : BgCard;
        turboBtn.BorderColor = mode == "turbo" ? Color.Transparent : BorderSoft;
        turboBtn.ForeColor = mode == "turbo" ? SoftCoral : Color.FromArgb(218, 226, 240);

        autoBtn.BaseColor = mode == "auto" ? DeepNavy : BgCard;
        autoBtn.BorderColor = mode == "auto" ? Color.Transparent : BorderSoft;
        autoBtn.ForeColor = mode == "auto" ? SoftSky : Color.FromArgb(218, 226, 240);

        warnLabel.Text = note;
        quietBtn.Invalidate(); balanceBtn.Invalidate(); turboBtn.Invalidate(); autoBtn.Invalidate();
    }

    static string Fmt(string name, int t, int rpm, int duty)
    {
        return string.Format("{0}   {1}\u00B0C   {2} RPM   {3}",
            name, t >= 0 ? t.ToString().PadLeft(3) : " --", rpm >= 0 ? rpm.ToString().PadLeft(5) : "   --", duty >= 0 ? duty.ToString().PadLeft(3) + "%" : "  --");
    }

    static Color TempCol(int t) { return t >= 82 ? SoftCoral : (t >= 72 ? Color.FromArgb(228, 186, 112) : Color.FromArgb(228, 236, 248)); }

    static ManagementObject First(string cls)
    {
        try { foreach (ManagementObject mo in new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM " + cls).Get()) return mo; }
        catch { }
        return null;
    }

    static bool WmiClassHasMethods(string className, string[] methods)
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using (var cls = new ManagementClass(scope, new ManagementPath(className), null))
            {
                cls.Get();
                foreach (string method in methods)
                    if (!cls.Methods.Cast<MethodData>().Any(delegate(MethodData m) { return string.Equals(m.Name, method, StringComparison.OrdinalIgnoreCase); })) return false;
                return true;
            }
        }
        catch { return false; }
    }

    static bool IsSupportedGigabyteA16()
    {
        try
        {
            using (var search = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                foreach (ManagementObject item in search.Get())
                {
                    string manufacturer = Convert.ToString(item["Manufacturer"] ?? "");
                    string model = Convert.ToString(item["Model"] ?? "");
                    return manufacturer.IndexOf("Gigabyte", StringComparison.OrdinalIgnoreCase) >= 0 && model.IndexOf("A16", StringComparison.OrdinalIgnoreCase) >= 0;
                }
        }
        catch { }
        return false;
    }

    static bool CompileEmbeddedMof(string resourceName, string fileName)
    {
        string folder = Path.Combine(Path.GetTempPath(), "GigabyteA16Tuner-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, fileName);
        try
        {
            Directory.CreateDirectory(folder);
            using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (input == null) return false;
                using (var output = new MemoryStream())
                {
                    input.CopyTo(output);
                    File.WriteAllBytes(path, output.ToArray());
                }
            }
            string compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "wbem", "mofcomp.exe");
            using (var process = Process.Start(new ProcessStartInfo(compiler, "\"" + path + "\"") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden }))
            {
                if (process == null || !process.WaitForExit(20000))
                {
                    try { if (process != null) process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0;
            }
        }
        catch { return false; }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            try { if (Directory.Exists(folder)) Directory.Delete(folder, false); } catch { }
        }
    }

    static void EnsureGigabyteWmiSchema()
    {
        if (!IsSupportedGigabyteA16()) return;

        // Keep Gigabyte's existing, fuller getter schema untouched. The setter
        // definition is a superset for the methods this app uses; install it
        // only if required methods are absent.
        string[] requiredSet = { "SetCurrentFanStep", "SetAutoFanStatus", "SetFixedFanSpeed", "SetGPUFanDuty", "SetStepFanStatus", "SetFixedFanStatus", "SetFanModeNotify", "SetNvThermalTarget", "SetChargePolicy", "SetChargeStop", "SetPEG2orSG2" };
        string[] requiredGet = { "getRpm1", "getRpm2", "getCpuTemp", "getGpuTemp1", "GetCPUFanDuty", "GetGPUFanDuty", "GetFixedFanStatus", "GetAutoFanStatus", "GetChargePolicy", "GetChargeStop", "GetPEG2orSG2" };

        if (!WmiClassHasMethods("GB_WMIACPI_Set", requiredSet))
            CompileEmbeddedMof("gb-wmiacpi-set.mof", "gb-wmiacpi-set.mof");
        if (!WmiClassHasMethods("GB_WMIACPI_Get", requiredGet))
        {
            // Do not attempt to replace an existing but incomplete getter class;
            // an OEM definition may contain methods unknown to this app.
            bool getterExists = false;
            try
            {
                var scope = new ManagementScope(@"\\.\root\wmi"); scope.Connect();
                using (var cls = new ManagementClass(scope, new ManagementPath("GB_WMIACPI_Get"), null)) { cls.Get(); getterExists = true; }
            }
            catch { }
            if (!getterExists) CompileEmbeddedMof("gb-wmiacpi-get.mof", "gb-wmiacpi-get.mof");
        }
    }

    int Read(string m) { try { return Convert.ToInt32(getObj.InvokeMethod(m, null, null)["Data"]); } catch { return -1; } }

    bool Write(string m, int val)
    {
        if (setObj == null) return false;
        try
        {
            var p = setObj.GetMethodParameters(m);
            var d = p.Properties["Data"];
            switch (d.Type)
            {
                case CimType.UInt8: p["Data"] = (byte)val; break;
                case CimType.UInt16: p["Data"] = (ushort)val; break;
                case CimType.UInt32: p["Data"] = (uint)val; break;
                case CimType.SInt16: p["Data"] = (short)val; break;
                default: p["Data"] = val; break;
            }
            // Gigabyte ACPI-WMI methods expose a provider-level ReturnValue
            // that is not a reliable hardware-write status on every BIOS.
            // Treat a completed invocation as success; callers that support
            // read-back (such as the charge limit) verify the value separately.
            setObj.InvokeMethod(m, p, null);
            return true;
        }
        catch { return false; }
    }

    // Mode names follow GiMATE: Eco / Normal / Turbo / Power (Auto). Mirrors what GIGABYTE GiMATE does (ucNotebook.Helper.SetFanMode):
    // notify BIOS of the mode first (0=Eco/Quiet, 1=Normal/Balance, 2=Power/Auto, 3=Turbo), then set the fan flags.
    void SetMode(string m)
    {
        bool ok;
        if (m == "quiet")
        {
            ok = Write("SetFanModeNotify", 0);
            ok &= Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 0);
            ok &= Write("SetNvThermalTarget", 1);
        }
        else if (m == "balance")
        {
            ok = Write("SetFanModeNotify", 1);
            ok &= Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 0);
            ok &= Write("SetNvThermalTarget", 0);
        }
        else if (m == "turbo")
        {
            ok = Write("SetFanModeNotify", 3);
            ok &= Write("SetAutoFanStatus", 0) & Write("SetStepFanStatus", 1) & Write("SetFixedFanStatus", 1);
            ok &= Write("SetNvThermalTarget", 0);
        }
        else
        {
            ok = Write("SetFanModeNotify", 2);
            ok &= Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 1);
            ok &= Write("SetNvThermalTarget", 0);
        }
        if (!ok) { note = T("wmi_err"); return; }
        mode = m;
        ApplyAfterburnerProfile(m);
        SyncAmdProfileToMode();
    }

    void OnTimer()
    {
        if (getObj == null || setObj == null) { cpuLabel.Text = T("wmi_missing"); gpuLabel.Text = T("gigabyte_only"); return; }
        int cpuT = Read("getCpuTemp"), gpuT = Read("getGpuTemp1");
        int r1 = Read("getRpm1"), r2 = Read("getRpm2");
        int d1 = r1 >= 0 ? Math.Max(0, Math.Min(100, (int)Math.Round(r1 * 100.0 / 6300))) : -1;
        int d2 = r2 >= 0 ? Math.Max(0, Math.Min(100, (int)Math.Round(r2 * 100.0 / 6300))) : -1;

        cpuLabel.Text = Fmt("CPU", cpuT, r1, d1);
        gpuLabel.Text = Fmt("GPU", gpuT, r2, d2);
        cpuLabel.ForeColor = TempCol(cpuT); gpuLabel.ForeColor = TempCol(gpuT);
        cpuDutyBar.Percent = Math.Max(0, Math.Min(100, d1));
        gpuDutyBar.Percent = Math.Max(0, Math.Min(100, d2));
        cpuDutyBar.FillColor = cpuT >= 82 ? SoftCoral : (cpuT >= 72 ? Color.FromArgb(228, 186, 112) : SoftSky);
        gpuDutyBar.FillColor = gpuT >= 82 ? SoftCoral : (gpuT >= 72 ? Color.FromArgb(228, 186, 112) : SoftMint);

        if (reapplyAt != DateTime.MinValue && DateTime.Now >= reapplyAt)
        {
            reapplyAt = DateTime.MinValue;
            if (mode != "none") SetMode(mode);
            ApplyPowerSettings(false);
        }
        UpdateButtons();
    }
}

class AmdLogForm : Form
{
    TextBox view;
    string path;
    public AmdLogForm(string file)
    {
        path = file; Text = "AMD RyzenAdj — журнал"; Width = 760; Height = 520; StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(25, 22, 38); ForeColor = Color.White;
        view = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, BackColor = Color.FromArgb(16, 15, 23), ForeColor = Color.FromArgb(220, 220, 230), Font = new Font("Consolas", 9) };
        Controls.Add(view);
        try { if (File.Exists(path)) view.Text = File.ReadAllText(path); } catch { }
        Shown += delegate { view.SelectionStart = view.TextLength; view.ScrollToCaret(); };
    }
    public void Append(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new Action<string>(Append), line); return; }
        view.AppendText(line + Environment.NewLine); view.SelectionStart = view.TextLength; view.ScrollToCaret();
    }
    public void ClearLog()
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new MethodInvoker(ClearLog)); return; }
        view.Clear();
    }
}

class InlineNumericBadge : Control
{
    public int Minimum = 50, Maximum = 85, Step = 1;
    public Color BaseColor = Color.FromArgb(24, 32, 52), AccentColor = Color.FromArgb(128, 209, 242);
    public event EventHandler ValueChanged;
    int _val = 82; string _suf = ""; bool hov, edit; TextBox tb;

    public int Value
    {
        get { return _val; }
        set
        {
            int c = Math.Max(Minimum, Math.Min(Maximum, value));
            if (Step > 1) c = Math.Max(Minimum, Math.Min(Maximum, Minimum + (int)Math.Round((double)(c - Minimum) / Step) * Step));
            if (c != _val) { _val = c; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        }
    }
    public string Suffix { get { return _suf; } set { _suf = value ?? ""; Invalidate(); } }

    public void SetPalette(Color baseColor, Color accentColor)
    {
        BaseColor = Color.FromArgb(baseColor.R, baseColor.G, baseColor.B);
        AccentColor = accentColor;
        if (tb != null) { tb.BackColor = Color.FromArgb(baseColor.R, baseColor.G, baseColor.B); tb.ForeColor = accentColor; }
        Invalidate();
    }

    public InlineNumericBadge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent; ForeColor = Color.FromArgb(228, 236, 248); Font = new Font("Consolas", 9.5f, FontStyle.Bold); Cursor = Cursors.IBeam;
        tb = new TextBox { BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(15, 31, 98), ForeColor = Color.FromArgb(128, 209, 242), Font = Font, TextAlign = HorizontalAlignment.Center, Visible = false };
        tb.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; edit = false; tb.Visible = false; Invalidate(); }
        };
        tb.LostFocus += delegate { Commit(); };
        Controls.Add(tb);
    }

    void Commit()
    {
        if (!edit) return; edit = false; tb.Visible = false;
        int n; if (int.TryParse(tb.Text.Trim(), out n)) Value = n;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e); if (edit) return; edit = true;
        tb.SetBounds(6, (Height - 16) / 2, Width - 12, 16); tb.Text = _val.ToString(); tb.Visible = true; tb.Focus(); tb.SelectAll(); Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill = edit ? Color.FromArgb(15, 31, 98) : (hov ? Color.FromArgb(32, 44, 70) : BaseColor);
        using (var p = RoundedButton.RoundPath(r, 9))
        using (var b = new SolidBrush(fill))
            e.Graphics.FillPath(b, p);
        if (!edit) TextRenderer.DrawText(e.Graphics, _val + _suf, Font, r, hov ? AccentColor : ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

class GlassBar : Control
{
    public Color TrackColor = Color.FromArgb(28, 37, 56), FillColor = Color.FromArgb(128, 209, 242);
    int _pct;
    public int Percent { get { return _pct; } set { int c = Math.Max(0, Math.Min(100, value)); if (c != _pct) { _pct = c; Invalidate(); } } }
    public GlassBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = RoundedButton.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), 2))
        using (var sb = new SolidBrush(TrackColor)) e.Graphics.FillPath(sb, bg);
        int fw = (int)((Width - 1) * (_pct / 100.0));
        if (fw > 2) using (var fg = RoundedButton.RoundPath(new Rectangle(0, 0, fw, Height - 1), 2)) using (var fb = new SolidBrush(FillColor)) e.Graphics.FillPath(fb, fg);
    }
}

class GlassComboBox : Control
{
    public Color BaseColor = Color.FromArgb(22, 29, 46), BorderColor = Color.FromArgb(34, 45, 68), AccentColor = Color.FromArgb(128, 209, 242);
    public List<string> Items = new List<string>();
    public event EventHandler SelectedIndexChanged;
    int _idx = -1; bool hov;

    public int SelectedIndex
    {
        get { return _idx; }
        set { if (value >= -1 && value < Items.Count && value != _idx) { _idx = value; Invalidate(); if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty); } }
    }
    public override string Text { get { return (_idx >= 0 && _idx < Items.Count) ? Items[_idx] : ""; } }

    public GlassComboBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent; ForeColor = Color.FromArgb(228, 236, 248); Font = new Font("Segoe UI", 8.8f); Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e); if (Items.Count == 0) return;
        var menu = new ContextMenuStrip { BackColor = Color.FromArgb(14, 19, 31), ForeColor = Color.FromArgb(228, 236, 248), ShowImageMargin = false, Font = Font };
        for (int i = 0; i < Items.Count; i++)
        {
            int idx = i;
            var item = new ToolStripMenuItem(Items[i]) { BackColor = idx == _idx ? Color.FromArgb(15, 31, 98) : Color.FromArgb(14, 19, 31), ForeColor = idx == _idx ? AccentColor : Color.FromArgb(228, 236, 248) };
            item.Click += delegate { SelectedIndex = idx; };
            menu.Items.Add(item);
        }
        menu.Show(this, new Point(0, Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = RoundedButton.RoundPath(r, 9))
        using (var b = new SolidBrush(hov ? Color.FromArgb(30, 40, 62) : BaseColor))
        using (var pen = new Pen(BorderColor, 1f)) { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
        using (var dot = new SolidBrush(AccentColor)) e.Graphics.FillEllipse(dot, 10, (Height - 8) / 2, 8, 8);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(24, 0, Width - 46, Height), ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        int ax = Width - 17, ay = Height / 2 - 2;
        using (var ab = new SolidBrush(AccentColor)) e.Graphics.FillPolygon(ab, new[] { new Point(ax, ay), new Point(ax + 7, ay), new Point(ax + 3, ay + 5) });
    }
}

class ModernSlider : Control
{
    public int Minimum = 1200, Maximum = 5600, Step = 25;
    public Color TrackColor = Color.FromArgb(28, 37, 56), ActiveColor = Color.FromArgb(128, 209, 242);
    public event EventHandler ValueChanged;
    int _val = 4225; bool drag, hov;

    public int Value
    {
        get { return _val; }
        set
        {
            int c = Math.Max(Minimum, Math.Min(Maximum, Minimum + (int)Math.Round((double)(Math.Max(Minimum, Math.Min(Maximum, value)) - Minimum) / Step) * Step));
            if (c != _val) { _val = c; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        }
    }

    public ModernSlider() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Cursor = Cursors.Hand; }
    float Ratio() { return Maximum <= Minimum ? 0f : (float)(_val - Minimum) / (Maximum - Minimum); }
    void FromX(int x) { int pad = 9, w = Math.Max(1, Width - pad * 2); Value = Minimum + (int)Math.Round(Math.Max(0f, Math.Min(1f, (float)(x - pad) / w)) * (Maximum - Minimum)); }

    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { drag = true; Capture = true; FromX(e.X); } base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (drag) FromX(e.X); base.OnMouseMove(e); }
    protected override void OnMouseUp(MouseEventArgs e) { if (drag) { drag = false; Capture = false; Invalidate(); } base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int pad = 9, th = 6, ty = (Height - th) / 2, tw = Math.Max(10, Width - pad * 2);
        using (var bp = RoundedButton.RoundPath(new Rectangle(pad, ty, tw, th), 3)) using (var bb = new SolidBrush(TrackColor)) e.Graphics.FillPath(bb, bp);
        float rat = Ratio();
        int aw = Math.Max(th, (int)(tw * rat));
        using (var ap = RoundedButton.RoundPath(new Rectangle(pad, ty, Math.Min(tw, aw), th), 3)) using (var ab = new SolidBrush(ActiveColor)) e.Graphics.FillPath(ab, ap);
        int tr = (hov || drag) ? 9 : 8, cx = pad + (int)(tw * rat), cy = Height / 2;
        var trc = new Rectangle(cx - tr, cy - tr, tr * 2, tr * 2);
        using (var tb = new SolidBrush(Color.FromArgb(15, 31, 98))) using (var pen = new Pen(ActiveColor, 2.5f)) { e.Graphics.FillEllipse(tb, trc); e.Graphics.DrawEllipse(pen, trc); }
    }
}

class RoundedPanel : Panel
{
    public int Radius = 14;
    public Color FillColor = Color.FromArgb(235, 16, 21, 34), BorderColor = Color.FromArgb(34, 45, 68);
    public RoundedPanel() { DoubleBuffered = true; BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var sh = new Rectangle(2, 3, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
        using (var sp = RoundedButton.RoundPath(sh, Radius)) using (var sb = new SolidBrush(Color.FromArgb(85, 2, 4, 9))) e.Graphics.FillPath(sb, sp);
        var r = new Rectangle(0, 0, Width - 2, Height - 2);
        Color top = Color.FromArgb(FillColor.A, Math.Min(255, FillColor.R + 8), Math.Min(255, FillColor.G + 10), Math.Min(255, FillColor.B + 14));
        using (var p = RoundedButton.RoundPath(r, Radius))
        using (var b = new LinearGradientBrush(r, top, FillColor, LinearGradientMode.Vertical))
        using (var pen = new Pen(BorderColor, 1f))
        {
            e.Graphics.FillPath(b, p);
            e.Graphics.DrawPath(pen, p);
            using (var shine = new Pen(Color.FromArgb(34, 255, 255, 255), 1f)) e.Graphics.DrawLine(shine, Radius, 1, Math.Max(Radius, Width - Radius - 2), 1);
        }
    }
}

class A16KeyboardLampArray
{
    // A16 keyboard HID interface: VID 0414, PID 8105, MI_04.
    const string LampInterface = "vid_0414&pid_8105&mi_04";
    const uint Present = 2, DeviceInterface = 16, ReadAccess = 0x80000000, WriteAccess = 0x40000000;
    [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid Guid; public uint Flags; public IntPtr Reserved; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(IntPtr h, byte[] b, int n);
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint n, ref InterfaceData i);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref InterfaceData i, IntPtr detail, uint size, out uint required, IntPtr d);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
    static bool Bad(IntPtr h) { return h == IntPtr.Zero || h == new IntPtr(-1); }
    static byte[] NewReport(byte id) { byte[] b = new byte[51]; b[0] = id; return b; }
    static IntPtr Open()
    {
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Present | DeviceInterface);
        if (set == new IntPtr(-1)) return IntPtr.Zero;
        try
        {
            for (uint n = 0; ; n++)
            {
                InterfaceData i = new InterfaceData(); i.Size = Marshal.SizeOf(typeof(InterfaceData));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, n, ref i)) break;
                uint need; SetupDiGetDeviceInterfaceDetail(set, ref i, IntPtr.Zero, 0, out need, IntPtr.Zero);
                if (need < 8) continue;
                IntPtr detail = Marshal.AllocHGlobal((int)need);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref i, detail, need, out need, IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                    if (path == null || path.IndexOf(LampInterface, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    IntPtr h = CreateFile(path, ReadAccess | WriteAccess, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (!Bad(h)) return h;
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return IntPtr.Zero;
    }
    public static bool Available() { IntPtr h = Open(); if (Bad(h)) return false; CloseHandle(h); return true; }
    public static void SetColor(Color color, int brightness) { KeyboardLampService.SetAndSave(color, brightness, false); }
    public static void SetRainbow(Color color, int brightness) { KeyboardLampService.SetAndSave(color, brightness, true); }
    public static void LoadAndApplySaved() { KeyboardLampService.LoadAndApply(); }
    public static void ReapplySaved() { KeyboardLampService.ReapplySaved(); }
    public static void WriteColorDirect(Color color, int brightness)
    {
        IntPtr h = Open(); if (Bad(h)) throw new InvalidOperationException("GIGABYTE keyboard HID interface was not found.");
        try
        {
            byte[] control = NewReport(6); control[1] = 0;
            if (!HidD_SetFeature(h, control, control.Length)) throw new InvalidOperationException("Could not control keyboard lighting.");
            byte[] range = NewReport(5); range[1] = 1;
            range[2] = 0; range[3] = 0; range[4] = 0; range[5] = 0;
            range[6] = (byte)((color.R * Math.Max(0, Math.Min(100, brightness)) + 50) / 100); range[7] = (byte)((color.G * Math.Max(0, Math.Min(100, brightness)) + 50) / 100); range[8] = (byte)((color.B * Math.Max(0, Math.Min(100, brightness)) + 50) / 100); range[9] = 255;
            if (!HidD_SetFeature(h, range, range.Length)) throw new InvalidOperationException("Keyboard rejected the lighting update.");
        }
        finally { CloseHandle(h); }
    }
    public static void FirmwareMode() { KeyboardLampService.RestoreFirmware(); }
    public static void WriteFirmwareModeDirect()
    {
        IntPtr h = Open(); if (Bad(h)) throw new InvalidOperationException("GIGABYTE keyboard HID interface was not found.");
        try { byte[] b = NewReport(6); b[1] = 1; if (!HidD_SetFeature(h, b, b.Length)) throw new InvalidOperationException("Could not restore keyboard firmware lighting mode."); }
        finally { CloseHandle(h); }
    }
}

class KeyboardLampService
{
    const string SettingsKey = @"SOFTWARE\GigabyteA16Tuner";
    static readonly object Sync = new object();
    static readonly AutoResetEvent Wake = new AutoResetEvent(false);
    static Color savedColor = Color.White;
    static int savedBrightness = 100;
    static bool active, rainbow, pending, firmwarePending;
    static long revision;
    static int hue;

    static KeyboardLampService()
    {
        Thread t = new Thread(WorkerLoop); t.IsBackground = true; t.Name = "A16 keyboard light"; t.Start();
    }

    public static void ReadSettings(out Color color, out int brightness, out bool effect, out bool enabled)
    {
        color = Color.White; brightness = 100; effect = false; enabled = false;
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(SettingsKey, false))
            {
                if (k == null) return;
                object v = k.GetValue("KeyboardColor"); int argb;
                if (v != null && int.TryParse(v.ToString(), out argb)) color = Color.FromArgb(argb);
                v = k.GetValue("KeyboardBrightness"); int b;
                if (v != null && int.TryParse(v.ToString(), out b)) brightness = Math.Max(0, Math.Min(100, b));
                v = k.GetValue("KeyboardRainbow"); effect = v != null && Convert.ToInt32(v) != 0;
                v = k.GetValue("KeyboardEnabled"); enabled = v != null && Convert.ToInt32(v) != 0;
            }
        }
        catch { }
    }

    public static void Save(Color color, int brightness, bool effect, bool enabled)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                if (k == null) return;
                k.SetValue("KeyboardColor", color.ToArgb());
                k.SetValue("KeyboardBrightness", Math.Max(0, Math.Min(100, brightness)));
                k.SetValue("KeyboardRainbow", effect ? 1 : 0);
                k.SetValue("KeyboardEnabled", enabled ? 1 : 0);
            }
        }
        catch { }
    }

    public static void SetAndSave(Color color, int brightness, bool effect)
    {
        Save(color, brightness, effect, true);
        lock (Sync)
        {
            savedColor = color; savedBrightness = Math.Max(0, Math.Min(100, brightness)); rainbow = effect;
            active = true; pending = true; revision++;
        }
        Wake.Set();
    }

    public static void RestoreFirmware()
    {
        lock (Sync) { active = false; rainbow = false; pending = false; firmwarePending = true; revision++; }
        Wake.Set();
    }

    public static void LoadAndApply()
    {
        Color c; int b; bool r, enabled; ReadSettings(out c, out b, out r, out enabled);
        if (enabled) Set(c, b, r);
    }

    public static void ReapplySaved() { LoadAndApply(); }

    static void Set(Color color, int brightness, bool effect)
    {
        lock (Sync)
        {
            savedColor = color; savedBrightness = brightness; rainbow = effect;
            active = true; pending = true; revision++;
        }
        Wake.Set();
    }

    static void WorkerLoop()
    {
        DateTime lastWrite = DateTime.MinValue;
        int retryMs = 1000;
        while (true)
        {
            bool doRainbow, doWrite, doFirmware; Color c; int b; long captured;
            lock (Sync)
            {
                doFirmware = firmwarePending;
                doRainbow = active && rainbow && savedBrightness > 0;
                doWrite = active && (pending || doRainbow || DateTime.UtcNow - lastWrite >= TimeSpan.FromMinutes(5));
                c = savedColor; b = savedBrightness; captured = revision;
            }
            if (doFirmware)
            {
                try { A16KeyboardLampArray.WriteFirmwareModeDirect(); lock (Sync) if (captured == revision) firmwarePending = false; }
                catch { Wake.WaitOne(retryMs); retryMs = Math.Min(15000, retryMs * 2); }
                continue;
            }
            if (!doWrite)
            {
                Wake.WaitOne(active ? 300000 : Timeout.Infinite);
                continue;
            }
            if (doRainbow) { hue = (hue + 2) % 360; c = HueColor(hue); }
            try
            {
                A16KeyboardLampArray.WriteColorDirect(c, b);
                lastWrite = DateTime.UtcNow; retryMs = 1000;
                lock (Sync) if (captured == revision) pending = false;
                if (doRainbow) Wake.WaitOne(40);
            }
            catch
            {
                Wake.WaitOne(retryMs);
                retryMs = Math.Min(15000, retryMs * 2);
            }
        }
    }

    static Color HueColor(int degrees)
    {
        double h = degrees / 60.0, x = 1.0 - Math.Abs(h % 2 - 1.0);
        if (h < 1) return Color.FromArgb(255, 255, (int)(x * 255), 0);
        if (h < 2) return Color.FromArgb(255, (int)(x * 255), 255, 0);
        if (h < 3) return Color.FromArgb(255, 0, 255, (int)(x * 255));
        if (h < 4) return Color.FromArgb(255, 0, (int)(x * 255), 255);
        if (h < 5) return Color.FromArgb(255, (int)(x * 255), 0, 255);
        return Color.FromArgb(255, 255, 0, (int)(x * 255));
    }
}
class KeyboardPreview : Control
{
    public Color Glow = Color.DeepSkyBlue;
    public KeyboardPreview() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle shell = new Rectangle(12, 14, Width - 24, Height - 28);
        using (GraphicsPath path = RoundedButton.RoundPath(shell, 16))
        using (LinearGradientBrush bg = new LinearGradientBrush(shell, Color.FromArgb(52, 48, 52), Color.FromArgb(12, 12, 14), LinearGradientMode.Vertical)) e.Graphics.FillPath(bg, path);
        using (GraphicsPath path = RoundedButton.RoundPath(shell, 16)) using (Pen glow = new Pen(Color.FromArgb(135, Glow), 2f)) e.Graphics.DrawPath(glow, path);
        int rows = 5, gap = 5, keyH = Math.Max(15, (shell.Height - 54 - gap * (rows - 1)) / rows);
        int y = shell.Top + 16;
        for (int row = 0; row < rows; row++)
        {
            int count = row == 0 ? 14 : (row == 4 ? 8 : 13);
            int keyW = (shell.Width - 38 - gap * (count - 1)) / count;
            int x = shell.Left + 18;
            for (int k = 0; k < count; k++)
            {
                int w = keyW;
                if (row == 0 && k == count - 1) w = keyW * 2;
                if (row > 0 && k == 0) w = (int)(keyW * 1.35);
                if (row == 4 && k == 3) w = keyW * 4;
                Rectangle key = new Rectangle(x, y, w, keyH);
                using (GraphicsPath kp = RoundedButton.RoundPath(key, 4))
                using (SolidBrush kb = new SolidBrush(Color.FromArgb(248, 28, 29, 33)))
                using (Pen border = new Pen(Color.FromArgb(175, 206, 211, 220), 1f)) { e.Graphics.FillPath(kb, kp); e.Graphics.DrawPath(border, kp); }
                x += w + gap;
            }
            y += keyH + gap;
        }
    }
}

class KeyboardLightingDialog : Form
{
    readonly bool russian;
    readonly Color[] swatches = { Color.White, Color.Red, Color.FromArgb(255, 128, 0), Color.Lime, Color.Cyan, Color.FromArgb(0, 96, 255), Color.FromArgb(160, 32, 240), Color.FromArgb(255, 0, 170) };
    Color chosen = Color.White;
    TrackBar brightness;
    Label status, percent;
    KeyboardPreview preview;
    CheckBox rainbowBox;
    bool rainbow;
    string S(string ru, string en) { return russian ? ru : en; }

    public KeyboardLightingDialog(bool ru)
    {
        russian = ru;
        int savedBrightness; bool savedRainbow, savedEnabled;
        KeyboardLampService.ReadSettings(out chosen, out savedBrightness, out savedRainbow, out savedEnabled);
        if (!savedEnabled && chosen.IsEmpty) chosen = Color.White;
        savedBrightness = Math.Max(0, Math.Min(100, savedBrightness));
        rainbow = savedEnabled && savedRainbow;

        Text = S("\u041F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u044B", "Keyboard lighting");
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ClientSize = new Size(720, 470);
        BackColor = Color.FromArgb(20, 20, 22); ForeColor = Color.White; Font = new Font("Segoe UI", 9f);
        var left = new Panel { Left = 14, Top = 14, Width = 400, Height = 305, BackColor = Color.FromArgb(28, 28, 30) };
        preview = new KeyboardPreview { Left = 14, Top = 20, Width = 372, Height = 245, Glow = chosen }; left.Controls.Add(preview);
        left.Controls.Add(MakeLabel(S("\u041E\u0434\u0438\u043D \u0446\u0432\u0435\u0442 \u0434\u043B\u044F \u0432\u0441\u0435\u0439 \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u044B", "One color applies to the whole keyboard"), 16, 270, 370, 22, false)); Controls.Add(left);
        var right = new Panel { Left = 428, Top = 14, Width = 278, Height = 305, BackColor = Color.FromArgb(28, 28, 30) };
        right.Controls.Add(MakeLabel(S("\u0426\u0432\u0435\u0442\u0430", "Colours"), 18, 18, 240, 24, true));
        for (int i = 0; i < swatches.Length; i++)
        {
            int n = i; var b = new Button { Left = 18 + (i % 6) * 40, Top = 56 + (i / 6) * 42, Width = 32, Height = 32, BackColor = swatches[i], FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(90, 100, 110); b.Click += delegate { rainbowBox.Checked = false; SetChosen(swatches[n]); ApplyQuietly(); }; right.Controls.Add(b);
        }
        var custom = MakeButton(S("\u0414\u0440\u0443\u0433\u043E\u0439 \u0446\u0432\u0435\u0442...", "Custom color..."), 18, 146, 242, 32, Color.FromArgb(45, 45, 48)); custom.Click += ChooseColor; right.Controls.Add(custom);
        right.Controls.Add(MakeLabel(S("\u042F\u0440\u043A\u043E\u0441\u0442\u044C", "Brightness"), 18, 193, 145, 22, true));
        percent = MakeLabel(savedBrightness + "%", 206, 193, 54, 22, true); percent.TextAlign = ContentAlignment.MiddleRight; right.Controls.Add(percent);
        brightness = new TrackBar { Left = 12, Top = 214, Width = 252, Height = 38, Minimum = 0, Maximum = 100, Value = savedBrightness, TickFrequency = 25, BackColor = right.BackColor };
        brightness.ValueChanged += delegate { percent.Text = brightness.Value + "%"; preview.Invalidate(); ApplyQuietly(); }; right.Controls.Add(brightness);
        rainbowBox = new CheckBox { Text = S("\u0420\u0430\u0434\u0443\u0436\u043D\u044B\u0439 \u044D\u0444\u0444\u0435\u043A\u0442", "Rainbow effect"), Left = 18, Top = 257, Width = 242, Height = 25, ForeColor = Color.White, BackColor = Color.Transparent, Checked = rainbow };
        rainbowBox.CheckedChanged += delegate { rainbow = rainbowBox.Checked; ApplyQuietly(); }; right.Controls.Add(rainbowBox); Controls.Add(right);
        var lower = new Panel { Left = 14, Top = 333, Width = 692, Height = 120, BackColor = Color.FromArgb(28, 28, 30) };
        lower.Controls.Add(MakeLabel(S("\u041F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u044B", "Keyboard backlight"), 18, 14, 640, 22, true));
        status = MakeLabel("", 18, 44, 640, 24, false); lower.Controls.Add(status);
        var off = MakeButton(S("\u0412\u044B\u043A\u043B\u044E\u0447\u0438\u0442\u044C \u043F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0443", "Turn lights off"), 18, 78, 185, 30, Color.FromArgb(47, 47, 50));
        off.Click += delegate { rainbowBox.Checked = false; brightness.Value = 0; ApplyQuietly(); }; lower.Controls.Add(off);
        var fw = MakeButton(S("\u0412\u0441\u0442\u0440\u043E\u0435\u043D\u043D\u044B\u0439 \u0440\u0435\u0436\u0438\u043C (Fn+Space)", "Firmware mode (Fn+Space)"), 215, 78, 250, 30, Color.FromArgb(47, 47, 50)); fw.Click += RestoreFirmware; lower.Controls.Add(fw);
        var close = MakeButton(S("\u0417\u0430\u043A\u0440\u044B\u0442\u044C", "Close"), 477, 78, 195, 30, Color.FromArgb(37, 61, 110)); close.Click += delegate { Close(); }; lower.Controls.Add(close); Controls.Add(lower);
        bool available = false; try { available = A16KeyboardLampArray.Available(); } catch { }
        status.Text = available ? S("LampArray \u043D\u0430\u0439\u0434\u0435\u043D \u2022 \u043F\u043E\u0434\u0441\u0432\u0435\u0442\u043A\u0430 \u043F\u0440\u0438\u043C\u0435\u043D\u044F\u0435\u0442\u0441\u044F \u043A \u0432\u0441\u0435\u0439 \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u0435", "LampArray detected • color applies to the whole keyboard") : S("HID LampArray \u043D\u0435 \u043D\u0430\u0439\u0434\u0435\u043D. \u041F\u0440\u043E\u0432\u0435\u0440\u044C \u043A\u043B\u0430\u0432\u0438\u0430\u0442\u0443\u0440\u0443.", "HID LampArray not found. Check the keyboard device.");
        status.ForeColor = available ? Color.FromArgb(120, 220, 180) : Color.FromArgb(238, 170, 115);
        foreach (Control c in Controls) c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
    }

    Label MakeLabel(string text, int x, int y, int w, int h, bool bold) { return new Label { Text = text, Left = x, Top = y, Width = w, Height = h, ForeColor = Color.FromArgb(236, 239, 245), BackColor = Color.Transparent, Font = new Font("Segoe UI", 9f, bold ? FontStyle.Bold : FontStyle.Regular) }; }
    Button MakeButton(string text, int x, int y, int w, int h, Color fill) { var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = h, BackColor = fill, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand }; b.FlatAppearance.BorderColor = Color.FromArgb(55, 60, 68); return b; }
    void SetChosen(Color c) { chosen = c; preview.Glow = c; preview.Invalidate(); }
    void ChooseColor(object sender, EventArgs e) { using (ColorDialog d = new ColorDialog { Color = chosen, FullOpen = true }) if (d.ShowDialog(this) == DialogResult.OK) { rainbowBox.Checked = false; SetChosen(d.Color); ApplyQuietly(); } }
    void ApplyQuietly()
    {
        try
        {
            A16KeyboardLampArray.SetColor(chosen, brightness.Value);
            if (rainbow) A16KeyboardLampArray.SetRainbow(chosen, brightness.Value);
            status.ForeColor = Color.FromArgb(120, 220, 180);
            status.Text = S("\u0421\u043E\u0445\u0440\u0430\u043D\u0435\u043D\u043E \u0432 \u0440\u0435\u0435\u0441\u0442\u0440\u0435, \u043F\u0440\u0438\u043C\u0435\u043D\u044F\u0435\u0442\u0441\u044F", "Saved to registry, applying");
        }
        catch (Exception ex) { status.ForeColor = Color.FromArgb(238, 170, 115); status.Text = ex.Message; }
    }
    void RestoreFirmware(object sender, EventArgs e)
    {
        KeyboardLampService.Save(chosen, brightness.Value, false, false);
        try { A16KeyboardLampArray.FirmwareMode(); status.ForeColor = Color.FromArgb(120, 220, 180); status.Text = S("\u0412\u0441\u0442\u0440\u043E\u0435\u043D\u043D\u044B\u0439 \u0440\u0435\u0436\u0438\u043C \u0432\u043A\u043B\u044E\u0447\u0451\u043D \u2022 Fn+Space", "Firmware mode restored • Fn+Space"); }
        catch (Exception ex) { status.ForeColor = Color.FromArgb(238, 170, 115); status.Text = ex.Message; }
    }
}
class RoundedButton : Control
{
    public int Radius = 10;
    public Color BaseColor = Color.FromArgb(22, 29, 46), BorderColor = Color.FromArgb(34, 45, 68);
    public Image IconImage;
    bool hov, press;

    public RoundedButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent; ForeColor = Color.FromArgb(228, 236, 248); Cursor = Cursors.Hand;
    }

    public static GraphicsPath RoundPath(Rectangle r, int rad)
    {
        int d = Math.Max(2, rad * 2);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    static Color Adj(Color c, int d) { return Color.FromArgb(c.A, Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d))); }

    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = press = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { press = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (BaseColor.A > 0)
        {
            var sh = new Rectangle(1, 2, Math.Max(4, Width - 2), Math.Max(4, Height - 2));
            using (var sp = RoundPath(sh, Radius)) using (var sb = new SolidBrush(Color.FromArgb(80, 2, 4, 9))) e.Graphics.FillPath(sb, sp);
        }

        Color fill = !Enabled ? Adj(BaseColor, -8) : (press && BaseColor.A > 0 ? Adj(BaseColor, -10) : (hov ? (BaseColor.A == 0 ? Color.FromArgb(20, 128, 209, 242) : Adj(BaseColor, 10)) : BaseColor));
        Color drawFore = !Enabled ? Color.Gray : ForeColor;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = RoundPath(r, Radius))
        {
            if (fill.A > 0)
            {
                Color top = Adj(fill, 6);
                using (var b = new LinearGradientBrush(r, top, fill, LinearGradientMode.Vertical)) e.Graphics.FillPath(b, p);
            }
            if (BorderColor.A > 0) using (var pen = new Pen(BorderColor, 1f)) e.Graphics.DrawPath(pen, p);
        }
        if (IconImage != null && !string.IsNullOrEmpty(Text))
        {
            int iconSize = Math.Min(28, Height - 18);
            Size textSize = TextRenderer.MeasureText(Text, Font, new Size(Width, Height), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int gap = 8, total = iconSize + gap + textSize.Width;
            int left = Math.Max(8, (Width - total) / 2);
            e.Graphics.DrawImage(IconImage, left, (Height - iconSize) / 2, iconSize, iconSize);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left + iconSize + gap, 0, Math.Max(10, Width - left - iconSize - gap - 8), Height), drawFore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        else if (IconImage != null) e.Graphics.DrawImage(IconImage, (Width - IconImage.Width) / 2, (Height - IconImage.Height) / 2, IconImage.Width, IconImage.Height);
        else if (!string.IsNullOrEmpty(Text)) TextRenderer.DrawText(e.Graphics, Text, Font, r, drawFore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
