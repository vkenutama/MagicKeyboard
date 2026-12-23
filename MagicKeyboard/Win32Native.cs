using System.Runtime.InteropServices;

namespace MagicKeyboard;

internal static class Win32Native
{
    public const int WH_KEYBOARD_LL = 13;

    public const int WM_KEYDOWN = 0x0100;
    public const int WM_KEYUP = 0x0101;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_SYSKEYUP = 0x0105;
    public const int WM_QUIT = 0x0012;

    public const uint LLKHF_INJECTED = 0x00000010;

    public const uint INPUT_MOUSE = 0;
    public const uint INPUT_KEYBOARD = 1;

    public const uint MOUSEEVENTF_MOVE = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    public const uint MOUSEEVENTF_WHEEL = 0x0800;
    public const uint MOUSEEVENTF_HWHEEL = 0x1000;

    public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const uint KEYEVENTF_KEYUP = 0x0002;
    public const uint KEYEVENTF_UNICODE = 0x0004;

    // Konstanta Window Management (Minimize, Maximize/Restore, Close)
    public const uint WM_CLOSE = 0x0010;
    public const uint GA_ROOT = 2;
    public const int SW_MAXIMIZE = 3;
    public const int SW_MINIMIZE = 6;
    public const int SW_RESTORE = 9;

    // Konstanta Touch Injection (Multi-touch Pinch)
    public const uint PT_TOUCH = 2;
    public const uint TOUCH_FEEDBACK_DEFAULT = 1;
    public const uint TOUCH_FEEDBACK_NONE = 3;
    public const uint TOUCH_FLAG_NONE = 0;
    public const uint TOUCH_MASK_CONTACTAREA = 0x00000001;
    public const uint TOUCH_MASK_ORIENTATION = 0x00000002;
    public const uint TOUCH_MASK_PRESSURE = 0x00000004;

    public const uint POINTER_FLAG_INRANGE = 0x00000002;
    public const uint POINTER_FLAG_INCONTACT = 0x00000004;
    public const uint POINTER_FLAG_DOWN = 0x00010000;
    public const uint POINTER_FLAG_UPDATE = 0x00020000;
    public const uint POINTER_FLAG_UP = 0x00040000;

    public const int SM_XVIRTUALSCREEN = 76;
    public const int SM_YVIRTUALSCREEN = 77;
    public const int SM_CXVIRTUALSCREEN = 78;
    public const int SM_CYVIRTUALSCREEN = 79;
    public const int SM_CMONITORS = 80;

    // Tag khusus agar hook keyboard mengabaikan event hasil SendInput program ini
    public static readonly UIntPtr MagicExtraInfo = new(0x4D474B42);

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_INFO
    {
        public uint pointerType;
        public uint pointerId;
        public uint frameId;
        public uint pointerFlags;
        public IntPtr sourceDevice;
        public IntPtr hwndTarget;
        public POINT ptPixelLocation;
        public POINT ptHimetricLocation;
        public POINT ptPixelLocationRaw;
        public POINT ptHimetricLocationRaw;
        public uint dwTime;
        public uint historyCount;
        public int InputData;
        public uint dwKeyStates;
        public ulong PerformanceCount;
        public int ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTER_TOUCH_INFO
    {
        public POINTER_INFO pointerInfo;
        public uint touchFlags;
        public uint touchMask;
        public RECT rcContact;
        public RECT rcContactRaw;
        public uint orientation;
        public uint pressure;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct POINTER_TYPE_INFO
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public POINTER_TOUCH_INFO touchInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    private const int ProcessPowerThrottling = 4;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    private const uint PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4;

    public const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
    public const uint TIMER_ALL_ACCESS = 0x001F0003;

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(
        IntPtr hProcess,
        int processInformationClass,
        ref PROCESS_POWER_THROTTLING_STATE processInformation,
        uint processInformationSize);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateWaitableTimerEx(
        IntPtr lpTimerAttributes,
        string? lpTimerName,
        uint dwFlags,
        uint dwDesiredAccess);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWaitableTimer(
        IntPtr hTimer,
        ref long pDueTime,
        int lPeriod,
        IntPtr pfnCompletionRoutine,
        IntPtr lpArgToCompletionRoutine,
        [MarshalAs(UnmanagedType.Bool)] bool fResume);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    /// <summary>
    /// Mencegah Windows 11 menurunkan timer resolution atau CPU speed saat aplikasi berada di background.
    /// </summary>
    public static bool DisableBackgroundTimerThrottling()
    {
        if (Environment.OSVersion.Version.Major < 10)
            return false;

        var state = new PROCESS_POWER_THROTTLING_STATE
        {
            Version = 1,
            ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED | PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION,
            StateMask = 0
        };

        using var proc = System.Diagnostics.Process.GetCurrentProcess();
        return SetProcessInformation(
            proc.Handle,
            ProcessPowerThrottling,
            ref state,
            (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
    }

    public static void SendMouseMove(int dx, int dy)
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi = new MOUSEINPUT
        {
            dx = dx,
            dy = dy,
            dwFlags = MOUSEEVENTF_MOVE,
            dwExtraInfo = MagicExtraInfo
        };
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseWheel(int delta, bool horizontal = false)
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi = new MOUSEINPUT
        {
            mouseData = unchecked((uint)delta),
            dwFlags = horizontal ? MOUSEEVENTF_HWHEEL : MOUSEEVENTF_WHEEL,
            dwExtraInfo = MagicExtraInfo
        };
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseButton(uint flag)
    {
        var input = new INPUT[1];
        input[0].type = INPUT_MOUSE;
        input[0].U.mi = new MOUSEINPUT
        {
            dwFlags = flag,
            dwExtraInfo = MagicExtraInfo
        };
        SendInput(1, input, Marshal.SizeOf<INPUT>());
    }

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    public static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InitializeTouchInjection(uint maxCount, uint dwMode);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InjectTouchInput(uint count, [In] POINTER_TOUCH_INFO[] contacts);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr CreateSyntheticPointerDevice(uint pointerType, uint maxCount, uint mode);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InjectSyntheticPointerInput(IntPtr device, [In] POINTER_TYPE_INFO[] pointerInfo, uint count);

    [DllImport("user32.dll")]
    public static extern void DestroySyntheticPointerDevice(IntPtr device);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    public static void MinimizeActiveWindow()
    {
        IntPtr hwnd = GetActiveRootWindow();
        if (hwnd != IntPtr.Zero && !IsDesktopOrShellWindow(hwnd))
            ShowWindowAsync(hwnd, SW_MINIMIZE);
    }

    public static void ToggleMaximizeActiveWindow()
    {
        IntPtr hwnd = GetActiveRootWindow();
        if (hwnd != IntPtr.Zero && !IsDesktopOrShellWindow(hwnd))
            ShowWindowAsync(hwnd, IsZoomed(hwnd) ? SW_RESTORE : SW_MAXIMIZE);
    }

    public static void CloseActiveWindow()
    {
        IntPtr hwnd = GetActiveRootWindow();
        if (hwnd != IntPtr.Zero && !IsDesktopOrShellWindow(hwnd))
            PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    private static IntPtr GetActiveRootWindow()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return IntPtr.Zero;
        IntPtr root = GetAncestor(fg, GA_ROOT);
        return root != IntPtr.Zero ? root : fg;
    }

    private static bool IsDesktopOrShellWindow(IntPtr hwnd)
    {
        var sb = new System.Text.StringBuilder(64);
        if (GetClassName(hwnd, sb, sb.Capacity) <= 0) return false;
        string cls = sb.ToString();
        return cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    public static void EnablePerMonitorDpiAwareness()
    {
        // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (HANDLE)-4
        SetProcessDpiAwarenessContext(new IntPtr(-4));
    }

    private static INPUT CreateKeyInput(ushort vk, bool keyUp, bool extended)
    {
        uint flags = (keyUp ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0);
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = (ushort)MapVirtualKey(vk, 0),
                    dwFlags = flags,
                    dwExtraInfo = MagicExtraInfo
                }
            }
        };
    }

    public static void SendKeyDown(ushort vk, bool extended = false)
    {
        INPUT[] inputs = [CreateKeyInput(vk, keyUp: false, extended)];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendKeyUp(ushort vk, bool extended = false)
    {
        INPUT[] inputs = [CreateKeyInput(vk, keyUp: true, extended)];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendKeyTap(ushort vk, bool extended = false)
    {
        INPUT[] inputs =
        [
            CreateKeyInput(vk, keyUp: false, extended),
            CreateKeyInput(vk, keyUp: true, extended)
        ];
        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendKeyCombo(ushort modifierVk, ushort keyVk, bool extended = false)
    {
        INPUT[] inputs =
        [
            CreateKeyInput(modifierVk, keyUp: false, extended: false),
            CreateKeyInput(keyVk, keyUp: false, extended),
            CreateKeyInput(keyVk, keyUp: true, extended),
            CreateKeyInput(modifierVk, keyUp: true, extended: false)
        ];
        SendInput(4, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendCtrlCombo(ushort keyVk, bool withShift = false, bool extended = false)
    {
        const ushort VK_LSHIFT = 0xA0;
        const ushort VK_RSHIFT = 0xA1;
        const ushort VK_LCONTROL = 0xA2;
        const ushort VK_RCONTROL = 0xA3;

        bool ctrlDown = (GetAsyncKeyState(VK_LCONTROL) & 0x8000) != 0 || (GetAsyncKeyState(VK_RCONTROL) & 0x8000) != 0;
        bool shiftDown = (GetAsyncKeyState(VK_LSHIFT) & 0x8000) != 0 || (GetAsyncKeyState(VK_RSHIFT) & 0x8000) != 0;

        var list = new List<INPUT>(6);
        if (!ctrlDown) list.Add(CreateKeyInput(VK_LCONTROL, keyUp: false, extended: false));
        if (withShift && !shiftDown) list.Add(CreateKeyInput(VK_LSHIFT, keyUp: false, extended: false));

        list.Add(CreateKeyInput(keyVk, keyUp: false, extended));
        list.Add(CreateKeyInput(keyVk, keyUp: true, extended));

        if (withShift && !shiftDown) list.Add(CreateKeyInput(VK_LSHIFT, keyUp: true, extended: false));
        if (!ctrlDown) list.Add(CreateKeyInput(VK_LCONTROL, keyUp: true, extended: false));

        INPUT[] inputs = list.ToArray();
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendCtrlWinCombo(ushort keyVk, bool extended = false)
    {
        const ushort VK_LCONTROL = 0xA2;
        const ushort VK_LWIN = 0x5B;

        INPUT[] inputs =
        [
            CreateKeyInput(VK_LCONTROL, keyUp: false, extended: false),
            CreateKeyInput(VK_LWIN, keyUp: false, extended: false),
            CreateKeyInput(keyVk, keyUp: false, extended),
            CreateKeyInput(keyVk, keyUp: true, extended),
            CreateKeyInput(VK_LWIN, keyUp: true, extended: false),
            CreateKeyInput(VK_LCONTROL, keyUp: true, extended: false)
        ];
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendChordTap(ushort keyVk, bool extended, params ushort[] modifiers)
    {
        var list = new List<INPUT>(modifiers.Length * 2 + 2);
        foreach (ushort mod in modifiers)
            list.Add(CreateKeyInput(mod, keyUp: false, extended: false));

        list.Add(CreateKeyInput(keyVk, keyUp: false, extended));
        list.Add(CreateKeyInput(keyVk, keyUp: true, extended));

        for (int i = modifiers.Length - 1; i >= 0; i--)
            list.Add(CreateKeyInput(modifiers[i], keyUp: true, extended: false));

        INPUT[] inputs = list.ToArray();
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendUnicodeTap(char ch)
    {
        INPUT[] inputs =
        [
            CreateUnicodeInput(ch, keyUp: false),
            CreateUnicodeInput(ch, keyUp: true)
        ];
        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendUnicodeString(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var inputs = new INPUT[text.Length * 2];
        for (int i = 0; i < text.Length; i++)
        {
            inputs[i * 2] = CreateUnicodeInput(text[i], keyUp: false);
            inputs[i * 2 + 1] = CreateUnicodeInput(text[i], keyUp: true);
        }
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT CreateUnicodeInput(char ch, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = 0,
                wScan = ch,
                dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0),
                dwExtraInfo = MagicExtraInfo
            }
        }
    };

    public static void SendRawKeyboardEvent(ushort vk, ushort scan, bool keyUp, bool extended)
    {
        uint flags = (keyUp ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0);
        INPUT[] inputs =
        [
            new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = scan,
                        dwFlags = flags,
                        dwExtraInfo = MagicExtraInfo
                    }
                }
            }
        ];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }
}
