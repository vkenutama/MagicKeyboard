using System.Runtime.InteropServices;

namespace MagicKeyboard;

/// <summary>
/// Mensimulasikan gesture pinch 2 jari (multi-touch asli) di sekitar posisi kursor mouse
/// menggunakan Windows Touch Injection API.
/// Membutuhkan manifest uiAccess="true" + signed exe di C:\Program Files agar diizinkan OS.
/// </summary>
internal sealed class TouchPinchController : IDisposable
{
    private const int MaxContacts = 2;

    private readonly Win32Native.POINTER_TOUCH_INFO[] _legacyContacts = new Win32Native.POINTER_TOUCH_INFO[MaxContacts];
    private readonly Win32Native.POINTER_TYPE_INFO[] _synthContacts = new Win32Native.POINTER_TYPE_INFO[MaxContacts];

    private IntPtr _synthDevice;
    private bool _legacyInitialized;
    private bool _legacySupported;
    private bool _initialized;

    private bool _pinchActive;
    private int _pinchCenterX;
    private int _pinchCenterY;
    private double _pinchRadius;
    private double _pinchFrameTimer;
    private uint _frameId;

    public bool IsSupported { get; private set; }
    public int LastWin32Error { get; private set; }

    public bool EnsureInitialized()
    {
        if (_initialized) return IsSupported;
        _initialized = true;

        _synthDevice = Win32Native.CreateSyntheticPointerDevice(
            Win32Native.PT_TOUCH,
            MaxContacts,
            Win32Native.TOUCH_FEEDBACK_NONE);

        if (_synthDevice != IntPtr.Zero)
        {
            IsSupported = true;
            return true;
        }

        _legacyInitialized = true;
        _legacySupported = Win32Native.InitializeTouchInjection(MaxContacts, Win32Native.TOUCH_FEEDBACK_NONE);
        IsSupported = _legacySupported;
        return IsSupported;
    }

    public bool UpdatePinch(MouseConfig cfg, double dt, double speedMult, int zoomDir)
    {
        if (zoomDir == 0)
        {
            EndPinch();
            return true;
        }

        if (!EnsureInitialized())
            return false;

        double minR = Math.Max(10, cfg.PinchMinRadiusPx);
        double maxR = Math.Max(minR + 20, cfg.PinchMaxRadiusPx);

        if (!_pinchActive)
        {
            Win32Native.GetCursorPos(out var cursor);
            _pinchCenterX = cursor.x;
            _pinchCenterY = cursor.y;
            _pinchRadius = zoomDir > 0 ? minR : maxR;
            _pinchFrameTimer = 0.0;

            if (!SendPinchFrame(Win32Native.POINTER_FLAG_DOWN | Win32Native.POINTER_FLAG_INRANGE | Win32Native.POINTER_FLAG_INCONTACT))
                return false;

            _pinchActive = true;
            return true;
        }

        _pinchRadius += zoomDir * cfg.PinchSpeedPxPerSec * speedMult * dt;
        _pinchFrameTimer += dt;

        double frameInterval = Math.Max(0.004, cfg.PinchFrameIntervalMs / 1000.0);
        if (_pinchFrameTimer < frameInterval)
            return true;

        _pinchFrameTimer = 0.0;

        if ((zoomDir > 0 && _pinchRadius >= maxR) || (zoomDir < 0 && _pinchRadius <= minR))
        {
            SendPinchFrame(Win32Native.POINTER_FLAG_UP);
            _pinchRadius = zoomDir > 0 ? minR : maxR;
            if (!SendPinchFrame(Win32Native.POINTER_FLAG_DOWN | Win32Native.POINTER_FLAG_INRANGE | Win32Native.POINTER_FLAG_INCONTACT))
            {
                _pinchActive = false;
                return false;
            }
            return true;
        }

        if (!SendPinchFrame(Win32Native.POINTER_FLAG_UPDATE | Win32Native.POINTER_FLAG_INRANGE | Win32Native.POINTER_FLAG_INCONTACT))
        {
            _pinchActive = false;
            return false;
        }
        return true;
    }

    public void EndPinch()
    {
        if (!_pinchActive) return;
        SendPinchFrame(Win32Native.POINTER_FLAG_UP);
        _pinchActive = false;
    }

    private bool SendPinchFrame(uint pointerFlags)
    {
        int vx = Win32Native.GetSystemMetrics(Win32Native.SM_XVIRTUALSCREEN);
        int vy = Win32Native.GetSystemMetrics(Win32Native.SM_YVIRTUALSCREEN);
        int vw = Math.Max(1, Win32Native.GetSystemMetrics(Win32Native.SM_CXVIRTUALSCREEN));
        int vh = Math.Max(1, Win32Native.GetSystemMetrics(Win32Native.SM_CYVIRTUALSCREEN));

        int r = (int)Math.Round(_pinchRadius);
        int y = Math.Clamp(_pinchCenterY, vy + 2, vy + vh - 3);
        int x1 = Math.Clamp(_pinchCenterX - r, vx + 2, vx + vw - 3);
        int x2 = Math.Clamp(_pinchCenterX + r, vx + 2, vx + vw - 3);

        uint frame = ++_frameId;
        SetContact(0, x1, y, frame, pointerFlags);
        SetContact(1, x2, y, frame, pointerFlags);

        if (_synthDevice != IntPtr.Zero)
        {
            if (Win32Native.InjectSyntheticPointerInput(_synthDevice, _synthContacts, 2))
                return true;

            LastWin32Error = Marshal.GetLastWin32Error();
            return false;
        }

        if (_legacyInitialized && _legacySupported)
        {
            if (Win32Native.InjectTouchInput(2, _legacyContacts))
                return true;

            LastWin32Error = Marshal.GetLastWin32Error();
        }

        return false;
    }

    private void SetContact(uint id, int x, int y, uint frameId, uint pointerFlags)
    {
        var rect = new Win32Native.RECT
        {
            left = x - 2,
            top = y - 2,
            right = x + 2,
            bottom = y + 2
        };

        var touchInfo = new Win32Native.POINTER_TOUCH_INFO
        {
            pointerInfo = new Win32Native.POINTER_INFO
            {
                pointerType = Win32Native.PT_TOUCH,
                pointerId = id,
                frameId = frameId,
                pointerFlags = pointerFlags,
                ptPixelLocation = new Win32Native.POINT { x = x, y = y },
                ptPixelLocationRaw = new Win32Native.POINT { x = x, y = y }
            },
            touchFlags = Win32Native.TOUCH_FLAG_NONE,
            touchMask = Win32Native.TOUCH_MASK_CONTACTAREA | Win32Native.TOUCH_MASK_ORIENTATION | Win32Native.TOUCH_MASK_PRESSURE,
            rcContact = rect,
            rcContactRaw = rect,
            orientation = 90,
            pressure = 512
        };

        _legacyContacts[id] = touchInfo;
        _synthContacts[id] = new Win32Native.POINTER_TYPE_INFO
        {
            type = Win32Native.PT_TOUCH,
            touchInfo = touchInfo
        };
    }

    public void Dispose()
    {
        EndPinch();
        if (_synthDevice != IntPtr.Zero)
        {
            Win32Native.DestroySyntheticPointerDevice(_synthDevice);
            _synthDevice = IntPtr.Zero;
        }
    }
}
