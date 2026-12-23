using System.Text.Json;

namespace MagicKeyboard;

public sealed class MouseConfig
{
    // Kecepatan awal & maksimal kursor (pixel per detik)
    public double InitialSpeed { get; set; } = 450.0;
    public double MaxSpeed { get; set; } = 1850.0;
    public double RampTimeSeconds { get; set; } = 0.50;

    // Responsivitas belokan/steering (makin kecil = belokan makin melengkung lembut; makin besar = makin tajam)
    public double SteeringResponsiveness { get; set; } = 22.0;

    // Redaman saat tombol dilepas (0 = berhenti seketika, >0 = rem sangat singkat)
    public double ReleaseDamping { get; set; } = 90.0;

    // Pengali kecepatan saat menahan S (lambat) atau F (cepat)
    public double SlowMultiplier { get; set; } = 0.35;
    public double FastMultiplier { get; set; } = 2.00;

    // Parameter scroll ala touchpad (120 unit = 1 klik roda mouse standar Windows)
    public double ScrollInitialSpeed { get; set; } = 380.0;
    public double ScrollMaxSpeed { get; set; } = 2400.0;
    public double ScrollRampTimeSeconds { get; set; } = 0.65;
    public double ScrollReleaseDamping { get; set; } = 14.0;
    public int ScrollQuantum { get; set; } = 2;

    // Mode pinch zoom: "Touch" (multi-touch 2 jari asli, cocok untuk Foto/Browser/Maps) atau "CtrlWheel"
    public string PinchMode { get; set; } = "Touch";
    public double PinchSpeedPxPerSec { get; set; } = 260.0;
    public int PinchMinRadiusPx { get; set; } = 35;
    public int PinchMaxRadiusPx { get; set; } = 220;
    public int PinchFrameIntervalMs { get; set; } = 8;

    // Parameter fallback Ctrl + Smooth Wheel (jika PinchMode = "CtrlWheel")
    public double ZoomInitialSpeed { get; set; } = 140.0;
    public double ZoomMaxSpeed { get; set; } = 900.0;
    public double ZoomRampTimeSeconds { get; set; } = 0.60;
    public int ZoomQuantum { get; set; } = 4;

    // Aksi instan tap 3 jari (,) & 4 jari (.): "Search", "MiddleClick", "Notification", "QuickSettings", "TaskView"
    public string ThreeFingerAction { get; set; } = "Search";
    public string FourFingerAction { get; set; } = "Notification";

    // Indikator UI: Floating HUD, Cheat-Sheet Hotkey Help pojok kiri atas & System Tray
    public bool ShowHudOverlay { get; set; } = true;
    public bool ShowHotkeyHelp { get; set; } = true;
    public bool ShowTrayIcon { get; set; } = true;
    public string HudPosition { get; set; } = "BottomCenter";

    // Fitur tambahan ala ppy
    public bool EnableShiftedUnderscore { get; set; } = true;
    public bool EnableGraveSurround { get; set; } = true;
    public int ShiftTapTimeoutMs { get; set; } = 250;

    // Batas waktu tap CapsLock menjadi Esc (ms)
    public int TapTimeoutMs { get; set; } = 220;

    // Practice Mode: memblokir tombol fisik yang sudah ada di layer (Nav/Edit/F-Keys + baris angka/simbol)
    public bool PracticeMode { get; set; } = false;
    public bool PracticeBlockNumberRow { get; set; } = true;

    // Hint Mode (ala Vimium): double-tap Left Alt untuk memetakan elemen layar dengan UI Automation
    public bool EnableHintMode { get; set; } = true;
    public int HintDoubleTapTimeoutMs { get; set; } = 320;
    public string HintCharacters { get; set; } = "ASDFJKLGHQWERTYUIOPZXCVBNM";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static MouseConfig LoadOrDefault(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<MouseConfig>(json, JsonOptions) ?? new MouseConfig();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Gagal membaca {Path.GetFileName(path)}: {ex.Message}. Memakai nilai default.");
        }

        return new MouseConfig();
    }
}
