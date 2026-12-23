namespace MagicKeyboard;

internal static class Program
{
    private static void Main()
    {
        using var singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            "Local\\MagicKeyboard_Instance_v1",
            out bool isNewInstance);
        if (!isNewInstance)
        {
            System.Windows.Forms.MessageBox.Show(
                "MagicKeyboard sudah berjalan di System Tray.",
                "MagicKeyboard",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Information);
            return;
        }

        Win32Native.EnablePerMonitorDpiAwareness();

        string configPath = ResolveConfigPath();
        MouseConfig initialConfig = MouseConfig.LoadOrDefault(configPath);

        using var engine = new MouseEngine(initialConfig);
        KeyboardHook? hook = null;
        ModeHudOverlay? hud = null;

        void ReloadConfig()
        {
            MouseConfig updated = MouseConfig.LoadOrDefault(configPath);
            engine.UpdateConfig(updated);
            hud?.UpdateConfig(updated);
            hook?.SyncConfigFlags();
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Config reloaded dari {Path.GetFileName(configPath)} " +
                              $"(Init={updated.InitialSpeed}, Max={updated.MaxSpeed}, Steer={updated.SteeringResponsiveness})");
        }

        hud = new ModeHudOverlay(
            initialConfig,
            ReloadConfig,
            () => hook?.TogglePracticeModeFromUi(),
            () => hook?.Stop());

        hook = new KeyboardHook(engine, ReloadConfig, hud);

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\nMenghentikan MagicKeyboard...");
            hook.Stop();
        };

        Console.WriteLine("==================================================");
        Console.WriteLine(" MagicKeyboard 1000Hz Custom Mouse Engine (C#)");
        Console.WriteLine("==================================================");
        Console.WriteLine($"Config : {configPath}");
        Console.WriteLine("Kontrol Utama:");
        Console.WriteLine("  Tap CapsLock            -> Esc");
        Console.WriteLine("  Hold CapsLock + I/J/K/L -> Gerak kursor (1000Hz + Vector Steering)");
        Console.WriteLine("  Hold CapsLock + P/; U/O -> Scroll Vertikal / Scroll Horizontal");
        Console.WriteLine("  Hold CapsLock + Z / X   -> Pinch Zoom Out / Zoom In");
        Console.WriteLine("  Hold CapsLock + N / M   -> Klik Kiri / Kanan");
        Console.WriteLine("  Hold CapsLock + , / .   -> Tap 3 Jari (Search) / 4 Jari (Notifikasi)");
        Console.WriteLine("  Hold CapsLock + D / F   -> Mode Presisi / Mode Cepat");
        Console.WriteLine("  Hold CapsLock + Q/W/E   -> Pindah Monitor Kiri / Tengah Layar / Monitor Kanan");
        Console.WriteLine("  Hold CapsLock + C/V/2xSpc-> Minimize / Maximize-Restore / Close Window");
        Console.WriteLine("  Hold CapsLock + H/Bspc  -> Delete | Tab -> CapsLock");
        Console.WriteLine("  Hold CapsLock + A / B   -> Screenshot / Copy URL");
        Console.WriteLine("  Hold CapsLock + T/Y/\\   -> Record Macro / Play Macro / Lock Screen");
        Console.WriteLine("  Hold CapsLock + R       -> Live reload mouse_config.json");
        Console.WriteLine("  Hold RightAlt + I/J/K/L -> Arrow Up/Left/Down/Right | 1..= -> F1..F12");
        Console.WriteLine("  Hold RightAlt + CapsLock-> Ctrl di dalam Nav | ; -> Mode Ctrl RAW");
        Console.WriteLine("  Hold RightAlt + Space   -> Shift di dalam Nav");
        Console.WriteLine("  Hold RightAlt + S/D/F/N -> Hapus Kata / Backspace / Enter / Delete");
        Console.WriteLine("  Hold RightAlt + U/O Y/H -> Home / End / PgUp / PgDn");
        Console.WriteLine("  Hold RightAlt + B / W   -> Lompat kata Kiri / Kanan");
        Console.WriteLine("  Hold RightAlt + Q / E   -> Snap Split-Screen Kiri / Kanan");
        Console.WriteLine("  Hold RightAlt + , / .   -> Pindah Virtual Desktop Kiri / Kanan");
        Console.WriteLine("  Hold RightAlt + Tab     -> Alt+Tab Interaktif");
        Console.WriteLine("  Hold RightAlt + C/M/X   -> Tab Kiri / Tab Kanan / Tutup Tab");
        Console.WriteLine("  Tap / Hold RightCtrl    -> Tap = Backspace | Hold = Layer _LOWER (Angka & Simbol)");
        Console.WriteLine("  Tap LShift 1x/2x/3x     -> Space jadi '_' / '-' / blok ```csharp");
        Console.WriteLine("  LShift + RShift         -> Grave surround `` (Space/Esc melompat keluar)");
        Console.WriteLine("Tekan Ctrl+C untuk keluar.");
        Console.WriteLine();

        hud.Start();
        engine.Start();
        Thread.Sleep(50);
        hud.ShowToast("MAGICKEYBOARD ACTIVE");
        Console.WriteLine($"Status Timer: HighResWaitableTimer={engine.HighResTimerActive}, " +
                          $"AntiThrottle={engine.BackgroundThrottlingDisabled}, " +
                          $"TouchPinch={engine.TouchPinchReady}");
        try
        {
            hook.RunMessageLoop();
        }
        finally
        {
            hook.Dispose();
            hud.Dispose();
        }
    }

    private static string ResolveConfigPath()
    {
        string[] candidates =
        [
            Path.Combine(Environment.CurrentDirectory, "mouse_config.json"),
            Path.Combine(Environment.CurrentDirectory, "MagicKeyboard", "mouse_config.json"),
            Path.Combine(AppContext.BaseDirectory, "mouse_config.json")
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path)) return path;
        }

        return candidates[^1];
    }
}
