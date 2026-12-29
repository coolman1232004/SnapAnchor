using SnapAnchor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SnapAnchor.Windows;

public partial class JoinReviewWindow : Window
{
    private readonly ScrollingCaptureResult _capture;
    private readonly int[] _trims;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(140) };
    internal BitmapSource Result { get; private set; }

    internal JoinReviewWindow(ScrollingCaptureResult capture)
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        DpiLayoutService.Attach(this);
        _capture = capture;
        Summary.Text = LocalizationService.Format("{0} frames · {1}", capture.FrameCount, LocalizationService.Current(capture.StopReason));
        _trims = capture.Strips!.Select(s => s.Overlap).ToArray();
        Result = capture.Image;
        _refresh.Tick += (_, _) => UpdateImage();
        Closed += (_, _) => _refresh.Stop();
        Joins.ItemsSource = Enumerable.Range(1, _trims.Length).Select(i => $"{i} / {_trims.Length}");
        Loaded += (_, _) => { Joins.SelectedIndex = 0; UpdateImage(); };
    }

    private bool _selecting;
    private void SelectJoin(object sender, SelectionChangedEventArgs e)
    {
        var i = Joins.SelectedIndex;
        if (i < 0) return;
        _selecting = true;
        var strip = _capture.Strips![i];
        Trim.Maximum = Math.Min(strip.Image.PixelHeight-1, strip.Overlap+80);
        Trim.Value = _trims[i];
        _selecting = false;
        UpdateImage();
    }

    private void Adjust(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_selecting || !IsLoaded || Joins.SelectedIndex < 0) return;
        _trims[Joins.SelectedIndex] = (int)Trim.Value;
        Count.Text = Trim.Value.ToString("0");
        Accept.IsEnabled = false;
        _refresh.Stop(); _refresh.Start();
    }

    private void UpdateImage()
    {
        _refresh.Stop();
        try
        {
            var strips = _capture.Strips!;
            Result = strips.Select(s => s.Overlap).SequenceEqual(_trims) ? _capture.Image : ScrollingCaptureService.Adjust(_capture, _trims);
            var join = Result.PixelHeight - strips.Select((s,i) => s.Image.PixelHeight - _trims[i]).Skip(Joins.SelectedIndex).Sum();
            Preview.Source = Result;
            Preview.Width = Result.PixelWidth;
            Preview.Height = Result.PixelHeight;
            Guide.Margin = new Thickness(0, join, 0, 0);
            Scroll.UpdateLayout();
            Scroll.ScrollToVerticalOffset(Math.Max(0, join - Scroll.ViewportHeight / 2));
            Count.Text = Trim.Value.ToString("0");
            Status.Text = $"{Result.PixelWidth} × {Result.PixelHeight} px";
            Accept.IsEnabled = true;
        }
        catch (Exception ex) { Accept.IsEnabled = false; Status.Text = ex.Message; }
    }

    private void Reset_Click(object sender, RoutedEventArgs e) => Trim.Value = _capture.Strips![Joins.SelectedIndex].Overlap;
    private void Use_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
