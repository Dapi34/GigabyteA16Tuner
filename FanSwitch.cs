using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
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
    System.Windows.Forms.Timer timer;

    Label titleLabel, cpuLabel, gpuLabel, warnLabel;
    Label planLabel, acFreqTitle, acFreqDesc, dcFreqTitle, dcFreqDesc, powerStatusLabel;
    Label dispResTitle, dispResValue, dispHzTitle, sysStatusLabel;
    RoundedButton infoBtn, langBtn, ghBtn, tabFansBtn, tabPowerBtn, tabSysBtn;
    RoundedButton quietBtn, balanceBtn, turboBtn, autoBtn, createPlanBtn, applyPowerBtn, startupBtn, lightBtn;
    GlassBar cpuDutyBar, gpuDutyBar;
    InlineNumericBadge acFreqBadge, dcFreqBadge;
    ModernSlider acFreqSlider, dcFreqSlider;
    GlassComboBox planCombo, hzCombo;
    CheckBox boostCheck;
    Panel fansPanel, powerPanel, sysPanel;

    string lang = "ru", mode = "none", note = "", startMode = "balance";
    string lastPowerStatusKey = "", lastSysStatusKey = "";
    int lastPowerVal1, lastPowerVal2, lastSysVal;
    DateTime reapplyAt = DateTime.MinValue;
    int detectedMaxCpuMhz = 5400;
    int fansHeight, powerHeight, sysHeight;
    bool startupEnabled, applyingPower;

    string cpuNameInfo = "Unknown CPU", ramInfo = "Unknown RAM", osInfo = "Windows", biosInfo = "Unknown BIOS";
    List<string> gpuListInfo = new List<string>();
    List<int> availableHzList = new List<int>();

    static readonly Color BgBase = Color.FromArgb(10, 13, 21);
    static readonly Color BgCard = Color.FromArgb(235, 16, 21, 34);
    static readonly Color BgPill = Color.FromArgb(14, 19, 31);
    static readonly Color BgCtrl = Color.FromArgb(22, 29, 46);
    static readonly Color BorderSoft = Color.FromArgb(34, 45, 68);
    static readonly Color DeepNavy = Color.FromArgb(15, 31, 98);
    static readonly Color SoftSky = Color.FromArgb(128, 209, 242);
    static readonly Color SoftMint = Color.FromArgb(94, 204, 172);
    static readonly Color SoftCoral = Color.FromArgb(214, 86, 94);

    static readonly Dictionary<string, Dictionary<string, string>> I18n = new Dictionary<string, Dictionary<string, string>>
    {
        ["ru"] = new Dictionary<string, string>
        {
            ["title"] = "Gigabyte a16 Tuner",
            ["tab_fans"] = "Охлаждение", ["tab_power"] = "Питание и ЦП", ["tab_sys"] = "Система",
            ["quiet"] = "Eco", ["balance"] = "Normal", ["turbo"] = "Turbo", ["auto"] = "Power / Auto",
            ["tip_info"] = "О программе", ["tip_gh"] = "GitHub автора",
            ["tip_quiet"] = "Eco — тихий режим, до ~3500 RPM.",
            ["tip_balance"] = "Normal — сбалансированный режим, до ~4900 RPM.",
            ["tip_turbo"] = "Turbo — максимальное охлаждение, до ~6300 RPM.",
            ["tip_auto"] = "Power / Auto — автоматическое управление BIOS/EC; при ~80 °C обороты до ~5800 RPM.",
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
            ["hw_cpu"] = "Процессор (CPU)", ["hw_ram"] = "Память (RAM)", ["hw_gpu"] = "Видеокарты (GPU)",
            ["hw_os"] = "Операционная система", ["hw_bios"] = "BIOS / Прошивка",
            ["disp_res"] = "Разрешение экрана", ["disp_hz"] = "Частота обновления:",
            ["hz_applied"] = "Частота обновления: {0} Гц", ["hz_err"] = "Не удалось сменить частоту.",
            ["startup_off"] = "Автозапуск: выкл", ["startup_on"] = "Автозапуск: вкл",
            ["light_btn"] = "Динамическое освещение Windows",
            ["tip_light"] = "Открыть «Динамическое освещение» Windows 11 (подсветка клавиатуры)."
        },
        ["eng"] = new Dictionary<string, string>
        {
            ["title"] = "Gigabyte a16 Tuner",
            ["tab_fans"] = "Cooling", ["tab_power"] = "Power & CPU", ["tab_sys"] = "System",
            ["quiet"] = "Eco", ["balance"] = "Normal", ["turbo"] = "Turbo", ["auto"] = "Power / Auto",
            ["tip_info"] = "About", ["tip_gh"] = "Author GitHub",
            ["tip_quiet"] = "Eco — quiet mode, up to ~3500 RPM.",
            ["tip_balance"] = "Normal — balanced mode, up to ~4900 RPM.",
            ["tip_turbo"] = "Turbo — maximum cooling, up to ~6300 RPM.",
            ["tip_auto"] = "Power / Auto — automatic BIOS/EC control; at ~80 °C fans up to ~5800 RPM.",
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
            ["hw_cpu"] = "Processor (CPU)", ["hw_ram"] = "Memory (RAM)", ["hw_gpu"] = "Graphics (GPU)",
            ["hw_os"] = "Operating System", ["hw_bios"] = "BIOS / Firmware",
            ["disp_res"] = "Display Resolution", ["disp_hz"] = "Refresh Rate:",
            ["hz_applied"] = "Refresh rate: {0} Hz", ["hz_err"] = "Failed to change refresh rate.",
            ["startup_off"] = "Autostart: OFF", ["startup_on"] = "Autostart: ON",
            ["light_btn"] = "Windows Dynamic Lighting",
            ["tip_light"] = "Open Windows 11 Dynamic Lighting settings (keyboard backlight)."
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
    static void Main()
    {
        if (!IsAdmin())
        {
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true }); }
            catch { }
            return;
        }
        bool created;
        using (new System.Threading.Mutex(true, "GigabyteA16Tuner_single_instance", out created))
        {
            if (!created) return;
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
            Application.Run(new FanSwitch());
        }
    }

    static bool IsAdmin() { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }

    FanSwitch()
    {
        instance = this;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        TopMost = true;
        BackColor = BgBase;
        ForeColor = Color.FromArgb(226, 234, 246);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(468, 464);
        DoubleBuffered = true;

        toolTip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 7500, BackColor = DeepNavy, ForeColor = SoftSky };

        startupEnabled = CheckStartupEnabled();
        DetectHardware();
        LoadEmbeddedIcon();
        BuildTopAndTabs();
        BuildFansTab();
        BuildPowerTab();
        BuildSystemTab();
        LoadSavedRegistryConfig();
        SwitchTab("fans");

        getObj = First("GB_WMIACPI_Get");
        setObj = First("GB_WMIACPI_Set");
        if (getObj == null || setObj == null) quietBtn.Enabled = balanceBtn.Enabled = turboBtn.Enabled = autoBtn.Enabled = false;
        else { SetMode(startMode); if (mode != "none") SaveRegistryConfig(); }

        SystemEvents.SessionEnding += delegate { SaveRegistryConfig(); };
        SystemEvents.PowerModeChanged += delegate(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) reapplyAt = DateTime.Now.AddSeconds(4);
        };
        FormClosing += delegate
        {
            if (timer != null) timer.Stop();
            SaveRegistryConfig();
        };

        ApplyLanguage();
        UpdateButtons();
        OnTimer();

        timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += delegate { OnTimer(); };
        timer.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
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
            }
            ApplyPowerSettings(false);
        }
        catch { }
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
            }
        }
        catch { }
    }

    void DetectHardware()
    {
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
            string args = string.Format("/Create /TN \"{0}\" /TR \"\\\"{1}\\\"\" /SC ONLOGON /RL HIGHEST /F", AppRegName, Application.ExecutablePath);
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
        Controls.Add(titleLabel);

        infoBtn = new RoundedButton { Left = 308, Top = 9, Width = 32, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft };
        var infoImg = LoadEmbeddedImg("ico.png", 17, 17, true);
        if (infoImg != null) infoBtn.IconImage = infoImg; else { infoBtn.Text = "i"; infoBtn.ForeColor = SoftSky; infoBtn.Font = new Font("Segoe UI", 10f, FontStyle.Bold); }
        infoBtn.Click += delegate { MessageBox.Show(this, T("info_body"), T("info_title"), MessageBoxButtons.OK, MessageBoxIcon.Information); };
        Controls.Add(infoBtn);

        langBtn = new RoundedButton { Left = 346, Top = 9, Width = 54, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
        langBtn.Click += delegate { lang = lang == "ru" ? "eng" : "ru"; ApplyLanguage(); SaveRegistryConfig(); };
        Controls.Add(langBtn);

        ghBtn = new RoundedButton { Left = 406, Top = 9, Width = 44, Height = 28, Radius = 9, BaseColor = BgCtrl, BorderColor = BorderSoft };
        var ghImg = LoadEmbeddedImg("github-light.png", 18, 18, false);
        if (ghImg != null) ghBtn.IconImage = ghImg; else { ghBtn.Text = "GH"; ghBtn.ForeColor = SoftSky; ghBtn.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold); }
        ghBtn.Click += delegate { try { Process.Start(new ProcessStartInfo(GitHubUrl) { UseShellExecute = true }); } catch { } };
        Controls.Add(ghBtn);

        var pill = new RoundedPanel { Left = 18, Top = 48, Width = 432, Height = 38, Radius = 14, FillColor = BgPill, BorderColor = BorderSoft };
        Controls.Add(pill);

        int bw = (pill.Width - 16) / 3;
        tabFansBtn = new RoundedButton { Left = 4, Top = 4, Width = bw, Height = 30, Radius = 10, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        tabPowerBtn = new RoundedButton { Left = 8 + bw, Top = 4, Width = bw, Height = 30, Radius = 10, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        tabSysBtn = new RoundedButton { Left = 12 + bw * 2, Top = 4, Width = pill.Width - (12 + bw * 2) - 4, Height = 30, Radius = 10, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };

        tabFansBtn.Click += delegate { SwitchTab("fans"); };
        tabPowerBtn.Click += delegate { SwitchTab("power"); };
        tabSysBtn.Click += delegate { SwitchTab("sys"); };
        pill.Controls.AddRange(new Control[] { tabFansBtn, tabPowerBtn, tabSysBtn });
    }

    void SwitchTab(string t)
    {
        fansPanel.Visible = t == "fans";
        powerPanel.Visible = t == "power";
        sysPanel.Visible = t == "sys";
        SetSeg(tabFansBtn, t == "fans");
        SetSeg(tabPowerBtn, t == "power");
        SetSeg(tabSysBtn, t == "sys");

        int contentH = t == "fans" ? fansHeight : (t == "power" ? powerHeight : sysHeight);
        ClientSize = new Size(ClientSize.Width, 96 + contentH + 14);
    }

    void SetSeg(RoundedButton b, bool active)
    {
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
        Image gpuImg = LoadTintedImg("gpu.png", 26, SoftMint);

        var cpuCard = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = 54, Radius = 13, FillColor = BgCard, BorderColor = BorderSoft };
        fansPanel.Controls.Add(cpuCard);
        if (cpuImg != null) cpuCard.Controls.Add(new PictureBox { Left = 14, Top = 13, Width = 26, Height = 26, Image = cpuImg, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent });
        cpuLabel = MakeLabel(46, 8, 370, 20, mono, Color.FromArgb(228, 236, 248), ContentAlignment.MiddleCenter);
        cpuDutyBar = new GlassBar { Left = 48, Top = 35, Width = 336, Height = 5, FillColor = SoftSky };
        cpuCard.Controls.AddRange(new Control[] { cpuLabel, cpuDutyBar });

        var gpuCard = new RoundedPanel { Left = 18, Top = 60, Width = 432, Height = 54, Radius = 13, FillColor = BgCard, BorderColor = BorderSoft };
        fansPanel.Controls.Add(gpuCard);
        if (gpuImg != null) gpuCard.Controls.Add(new PictureBox { Left = 14, Top = 13, Width = 26, Height = 26, Image = gpuImg, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent });
        gpuLabel = MakeLabel(46, 8, 370, 20, mono, Color.FromArgb(228, 236, 248), ContentAlignment.MiddleCenter);
        gpuDutyBar = new GlassBar { Left = 48, Top = 35, Width = 336, Height = 5, FillColor = SoftMint };
        gpuCard.Controls.AddRange(new Control[] { gpuLabel, gpuDutyBar });

        warnLabel = MakeLabel(18, 118, 432, 16, new Font("Segoe UI", 8f, FontStyle.Bold), SoftSky, ContentAlignment.MiddleCenter);
        fansPanel.Controls.Add(warnLabel);

        quietBtn = new RoundedButton { Left = 18, Top = 140, Width = 210, Height = 72, Radius = 14, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
        balanceBtn = new RoundedButton { Left = 240, Top = 140, Width = 210, Height = 72, Radius = 14, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
        autoBtn = new RoundedButton { Left = 18, Top = 220, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold) };
        turboBtn = new RoundedButton { Left = 240, Top = 220, Width = 210, Height = 64, Radius = 14, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };

        quietBtn.Click += delegate { note = ""; SetMode("quiet"); SaveRegistryConfig(); UpdateButtons(); };
        balanceBtn.Click += delegate { note = ""; SetMode("balance"); SaveRegistryConfig(); UpdateButtons(); };
        turboBtn.Click += delegate { note = ""; SetMode("turbo"); SaveRegistryConfig(); UpdateButtons(); };
        autoBtn.Click += delegate { note = ""; SetMode("auto"); SaveRegistryConfig(); UpdateButtons(); };
        fansPanel.Controls.AddRange(new Control[] { quietBtn, balanceBtn, turboBtn, autoBtn });

        fansHeight = 284;
        fansPanel.Height = fansHeight;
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
        int hwH = twoGpu ? 260 : 240;
        var hwCard = new RoundedPanel { Left = 18, Top = 0, Width = 432, Height = hwH, Radius = 15, FillColor = BgCard, BorderColor = BorderSoft };
        sysPanel.Controls.Add(hwCard);

        var tCpu = SysTitle(hwCard, 11, "hw_cpu");
        SysVal(hwCard, 27, cpuNameInfo, SoftSky);
        var tRam = SysTitle(hwCard, 52, "hw_ram");
        SysVal(hwCard, 68, ramInfo, SoftMint);
        var tGpu = SysTitle(hwCard, 93, "hw_gpu");
        SysVal(hwCard, 109, twoGpu ? "1. " + gpuListInfo[0] : gpuListInfo[0], Color.FromArgb(228, 206, 148));
        if (twoGpu) SysVal(hwCard, 129, "2. " + gpuListInfo[1], Color.FromArgb(214, 184, 134));

        int yOff = twoGpu ? 154 : 134;
        var tOs = SysTitle(hwCard, yOff, "hw_os");
        SysVal(hwCard, yOff + 16, osInfo, Color.FromArgb(196, 208, 228));
        var tBios = SysTitle(hwCard, yOff + 41, "hw_bios");
        SysVal(hwCard, yOff + 57, biosInfo, Color.FromArgb(196, 208, 228));

        int dispTop = hwH + 8;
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

        lightBtn = new RoundedButton { Left = 18, Top = btnTop + 52, Width = 432, Height = 44, Radius = 13, BaseColor = BgCtrl, BorderColor = BorderSoft, ForeColor = SoftSky, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold) };
        lightBtn.Click += delegate { OpenDynamicLighting(); };
        sysPanel.Controls.Add(lightBtn);

        hwCard.Tag = new Label[] { tCpu, tRam, tGpu, tOs, tBios };
        PopulateDisplayModes();

        sysHeight = btnTop + 52 + 44;
        sysPanel.Height = sysHeight;
    }

    // Подсветкой клавиатуры управляет сама Windows 11 (Dynamic Lighting) — WMI не используется.
    void OpenDynamicLighting()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:personalization-lighting") { UseShellExecute = true }); }
        catch
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true }); } catch { }
        }
    }

    Label SysTitle(Control p, int top, string key)
    {
        var l = MakeLabel(18, top, 396, 15, new Font("Segoe UI", 7.8f, FontStyle.Bold), Color.FromArgb(150, 166, 190), ContentAlignment.MiddleLeft, false, "", key);
        p.Controls.Add(l);
        return l;
    }

    void SysVal(Control p, int top, string text, Color col)
    {
        p.Controls.Add(MakeLabel(18, top, 396, 19, new Font("Segoe UI", 8.8f, FontStyle.Bold), col, ContentAlignment.MiddleLeft, true, text));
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
        Text = titleLabel.Text = T("title");
        langBtn.Text = lang == "ru" ? "ENG" : "РУС";
        tabFansBtn.Text = T("tab_fans"); tabPowerBtn.Text = T("tab_power"); tabSysBtn.Text = T("tab_sys");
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

        foreach (Control c in sysPanel.Controls)
            if (c.Tag is Label[]) foreach (Label lbl in (Label[])c.Tag) if (lbl.Tag is string) lbl.Text = T((string)lbl.Tag);

        dispResTitle.Text = T("disp_res"); dispHzTitle.Text = T("disp_hz");
        UpdateStartupBtn();
        lightBtn.Text = T("light_btn"); toolTip.SetToolTip(lightBtn, T("tip_light"));
        RefreshPowerStatusText();
        RefreshSysStatusText();
        UpdateButtons();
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
            Write("SetFanModeNotify", 0);
            ok = Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 0);
            Write("SetNvThermalTarget", 1);
        }
        else if (m == "balance")
        {
            Write("SetFanModeNotify", 1);
            ok = Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 0);
            Write("SetNvThermalTarget", 0);
        }
        else if (m == "turbo")
        {
            Write("SetFanModeNotify", 3);
            ok = Write("SetAutoFanStatus", 0) & Write("SetStepFanStatus", 1) & Write("SetFixedFanStatus", 1);
            Write("SetNvThermalTarget", 0);
        }
        else
        {
            Write("SetFanModeNotify", 2);
            ok = Write("SetFixedFanStatus", 0) & Write("SetStepFanStatus", 0) & Write("SetAutoFanStatus", 1);
            Write("SetNvThermalTarget", 0);
        }
        if (!ok) { note = T("wmi_err"); return; }
        mode = m;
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
        using (var p = RoundedButton.RoundPath(r, Radius)) using (var b = new SolidBrush(FillColor)) using (var pen = new Pen(BorderColor, 1f)) { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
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
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = RoundPath(r, Radius))
        {
            if (fill.A > 0) using (var b = new SolidBrush(fill)) e.Graphics.FillPath(b, p);
            if (BorderColor.A > 0) using (var pen = new Pen(BorderColor, 1f)) e.Graphics.DrawPath(pen, p);
        }
        if (IconImage != null) e.Graphics.DrawImage(IconImage, (Width - IconImage.Width) / 2, (Height - IconImage.Height) / 2, IconImage.Width, IconImage.Height);
        else if (!string.IsNullOrEmpty(Text)) TextRenderer.DrawText(e.Graphics, Text, Font, r, Enabled ? ForeColor : Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}