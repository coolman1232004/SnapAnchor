using SnapAnchor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Windows;

public partial class ImageToolsWindow : Window
{
    private readonly List<BitmapSource> _images;
    private bool _fit = true;
    private bool _settingZoom;
    private Point? _dragStart;
    private int _dragIndex;
    private CancellationTokenSource? _pending;
    private readonly SemaphoreSlim _worker = new(1, 1);

    private readonly bool _privacy;
    internal ImageToolsWindow(IEnumerable<BitmapSource> images, bool privacy = false)
    {
        _privacy = privacy;
        _images = images.ToList();
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        DpiLayoutService.Attach(this);
        Modes.Visibility = _images.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ((ComboBoxItem)Mode.Items[0]).IsEnabled = _images.Count == 2;
        ((ComboBoxItem)Mode.Items[3]).IsEnabled = _images.Count == 2;
        Order.ItemsSource = _images;
        foreach (var slider in new[] { Inset, Gap, Radius }) slider.ValueChanged += async (_, _) => await RefreshImagesAsync();
        foreach (var choice in new[] { Align, Backdrop }) choice.SelectionChanged += Mode_Changed;
        foreach (var toggle in new[] { Trim, Shadow }) toggle.Click += async (_, _) => await RefreshImagesAsync();
        Closed += (_, _) => _pending?.Cancel();
        Mode.SelectedIndex = _images.Count == 2 ? 0 : 1;
        Loaded += (_, _) => Fit();
        LeftView.SizeChanged += (_, _) => { if (_fit) Fit(); };
        SizeChanged += (_, _) => { if (_fit) Fit(); };
    }

    private void Studio_Click(object sender, RoutedEventArgs e)
    {
        var pages = Mode.SelectedIndex == 0 ? _images.ToArray() : First.Source is BitmapSource image ? [image] : Array.Empty<BitmapSource>();
        if (pages.Length > 0) new ExportWindow(pages, _privacy) { Owner = this }.ShowDialog();
    }

    private async void Mode_Changed(object sender, SelectionChangedEventArgs e) => await RefreshImagesAsync();
    private async void Reverse_Click(object sender, RoutedEventArgs e)
    {
        _images.Reverse();
        Order.Items.Refresh();
        await RefreshImagesAsync();
    }

    private void Design_Click(object sender, RoutedEventArgs e) =>
        StyleBar.Visibility = Design.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private int IndexAt(object source) => source is DependencyObject child &&
        ItemsControl.ContainerFromElement(Order, child) is ListBoxItem item ? Order.ItemContainerGenerator.IndexFromContainer(item) : -1;

    private void Order_Start(object sender, MouseButtonEventArgs e)
    {
        Order.Cursor = null;
        _dragIndex = IndexAt(e.OriginalSource);
        _dragStart = e.GetPosition(Order);
    }

    private void Order_Move(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not Point start || _dragIndex < 0 ||
            Math.Abs(start.X - e.GetPosition(Order).X) < SystemParameters.MinimumHorizontalDragDistance) return;
        Order.Cursor = Cursors.SizeWE;
        var target = IndexAt(Order.InputHitTest(e.GetPosition(Order))!);
        if (target >= 0) Order.SelectedIndex = target;
    }

    private async void Order_End(object sender, MouseButtonEventArgs e)
    {
        var dragging = Order.Cursor == Cursors.SizeWE;
        Order.Cursor = null;
        _dragStart = null;
        if (!dragging || _dragIndex < 0) return;
        var target = IndexAt(Order.InputHitTest(e.GetPosition(Order))!);
        if (target < 0 || target == _dragIndex) return;
        MoveImage(_dragIndex, target);
        await RefreshImagesAsync();
    }

    internal void MoveImage(int from, int to)
    {
        var image = _images[from];
        _images.RemoveAt(from);
        _images.Insert(to, image);
        Order.Items.Refresh();
        Order.SelectedIndex = to;
    }

    private async Task RefreshImagesAsync()
    {
        _pending?.Cancel();
        using var current = _pending = new CancellationTokenSource();
        var token = current.Token;
        int mode = Mode.SelectedIndex;
        bool compare = mode == 0, difference = mode == 3;
        var arrange = _images.Count > 1 && !compare && !difference;
        Arrangement.Visibility = arrange ? Visibility.Visible : Visibility.Collapsed;
        Design.Visibility = !compare && !difference ? Visibility.Visible : Visibility.Collapsed;
        StyleBar.Visibility = !compare && !difference && Design.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        First.Source = null;
        Second.Source = compare ? _images[1] : null;
        RightColumn.Width = compare ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        RightView.Visibility = compare ? Visibility.Visible : Visibility.Collapsed;
        Copy.Visibility = Save.Visibility = compare ? Visibility.Collapsed : Visibility.Visible;
        Copy.IsEnabled = Save.IsEnabled = false;
        Status.Text = "";
        try
        {
            if (compare) First.Source = _images[0];
            else
            {
                var inputs = _images.ToArray();
                var options = new StudioOptions(mode, (int)Gap.Value, Align.SelectedIndex, Trim.IsChecked == true,
                    Backdrop.SelectedIndex, (int)Inset.Value, (int)Radius.Value, Shadow.IsChecked == true);
                Status.Text = "…";
                await Task.Delay(100, token);
                await _worker.WaitAsync(token);
                try
                {
                    var result = await Task.Run(() => difference
                        ? ImageStudio.Difference(inputs[0], inputs[1], token)
                        : (ImageStudio.Compose(inputs, options, token), 0), token);
                    token.ThrowIfCancellationRequested();
                    First.Source = result.Item1;
                    Status.Text = difference ? LocalizationService.Format("{0} changed pixels", result.Item2.ToString("N0")) :
                        $"{result.Item1.PixelWidth} × {result.Item1.PixelHeight}";
                }
                finally { _worker.Release(); }
            }
            Copy.IsEnabled = Save.IsEnabled = !compare;
            Fit();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { if (!token.IsCancellationRequested) Status.Text = ex.Message; }
        finally { if (_pending == current) _pending = null; }
    }

    private void Fit()
    {
        if (First.Source is not BitmapSource image || ActualWidth < 1) return;
        var other = Second.Source as BitmapSource;
        var width = (ActualWidth - 74) / (other == null ? 1 : 2);
        var height = ActualHeight - 165 - Arrangement.ActualHeight * (Arrangement.IsVisible ? 1 : 0)
            - StyleBar.ActualHeight * (StyleBar.IsVisible ? 1 : 0);
        var factor = Math.Min(width / Math.Max(image.PixelWidth, other?.PixelWidth ?? 0),
            height / Math.Max(image.PixelHeight, other?.PixelHeight ?? 0));
        _settingZoom = true;
        Scale.Value = Math.Clamp(factor * 100, 1, 100);
        _settingZoom = false;
        _fit = true;
        ApplyScale();
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => Fit();
    private void Zoom_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_settingZoom || First == null) return;
        _fit = false;
        ApplyScale();
    }

    private void ApplyScale()
    {
        Percent.Text = $"{Scale.Value:N0}%";
        foreach (var element in new[] { First, Second })
            if (element.Source is BitmapSource source)
            {
                element.Width = source.PixelWidth * Scale.Value / 100;
                element.Height = source.PixelHeight * Scale.Value / 100;
            }
    }

    private void View_Scrolled(object sender, ScrollChangedEventArgs e)
    {
        if (Second?.Source == null || sender is not ScrollViewer view || !view.IsMouseOver && !view.IsKeyboardFocusWithin) return;
        var other = view == LeftView ? RightView : LeftView;
        if (e.HorizontalChange != 0) other.ScrollToHorizontalOffset(view.HorizontalOffset);
        if (e.VerticalChange != 0) other.ScrollToVerticalOffset(view.VerticalOffset);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (First.Source is not BitmapSource image) return;
        try { ClipboardWriter.SetImage(image); Status.Text = LocalizationService.Current("Copied"); }
        catch (System.Runtime.InteropServices.ExternalException) { Status.Text = LocalizationService.Current("Could not copy capture"); }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (First.Source is not BitmapSource image) return;
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png", DefaultExt = ".png", FileName = "SnapAnchor.png" };
        if (dialog.ShowDialog(this) != true) return;
        try { CaptureService.SavePng(image, dialog.FileName); Status.Text = LocalizationService.Current("Saved"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Mode.IsDropDownOpen || Align.IsDropDownOpen || Backdrop.IsDropDownOpen) return;
        if (e.Key == Key.Escape || e.Key == Key.Space && e.OriginalSource is not (Button or CheckBox or ComboBox) && !Mode.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            if (!e.IsRepeat) Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
