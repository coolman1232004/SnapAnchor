using Microsoft.Win32;
using SnapAnchor.Services;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Windows;

public partial class ExportWindow : Window
{
    private readonly BitmapSource[] _sources;
    private readonly BitmapSource?[] _pages;
    private readonly Dictionary<int, List<Int32Rect>> _masks = [];
    private readonly CancellationTokenSource _closed = new();
    private readonly AppSettings _settings = SettingsService.Load();
    private int _page, _revision;
    private bool _writing;
    private readonly SemaphoreSlim _worker = new(1, 1);
    internal bool Completed { get; private set; }

    internal ExportWindow(BitmapSource[] images, bool privacy = false)
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        DpiLayoutService.Attach(this);
        Export.IsEnabled = Copy.IsEnabled = false;
        _sources = images;
        _pages = new BitmapSource?[images.Length];
        Pager.Visibility = images.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        Remember.Visibility = privacy ? Visibility.Collapsed : Visibility.Visible;
        Frame.SelectedIndex = Math.Clamp(_settings.ExportFrame, 0, 2);
        Limit.SelectedIndex = Math.Clamp(_settings.ExportWidthIndex, 0, 4);
        Format.SelectedIndex = Math.Clamp(_settings.ExportFormatIndex, 0, 3);
        Mark.Text = privacy ? "" : _settings.ExportWatermark;
        QuickFolder.IsChecked = !privacy && _settings.ExportToQuickFolder;
        QuickFolder.ToolTip = _settings.QuickSaveFolder;
        AlsoCopy.IsChecked = !privacy && _settings.ExportCopy && images.Length == 1;
        AlsoCopy.IsEnabled = images.Length == 1;
        Mask.IsChecked = _settings.ExportMask;
        Frame.SelectionChanged += (_, _) => RefreshPage(true);
        Limit.SelectionChanged += (_, _) => RefreshPage(true);
        Mask.Click += (_, _) => RefreshPage(true);
        Mark.TextChanged += (_, _) => RefreshPage(true);
        Closing += (_, e) => e.Cancel = _writing;
        Closed += (_, _) => _closed.Cancel();
        Loaded += (_, _) => RefreshPage(true);
    }

    private void Remember_Click(object sender, RoutedEventArgs e)
    {
        _settings.ExportFrame = Frame.SelectedIndex;
        _settings.ExportWidthIndex = Limit.SelectedIndex;
        _settings.ExportFormatIndex = Format.SelectedIndex;
        _settings.ExportMask = Mask.IsChecked == true;
        _settings.ExportToQuickFolder = QuickFolder.IsChecked == true;
        _settings.ExportWatermark = Mark.Text;
        if (_sources.Length == 1) _settings.ExportCopy = AlsoCopy.IsChecked == true;
        try { SettingsService.Save(_settings); Status.Text = LocalizationService.Current("Saved"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void Prev_Click(object sender, RoutedEventArgs e) { _page = (_page + _pages.Length - 1) % _pages.Length; RefreshPage(false); }
    private void Next_Click(object sender, RoutedEventArgs e) { _page = (_page + 1) % _pages.Length; RefreshPage(false); }

    private ExportStyle CurrentStyle()
    {
        int[] widths = [0,720,1080,1440,1920];
        return new ExportStyle(widths[Limit.SelectedIndex], Frame.SelectedIndex, Mark.Text.Trim(), Mask.IsChecked == true);
    }

    private async void RefreshPage(bool reset)
    {
        var revision = ++_revision;
        if (reset) Array.Clear(_pages);
        var index = _page;
        var style = CurrentStyle();
        Copy.IsEnabled = Export.IsEnabled = false;
        Preview.Source = null;
        Page.Text = $"{index+1} / {_sources.Length}";
        Details.Text = "";
        Status.Text = "…";
        var token = _closed.Token;
        try
        {
            await Task.Delay(110, token);
            await _worker.WaitAsync(token);
            try
            {
                if (revision != _revision) return;
                var image = _sources[index];
                if (style.Mask && !_masks.ContainsKey(index))
                {
                    var result = await RecognitionService.RecognizeAsync(image, _settings.OcrLanguage, token);
                    if (result.ErrorMessage.Contains("OCR:", StringComparison.Ordinal)) throw new InvalidOperationException(result.ErrorMessage);
                    _masks[index] = RecognitionTools.FindSensitive(result.RecognizedWords, image.PixelWidth, image.PixelHeight);
                }
                if (revision != _revision || token.IsCancellationRequested) return;
                if (_pages[index] == null)
                {
                    if (style.Mask) image = RecognitionTools.Mask(image, _masks[index]);
                    _pages[index] = PageRenderer.Style(image, style);
                }
                var preview = _pages[index]!;
                Preview.Source = preview;
                Details.Text = $"{preview.PixelWidth} × {preview.PixelHeight} px";
                Copy.IsEnabled = true;
                Export.IsEnabled = !style.Mask || _pages.All(p => p != null);
                Status.Text = style.Mask ? LocalizationService.Format("Masks on this page: {0}. Preview all pages before export.", _masks[index].Count) : "";
            }
            finally { _worker.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (revision == _revision) Status.Text = ex.Message; }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (Preview.Source is not BitmapSource page) return;
        try { ClipboardWriter.SetImage(page); Completed = true; Status.Text = LocalizationService.Current("Copied"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_writing || !Export.IsEnabled) return;
        var destination = _settings.QuickSaveFolder;
        if (QuickFolder.IsChecked != true || !Directory.Exists(destination))
        {
            var folder = new OpenFolderDialog();
            if (folder.ShowDialog(this) != true) return;
            destination = folder.FolderName;
        }
        string[] formats = ["png","jpg","webp","pdf"];
        var format = formats[Format.SelectedIndex];
        var name = $"SnapAnchor-{DateTime.Now:yyyyMMdd-HHmmss-fff}" + (format == "pdf" ? ".pdf" : "");
        var target = Path.Combine(destination, name);
        var style = CurrentStyle();
        _writing = true;
        Options.IsEnabled = Pager.IsEnabled = Copy.IsEnabled = Export.IsEnabled = false;
        try
        {
            for (var i = 0; i < _pages.Length; i++)
            {
                if (_pages[i] == null && style.Mask) throw new InvalidOperationException();
                _pages[i] ??= PageRenderer.Style(_sources[i], style);
                Status.Text = $"{i+1} / {_pages.Length}";
                await System.Windows.Threading.Dispatcher.Yield();
            }
            await Task.Run(() => PageRenderer.Export(_pages.Cast<BitmapSource>().ToArray(), target, format, _settings.ImageQuality));
            Completed = true;
            Status.Text = target;
            if (AlsoCopy.IsChecked == true) ClipboardWriter.SetImage(_pages[0]!);
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { _writing = false; Options.IsEnabled = Pager.IsEnabled = Copy.IsEnabled = Export.IsEnabled = true; }
    }
}
