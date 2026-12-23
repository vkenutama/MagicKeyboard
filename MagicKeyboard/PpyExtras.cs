using System.Diagnostics;

namespace MagicKeyboard;

internal readonly record struct MacroEvent(ushort Vk, ushort Scan, bool IsUp, bool Extended);

/// <summary>
/// Merekam dan memutar ulang urutan tombol secara on-the-fly (ala QMK Dynamic Macro).
/// </summary>
internal sealed class DynamicMacroRecorder
{
    private const int MaxEvents = 256;
    private readonly List<MacroEvent> _buffer = new();

    public bool IsRecording { get; private set; }
    public int RecordedCount => _buffer.Count;

    public bool ToggleRecording()
    {
        if (IsRecording)
        {
            IsRecording = false;
            return false;
        }

        _buffer.Clear();
        IsRecording = true;
        return true;
    }

    public void Record(uint vk, uint scan, bool isUp, bool extended)
    {
        if (!IsRecording || _buffer.Count >= MaxEvents) return;
        _buffer.Add(new MacroEvent((ushort)vk, (ushort)scan, isUp, extended));
    }

    public void PlayAsync()
    {
        if (IsRecording || _buffer.Count == 0) return;
        MacroEvent[] snapshot = _buffer.ToArray();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            foreach (MacroEvent ev in snapshot)
            {
                Win32Native.SendRawKeyboardEvent(ev.Vk, ev.Scan, ev.IsUp, ev.Extended);
                Thread.Sleep(4);
            }
        });
    }
}

/// <summary>
/// Shifted Underscoring ala ppy:
/// - Tap Left Shift 1x -> Space jadi '_' (snake_case)
/// - Tap Left Shift 2x -> Space jadi '-' (kebab-case)
/// - Tap Left Shift 3x -> ketik blok kode ```csharp ... ```
/// </summary>
internal sealed class ShiftedUnderscoringTracker
{
    private const uint VK_SPACE = 0x20;
    private const uint VK_BACK = 0x08;
    private const uint VK_LEFT = 0x25;
    private const uint VK_RETURN = 0x0D;
    private const uint VK_0 = 0x30;
    private const uint VK_9 = 0x39;
    private const uint VK_A = 0x41;
    private const uint VK_Z = 0x5A;

    private long _lastTapTick;
    private bool _lshiftDown;
    private bool _lshiftUsedWithKey;
    private long _lshiftDownTick;

    public int State { get; private set; } // 0 = off, 1 = '_', 2 = '-'

    public void MarkOtherKeyUsed()
    {
        if (_lshiftDown) _lshiftUsedWithKey = true;
    }

    public void Reset()
    {
        State = 0;
    }

    public bool OnLeftShiftKey(bool isDown, int tapTimeoutMs, int chainTimeoutMs)
    {
        if (isDown)
        {
            if (!_lshiftDown)
            {
                _lshiftDown = true;
                _lshiftUsedWithKey = false;
                _lshiftDownTick = Stopwatch.GetTimestamp();
            }
            return false;
        }

        if (!_lshiftDown) return false;
        _lshiftDown = false;

        double heldMs = ElapsedMs(_lshiftDownTick);
        if (_lshiftUsedWithKey || heldMs > tapTimeoutMs)
        {
            State = 0;
            return false;
        }

        double sincePrevTapMs = _lastTapTick == 0 ? double.MaxValue : ElapsedMs(_lastTapTick);
        _lastTapTick = Stopwatch.GetTimestamp();

        if (State == 0 || sincePrevTapMs > chainTimeoutMs)
        {
            State = 1;
            return false;
        }

        State++;
        if (State >= 3)
        {
            State = 0;
            Win32Native.SendUnicodeString("```csharp");
            Win32Native.SendKeyTap((ushort)VK_RETURN);
            Win32Native.SendKeyTap((ushort)VK_RETURN);
            Win32Native.SendUnicodeString("```");
            for (int i = 0; i < 4; i++)
            {
                Win32Native.SendKeyTap((ushort)VK_LEFT, extended: true);
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// Mengembalikan true jika tombol Space ditelan dan diganti dengan '_' atau '-'.
    /// </summary>
    public bool HandleKeyDown(uint vk)
    {
        if (State == 0) return false;

        if (vk == VK_SPACE)
        {
            Win32Native.SendUnicodeTap(State == 1 ? '_' : '-');
            return true;
        }

        if (vk == VK_BACK || (vk >= VK_A && vk <= VK_Z) || (vk >= VK_0 && vk <= VK_9))
            return false;

        State = 0;
        return false;
    }

    private static double ElapsedMs(long startTick) =>
        (Stopwatch.GetTimestamp() - startTick) * 1000.0 / Stopwatch.Frequency;
}

/// <summary>
/// Grave Surround ala ppy: tekan Left Shift + Right Shift bersamaan untuk mengetik ``
/// dan menempatkan kursor di tengah; Space/Esc melompat keluar.
/// </summary>
internal sealed class GraveSurroundTracker
{
    private const uint VK_BACK = 0x08;
    private const uint VK_ESCAPE = 0x1B;
    private const uint VK_SPACE = 0x20;
    private const uint VK_LEFT = 0x25;
    private const uint VK_RIGHT = 0x27;
    private const uint VK_LSHIFT = 0xA0;
    private const uint VK_RSHIFT = 0xA1;
    private const uint VK_LCONTROL = 0xA2;

    private int _state; // 0 = off, 1 = baru dibuka ``, 2 = sudah mengetik isi

    public void Reset() => _state = 0;

    public bool TryTriggerOnShift(uint vk, bool isDown)
    {
        if (!isDown || _state != 0) return false;

        bool lDown = (Win32Native.GetAsyncKeyState((int)VK_LSHIFT) & 0x8000) != 0;
        bool rDown = (Win32Native.GetAsyncKeyState((int)VK_RSHIFT) & 0x8000) != 0;

        bool triggered = (vk == VK_LSHIFT && rDown) || (vk == VK_RSHIFT && lDown);
        if (!triggered) return false;

        if (lDown) Win32Native.SendKeyUp((ushort)VK_LSHIFT);
        if (rDown) Win32Native.SendKeyUp((ushort)VK_RSHIFT);

        Win32Native.SendUnicodeString("``");
        Win32Native.SendKeyTap((ushort)VK_LEFT, extended: true);
        _state = 1;

        if (lDown) Win32Native.SendKeyDown((ushort)VK_LSHIFT);
        if (rDown) Win32Native.SendKeyDown((ushort)VK_RSHIFT);
        return true;
    }

    /// <summary>
    /// Mengembalikan true jika event ditelan oleh Grave Surround.
    /// </summary>
    public bool HandleKeyDown(uint vk)
    {
        if (_state == 0) return false;

        if (vk is VK_LSHIFT or VK_RSHIFT or VK_LCONTROL)
            return false;

        if (vk is VK_SPACE or VK_ESCAPE)
        {
            Commit();
            return false;
        }

        if (vk == VK_BACK && _state == 1)
        {
            Commit();
            return true;
        }

        _state = 2;
        return false;
    }

    private void Commit()
    {
        if (_state == 1)
        {
            Win32Native.SendKeyTap((ushort)VK_RIGHT, extended: true);
            Win32Native.SendKeyTap((ushort)VK_BACK);
            Win32Native.SendKeyTap((ushort)VK_BACK);
        }
        else if (_state == 2)
        {
            Win32Native.SendKeyTap((ushort)VK_RIGHT, extended: true);
        }
        _state = 0;
    }
}
