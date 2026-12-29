using SnapAnchor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SnapAnchor.Windows;

internal sealed class LongCaptureProgressWindow : Window
{
    private readonly TextBlock _status;
    private readonly Image _preview = new() { MaxHeight = 145, Stretch = Stretch.Uniform, Margin = new Thickness(0,0,0,6) };
    internal event EventHandler? StopRequested;

    internal LongCaptureProgressWindow(Point scrollPoint)
    {
        Title = LocalizationService.Current("SnapAnchor long capture");
        Width = 340;
        SizeToContent = SizeToContent.Height;
        MinHeight = 215;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;

        _status = new TextBlock
        {
            Text = LocalizationService.Current("Preparing long capture..."),
            Foreground = new SolidColorBrush(Color.FromRgb(28, 25, 23)),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, MinHeight = 36
        };
        var stop = new Button
        {
            Content = LocalizationService.Current("Stop"),
            Width = 62,
            Height = 30,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(10, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(231, 229, 228))
        };
        stop.Click += (_, _) => StopRequested?.Invoke(this, EventArgs.Empty);
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_preview, Dock.Top);
        row.Children.Add(_preview);
        DockPanel.SetDock(stop, Dock.Right);
        row.Children.Add(stop);
        row.Children.Add(_status);
        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(248, 250, 249, 247)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(120, 113, 108)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 9, 8),
            Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 2, Opacity = 0.25 },
            Child = row
        };
        SourceInitialized += (_, _) => NativeMethods.SetWindowDisplayAffinity(
            new WindowInteropHelper(this).Handle, NativeMethods.WdaExcludeFromCapture);
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            var pointer = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice.Transform(scrollPoint) ?? scrollPoint;
            Left = pointer.X > area.Left + area.Width / 2 ? area.Left + 18 : area.Right - ActualWidth - 18;
            Top = area.Bottom - ActualHeight - 18;
        };
    }

    internal void Report(ScrollingCaptureProgress progress)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Report(progress));
            return;
        }
        if (progress.Preview != null) _preview.Source = progress.Preview;
        _status.Text = progress.Message + Environment.NewLine +
            LocalizationService.Format("Part {0} · {1} frames · Esc to finish", progress.Part, progress.FrameCount);
    }
}
