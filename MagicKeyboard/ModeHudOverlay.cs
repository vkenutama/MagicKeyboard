using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MagicKeyboard;

/// <summary>
/// Menampilkan indikator mode aktif (Floating HUD Pill + Cheat-Sheet Hotkey Help pojok kiri atas + System Tray).
/// Berjalan di thread STA terpisah agar tidak memperlambat hook 1000Hz.
/// </summary>
internal sealed class ModeHudOverlay : IDisposable
{
    private readonly Action _onReloadRequested;
    private readonly Action _onTogglePracticeModeRequested;
    private readonly Action _onExitRequested;
    private readonly ManualResetEventSlim _ready = new(false);

    private volatile MouseConfig _config;
    private Thread? _uiThread;
    private HudForm? _hudForm;
    private HotkeyHelpForm? _helpForm;
    private HintOverlayForm? _hintForm;
    private NotifyIcon? _trayIcon;
    private ToolStripMenuItem? _helpMenuItem;
    private System.Windows.Forms.Timer? _toastTimer;
    private bool _hotkeyHelpEnabled;

    private ModeStatus _lastStatus = ModeStatus.Normal;
    private ModeStatus _activeLayerStatus = ModeStatus.Normal;
    private ModeKind _lastTrayKind = ModeKind.Normal;
    private ModeKind _lastHelpKind = ModeKind.Normal;
    private Icon? _currentIcon;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_HIDE = 0;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    public ModeHudOverlay(
        MouseConfig config,
        Action onReloadRequested,
        Action onTogglePracticeModeRequested,
        Action onExitRequested)
    {
        _config = config;
        _hotkeyHelpEnabled = config.ShowHotkeyHelp;
        _onReloadRequested = onReloadRequested;
        _onTogglePracticeModeRequested = onTogglePracticeModeRequested;
        _onExitRequested = onExitRequested;
    }

    public void Start()
    {
        if (_uiThread != null) return;
        _uiThread = new Thread(RunUiThread)
        {
            Name = "MagicKeyboard-HUD",
            IsBackground = true
        };
        _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.Start();
        _ready.Wait(2000);
    }

    public void UpdateConfig(MouseConfig config)
    {
        _config = config;
        if (_hudForm != null && !_hudForm.IsDisposed && _hudForm.IsHandleCreated)
        {
            _hudForm.BeginInvoke(ApplyConfigOnUiThread);
        }
    }

    public void SetLayerMode(ModeStatus status)
    {
        if (status == _lastStatus) return;
        _lastStatus = status;

        if (_hudForm == null || _hudForm.IsDisposed || !_hudForm.IsHandleCreated) return;
        _hudForm.BeginInvoke(() => ApplyLayerModeOnUiThread(status));
    }

    public void ShowCapsLockToast(bool isOn)
    {
        ShowToast(isOn ? "CAPSLOCK ON" : "CAPSLOCK OFF");
    }

    public void ShowToast(string label)
    {
        if (_hudForm == null || _hudForm.IsDisposed || !_hudForm.IsHandleCreated) return;
        var toast = new ModeStatus(ModeKind.Toast, label);
        _hudForm.BeginInvoke(() => ShowToastOnUiThread(toast));
    }

    public void ToggleHotkeyHelp()
    {
        if (_hudForm == null || _hudForm.IsDisposed || !_hudForm.IsHandleCreated) return;
        _hudForm.BeginInvoke(() =>
        {
            _hotkeyHelpEnabled = !_hotkeyHelpEnabled;
            if (_helpMenuItem != null)
                _helpMenuItem.Checked = _hotkeyHelpEnabled;

            if (!_hotkeyHelpEnabled && _helpForm != null)
            {
                _lastHelpKind = ModeKind.Normal;
                ShowWindow(_helpForm.Handle, SW_HIDE);
            }
            else
            {
                _lastHelpKind = ModeKind.Normal;
                UpdateHelpOverlay(_activeLayerStatus.Kind);
            }

            ShowToastOnUiThread(new ModeStatus(
                ModeKind.Toast,
                _hotkeyHelpEnabled ? "HOTKEY HELP ON" : "HOTKEY HELP OFF"));
        });
    }

    public void ShowHints(IReadOnlyList<HintTarget> targets, string typedPrefix, Rectangle screenBounds)
    {
        if (_hintForm == null || _hintForm.IsDisposed || !_hintForm.IsHandleCreated) return;
        _hintForm.BeginInvoke(() =>
        {
            if (_hintForm.IsDisposed) return;
            _hintForm.UpdateHints(targets, typedPrefix, screenBounds);
            ShowOverlayWindow(_hintForm);
        });
    }

    public void HideHints()
    {
        if (_hintForm == null || _hintForm.IsDisposed || !_hintForm.IsHandleCreated) return;
        _hintForm.BeginInvoke(() =>
        {
            if (_hintForm.IsDisposed) return;
            ShowWindow(_hintForm.Handle, SW_HIDE);
        });
    }

    private void RunUiThread()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();

        _hudForm = new HudForm();
        _ = _hudForm.Handle;

        _helpForm = new HotkeyHelpForm();
        _ = _helpForm.Handle;

        _hintForm = new HintOverlayForm();
        _ = _hintForm.Handle;

        _toastTimer = new System.Windows.Forms.Timer { Interval = 950 };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            RenderStatus(_activeLayerStatus);
        };

        _helpMenuItem = new ToolStripMenuItem("Tampilkan Hotkey Help (CapsLock + 1)")
        {
            Checked = _hotkeyHelpEnabled
        };
        _helpMenuItem.Click += (_, _) => ToggleHotkeyHelp();

        var menu = new ContextMenuStrip();
        menu.Items.Add(_helpMenuItem);
        menu.Items.Add("Toggle Practice Mode (CapsLock + G)", null, (_, _) => _onTogglePracticeModeRequested());
        menu.Items.Add("Reload Config (CapsLock + R)", null, (_, _) => _onReloadRequested());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Keluar", null, (_, _) => _onExitRequested());

        _currentIcon = CreateTrayIcon(ModeKind.Normal);
        _trayIcon = new NotifyIcon
        {
            Icon = _currentIcon,
            Text = "MagicKeyboard — NORMAL",
            ContextMenuStrip = menu,
            Visible = _config.ShowTrayIcon
        };

        _ready.Set();
        Application.Run();

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        DisposeCurrentIcon();
        _toastTimer.Dispose();
        _hintForm.Dispose();
        _helpForm.Dispose();
        _hudForm.Dispose();
    }

    private void ApplyConfigOnUiThread()
    {
        _hotkeyHelpEnabled = _config.ShowHotkeyHelp;
        if (_helpMenuItem != null)
            _helpMenuItem.Checked = _hotkeyHelpEnabled;

        if (_trayIcon != null)
            _trayIcon.Visible = _config.ShowTrayIcon;

        if (!_config.ShowHudOverlay && _hudForm != null)
            ShowWindow(_hudForm.Handle, SW_HIDE);

        if (!_hotkeyHelpEnabled && _helpForm != null)
        {
            _lastHelpKind = ModeKind.Normal;
            ShowWindow(_helpForm.Handle, SW_HIDE);
        }

        RenderStatus(_activeLayerStatus);
    }

    private void ApplyLayerModeOnUiThread(ModeStatus status)
    {
        _activeLayerStatus = status;
        _toastTimer?.Stop();
        RenderStatus(status);
    }

    private void ShowToastOnUiThread(ModeStatus toast)
    {
        if (_toastTimer == null) return;
        _toastTimer.Stop();
        RenderStatus(toast);
        _toastTimer.Start();
    }

    private void RenderStatus(ModeStatus status)
    {
        if (_hudForm == null || _hudForm.IsDisposed) return;

        UpdateTray(status);
        UpdateHelpOverlay(_activeLayerStatus.Kind);

        if (!_config.ShowHudOverlay || status.Kind == ModeKind.Normal)
        {
            ShowWindow(_hudForm.Handle, SW_HIDE);
            return;
        }

        _hudForm.UpdateContent(status, _config.HudPosition);
        ShowOverlayWindow(_hudForm);
    }

    private void UpdateHelpOverlay(ModeKind kind)
    {
        if (_helpForm == null || _helpForm.IsDisposed) return;

        if (!_hotkeyHelpEnabled || !HotkeyHelpData.HasHelp(kind))
        {
            if (_lastHelpKind != ModeKind.Normal)
            {
                _lastHelpKind = ModeKind.Normal;
                ShowWindow(_helpForm.Handle, SW_HIDE);
            }
            return;
        }

        if (kind == _lastHelpKind) return;
        _lastHelpKind = kind;

        _helpForm.UpdateLayer(kind);
        ShowOverlayWindow(_helpForm);
    }

    private static void ShowOverlayWindow(Form form)
    {
        ShowWindow(form.Handle, SW_SHOWNOACTIVATE);
        SetWindowPos(form.Handle, HWND_TOPMOST, form.Left, form.Top, 0, 0,
            SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private void UpdateTray(ModeStatus status)
    {
        if (_trayIcon == null) return;

        string tip = $"MagicKeyboard — {status.Label}";
        _trayIcon.Text = tip.Length > 63 ? tip[..63] : tip;

        if (status.Kind != _lastTrayKind)
        {
            _lastTrayKind = status.Kind;
            var nextIcon = CreateTrayIcon(status.Kind);
            _trayIcon.Icon = nextIcon;
            DisposeCurrentIcon();
            _currentIcon = nextIcon;
        }
    }

    private void DisposeCurrentIcon()
    {
        if (_currentIcon == null) return;
        IntPtr handle = _currentIcon.Handle;
        _currentIcon.Dispose();
        DestroyIcon(handle);
        _currentIcon = null;
    }

    internal static Color GetAccentColor(ModeKind kind, string label = "") => kind switch
    {
        ModeKind.Mouse => Color.FromArgb(56, 189, 248),
        ModeKind.Nav => Color.FromArgb(251, 191, 36),
        ModeKind.Lower => Color.FromArgb(192, 132, 252),
        ModeKind.Hint => Color.FromArgb(245, 158, 11),
        ModeKind.Practice => Color.FromArgb(251, 113, 133),
        ModeKind.SpecialTyping => Color.FromArgb(244, 114, 182),
        ModeKind.Toast => label.Contains("OFF")
            ? Color.FromArgb(148, 163, 184)
            : Color.FromArgb(52, 211, 153),
        _ => Color.FromArgb(148, 163, 184)
    };

    private static Icon CreateTrayIcon(ModeKind kind)
    {
        Color bg = GetAccentColor(kind);
        string letter = kind switch
        {
            ModeKind.Mouse => "M",
            ModeKind.Nav => "N",
            ModeKind.Lower => "L",
            ModeKind.Hint => "H",
            ModeKind.Practice => "P",
            ModeKind.SpecialTyping => "_",
            ModeKind.Toast => "T",
            _ => "K"
        };

        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var brush = new SolidBrush(bg);
            g.FillEllipse(brush, 2, 2, 28, 28);

            using var font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(letter, font, Brushes.White, new RectangleF(0, 1, 32, 32), sf);
        }

        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public void Dispose()
    {
        if (_hudForm != null && !_hudForm.IsDisposed && _hudForm.IsHandleCreated)
        {
            try
            {
                _hudForm.BeginInvoke(Application.ExitThread);
            }
            catch
            {
                // Abaikan jika thread UI sudah keluar
            }
        }
        _uiThread?.Join(500);
        _ready.Dispose();
    }

    private abstract class OverlayFormBase : Form
    {
        protected OverlayFormBase()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(20, 22, 28);
            Opacity = 0.93;
            StartPosition = FormStartPosition.Manual;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TRANSPARENT = 0x00000020;
                const int WS_EX_TOOLWINDOW = 0x00000080;
                const int WS_EX_NOACTIVATE = 0x08000000;
                const int WS_EX_TOPMOST = 0x00000008;

                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }

        protected static Region CreateRoundedRegion(int width, int height, int radius)
        {
            using var path = CreateRoundedPath(new RectangleF(0, 0, width, height), radius);
            return new Region(path);
        }

        protected static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    private sealed class HudForm : OverlayFormBase
    {
        private ModeStatus _status = ModeStatus.Normal;

        public HudForm()
        {
            Size = new Size(190, 40);
        }

        public void UpdateContent(ModeStatus status, string position)
        {
            _status = status;

            using var g = CreateGraphics();
            using var font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            SizeF textSize = g.MeasureString(status.Label, font);

            int width = Math.Max(120, (int)Math.Ceiling(textSize.Width) + 50);
            int height = 40;
            Size = new Size(width, height);
            Region = CreateRoundedRegion(width, height, 18);

            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            const int margin = 20;
            (int x, int y) = position.Trim().ToLowerInvariant() switch
            {
                "bottomright" => (area.Right - width - margin, area.Bottom - height - margin),
                "topright" => (area.Right - width - margin, area.Top + margin),
                _ => (area.Left + (area.Width - width) / 2, area.Bottom - height - margin)
            };
            Location = new Point(x, y);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color accent = GetAccentColor(_status.Kind, _status.Label);

            using var borderPen = new Pen(Color.FromArgb(85, accent), 1.5f);
            using var path = CreateRoundedPath(new RectangleF(1, 1, Width - 3, Height - 3), 18);
            g.DrawPath(borderPen, path);

            using var dotBrush = new SolidBrush(accent);
            g.FillEllipse(dotBrush, 16, (Height - 10) / 2f, 10, 10);

            using var font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            using var textRect = new StringFormat { LineAlignment = StringAlignment.Center };
            g.DrawString(_status.Label, font, Brushes.WhiteSmoke, new RectangleF(34, 0, Width - 42, Height), textRect);
        }
    }

    private sealed class HotkeyHelpForm : OverlayFormBase
    {
        private ModeKind _kind = ModeKind.Normal;
        private string _title = string.Empty;
        private (string Key, string Desc)[] _items = [];

        public HotkeyHelpForm()
        {
            Size = new Size(340, 200);
        }

        public void UpdateLayer(ModeKind kind)
        {
            _kind = kind;
            (_title, _items) = HotkeyHelpData.GetHelp(kind);

            const int headerHeight = 36;
            const int rowHeight = 22;
            const int bottomPadding = 12;
            const int width = 360;

            int height = headerHeight + (_items.Length * rowHeight) + bottomPadding;
            Size = new Size(width, height);
            Region = CreateRoundedRegion(width, height, 14);

            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + 18, area.Bottom - height - 18);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color accent = GetAccentColor(_kind);
            using var borderPen = new Pen(Color.FromArgb(95, accent), 1.5f);
            using var path = CreateRoundedPath(new RectangleF(1, 1, Width - 3, Height - 3), 14);
            g.DrawPath(borderPen, path);

            using var titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            using var keyFont = new Font("Consolas", 9.0f, FontStyle.Bold);
            using var descFont = new Font("Segoe UI", 9.0f, FontStyle.Regular);

            using var titleBrush = new SolidBrush(accent);
            g.DrawString(_title, titleFont, titleBrush, 16, 10);

            using var sepPen = new Pen(Color.FromArgb(45, 255, 255, 255), 1f);
            g.DrawLine(sepPen, 16, 32, Width - 16, 32);

            using var descBrush = new SolidBrush(Color.FromArgb(186, 196, 210));

            int y = 38;
            foreach (var (key, desc) in _items)
            {
                g.DrawString(key, keyFont, titleBrush, 16, y);
                g.DrawString(desc, descFont, descBrush, 146, y);
                y += 22;
            }
        }
    }

    private static class HotkeyHelpData
    {
        public static bool HasHelp(ModeKind kind) => kind is
            ModeKind.Mouse or ModeKind.Nav or ModeKind.Lower;

        public static (string Title, (string Key, string Desc)[] Items) GetHelp(ModeKind kind) => kind switch
        {
            ModeKind.Mouse => ("CAPSLOCK · MOUSE & WINDOW", [
                ("I / J / K / L", "Gerak kursor 1000Hz"),
                ("P / ;", "Scroll Atas / Bawah"),
                ("U / O", "Scroll Kiri / Kanan"),
                ("Z / X", "Pinch Zoom Out / In"),
                ("D / F", "Mode Presisi / Cepat"),
                ("N / M / /", "Klik Kiri / Kanan / Tengah"),
                (", / .", "Search (3j) / Notif (4j)"),
                ("7 8 9", "Prev / Play-Pause / Next"),
                ("0 / - / =", "Mute / Vol Down / Vol Up"),
                ("Q / W / E", "Monitor Kiri / Tengah / Kanan"),
                ("C / V / 2xSpc", "Minimize / Maximize / Close"),
                ("H / Bspc", "Delete"),
                ("Tab / R / 1", "CapsLock / Reload / Help"),
                ("A / B / \\", "Snip / CopyURL / Lock"),
                ("T / Y / G", "Rec / Play Macro / Practice")
            ]),
            ModeKind.Nav => ("RIGHT ALT · NAVIGASI (_NAV)", [
                ("I / J / K / L", "Arrow Atas / Kiri / Bawah / Kanan"),
                ("U / O", "Home / End"),
                ("Y / H", "Page Up / Page Down"),
                ("B / W", "Lompat Kata Kiri / Kanan"),
                ("A / G", "Suggest (Ctrl+Spc) / Fix (Ctrl+.)"),
                ("S / D / F / N", "DelKata / Bspc / Enter / Del"),
                ("Q / E", "Snap Split Kiri / Kanan"),
                (", / .", "Virtual Desktop Kiri / Kanan"),
                ("Tab", "Alt + Tab Interaktif"),
                ("C / M / X", "Tab Kiri / Kanan / Tutup Tab"),
                ("1 .. =", "F1 – F12"),
                ("CapsLock", "Ctrl (Navigasi & Kata)"),
                (";", "Ctrl RAW (Bypass Nav)"),
                ("Space", "Shift (Seleksi Teks)")
            ]),
            ModeKind.Lower => ("RIGHT CTRL · _LOWER (123 & SYM)", [
                ("Q .. P", "1 2 3 4 5 6 7 8 9 0"),
                ("A .. ;", "( ) + = < > - [ ] ;"),
                ("Z .. / RShift", "! @ # $ % ^ & * { } \\"),
                ("Tab / Caps", "` / ~"),
                ("' / -", "_  (angka lalu . = titik)"),
                ("Bspc / Space", "Hapus Kata / Shift"),
                ("1 / 2", "Bahasa (Win+Spc) / JP (Alt+`)")
            ]),
            _ => ("", [])
        };
    }

    private sealed class HintOverlayForm : Form
    {
        private static readonly Color KeyTransparent = Color.FromArgb(255, 1, 2, 3);
        private readonly Font _badgeFont = new("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        private IReadOnlyList<HintTarget> _targets = Array.Empty<HintTarget>();
        private string _prefix = string.Empty;

        public HintOverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = KeyTransparent;
            TransparencyKey = KeyTransparent;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TRANSPARENT = 0x20;
                const int WS_EX_TOOLWINDOW = 0x80;
                const int WS_EX_NOACTIVATE = 0x08000000;
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void UpdateHints(IReadOnlyList<HintTarget> targets, string typedPrefix, Rectangle screenBounds)
        {
            _targets = targets;
            _prefix = typedPrefix;
            if (Bounds != screenBounds)
            {
                Bounds = screenBounds;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(KeyTransparent);

            if (_targets.Count == 0) return;

            using var bgBrush = new SolidBrush(Color.FromArgb(245, 24, 24, 30));
            using var borderPen = new Pen(Color.FromArgb(245, 158, 11), 1.5f);
            using var typedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
            using var remainBrush = new SolidBrush(Color.FromArgb(253, 224, 71));

            foreach (var target in _targets)
            {
                if (_prefix.Length > 0 && !target.Label.StartsWith(_prefix, StringComparison.Ordinal))
                    continue;

                Size textSize = TextRenderer.MeasureText(
                    g, target.Label, _badgeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                int w = textSize.Width + 10;
                int h = textSize.Height + 4;

                int x = Math.Clamp(target.Bounds.Left - Left, 2, Math.Max(2, Width - w - 2));
                int y = Math.Clamp(target.Bounds.Top - Top, 2, Math.Max(2, Height - h - 2));
                var rect = new Rectangle(x, y, w, h);

                using var path = CreateRoundedRectPath(rect, 5);
                g.FillPath(bgBrush, path);
                g.DrawPath(borderPen, path);

                if (_prefix.Length == 0)
                {
                    g.DrawString(target.Label, _badgeFont, remainBrush, x + 5, y + 2);
                }
                else
                {
                    string matched = target.Label[.._prefix.Length];
                    string rest = target.Label[_prefix.Length..];
                    Size matchedSize = TextRenderer.MeasureText(
                        g, matched, _badgeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                    g.DrawString(matched, _badgeFont, typedBrush, x + 5, y + 2);
                    if (rest.Length > 0)
                    {
                        g.DrawString(rest, _badgeFont, remainBrush, x + 5 + matchedSize.Width, y + 2);
                    }
                }
            }
        }

        private static GraphicsPath CreateRoundedRectPath(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _badgeFont.Dispose();
            base.Dispose(disposing);
        }
    }
}
