using SnapAnchor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SnapAnchor.Windows;

// Visible presentation aids only. Never inspect printable keys or persist input.
internal sealed class RecordingGuides : IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly Window? _halo;
    private readonly Window? _keys;
    private readonly TextBlock _label = new() { Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold };
    private readonly Rect _bounds;
    private readonly Func<bool> _paused;

    internal RecordingGuides(Rect bounds, AppSettings settings, Func<bool> paused)
    {
        _bounds = bounds;
        _paused = paused;
        var mp4 = settings.RecordingFormat.Equals("MP4", StringComparison.OrdinalIgnoreCase);
        if (mp4 && settings.RecordingCaptureMode.Equals("Window", StringComparison.OrdinalIgnoreCase)) return;
        if (mp4 && settings.RecordingCaptureMode.Equals("FullScreen", StringComparison.OrdinalIgnoreCase))
        {
            var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(bounds.X + bounds.Width/2), (int)(bounds.Y + bounds.Height/2)));
            _bounds = new Rect(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
        }
        try
        {
            if (settings.RecordingPointerHalo)
                _halo = Create(new System.Windows.Shapes.Ellipse { Stroke = Brushes.Gold, StrokeThickness = 3,
                    Fill = new SolidColorBrush(Color.FromArgb(52,255,197,0)) }, 44, 44);
            if (settings.RecordingModifiers)
                _keys = Create(new Border { Child = _label, Padding = new Thickness(12,6,12,6), CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(Color.FromArgb(225,22,27,36)) }, 155, 36);
            if (_halo == null && _keys == null) return;
            _timer.Tick += Update;
            _timer.Start();
        }
        catch { Dispose(); throw; }
    }

    private static Window Create(UIElement content, double width, double height)
    {
        var window = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false,
            IsHitTestVisible = false, Width = width, Height = height, Opacity = 0, Content = content };
        var handle = new WindowInteropHelper(window).EnsureHandle();
        var style = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle);
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new IntPtr(style.ToInt64() | NativeMethods.WsExTransparent | 0x08000000));
        window.Show();
        return window;
    }

    private static void Place(Window window, double x, double y)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        NativeMethods.SetWindowPos(new WindowInteropHelper(window).Handle, IntPtr.Zero, (int)x, (int)y,
            (int)(window.Width*dpi.DpiScaleX), (int)(window.Height*dpi.DpiScaleY), NativeMethods.SwpNoActivate | NativeMethods.SwpNoZOrder);
        window.Opacity = 1;
    }

    private void Update(object? sender, EventArgs e)
    {
        var cursor = Forms.Cursor.Position;
        bool visible = !_paused() && _bounds.Contains(cursor.X, cursor.Y);
        if (_halo != null)
        {
            var radius = 22 * VisualTreeHelper.GetDpi(_halo).DpiScaleX;
            if (visible) Place(_halo, cursor.X-radius, cursor.Y-radius);
            else _halo.Opacity = 0;
        }
        if (_keys == null) return;
        var names = new List<string>();
        if (visible)
        {
            if (NativeMethods.GetAsyncKeyState(0x11) < 0) names.Add("Ctrl");
            if (NativeMethods.GetAsyncKeyState(0x12) < 0) names.Add("Alt");
            if (NativeMethods.GetAsyncKeyState(0x10) < 0) names.Add("Shift");
        }
        if (names.Count == 0) { _keys.Opacity = 0; return; }
        _label.Text = string.Join(" + ", names);
        Place(_keys, _bounds.Left + 12, Math.Max(_bounds.Top, _bounds.Bottom - 12 - 36 * VisualTreeHelper.GetDpi(_keys).DpiScaleY));
    }

    public void Dispose()
    {
        _timer.Stop();
        _halo?.Close();
        _keys?.Close();
    }
}
