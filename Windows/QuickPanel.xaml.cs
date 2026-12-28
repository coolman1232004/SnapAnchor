using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SnapAnchor.Services;

namespace SnapAnchor.Windows;

public partial class QuickPanel : Window
{
    internal event Action? CaptureRequested;
    internal event Action? WorkspaceRequested;

    public QuickPanel()
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        Deactivated += (_, _) => { if (IsVisible) Close(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += async (_, _) =>
        {
            try
            {
                var anchor = System.Windows.Forms.Cursor.Position;
                Position(anchor);
                var records = await Task.Run(() => HistoryService.List().Where(r => !r.IsRecording)
                    .OrderByDescending(r => r.CreatedAt).Take(4).ToArray());
                if (!IsVisible) return;
                if (records.Length == 0) Recent.Children.Add(new TextBlock { Text = LocalizationService.Current("No captures to show") });
                var thumbnails = new HistoryThumbnailCache();
                foreach (var record in records)
                {
                    var thumbnail = await Task.Run(() => thumbnails.Load(record, false, 140, 88));
                    if (!IsVisible) return;
                    var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                    var copy = new Button { Content = LocalizationService.Current("Copy"), Padding = new Thickness(10, 3, 10, 3) };
                    copy.Click += (_, _) =>
                    {
                        try { ClipboardWriter.SetImage(HistoryService.LoadImage(record)); copy.Content = LocalizationService.Current("Copied"); }
                        catch (Exception ex) { copy.ToolTip = ex.Message; copy.Content = "!"; }
                    };
                    var pin = new Button { Content = LocalizationService.Current("Pin"), Margin = new Thickness(6, 0, 0, 0) };
                    pin.Click += (_, _) =>
                    {
                        try
                        {
                            var image = HistoryService.LoadImage(record);
                            Close();
                            new PinnedImageWindow(image, historyRecordId: record.Id).Show();
                        }
                        catch (Exception ex) { DiagnosticsService.Log("tray", "Cannot open pin", ex); }
                    };
                    DockPanel.SetDock(pin, Dock.Right);
                    DockPanel.SetDock(copy, Dock.Right);
                    row.Children.Add(pin);
                    row.Children.Add(copy);
                    row.Children.Add(new Image { Source = thumbnail, Width = 70, Height = 44 });
                    row.Children.Add(new TextBlock { Text = record.CreatedAt.ToString("HH:mm"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
                    Recent.Children.Add(row);
                }
                Position(anchor);
            }
            catch (Exception ex) { DiagnosticsService.Log("tray", "Cannot load recent captures", ex); }
        };
    }

    private void Position(System.Drawing.Point cursor)
    {
        UpdateLayout();
        if (!IsVisible) return;
        var work = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        var point = PointFromScreen(new Point(cursor.X, cursor.Y));
        var min = PointFromScreen(new Point(work.Left, work.Top));
        var max = PointFromScreen(new Point(work.Right, work.Bottom));
        Left += Math.Clamp(point.X - ActualWidth, min.X, Math.Max(min.X, max.X - ActualWidth));
        Top += Math.Clamp(point.Y - ActualHeight, min.Y, Math.Max(min.Y, max.Y - ActualHeight));
    }

    private void Capture_Click(object sender, RoutedEventArgs e) { Close(); CaptureRequested?.Invoke(); }
    private void Open_Click(object sender, RoutedEventArgs e) { Close(); WorkspaceRequested?.Invoke(); }
}
