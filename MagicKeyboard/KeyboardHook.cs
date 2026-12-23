using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MagicKeyboard;

/// <summary>
/// Low-level Windows keyboard hook (WH_KEYBOARD_LL) untuk seluruh layer & fitur MagicKeyboard + ppy:
/// 1. Layer Mouse/Window + Delete + Macros (CapsLock hold, tap = Esc)
/// 2. Layer Navigasi/Arrow _NAV + F1-F12 (Right Alt hold: IJKL, S/D/F/N, Q/E Snap, ,/. Desktop, Tab Alt+Tab, 1..= F1-F12)
/// 3. Layer Angka & Simbol _LOWER ala ppy (Right Ctrl hold, tap = Backspace)
/// 4. Fitur ketik ppy: Shifted Underscoring (_/-/```csharp), Grave Surround (Shift+Shift), Dynamic Macro
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    private const uint VK_BACK = 0x08;
    private const uint VK_TAB = 0x09;
    private const uint VK_RETURN = 0x0D;
    private const uint VK_CAPITAL = 0x14;
    private const uint VK_ESCAPE = 0x1B;
    private const uint VK_SPACE = 0x20;
    private const uint VK_PRIOR = 0x21;
    private const uint VK_NEXT = 0x22;
    private const uint VK_END = 0x23;
    private const uint VK_HOME = 0x24;
    private const uint VK_LEFT = 0x25;
    private const uint VK_UP = 0x26;
    private const uint VK_RIGHT = 0x27;
    private const uint VK_DOWN = 0x28;
    private const uint VK_DELETE = 0x2E;

    private const uint VK_0 = 0x30;
    private const uint VK_1 = 0x31;
    private const uint VK_2 = 0x32;
    private const uint VK_3 = 0x33;
    private const uint VK_4 = 0x34;
    private const uint VK_5 = 0x35;
    private const uint VK_6 = 0x36;
    private const uint VK_7 = 0x37;
    private const uint VK_8 = 0x38;
    private const uint VK_9 = 0x39;

    private const uint VK_A = 0x41;
    private const uint VK_B = 0x42;
    private const uint VK_C = 0x43;
    private const uint VK_D = 0x44;
    private const uint VK_E = 0x45;
    private const uint VK_F = 0x46;
    private const uint VK_G = 0x47;
    private const uint VK_H = 0x48;
    private const uint VK_I = 0x49;
    private const uint VK_J = 0x4A;
    private const uint VK_K = 0x4B;
    private const uint VK_L = 0x4C;
    private const uint VK_M = 0x4D;
    private const uint VK_N = 0x4E;
    private const uint VK_O = 0x4F;
    private const uint VK_P = 0x50;
    private const uint VK_Q = 0x51;
    private const uint VK_R = 0x52;
    private const uint VK_S = 0x53;
    private const uint VK_T = 0x54;
    private const uint VK_U = 0x55;
    private const uint VK_V = 0x56;
    private const uint VK_W = 0x57;
    private const uint VK_X = 0x58;
    private const uint VK_Y = 0x59;
    private const uint VK_Z = 0x5A;
    private const uint VK_LWIN = 0x5B;
    private const uint VK_RWIN = 0x5C;

    private const uint VK_NUMPAD0 = 0x60;
    private const uint VK_DIVIDE = 0x6F;
    private const uint VK_F1 = 0x70;
    private const uint VK_F2 = 0x71;
    private const uint VK_F3 = 0x72;
    private const uint VK_F4 = 0x73;
    private const uint VK_F5 = 0x74;
    private const uint VK_F6 = 0x75;
    private const uint VK_F7 = 0x76;
    private const uint VK_F8 = 0x77;
    private const uint VK_F9 = 0x78;
    private const uint VK_F10 = 0x79;
    private const uint VK_F11 = 0x7A;
    private const uint VK_F12 = 0x7B;

    private const uint VK_LSHIFT = 0xA0;
    private const uint VK_RSHIFT = 0xA1;
    private const uint VK_LCONTROL = 0xA2;
    private const uint VK_RCONTROL = 0xA3;
    private const uint VK_LMENU = 0xA4;
    private const uint VK_RMENU = 0xA5;
    private const uint VK_VOLUME_MUTE = 0xAD;
    private const uint VK_VOLUME_DOWN = 0xAE;
    private const uint VK_VOLUME_UP = 0xAF;
    private const uint VK_MEDIA_NEXT_TRACK = 0xB0;
    private const uint VK_MEDIA_PREV_TRACK = 0xB1;
    private const uint VK_MEDIA_PLAY_PAUSE = 0xB3;

    private const uint VK_OEM_1 = 0xBA;      // ; :
    private const uint VK_OEM_PLUS = 0xBB;   // = +
    private const uint VK_OEM_COMMA = 0xBC;  // , <
    private const uint VK_OEM_MINUS = 0xBD;  // - _
    private const uint VK_OEM_PERIOD = 0xBE; // . >
    private const uint VK_OEM_2 = 0xBF;      // / ?
    private const uint VK_OEM_3 = 0xC0;      // ` ~
    private const uint VK_OEM_4 = 0xDB;      // [ {
    private const uint VK_OEM_5 = 0xDC;      // \ |
    private const uint VK_OEM_6 = 0xDD;      // ] }
    private const uint VK_OEM_7 = 0xDE;      // ' "
    private const uint SCANCODE_CAPSLOCK = 0x3A;

    private static readonly IntPtr SwallowKey = new(1);

    private static readonly Dictionary<uint, ushort> NavFunctionKeyMap = new()
    {
        [VK_1] = (ushort)VK_F1,
        [VK_2] = (ushort)VK_F2,
        [VK_3] = (ushort)VK_F3,
        [VK_4] = (ushort)VK_F4,
        [VK_5] = (ushort)VK_F5,
        [VK_6] = (ushort)VK_F6,
        [VK_7] = (ushort)VK_F7,
        [VK_8] = (ushort)VK_F8,
        [VK_9] = (ushort)VK_F9,
        [VK_0] = (ushort)VK_F10,
        [VK_OEM_MINUS] = (ushort)VK_F11,
        [VK_OEM_PLUS] = (ushort)VK_F12
    };

    private static readonly Dictionary<uint, char> LowerSymbolMap = new()
    {
        [VK_TAB] = '`',
        [VK_CAPITAL] = '~',
        [VK_A] = '(',
        [VK_S] = ')',
        [VK_D] = '+',
        [VK_F] = '=',
        [VK_G] = '<',
        [VK_H] = '>',
        [VK_J] = '-',
        [VK_K] = '[',
        [VK_L] = ']',
        [VK_Z] = '!',
        [VK_X] = '@',
        [VK_C] = '#',
        [VK_V] = '$',
        [VK_B] = '%',
        [VK_N] = '^',
        [VK_M] = '&',
        [VK_OEM_COMMA] = '*',
        [VK_OEM_PERIOD] = '{',
        [VK_OEM_2] = '}',
        [VK_RSHIFT] = '\\',
        [VK_OEM_MINUS] = '_',
        [VK_OEM_7] = '_'
    };

    private static readonly Dictionary<uint, ushort> LowerVirtualKeyMap = new()
    {
        [VK_Q] = (ushort)VK_1,
        [VK_W] = (ushort)VK_2,
        [VK_E] = (ushort)VK_3,
        [VK_R] = (ushort)VK_4,
        [VK_T] = (ushort)VK_5,
        [VK_Y] = (ushort)VK_6,
        [VK_U] = (ushort)VK_7,
        [VK_I] = (ushort)VK_8,
        [VK_O] = (ushort)VK_9,
        [VK_P] = (ushort)VK_0,
        [VK_OEM_1] = (ushort)VK_OEM_1
    };

    private sealed class NavModifierState
    {
        public bool SwallowedPhysical { get; set; }
        public bool LogicalActive { get; set; }

        public void OnKey(bool isDown, bool navActive)
        {
            if (isDown)
            {
                if (!SwallowedPhysical && navActive)
                {
                    SwallowedPhysical = true;
                    LogicalActive = true;
                }
                return;
            }

            SwallowedPhysical = false;
            LogicalActive = false;
        }
    }

    private readonly MouseEngine _engine;
    private readonly Action _onReloadRequested;
    private readonly ModeHudOverlay? _hud;
    private readonly Win32Native.LowLevelKeyboardProc _proc;

    private readonly HashSet<uint> _swallowedMouseKeys = new();
    private readonly HashSet<uint> _swallowedNavKeys = new();
    private readonly HashSet<uint> _swallowedLowerKeys = new();
    private readonly HashSet<uint> _swallowedPracticeKeys = new();

    private readonly Dictionary<uint, (ushort vk, bool extended)> _heldMouseOutputKeys = new();
    private readonly Dictionary<uint, (ushort vk, bool extended)> _heldNavOutputKeys = new();
    private readonly Dictionary<uint, (ushort vk, bool extended)> _heldLowerOutputKeys = new();

    private readonly DynamicMacroRecorder _macro = new();
    private readonly ShiftedUnderscoringTracker _underscore = new();
    private readonly GraveSurroundTracker _grave = new();
    private readonly HintModeController _hint;

    private IntPtr _hookHandle;
    private uint _hookThreadId;

    private bool _lAltDown;
    private bool _lAltUsedWithOtherKey;
    private long _lAltDownTick;
    private long _lastLAltTapTick;

    private bool _capsDown;
    private bool _practiceMode;
    private bool _capsUsedAsLayer;
    private long _capsDownTick;
    private long _lastCloseSpaceTick;
    private bool _mouseSlowHeld;
    private bool _mouseFastHeld;

    private const double CloseConfirmWindowMs = 800.0;

    private bool _navDown;
    private bool _navAltTabActive;
    private readonly NavModifierState _navCapsCtrl = new();
    private readonly NavModifierState _navSclnCtrl = new();
    private readonly NavModifierState _navSpaceShift = new();
    private bool _navCtrlOutputHeld;
    private bool _navShiftOutputHeld;

    private bool _lowerDown;
    private bool _lowerUsedAsLayer;
    private bool _lowerSpaceShiftHeld;
    private long _lowerDownTick;
    private bool _lastWasNumber;

    public KeyboardHook(MouseEngine engine, Action onReloadRequested, ModeHudOverlay? hud = null)
    {
        _engine = engine;
        _onReloadRequested = onReloadRequested;
        _hud = hud;
        _practiceMode = engine.Config.PracticeMode;
        _hint = new HintModeController(hud, NotifyHudMode);
        // Simpan referensi delegate agar tidak dikumpulkan GC selama hook aktif
        _proc = HookCallback;
    }

    public void TogglePracticeModeFromUi()
    {
        SetPracticeMode(!_practiceMode);
    }

    public void SyncConfigFlags()
    {
        SetPracticeMode(_engine.Config.PracticeMode, showToast: false);
    }

    private void SetPracticeMode(bool enable, bool showToast = true)
    {
        if (_practiceMode == enable) return;
        _practiceMode = enable;
        _swallowedPracticeKeys.Clear();

        if (showToast)
        {
            _hud?.ShowToast(enable
                ? "PRACTICE MODE ON (CapsLock+G untuk keluar)"
                : "PRACTICE MODE OFF");
        }
        NotifyHudMode();
    }

    public void RunMessageLoop()
    {
        _hookThreadId = Win32Native.GetCurrentThreadId();
        IntPtr hMod = Win32Native.GetModuleHandle(null);
        _hookHandle = Win32Native.SetWindowsHookEx(Win32Native.WH_KEYBOARD_LL, _proc, hMod, 0);

        if (_hookHandle == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Gagal memasang WH_KEYBOARD_LL hook (Win32 error: {err}).");
        }

        while (Win32Native.GetMessage(out Win32Native.MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            Win32Native.TranslateMessage(ref msg);
            Win32Native.DispatchMessage(ref msg);
        }
    }

    public void Stop()
    {
        if (_hookThreadId != 0)
        {
            Win32Native.PostThreadMessage(_hookThreadId, Win32Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
            return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        var info = Marshal.PtrToStructure<Win32Native.KBDLLHOOKSTRUCT>(lParam);

        // Abaikan event sintetis yang dikirim oleh aplikasi ini sendiri
        if ((info.flags & Win32Native.LLKHF_INJECTED) != 0 && info.dwExtraInfo == Win32Native.MagicExtraInfo)
            return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        int msg = wParam.ToInt32();
        bool isDown = msg == Win32Native.WM_KEYDOWN || msg == Win32Native.WM_SYSKEYDOWN;
        bool isUp = msg == Win32Native.WM_KEYUP || msg == Win32Native.WM_SYSKEYUP;

        if (!isDown && !isUp)
            return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        // Normalisasi CapsLock fisik (scancode 0x3A): pada IME Jepang, Alt+CapsLock / CapsLock
        // bisa masuk sebagai VK_OEM_FINISH (0xF1, Katakana) atau VK_OEM_ATTN (0xF0), bukan VK_CAPITAL.
        bool isExtendedKey = (info.flags & 0x01) != 0;
        uint vk = (!isExtendedKey && info.scanCode == SCANCODE_CAPSLOCK) ? VK_CAPITAL : info.vkCode;

        // 0a. Deteksi Double-Tap Left Alt untuk Hint Mode (Vimium-style clicker), tanpa mengganggu Alt+Tab/Alt+lainnya
        if (vk == VK_LMENU)
        {
            HandleLeftAltDoubleTap(isDown);
        }
        else if (_lAltDown && isDown)
        {
            _lAltUsedWithOtherKey = true;
            _lastLAltTapTick = 0;
        }

        // 0b. Hint Mode aktif: tangkap huruf label, Backspace, dan Esc (kecuali tombol layer/modifier)
        if (_hint.IsActive)
        {
            if (vk is VK_LWIN or VK_RWIN && isDown)
            {
                _hint.Cancel(silent: true);
            }
            if (vk == VK_ESCAPE)
            {
                if (isDown) _hint.Cancel();
                return SwallowKey;
            }
            if (vk == VK_BACK)
            {
                if (isDown) _hint.HandleBackspace();
                return SwallowKey;
            }
            if (vk is >= VK_A and <= VK_Z && !_capsDown && !_navDown && !_lowerDown)
            {
                bool ctrlOrAlt =
                    (Win32Native.GetAsyncKeyState((int)VK_LCONTROL) & 0x8000) != 0 ||
                    (Win32Native.GetAsyncKeyState((int)VK_LMENU) & 0x8000) != 0 ||
                    (Win32Native.GetAsyncKeyState((int)VK_LWIN) & 0x8000) != 0;
                if (!ctrlOrAlt)
                {
                    if (isDown)
                    {
                        bool shiftDown =
                            (Win32Native.GetAsyncKeyState((int)VK_LSHIFT) & 0x8000) != 0 ||
                            (Win32Native.GetAsyncKeyState((int)VK_RSHIFT) & 0x8000) != 0;
                        _hint.HandleLetterKey((char)vk, shiftDown);
                    }
                    return SwallowKey;
                }
            }
        }

        // 0. Practice Mode: blokir tombol fisik khusus (Backspace, Del, Esc, Arrow, Home/End, PgUp/Dn, F1-F12)
        if (isUp && _swallowedPracticeKeys.Remove(vk))
            return SwallowKey;

        if (_practiceMode && TryGetPracticeHint(vk, includeNumberRow: false, out string? practiceHint))
        {
            if (isDown && _swallowedPracticeKeys.Add(vk))
            {
                _hud?.ShowToast(practiceHint);
            }
            return SwallowKey;
        }

        // 1. Right Ctrl: Tap = Backspace, Hold = Layer _LOWER ala ppy (Angka & Simbol)
        if (vk == VK_RCONTROL && !_capsDown && !_navDown)
        {
            HandleLowerLayer(isDown);
            return SwallowKey;
        }

        if (isUp && _swallowedLowerKeys.Remove(vk))
        {
            if (vk == VK_SPACE) ReleaseLowerSpaceShift();
            else ReleaseHeldKey(_heldLowerOutputKeys, vk);
            return SwallowKey;
        }

        if (_lowerDown)
        {
            _lowerUsedAsLayer = true;
            if (_hint.IsActive) _hint.Cancel(silent: true);
            if (isDown && IsMappedLowerKey(vk))
            {
                bool firstPress = _swallowedLowerKeys.Add(vk);
                ApplyLowerKeyDown(vk, firstPress);
                return SwallowKey;
            }
            if (isDown) _lastWasNumber = false;
            return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        // 2. Right Alt: Hold = Layer _NAV (prioritas lebih tinggi dari CapsLock Mouse)
        if (vk == VK_RMENU)
        {
            HandleNavLayer(isDown);
            return SwallowKey;
        }

        if (isUp && _swallowedNavKeys.Remove(vk))
        {
            ReleaseHeldKey(_heldNavOutputKeys, vk);
            return SwallowKey;
        }

        if (vk == VK_CAPITAL && !_capsDown && (_navCapsCtrl.SwallowedPhysical || _navDown))
        {
            _navCapsCtrl.OnKey(isDown, _navDown);
            SyncNavVirtualModifiers();
            NotifyHudMode();
            return SwallowKey;
        }

        if (vk == VK_OEM_1 && (_navSclnCtrl.SwallowedPhysical || _navDown))
        {
            _navSclnCtrl.OnKey(isDown, _navDown);
            SyncNavVirtualModifiers();
            NotifyHudMode();
            return SwallowKey;
        }

        if (vk == VK_SPACE && (_navSpaceShift.SwallowedPhysical || (_navDown && !_navSclnCtrl.LogicalActive)))
        {
            _navSpaceShift.OnKey(isDown, _navDown);
            SyncNavVirtualModifiers();
            NotifyHudMode();
            return SwallowKey;
        }

        if (_navDown)
        {
            if (!_navSclnCtrl.LogicalActive && isDown && IsMappedNavKey(vk))
            {
                bool firstPress = _swallowedNavKeys.Add(vk);
                ApplyNavKeyDown(vk, firstPress);
                return SwallowKey;
            }
            return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        // 3. CapsLock: Tap = Esc, Hold = Layer Mouse/Window/Macros
        if (vk == VK_CAPITAL)
        {
            HandleCapsLock(isDown);
            return SwallowKey;
        }

        if (isUp && _swallowedMouseKeys.Remove(vk))
        {
            ApplyMouseLayerKey(vk, isDown: false);
            return SwallowKey;
        }

        if (_capsDown)
        {
            _capsUsedAsLayer = true;

            if (IsModifierKey(vk))
                return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            if (isDown)
            {
                bool firstPress = _swallowedMouseKeys.Add(vk);
                if (IsMappedMouseLayerKey(vk) && (firstPress || IsRepeatableMouseLayerKey(vk)))
                {
                    ApplyMouseLayerKey(vk, isDown: true);
                }
            }
            return SwallowKey;
        }

        // 4. Practice Mode (opsional): blokir baris angka fisik saat tidak berada di layer
        if (_practiceMode && _engine.Config.PracticeBlockNumberRow &&
            TryGetPracticeHint(vk, includeNumberRow: true, out string? numHint))
        {
            bool modHeld =
                (Win32Native.GetAsyncKeyState((int)VK_LCONTROL) & 0x8000) != 0 ||
                (Win32Native.GetAsyncKeyState((int)VK_LMENU) & 0x8000) != 0 ||
                (Win32Native.GetAsyncKeyState((int)VK_LWIN) & 0x8000) != 0 ||
                (Win32Native.GetAsyncKeyState((int)VK_RWIN) & 0x8000) != 0;
            if (!modHeld)
            {
                if (isDown && _swallowedPracticeKeys.Add(vk))
                {
                    _hud?.ShowToast(numHint);
                }
                return SwallowKey;
            }
        }

        // 5. Dynamic Macro Recording (merekam ketikan normal jika sedang aktif)
        if (_macro.IsRecording)
        {
            bool extended = (info.flags & 0x01) != 0;
            _macro.Record(vk, info.scanCode, isUp, extended);
        }

        // 5. Fitur ketik cepat ppy (Grave Surround & Shifted Underscoring)
        if (vk is VK_LSHIFT or VK_RSHIFT)
        {
            if (_engine.Config.EnableGraveSurround && _grave.TryTriggerOnShift(vk, isDown))
            {
                _underscore.Reset();
                NotifyHudMode();
                return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
            }

            if (_engine.Config.EnableShiftedUnderscore && vk == VK_LSHIFT)
            {
                bool handledTriple = _underscore.OnLeftShiftKey(
                    isDown, _engine.Config.TapTimeoutMs, _engine.Config.ShiftTapTimeoutMs);
                NotifyHudMode();
                if (handledTriple)
                    return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
            }
        }
        else if (isDown)
        {
            _underscore.MarkOtherKeyUsed();

            if (_engine.Config.EnableGraveSurround && _grave.HandleKeyDown(vk))
                return SwallowKey;

            if (_engine.Config.EnableShiftedUnderscore)
            {
                bool swallowed = _underscore.HandleKeyDown(vk);
                NotifyHudMode();
                if (swallowed)
                    return SwallowKey;
            }
        }

        if (isDown && !IsModifierKey(vk))
        {
            _lastWasNumber = vk >= VK_0 && vk <= VK_9;
        }

        return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void HandleLowerLayer(bool isDown)
    {
        if (isDown)
        {
            if (!_lowerDown)
            {
                _lowerDown = true;
                _lowerUsedAsLayer = false;
                _lowerDownTick = Stopwatch.GetTimestamp();
                NotifyHudMode();
            }
            return;
        }

        if (_lowerDown)
        {
            _lowerDown = false;
            ReleaseLowerSpaceShift();
            ReleaseAllHeldKeys(_heldLowerOutputKeys);
            NotifyHudMode();

            double elapsedMs = (Stopwatch.GetTimestamp() - _lowerDownTick) * 1000.0 / Stopwatch.Frequency;
            if (!_lowerUsedAsLayer && elapsedMs <= _engine.Config.TapTimeoutMs)
            {
                if (_hint.IsActive) _hint.HandleBackspace();
                else Win32Native.SendKeyTap((ushort)VK_BACK);
            }
        }
    }

    private void ReleaseLowerSpaceShift()
    {
        if (_lowerSpaceShiftHeld)
        {
            _lowerSpaceShiftHeld = false;
            Win32Native.SendKeyUp((ushort)VK_LSHIFT);
        }
    }

    private void HandleNavLayer(bool isDown)
    {
        if (isDown)
        {
            if (!_navDown)
            {
                if (_hint.IsActive) _hint.Cancel(silent: true);
                _navDown = true;

                if (_capsDown)
                {
                    _capsDown = false;
                    _capsUsedAsLayer = true;
                    _mouseSlowHeld = false;
                    _mouseFastHeld = false;
                    _engine.ReleaseAllLayerKeys();
                    ReleaseAllHeldKeys(_heldMouseOutputKeys);

                    _navCapsCtrl.SwallowedPhysical = true;
                    _navCapsCtrl.LogicalActive = true;
                    SyncNavVirtualModifiers();
                }
                NotifyHudMode();
            }
            return;
        }

        if (_navDown)
        {
            _navDown = false;
            ReleaseNavAltTab();
            bool capsStillHeld = _navCapsCtrl.SwallowedPhysical;
            _navCapsCtrl.SwallowedPhysical = false;
            _navCapsCtrl.LogicalActive = false;
            _navSclnCtrl.LogicalActive = false;
            _navSpaceShift.LogicalActive = false;
            SyncNavVirtualModifiers();
            ReleaseAllHeldKeys(_heldNavOutputKeys);

            if (capsStillHeld)
            {
                _capsDown = true;
                _capsUsedAsLayer = true;
                _lastCloseSpaceTick = 0;
                _mouseSlowHeld = false;
                _mouseFastHeld = false;
                _capsDownTick = Stopwatch.GetTimestamp();
            }

            NotifyHudMode();
        }
    }

    private void ReleaseNavAltTab()
    {
        if (_navAltTabActive)
        {
            _navAltTabActive = false;
            Win32Native.SendKeyUp((ushort)VK_LMENU);
        }
    }

    private void SyncNavVirtualModifiers()
    {
        bool wantCtrl = _navCapsCtrl.LogicalActive || _navSclnCtrl.LogicalActive;
        if (wantCtrl != _navCtrlOutputHeld)
        {
            _navCtrlOutputHeld = wantCtrl;
            if (wantCtrl) Win32Native.SendKeyDown((ushort)VK_LCONTROL);
            else Win32Native.SendKeyUp((ushort)VK_LCONTROL);
        }

        bool wantShift = _navSpaceShift.LogicalActive;
        if (wantShift != _navShiftOutputHeld)
        {
            _navShiftOutputHeld = wantShift;
            if (wantShift) Win32Native.SendKeyDown((ushort)VK_LSHIFT);
            else Win32Native.SendKeyUp((ushort)VK_LSHIFT);
        }
    }

    private void HandleCapsLock(bool isDown)
    {
        if (isDown)
        {
            if (!_capsDown)
            {
                if (_hint.IsActive) _hint.Cancel(silent: true);
                _capsDown = true;
                _capsUsedAsLayer = false;
                _lastCloseSpaceTick = 0;
                _mouseSlowHeld = false;
                _mouseFastHeld = false;
                _capsDownTick = Stopwatch.GetTimestamp();
                NotifyHudMode();
            }
            return;
        }

        if (_capsDown)
        {
            _capsDown = false;
            _lastCloseSpaceTick = 0;
            _mouseSlowHeld = false;
            _mouseFastHeld = false;
            _engine.ReleaseAllLayerKeys();
            ReleaseAllHeldKeys(_heldMouseOutputKeys);

            double elapsedMs = (Stopwatch.GetTimestamp() - _capsDownTick) * 1000.0 / Stopwatch.Frequency;
            if (!_capsUsedAsLayer && elapsedMs <= _engine.Config.TapTimeoutMs)
            {
                if (_hint.IsActive) _hint.Cancel();
                else Win32Native.SendKeyTap((ushort)VK_ESCAPE);
            }

            NotifyHudMode();
        }
    }

    private void HandleLeftAltDoubleTap(bool isDown)
    {
        long now = Stopwatch.GetTimestamp();
        if (isDown)
        {
            if (!_lAltDown)
            {
                _lAltDown = true;
                _lAltUsedWithOtherKey = false;
                _lAltDownTick = now;
            }
            return;
        }

        if (_lAltDown)
        {
            _lAltDown = false;
            double heldMs = (now - _lAltDownTick) * 1000.0 / Stopwatch.Frequency;
            if (_lAltUsedWithOtherKey || heldMs > _engine.Config.TapTimeoutMs)
            {
                _lastLAltTapTick = 0;
                return;
            }

            if (_lastLAltTapTick != 0)
            {
                double sinceFirstTapMs = (now - _lastLAltTapTick) * 1000.0 / Stopwatch.Frequency;
                if (sinceFirstTapMs <= _engine.Config.HintDoubleTapTimeoutMs)
                {
                    _lastLAltTapTick = 0;
                    if (_engine.Config.EnableHintMode)
                    {
                        if (_hint.IsActive) _hint.Cancel();
                        else _hint.ActivateAsync(_engine.Config.HintCharacters);
                    }
                    return;
                }
            }

            _lastLAltTapTick = now;
        }
    }

    private void NotifyHudMode()
    {
        if (_hud == null) return;

        if (_hint.IsActive)
        {
            string label = _hint.IsScanning ? "HINT · SCANNING..." : $"HINT ({_hint.TargetCount})";
            _hud.SetLayerMode(new ModeStatus(ModeKind.Hint, label));
            return;
        }

        if (_navDown)
        {
            string label;
            if (_navSclnCtrl.LogicalActive)
            {
                label = _navShiftOutputHeld ? "CTRL + SHIFT (RAW)" : "CTRL (RAW)";
            }
            else
            {
                label = (_navCtrlOutputHeld, _navShiftOutputHeld) switch
                {
                    (true, true) => "NAV + CTRL + SHIFT",
                    (true, false) => "NAV + CTRL",
                    (false, true) => "NAV + SHIFT",
                    _ => "NAV"
                };
            }
            _hud.SetLayerMode(new ModeStatus(ModeKind.Nav, label));
            return;
        }

        if (_capsDown)
        {
            string label = _mouseSlowHeld ? "MOUSE · SLOW" : _mouseFastHeld ? "MOUSE · FAST" : "MOUSE";
            _hud.SetLayerMode(new ModeStatus(ModeKind.Mouse, label));
            return;
        }

        if (_lowerDown)
        {
            _hud.SetLayerMode(new ModeStatus(ModeKind.Lower, "LOWER (123 / SYM)"));
            return;
        }

        if (_underscore.State == 1)
        {
            _hud.SetLayerMode(new ModeStatus(ModeKind.SpecialTyping, "SNAKE (_)"));
            return;
        }

        if (_underscore.State == 2)
        {
            _hud.SetLayerMode(new ModeStatus(ModeKind.SpecialTyping, "KEBAB (-)"));
            return;
        }

        if (_macro.IsRecording)
        {
            _hud.SetLayerMode(new ModeStatus(ModeKind.SpecialTyping, "REC MACRO"));
            return;
        }

        if (_practiceMode)
        {
            _hud.SetLayerMode(new ModeStatus(ModeKind.Practice, "PRACTICE"));
            return;
        }

        _hud.SetLayerMode(ModeStatus.Normal);
    }

    private static bool TryGetPracticeHint(uint vk, bool includeNumberRow, out string hint)
    {
        if (!includeNumberRow)
        {
            hint = vk switch
            {
                VK_BACK => "PRACTICE: Pakai Tap RCtrl / RAlt+D!",
                VK_DELETE => "PRACTICE: Pakai RAlt+N / Caps+H!",
                VK_ESCAPE => "PRACTICE: Pakai Tap CapsLock!",
                VK_LEFT or VK_RIGHT or VK_UP or VK_DOWN => "PRACTICE: Pakai RAlt + I/J/K/L!",
                VK_HOME or VK_END => "PRACTICE: Pakai RAlt + U / O!",
                VK_PRIOR or VK_NEXT => "PRACTICE: Pakai RAlt + Y / H!",
                >= VK_F1 and <= VK_F12 => "PRACTICE: Pakai RAlt + 1..=!",
                _ => string.Empty
            };
            return hint.Length > 0;
        }

        if ((vk >= VK_0 && vk <= VK_9) || vk == VK_OEM_MINUS || vk == VK_OEM_PLUS ||
            (vk >= VK_NUMPAD0 && vk <= VK_DIVIDE))
        {
            hint = "PRACTICE: Pakai RCtrl + Q..P / A..;!";
            return true;
        }

        if (vk is VK_OEM_3 or VK_OEM_4 or VK_OEM_6)
        {
            hint = vk == VK_OEM_3
                ? "PRACTICE: Pakai RCtrl + Tab (`) / Caps (~)!"
                : "PRACTICE: Pakai RCtrl + K / L ([ ]) atau . / / ({ })!";
            return true;
        }

        hint = string.Empty;
        return false;
    }

    private static bool IsModifierKey(uint vk) => vk is
        VK_LSHIFT or VK_RSHIFT or VK_LCONTROL or VK_RCONTROL or VK_LMENU or VK_RMENU;

    private static bool IsMappedLowerKey(uint vk) =>
        vk == VK_BACK || vk == VK_SPACE || vk == VK_1 || vk == VK_2 || LowerSymbolMap.ContainsKey(vk) || LowerVirtualKeyMap.ContainsKey(vk);

    private static bool IsRepeatableMouseLayerKey(uint vk) =>
        vk is VK_H or VK_BACK or VK_OEM_MINUS or VK_OEM_PLUS;

    private static bool IsMappedMouseLayerKey(uint vk) => vk switch
    {
        VK_I or VK_J or VK_K or VK_L or
        VK_P or VK_OEM_1 or
        VK_U or VK_O or
        VK_Z or VK_X or
        VK_N or VK_M or VK_OEM_2 or VK_OEM_COMMA or VK_OEM_PERIOD or
        VK_7 or VK_8 or VK_9 or VK_0 or VK_OEM_MINUS or VK_OEM_PLUS or
        VK_D or VK_F or
        VK_Q or VK_W or VK_E or
        VK_C or VK_V or VK_SPACE or
        VK_G or VK_A or VK_T or VK_Y or VK_B or VK_OEM_5 or
        VK_TAB or VK_R or VK_1 or
        VK_H or VK_BACK => true,
        _ => false
    };

    private static bool IsMappedNavKey(uint vk) => vk switch
    {
        VK_I or VK_J or VK_K or VK_L or
        VK_U or VK_O or
        VK_Y or VK_H or
        VK_A or VK_S or VK_D or VK_F or VK_G or VK_N or
        VK_Q or VK_E or VK_W or VK_B or
        VK_C or VK_M or VK_X or
        VK_OEM_COMMA or VK_OEM_PERIOD or
        VK_TAB or
        VK_BACK => true,
        _ => NavFunctionKeyMap.ContainsKey(vk)
    };

    private void ApplyLowerKeyDown(uint vk, bool firstPress)
    {
        if (vk == VK_SPACE)
        {
            if (firstPress && !_lowerSpaceShiftHeld)
            {
                _lowerSpaceShiftHeld = true;
                Win32Native.SendKeyDown((ushort)VK_LSHIFT);
            }
            return;
        }

        if (vk == VK_1)
        {
            if (firstPress) Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_SPACE);
            _lastWasNumber = false;
            return;
        }

        if (vk == VK_2)
        {
            if (firstPress) Win32Native.SendKeyCombo((ushort)VK_LMENU, (ushort)VK_OEM_3);
            _lastWasNumber = false;
            return;
        }

        if (vk == VK_BACK)
        {
            Win32Native.SendCtrlCombo((ushort)VK_BACK);
            _lastWasNumber = false;
            return;
        }

        // Auto-decimal ala ppy: jika habis mengetik angka lalu tekan '.' (posisi '{' di _LOWER), ketik '.'
        if (vk == VK_OEM_PERIOD && _lastWasNumber)
        {
            Win32Native.SendUnicodeTap('.');
            _lastWasNumber = true;
            return;
        }

        if (LowerSymbolMap.TryGetValue(vk, out char symbol))
        {
            Win32Native.SendUnicodeTap(symbol);
            _lastWasNumber = false;
            return;
        }

        if (LowerVirtualKeyMap.TryGetValue(vk, out ushort targetVk))
        {
            SendHeldKey(_heldLowerOutputKeys, vk, targetVk, extended: false);
            _lastWasNumber = targetVk >= VK_0 && targetVk <= VK_9;
        }
    }

    private void ApplyMouseLayerKey(uint vk, bool isDown)
    {
        if (vk == VK_H || vk == VK_BACK)
        {
            if (isDown) SendHeldKey(_heldMouseOutputKeys, vk, (ushort)VK_DELETE, extended: true);
            else ReleaseHeldKey(_heldMouseOutputKeys, vk);
            return;
        }

        switch (vk)
        {
            case VK_I: _engine.SetDirectionKey(MouseAction.MoveUp, isDown); break;
            case VK_K: _engine.SetDirectionKey(MouseAction.MoveDown, isDown); break;
            case VK_J: _engine.SetDirectionKey(MouseAction.MoveLeft, isDown); break;
            case VK_L: _engine.SetDirectionKey(MouseAction.MoveRight, isDown); break;
            case VK_P: _engine.SetDirectionKey(MouseAction.ScrollUp, isDown); break;
            case VK_OEM_1: _engine.SetDirectionKey(MouseAction.ScrollDown, isDown); break;
            case VK_U: _engine.SetDirectionKey(MouseAction.ScrollLeft, isDown); break;
            case VK_O: _engine.SetDirectionKey(MouseAction.ScrollRight, isDown); break;
            case VK_Z: _engine.SetDirectionKey(MouseAction.ZoomOut, isDown); break;
            case VK_X: _engine.SetDirectionKey(MouseAction.ZoomIn, isDown); break;
            case VK_D:
                _mouseSlowHeld = isDown;
                _engine.SetDirectionKey(MouseAction.SlowMode, isDown);
                NotifyHudMode();
                break;
            case VK_F:
                _mouseFastHeld = isDown;
                _engine.SetDirectionKey(MouseAction.FastMode, isDown);
                NotifyHudMode();
                break;
            case VK_Q:
                if (isDown) WarpCursorToAdjacentMonitor(-1);
                break;
            case VK_W:
                if (isDown) WarpCursorToScreenFraction(0.50);
                break;
            case VK_E:
                if (isDown) WarpCursorToAdjacentMonitor(1);
                break;
            case VK_C:
                if (isDown) Win32Native.MinimizeActiveWindow();
                break;
            case VK_V:
                if (isDown) Win32Native.ToggleMaximizeActiveWindow();
                break;
            case VK_SPACE:
                if (isDown) HandleCloseWindowConfirm();
                break;
            case VK_N: _engine.SetLeftButton(isDown); break;
            case VK_M: _engine.SetRightButton(isDown); break;
            case VK_OEM_2: _engine.SetMiddleButton(isDown); break;
            case VK_7:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_MEDIA_PREV_TRACK, extended: true);
                break;
            case VK_8:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_MEDIA_PLAY_PAUSE, extended: true);
                break;
            case VK_9:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_MEDIA_NEXT_TRACK, extended: true);
                break;
            case VK_0:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_VOLUME_MUTE, extended: true);
                break;
            case VK_OEM_MINUS:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_VOLUME_DOWN, extended: true);
                break;
            case VK_OEM_PLUS:
                if (isDown) Win32Native.SendKeyTap((ushort)VK_VOLUME_UP, extended: true);
                break;
            case VK_OEM_COMMA:
                if (isDown) ExecuteTouchpadTapAction(_engine.Config.ThreeFingerAction);
                break;
            case VK_OEM_PERIOD:
                if (isDown) ExecuteTouchpadTapAction(_engine.Config.FourFingerAction);
                break;
            case VK_TAB:
                if (isDown)
                {
                    bool nextOn = (Win32Native.GetKeyState((int)VK_CAPITAL) & 0x0001) == 0;
                    Win32Native.SendKeyTap((ushort)VK_CAPITAL);
                    _hud?.ShowCapsLockToast(nextOn);
                }
                break;
            case VK_R:
                if (isDown) ThreadPool.QueueUserWorkItem(_ => _onReloadRequested());
                break;
            case VK_1:
                if (isDown) _hud?.ToggleHotkeyHelp();
                break;

            // Fitur ppy tambahan di slot bebas CapsLock:
            case VK_G:
                if (isDown) SetPracticeMode(!_practiceMode);
                break;
            case VK_A:
                if (isDown) Win32Native.SendChordTap((ushort)VK_S, extended: false, (ushort)VK_LWIN, (ushort)VK_LSHIFT);
                break;
            case VK_T:
                if (isDown)
                {
                    bool rec = _macro.ToggleRecording();
                    _hud?.ShowToast(rec ? "REC MACRO..." : $"MACRO SAVED ({_macro.RecordedCount})");
                    NotifyHudMode();
                }
                break;
            case VK_Y:
                if (isDown) _macro.PlayAsync();
                break;
            case VK_B:
                if (isDown)
                {
                    Win32Native.SendCtrlCombo((ushort)VK_L);
                    Win32Native.SendCtrlCombo((ushort)VK_C);
                    Win32Native.SendKeyTap((ushort)VK_ESCAPE);
                }
                break;
            case VK_OEM_5:
                if (isDown) Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_L);
                break;
        }
    }

    private void HandleCloseWindowConfirm()
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastCloseSpaceTick != 0)
        {
            double elapsedMs = (now - _lastCloseSpaceTick) * 1000.0 / Stopwatch.Frequency;
            if (elapsedMs <= CloseConfirmWindowMs)
            {
                _lastCloseSpaceTick = 0;
                Win32Native.CloseActiveWindow();
                return;
            }
        }

        _lastCloseSpaceTick = now;
        _hud?.ShowToast("SPACE 1x LAGI UNTUK CLOSE");
    }

    private void ApplyNavKeyDown(uint vk, bool firstPress)
    {
        if (NavFunctionKeyMap.TryGetValue(vk, out ushort fKeyVk))
        {
            SendHeldKey(_heldNavOutputKeys, vk, fKeyVk, extended: false);
            return;
        }

        switch (vk)
        {
            // Arrow keys T-terbalik (I J K L)
            case VK_I: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_UP, extended: true); break;
            case VK_J: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_LEFT, extended: true); break;
            case VK_K: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_DOWN, extended: true); break;
            case VK_L: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_RIGHT, extended: true); break;

            // Autocomplete (Ctrl+Space) & Quick Fix (Ctrl+.)
            case VK_A:
                if (firstPress) Win32Native.SendCtrlCombo((ushort)VK_SPACE);
                break;
            case VK_G:
                if (firstPress) Win32Native.SendCtrlCombo((ushort)VK_OEM_PERIOD);
                break;
            case VK_S: Win32Native.SendCtrlCombo((ushort)VK_BACK); break;
            case VK_N:
            case VK_BACK: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_DELETE, extended: true); break;
            case VK_D: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_BACK, extended: false); break;
            case VK_F: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_RETURN, extended: false); break;

            // Awal/Akhir Baris & Halaman (Home / End di U/O, PgUp/PgDn di Y/H)
            case VK_U: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_HOME, extended: true); break;
            case VK_O: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_END, extended: true); break;
            case VK_Y: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_PRIOR, extended: true); break;
            case VK_H: SendHeldKey(_heldNavOutputKeys, vk, (ushort)VK_NEXT, extended: true); break;

            // Lompat Per Kata (Ctrl+Left / Ctrl+Right)
            case VK_W: Win32Native.SendCtrlCombo((ushort)VK_RIGHT, extended: true); break;
            case VK_B: Win32Native.SendCtrlCombo((ushort)VK_LEFT, extended: true); break;

            // Snap Split-Screen Kiri / Kanan (Win+Left / Win+Right)
            case VK_Q:
                if (firstPress) Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_LEFT, extended: true);
                break;
            case VK_E:
                if (firstPress) Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_RIGHT, extended: true);
                break;

            // Pindah Virtual Desktop Kiri / Kanan (Ctrl+Win+Left / Right)
            case VK_OEM_COMMA:
                if (firstPress) Win32Native.SendCtrlWinCombo((ushort)VK_LEFT, extended: true);
                break;
            case VK_OEM_PERIOD:
                if (firstPress) Win32Native.SendCtrlWinCombo((ushort)VK_RIGHT, extended: true);
                break;

            // Alt+Tab interaktif
            case VK_TAB:
                if (!_navAltTabActive)
                {
                    _navAltTabActive = true;
                    Win32Native.SendKeyDown((ushort)VK_LMENU);
                }
                Win32Native.SendKeyTap((ushort)VK_TAB);
                break;

            // Pindah & Tutup Tab
            case VK_C:
                if (firstPress) Win32Native.SendCtrlCombo((ushort)VK_TAB, withShift: true);
                break;
            case VK_M:
                if (firstPress) Win32Native.SendCtrlCombo((ushort)VK_TAB);
                break;
            case VK_X:
                if (firstPress) Win32Native.SendCtrlCombo((ushort)VK_W);
                break;
        }
    }

    private static void WarpCursorToAdjacentMonitor(int direction)
    {
        Win32Native.GetCursorPos(out var cursor);
        var screens = System.Windows.Forms.Screen.AllScreens
            .OrderBy(s => s.Bounds.Left)
            .ThenBy(s => s.Bounds.Top)
            .ToArray();

        if (screens.Length <= 1)
        {
            WarpCursorToScreenFraction(direction < 0 ? 0.25 : 0.75);
            return;
        }

        var current = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.x, cursor.y));
        int currentIndex = Array.FindIndex(screens, s =>
            s.DeviceName == current.DeviceName || s.Bounds == current.Bounds);
        if (currentIndex < 0) currentIndex = 0;

        int targetIndex = Math.Clamp(currentIndex + direction, 0, screens.Length - 1);
        var area = screens[targetIndex].WorkingArea;
        Win32Native.SetCursorPos(area.Left + area.Width / 2, area.Top + area.Height / 2);
    }

    private static void WarpCursorToScreenFraction(double horizontalFraction)
    {
        Win32Native.GetCursorPos(out var cursor);
        var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.x, cursor.y)).WorkingArea;
        int targetX = area.Left + (int)Math.Round(area.Width * horizontalFraction);
        int targetY = area.Top + area.Height / 2;
        Win32Native.SetCursorPos(targetX, targetY);
    }

    private static void SendHeldKey(
        Dictionary<uint, (ushort vk, bool extended)> tracker,
        uint sourceVk,
        ushort targetVk,
        bool extended)
    {
        tracker[sourceVk] = (targetVk, extended);
        Win32Native.SendKeyDown(targetVk, extended);
    }

    private static void ReleaseHeldKey(
        Dictionary<uint, (ushort vk, bool extended)> tracker,
        uint sourceVk)
    {
        if (tracker.Remove(sourceVk, out var target))
        {
            Win32Native.SendKeyUp(target.vk, target.extended);
        }
    }

    private static void ReleaseAllHeldKeys(Dictionary<uint, (ushort vk, bool extended)> tracker)
    {
        if (tracker.Count == 0) return;
        foreach (var target in tracker.Values)
        {
            Win32Native.SendKeyUp(target.vk, target.extended);
        }
        tracker.Clear();
    }

    private static void ExecuteTouchpadTapAction(string action)
    {
        switch (action.Trim().ToLowerInvariant())
        {
            case "notification":
                Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_N);
                break;
            case "search":
                Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_S);
                break;
            case "quicksettings":
                Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_A);
                break;
            case "taskview":
                Win32Native.SendKeyCombo((ushort)VK_LWIN, (ushort)VK_TAB);
                break;
            case "middleclick":
                Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_MIDDLEDOWN);
                Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_MIDDLEUP);
                break;
        }
    }

    private void ResetAllLayers()
    {
        _capsDown = false;
        _mouseSlowHeld = false;
        _mouseFastHeld = false;
        _engine.ReleaseAllLayerKeys();
        ReleaseAllHeldKeys(_heldMouseOutputKeys);

        _navDown = false;
        ReleaseNavAltTab();
        _navCapsCtrl.LogicalActive = false;
        _navSclnCtrl.LogicalActive = false;
        _navSpaceShift.LogicalActive = false;
        SyncNavVirtualModifiers();
        ReleaseAllHeldKeys(_heldNavOutputKeys);

        _lowerDown = false;
        ReleaseLowerSpaceShift();
        ReleaseAllHeldKeys(_heldLowerOutputKeys);

        _underscore.Reset();
        _grave.Reset();
        _hint.Cancel(silent: true);
    }

    public void Dispose()
    {
        ResetAllLayers();
        if (_hookHandle != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }
}
