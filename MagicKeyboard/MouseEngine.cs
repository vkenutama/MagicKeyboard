using System.Diagnostics;

namespace MagicKeyboard;

/// <summary>
/// Loop fisika mouse & scroll 1000Hz dengan sub-pixel accumulator dan vector steering halus.
/// </summary>
internal sealed class MouseEngine : IDisposable
{
    private readonly TouchPinchController _touchPinch = new();
    private volatile MouseConfig _config;
    private volatile bool _running;
    private Thread? _thread;

    // State tombol arah & modifier (dibaca/tulis via Volatile agar lock-free di hot path)
    private int _up;
    private int _down;
    private int _left;
    private int _right;
    private int _scrollUp;
    private int _scrollDown;
    private int _scrollLeft;
    private int _scrollRight;
    private int _zoomIn;
    private int _zoomOut;
    private int _slow;
    private int _fast;

    // State tombol klik mouse fisik yang sedang ditahan
    private int _leftBtnDown;
    private int _rightBtnDown;
    private int _middleBtnDown;
    private int _cancelScroll;

    private bool _touchFallbackLogged;

    public MouseEngine(MouseConfig config)
    {
        _config = config;
    }

    public MouseConfig Config => _config;

    public void UpdateConfig(MouseConfig newConfig)
    {
        _config = newConfig;
    }

    public void SetDirectionKey(MouseAction action, bool isDown)
    {
        int val = isDown ? 1 : 0;
        switch (action)
        {
            case MouseAction.MoveUp: Volatile.Write(ref _up, val); break;
            case MouseAction.MoveDown: Volatile.Write(ref _down, val); break;
            case MouseAction.MoveLeft: Volatile.Write(ref _left, val); break;
            case MouseAction.MoveRight: Volatile.Write(ref _right, val); break;
            case MouseAction.ScrollUp: Volatile.Write(ref _scrollUp, val); break;
            case MouseAction.ScrollDown: Volatile.Write(ref _scrollDown, val); break;
            case MouseAction.ScrollLeft: Volatile.Write(ref _scrollLeft, val); break;
            case MouseAction.ScrollRight: Volatile.Write(ref _scrollRight, val); break;
            case MouseAction.ZoomIn: Volatile.Write(ref _zoomIn, val); break;
            case MouseAction.ZoomOut: Volatile.Write(ref _zoomOut, val); break;
            case MouseAction.SlowMode: Volatile.Write(ref _slow, val); break;
            case MouseAction.FastMode: Volatile.Write(ref _fast, val); break;
        }
    }

    public void SetLeftButton(bool isDown)
    {
        int prev = Interlocked.Exchange(ref _leftBtnDown, isDown ? 1 : 0);
        if (prev == 0 && isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_LEFTDOWN);
        else if (prev == 1 && !isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_LEFTUP);
    }

    public void SetRightButton(bool isDown)
    {
        int prev = Interlocked.Exchange(ref _rightBtnDown, isDown ? 1 : 0);
        if (prev == 0 && isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_RIGHTDOWN);
        else if (prev == 1 && !isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_RIGHTUP);
    }

    public void SetMiddleButton(bool isDown)
    {
        int prev = Interlocked.Exchange(ref _middleBtnDown, isDown ? 1 : 0);
        if (prev == 0 && isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_MIDDLEDOWN);
        else if (prev == 1 && !isDown)
            Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_MIDDLEUP);
    }

    public void ReleaseAllLayerKeys()
    {
        Volatile.Write(ref _up, 0);
        Volatile.Write(ref _down, 0);
        Volatile.Write(ref _left, 0);
        Volatile.Write(ref _right, 0);
        Volatile.Write(ref _scrollUp, 0);
        Volatile.Write(ref _scrollDown, 0);
        Volatile.Write(ref _scrollLeft, 0);
        Volatile.Write(ref _scrollRight, 0);
        Volatile.Write(ref _zoomIn, 0);
        Volatile.Write(ref _zoomOut, 0);
        Volatile.Write(ref _slow, 0);
        Volatile.Write(ref _fast, 0);
        // Hentikan inersia scroll seketika saat keluar layer agar tidak bertabrakan dengan Ctrl+Wheel (zoom)
        Volatile.Write(ref _cancelScroll, 1);

        SetLeftButton(false);
        SetRightButton(false);
        SetMiddleButton(false);
    }

    public bool HighResTimerActive { get; private set; }
    public bool BackgroundThrottlingDisabled { get; private set; }
    public bool TouchPinchReady { get; private set; }

    public void Start()
    {
        if (_running) return;
        BackgroundThrottlingDisabled = Win32Native.DisableBackgroundTimerThrottling();
        _running = true;
        _thread = new Thread(RunLoop)
        {
            Name = "MagicKeyboard-1000Hz",
            IsBackground = true,
            Priority = ThreadPriority.Highest
        };
        _thread.Start();
    }

    private void RunLoop()
    {
        // Naikkan resolusi timer OS Windows ke 1ms dan gunakan High-Resolution WaitableTimer
        Win32Native.timeBeginPeriod(1);
        IntPtr hTimer = Win32Native.CreateWaitableTimerEx(
            IntPtr.Zero,
            null,
            Win32Native.CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
            Win32Native.TIMER_ALL_ACCESS);

        HighResTimerActive = hTimer != IntPtr.Zero;
        TouchPinchReady = _touchPinch.EnsureInitialized();
        bool wePressedCtrl = false;

        try
        {
            double vx = 0.0;
            double vy = 0.0;
            double accumX = 0.0;
            double accumY = 0.0;
            double holdTime = 0.0;

            var vScroll = new ScrollAxis();
            var hScroll = new ScrollAxis();

            double zoomHoldTime = 0.0;
            double zoomAccum = 0.0;

            long prevTimestamp = Stopwatch.GetTimestamp();
            double freq = Stopwatch.Frequency;
            long oneMsTicks = -10_000; // -1 ms dalam satuan 100 nanodetik (waktu relatif)

            while (_running)
            {
                if (hTimer != IntPtr.Zero)
                {
                    Win32Native.SetWaitableTimer(hTimer, ref oneMsTicks, 0, IntPtr.Zero, IntPtr.Zero, false);
                    Win32Native.WaitForSingleObject(hTimer, 100);
                }
                else
                {
                    Thread.Sleep(1);
                }

                long now = Stopwatch.GetTimestamp();
                double dt = (now - prevTimestamp) / freq;
                prevTimestamp = now;

                // Cegah lonjakan besar jika OS sempat sleep/freeze
                if (dt <= 0.0) continue;
                if (dt > 0.05) dt = 0.05;

                MouseConfig cfg = _config;

                double speedMult = 1.0;
                if (Volatile.Read(ref _slow) == 1) speedMult *= cfg.SlowMultiplier;
                if (Volatile.Read(ref _fast) == 1) speedMult *= cfg.FastMultiplier;

                UpdateCursor(cfg, dt, speedMult, ref vx, ref vy, ref accumX, ref accumY, ref holdTime);
                UpdateZoomAndScroll(
                    cfg, dt, speedMult,
                    ref vScroll, ref hScroll,
                    ref zoomHoldTime, ref zoomAccum, ref wePressedCtrl);
            }
        }
        finally
        {
            _touchPinch.EndPinch();
            if (wePressedCtrl)
                Win32Native.SendKeyUp(0xA2);
            if (hTimer != IntPtr.Zero)
                Win32Native.CloseHandle(hTimer);
            Win32Native.timeEndPeriod(1);
        }
    }

    private void UpdateCursor(
        MouseConfig cfg,
        double dt,
        double speedMult,
        ref double vx,
        ref double vy,
        ref double accumX,
        ref double accumY,
        ref double holdTime)
    {
        int dirX = Volatile.Read(ref _right) - Volatile.Read(ref _left);
        int dirY = Volatile.Read(ref _down) - Volatile.Read(ref _up);

        double tx = dirX;
        double ty = dirY;

        if (tx != 0.0 || ty != 0.0)
        {
            // Normalisasi vektor diagonal 1/sqrt(2) agar diagonal tidak lebih cepat 1.41x
            if (tx != 0.0 && ty != 0.0)
            {
                const double invSqrt2 = 0.7071067811865475;
                tx *= invSqrt2;
                ty *= invSqrt2;
            }

            bool wasStopped = vx == 0.0 && vy == 0.0;
            double targetSpeed = ComputeSmoothstepSpeed(
                ref holdTime, dt, cfg.InitialSpeed, cfg.MaxSpeed, cfg.RampTimeSeconds, speedMult);

            double targetVx = tx * targetSpeed;
            double targetVy = ty * targetSpeed;

            if (wasStopped)
            {
                // Takeoff instan saat baru mulai menekan arah agar respons 0ms
                vx = targetVx;
                vy = targetVy;
                accumX += tx * 0.6;
                accumY += ty * 0.6;
            }
            else
            {
                // Exponential vector steering: belok melengkung alami saat sudah bergerak
                double alpha = 1.0 - Math.Exp(-cfg.SteeringResponsiveness * dt);
                vx += (targetVx - vx) * alpha;
                vy += (targetVy - vy) * alpha;
            }
        }
        else
        {
            holdTime = 0.0;
            if (cfg.ReleaseDamping <= 0.0)
            {
                vx = 0.0;
                vy = 0.0;
                accumX = 0.0;
                accumY = 0.0;
            }
            else
            {
                double decay = Math.Exp(-cfg.ReleaseDamping * dt);
                vx *= decay;
                vy *= decay;
                if (Math.Abs(vx) < 5.0 && Math.Abs(vy) < 5.0)
                {
                    vx = 0.0;
                    vy = 0.0;
                    accumX = 0.0;
                    accumY = 0.0;
                }
            }
        }

        if (vx != 0.0 || vy != 0.0)
        {
            accumX += vx * dt;
            accumY += vy * dt;

            int moveX = (int)Math.Truncate(accumX);
            int moveY = (int)Math.Truncate(accumY);

            if (moveX != 0 || moveY != 0)
            {
                accumX -= moveX;
                accumY -= moveY;
                Win32Native.SendMouseMove(moveX, moveY);
            }
        }
    }

    private static double ComputeSmoothstepSpeed(
        ref double holdTime,
        double dt,
        double initialSpeed,
        double maxSpeed,
        double rampTimeSeconds,
        double speedMult)
    {
        double ramp = Math.Max(0.01, rampTimeSeconds);
        holdTime = Math.Min(holdTime + dt, ramp);
        double u = holdTime / ramp;
        double eased = u * u * (3.0 - 2.0 * u);
        return (initialSpeed + (maxSpeed - initialSpeed) * eased) * speedMult;
    }

    private struct ScrollAxis
    {
        public double HoldTime;
        public double Speed;
        public double Accum;

        public void Reset()
        {
            HoldTime = 0.0;
            Speed = 0.0;
            Accum = 0.0;
        }

        public void Update(MouseConfig cfg, double dt, double speedMult, int dir, bool horizontal)
        {
            if (dir != 0)
            {
                if (Speed != 0.0 && Math.Sign(Speed) != dir)
                {
                    Reset();
                }

                double target = dir * ComputeSmoothstepSpeed(
                    ref HoldTime, dt, cfg.ScrollInitialSpeed, cfg.ScrollMaxSpeed, cfg.ScrollRampTimeSeconds, speedMult);

                if (Speed == 0.0)
                {
                    Speed = target;
                }
                else
                {
                    double alpha = 1.0 - Math.Exp(-20.0 * dt);
                    Speed += (target - Speed) * alpha;
                }
            }
            else
            {
                HoldTime = 0.0;
                if (cfg.ScrollReleaseDamping <= 0.0)
                {
                    Speed = 0.0;
                    Accum = 0.0;
                }
                else if (Speed != 0.0)
                {
                    Speed *= Math.Exp(-cfg.ScrollReleaseDamping * dt);
                    if (Math.Abs(Speed) < 25.0)
                    {
                        Speed = 0.0;
                        Accum = 0.0;
                    }
                }
            }

            if (Speed != 0.0)
            {
                EmitWheelFromAccumulator(ref Accum, Speed, dt, cfg.ScrollQuantum, horizontal);
            }
        }
    }

    private static void EmitWheelFromAccumulator(ref double accum, double speed, double dt, int quantum, bool horizontal = false)
    {
        accum += speed * dt;
        int minStep = Math.Max(1, quantum);
        if (Math.Abs(accum) >= minStep)
        {
            int delta = (int)Math.Truncate(accum);
            accum -= delta;
            Win32Native.SendMouseWheel(delta, horizontal);
        }
    }

    private void UpdateZoomAndScroll(
        MouseConfig cfg,
        double dt,
        double speedMult,
        ref ScrollAxis vScroll,
        ref ScrollAxis hScroll,
        ref double zoomHoldTime,
        ref double zoomAccum,
        ref bool wePressedCtrl)
    {
        const ushort VK_LCONTROL = 0xA2;

        if (Interlocked.Exchange(ref _cancelScroll, 0) == 1)
        {
            vScroll.Reset();
            hScroll.Reset();
            _touchPinch.EndPinch();
        }

        int zoomDir = Volatile.Read(ref _zoomIn) - Volatile.Read(ref _zoomOut);
        // Pada multi-monitor, touch injection di Windows sering memetakan koordinat ke monitor lain / primary saja,
        // sehingga otomatis gunakan Ctrl + Smooth Wheel agar zoom tetap akurat di posisi kursor.
        bool isMultiMonitor = Win32Native.GetSystemMetrics(Win32Native.SM_CMONITORS) > 1;
        bool useTouchPinch = !isMultiMonitor
                             && !string.Equals(cfg.PinchMode, "CtrlWheel", StringComparison.OrdinalIgnoreCase)
                             && TouchPinchReady
                             && !_touchFallbackLogged;

        if (useTouchPinch && zoomDir != 0)
        {
            vScroll.Reset();
            hScroll.Reset();

            if (_touchPinch.UpdatePinch(cfg, dt, speedMult, zoomDir))
                return;

            // Jika Windows memblokir Touch Injection (butuh UIAccess/Program Files), otomatis fallback ke Ctrl+Wheel
            _touchFallbackLogged = true;
            Console.WriteLine($"[INFO] Touch injection ditolak OS (err={_touchPinch.LastWin32Error}; butuh UIAccess + signed exe di Program Files); " +
                              "otomatis fallback ke Ctrl + Smooth Wheel.");
        }
        else if (useTouchPinch)
        {
            _touchPinch.EndPinch();
        }

        if (zoomDir != 0)
        {
            // Mode fallback Ctrl + Smooth Wheel
            vScroll.Reset();
            hScroll.Reset();

            if (!wePressedCtrl)
            {
                bool physicalCtrlDown = (Win32Native.GetAsyncKeyState(VK_LCONTROL) & 0x8000) != 0;
                if (!physicalCtrlDown)
                {
                    Win32Native.SendKeyDown(VK_LCONTROL);
                    wePressedCtrl = true;
                }
            }

            double speed = zoomDir * ComputeSmoothstepSpeed(
                ref zoomHoldTime, dt, cfg.ZoomInitialSpeed, cfg.ZoomMaxSpeed, cfg.ZoomRampTimeSeconds, speedMult);
            EmitWheelFromAccumulator(ref zoomAccum, speed, dt, cfg.ZoomQuantum);
            return;
        }
        else
        {
            _touchPinch.EndPinch();
            zoomHoldTime = 0.0;
            zoomAccum = 0.0;
            if (wePressedCtrl)
            {
                Win32Native.SendKeyUp(VK_LCONTROL);
                wePressedCtrl = false;
            }
        }

        int vDir = Volatile.Read(ref _scrollUp) - Volatile.Read(ref _scrollDown);
        int hDir = Volatile.Read(ref _scrollRight) - Volatile.Read(ref _scrollLeft);
        vScroll.Update(cfg, dt, speedMult, vDir, horizontal: false);
        hScroll.Update(cfg, dt, speedMult, hDir, horizontal: true);
    }

    public void Dispose()
    {
        _running = false;
        ReleaseAllLayerKeys();
        _thread?.Join(500);
        _touchPinch.Dispose();
    }
}

internal enum MouseAction
{
    MoveUp,
    MoveDown,
    MoveLeft,
    MoveRight,
    ScrollUp,
    ScrollDown,
    ScrollLeft,
    ScrollRight,
    ZoomIn,
    ZoomOut,
    SlowMode,
    FastMode
}
