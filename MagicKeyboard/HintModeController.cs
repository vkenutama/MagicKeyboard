using System.Diagnostics;
using System.Windows.Automation;

namespace MagicKeyboard;

internal readonly record struct HintTarget(
    string Label,
    int CenterX,
    int CenterY,
    System.Drawing.Rectangle Bounds);

/// <summary>
/// Vimium-style Hint Mode tingkat OS menggunakan Windows UI Automation.
/// Dipicu via Double-Tap Left Alt, lalu ketik huruf label untuk klik elemen secara instan.
/// </summary>
internal sealed class HintModeController
{
    private readonly ModeHudOverlay? _hud;
    private readonly Action _notifyHudMode;
    private readonly object _sync = new();

    private volatile bool _isActive;
    private volatile bool _isScanning;
    private int _generation;
    private List<HintTarget> _targets = new();
    private string _typedPrefix = string.Empty;
    private System.Drawing.Rectangle _overlayBounds;

    public HintModeController(ModeHudOverlay? hud, Action notifyHudMode)
    {
        _hud = hud;
        _notifyHudMode = notifyHudMode;
    }

    public bool IsActive => _isActive;
    public bool IsScanning => _isScanning;
    public int TargetCount { get { lock (_sync) return _targets.Count; } }

    public void ActivateAsync(string hintChars)
    {
        IntPtr fgHwnd = Win32Native.GetForegroundWindow();
        if (fgHwnd == IntPtr.Zero) return;

        int gen;
        lock (_sync)
        {
            gen = ++_generation;
            _targets.Clear();
            _typedPrefix = string.Empty;
            _isActive = true;
            _isScanning = true;
        }

        _notifyHudMode();

        Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            List<HintTarget> scanned;
            System.Drawing.Rectangle bounds;
            try
            {
                (scanned, bounds) = ScanForegroundWindow(fgHwnd, hintChars);
            }
            catch
            {
                scanned = new List<HintTarget>();
                bounds = System.Drawing.Rectangle.Empty;
            }
            sw.Stop();

            lock (_sync)
            {
                if (gen != _generation || !_isActive)
                    return;

                _isScanning = false;
                if (scanned.Count == 0)
                {
                    _isActive = false;
                    _targets.Clear();
                    _typedPrefix = string.Empty;
                    _hud?.HideHints();
                    _hud?.ShowToast("HINT: Tidak ada elemen");
                    _notifyHudMode();
                    return;
                }

                _targets = scanned;
                _overlayBounds = bounds;
            }

            _hud?.ShowHints(scanned, string.Empty, bounds);
            _notifyHudMode();
        });
    }

    public void Cancel(bool silent = false)
    {
        bool wasActive;
        lock (_sync)
        {
            wasActive = _isActive;
            _generation++;
            _isActive = false;
            _isScanning = false;
            _targets.Clear();
            _typedPrefix = string.Empty;
        }

        if (wasActive || !silent)
        {
            _hud?.HideHints();
            _notifyHudMode();
        }
    }

    public bool HandleBackspace()
    {
        List<HintTarget> snapshot;
        string prefix;
        System.Drawing.Rectangle bounds;

        lock (_sync)
        {
            if (!_isActive) return false;
            if (_isScanning || _typedPrefix.Length == 0) return true;

            _typedPrefix = _typedPrefix[..^1];
            prefix = _typedPrefix;
            snapshot = _targets;
            bounds = _overlayBounds;
        }

        _hud?.ShowHints(snapshot, prefix, bounds);
        return true;
    }

    public bool HandleLetterKey(char ch, bool rightClick)
    {
        ch = char.ToUpperInvariant(ch);

        HintTarget? exactMatch = null;
        List<HintTarget>? snapshot = null;
        string nextPrefix = string.Empty;
        System.Drawing.Rectangle bounds = System.Drawing.Rectangle.Empty;

        lock (_sync)
        {
            if (!_isActive) return false;
            if (_isScanning) return true;

            string candidate = _typedPrefix + ch;
            int matchCount = 0;

            foreach (var t in _targets)
            {
                if (t.Label.Equals(candidate, StringComparison.Ordinal))
                {
                    exactMatch = t;
                    matchCount = 1;
                    break;
                }
                if (t.Label.StartsWith(candidate, StringComparison.Ordinal))
                {
                    matchCount++;
                }
            }

            if (exactMatch.HasValue)
            {
                _generation++;
                _isActive = false;
                _isScanning = false;
                _targets.Clear();
                _typedPrefix = string.Empty;
            }
            else if (matchCount > 0)
            {
                _typedPrefix = candidate;
                nextPrefix = candidate;
                snapshot = _targets;
                bounds = _overlayBounds;
            }
            else
            {
                return true;
            }
        }

        if (exactMatch.HasValue)
        {
            _hud?.HideHints();
            _notifyHudMode();

            int cx = exactMatch.Value.CenterX;
            int cy = exactMatch.Value.CenterY;
            Task.Run(() =>
            {
                Thread.Sleep(25);
                Win32Native.SetCursorPos(cx, cy);
                Thread.Sleep(15);
                if (rightClick)
                {
                    Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_RIGHTDOWN);
                    Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_RIGHTUP);
                }
                else
                {
                    Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_LEFTDOWN);
                    Win32Native.SendMouseButton(Win32Native.MOUSEEVENTF_LEFTUP);
                }
            });
            return true;
        }

        if (snapshot != null)
        {
            _hud?.ShowHints(snapshot, nextPrefix, bounds);
        }
        return true;
    }

    private static (List<HintTarget> Targets, System.Drawing.Rectangle ScreenBounds) ScanForegroundWindow(
        IntPtr hwnd,
        string hintChars)
    {
        var root = AutomationElement.FromHandle(hwnd);
        if (root == null)
            return (new List<HintTarget>(), System.Drawing.Rectangle.Empty);

        var winRect = root.Current.BoundingRectangle;
        var screen = Win32Native.GetCursorPos(out var cur)
            ? System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cur.x, cur.y))
            : System.Windows.Forms.Screen.PrimaryScreen;
        var screenBounds = screen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);

        if (!winRect.IsEmpty && !double.IsNaN(winRect.Left) && winRect.Width > 50 && winRect.Height > 50)
        {
            var wr = new System.Drawing.Rectangle(
                (int)Math.Floor(winRect.Left),
                (int)Math.Floor(winRect.Top),
                (int)Math.Ceiling(winRect.Width),
                (int)Math.Ceiling(winRect.Height));
            var winScreen = System.Windows.Forms.Screen.FromRectangle(wr);
            screenBounds = winScreen.Bounds;
        }

        var condition = new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.RadioButton),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TreeItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.SplitButton),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.HeaderItem),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Slider));

        var cache = new CacheRequest();
        cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);
        cache.Add(AutomationElement.IsEnabledProperty);

        var candidates = new List<(int cx, int cy, System.Drawing.Rectangle rect)>();
        using (cache.Activate())
        {
            AutomationElementCollection found = root.FindAll(TreeScope.Descendants, condition);
            int count = Math.Min(found.Count, 500);
            for (int i = 0; i < count; i++)
            {
                AutomationElement el = found[i];
                if (el.Cached.IsOffscreen || !el.Cached.IsEnabled)
                    continue;

                System.Windows.Rect r = el.Cached.BoundingRectangle;
                if (r.IsEmpty || double.IsNaN(r.Left) || double.IsInfinity(r.Left))
                    continue;
                if (r.Width < 6 || r.Height < 6)
                    continue;
                if (r.Width > screenBounds.Width * 0.75 && r.Height > screenBounds.Height * 0.75)
                    continue;

                int cx = (int)Math.Round(r.Left + r.Width * 0.5);
                int cy = (int)Math.Round(r.Top + r.Height * 0.5);
                if (!screenBounds.Contains(cx, cy))
                    continue;

                bool duplicate = false;
                for (int j = Math.Max(0, candidates.Count - 40); j < candidates.Count; j++)
                {
                    if (Math.Abs(candidates[j].cx - cx) < 10 && Math.Abs(candidates[j].cy - cy) < 10)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;

                candidates.Add((cx, cy, new System.Drawing.Rectangle(
                    (int)Math.Round(r.Left),
                    (int)Math.Round(r.Top),
                    (int)Math.Round(r.Width),
                    (int)Math.Round(r.Height))));
            }
        }

        var labels = GeneratePrefixFreeLabels(candidates.Count, hintChars);
        var result = new List<HintTarget>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            result.Add(new HintTarget(labels[i], candidates[i].cx, candidates[i].cy, candidates[i].rect));
        }

        return (result, screenBounds);
    }

    private static List<string> GeneratePrefixFreeLabels(int count, string rawChars)
    {
        var chars = string.IsNullOrWhiteSpace(rawChars)
            ? "ASDFJKLGHQWERTYUIOPZXCVBNM"
            : new string(rawChars.ToUpperInvariant().Where(char.IsLetter).Distinct().ToArray());
        if (chars.Length < 4) chars = "ASDFJKLGHQWERTYUIOPZXCVBNM";

        var labels = new List<string>(count);
        if (count == 0) return labels;

        int k = chars.Length;
        if (count <= k)
        {
            for (int i = 0; i < count; i++)
                labels.Add(chars[i].ToString());
            return labels;
        }

        int prefixCount = (int)Math.Ceiling((double)(count - k) / (k - 1));
        prefixCount = Math.Clamp(prefixCount, 1, k);
        int singleCount = Math.Max(0, k - prefixCount);

        for (int i = 0; i < singleCount && labels.Count < count; i++)
            labels.Add(chars[i].ToString());

        for (int p = singleCount; p < k && labels.Count < count; p++)
        {
            for (int s = 0; s < k && labels.Count < count; s++)
            {
                labels.Add($"{chars[p]}{chars[s]}");
            }
        }

        // Fallback ke 3 huruf jika elemen > k*k
        for (int a = 0; a < k && labels.Count < count; a++)
        {
            for (int b = 0; b < k && labels.Count < count; b++)
            {
                for (int c = 0; c < k && labels.Count < count; c++)
                {
                    labels.Add($"{chars[a]}{chars[b]}{chars[c]}");
                }
            }
        }

        return labels;
    }
}
