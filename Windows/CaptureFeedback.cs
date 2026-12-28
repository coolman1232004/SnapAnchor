using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using SnapAnchor.Services;

namespace SnapAnchor.Windows;

internal sealed class CaptureFeedback : Window
{
    private static CaptureFeedback? _current;

    private CaptureFeedback(string message)
    {
        Left = Top = 0;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ShowActivated = false;
        ShowInTaskbar = false;
        Focusable = false;
        IsHitTestVisible = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        var text = new TextBlock { Text = "✓   " + message, FontSize = 14, FontWeight = FontWeights.SemiBold };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var frame = new Border { Child = text, CornerRadius = new CornerRadius(9), Padding = new Thickness(20, 10, 20, 10), BorderThickness = new Thickness(1) };
        frame.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
        frame.SetResourceReference(Border.BorderBrushProperty, "NeutralBrush");
        Content = frame;
        SourceInitialized += (_, _) => NativeMethods.SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, NativeMethods.WdaExcludeFromCapture);
        Loaded += (_, _) =>
        {
            if (!IsVisible) return;
            try
            {
                var work = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
                var offset = PointFromScreen(new Point(work.Left + work.Width / 2d, work.Bottom));
                Left += offset.X - ActualWidth / 2;
                Top += offset.Y - ActualHeight - 36;
            }
            catch (Exception ex)
            {
                DiagnosticsService.Log("capture", "Cannot position output feedback", ex);
                Close();
                return;
            }
            var animation = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 180 : 0))
                { BeginTime = TimeSpan.FromMilliseconds(1050) };
            animation.Completed += (_, _) => { if (IsVisible) Close(); };
            BeginAnimation(OpacityProperty, animation);
        };
        Closed += (_, _) => { if (_current == this) _current = null; };
    }

    internal static void ShowStatus(string message)
    {
        _current?.Close();
        _current = new CaptureFeedback(message);
        _current.Show();
    }

    internal static void Dismiss() => _current?.Close();
}
