using SnapAnchor.Models;
using SnapAnchor.Windows;
using SnapAnchor.Services;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Controls;

internal sealed class RecognitionCompletedEventArgs(RecognitionResult result) : EventArgs
{
    internal RecognitionResult Result { get; } = result;
}

public partial class RecognitionControl : UserControl
{
    private BitmapSource? _image;
    private CancellationTokenSource? _cancellation;
    private bool _loaded;
    private IReadOnlyList<RecognizedWord> _words = [];
    internal event RoutedEventHandler? AreaRequested;
    internal bool AutoCopyEnabled => AutoCopy.IsChecked == true;
    internal bool PrivateMode { get; set; }

    internal void ConfigureCapture(bool autoCopy, bool isPrivate)
    {
        PrivateMode = isPrivate;
        AreaButton.Visibility = Visibility.Visible;
        AutoCopy.Visibility = SearchButton.Visibility = OpenButton.Visibility = isPrivate ? Visibility.Collapsed : Visibility.Visible;
        AutoCopy.IsChecked = autoCopy && !isPrivate;
    }

    private void Area_Click(object sender, RoutedEventArgs e) => AreaRequested?.Invoke(this, e);
    private void AutoCopy_Click(object sender, RoutedEventArgs e)
    {
        var settings = SettingsService.Load();
        settings.OcrAutoCopy = AutoCopyEnabled;
        SettingsService.Save(settings);
    }

    private void Layout_Click(object sender, RoutedEventArgs e)
    {
        var columns = ResultBox.TextWrapping == TextWrapping.Wrap;
        ResultBox.TextWrapping = columns ? TextWrapping.NoWrap : TextWrapping.Wrap;
        ResultBox.HorizontalScrollBarVisibility = columns ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        ResultBox.FontFamily = new System.Windows.Media.FontFamily(columns ? "Consolas" : "Segoe UI");
    }

    private void Table_Click(object sender, RoutedEventArgs e)
    {
        var text = RecognitionTools.Table(_words);
        if (text.Length == 0) StatusText.Text = L("No table found");
        else new TableWindow(text) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private List<Int32Rect> _masks = [];
    private Point _start;
    private System.Windows.Shapes.Rectangle? _drag;

    private int _chosen = -1;
    private bool _resizing;
    private readonly List<Int32Rect[]> _undoMasks = [];

    private void SaveMasks()
    {
        if (_undoMasks.Count >= 32) _undoMasks.RemoveAt(0);
        _undoMasks.Add(_masks.ToArray());
    }

    private void MaskDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_chosen < 0 || _drag != null) return;
        SaveMasks();
        _masks.RemoveAt(_chosen);
        _chosen = -1;
        DrawMasks();
    }

    private void ReviewMasks_Click(object sender, RoutedEventArgs e)
    {
        if (_image is null) return;
        try { _masks = RecognitionTools.FindSensitive(_words, _image.PixelWidth, _image.PixelHeight); }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { _masks = []; }
        _chosen = -1;
        _undoMasks.Clear();
        ReviewImage.Source = _image;
        ReviewImage.Width = _image.PixelWidth;
        ReviewImage.Height = _image.PixelHeight;
        EditorHeader.Visibility = RecognitionLayout.Visibility = Visibility.Collapsed;
        Review.Visibility = Visibility.Visible;
        DrawMasks();
        Review.Focus();
    }

    private void DrawMasks()
    {
        MaskCanvas.Children.Clear();
        for (var i = 0; i < _masks.Count; i++)
        {
            var rect = _masks[i];
            var shape = new System.Windows.Shapes.Rectangle { Width = rect.Width, Height = rect.Height, Fill = System.Windows.Media.Brushes.Black };
            if (i == _chosen)
            {
                shape.Stroke = System.Windows.Media.Brushes.DodgerBlue;
                shape.StrokeThickness = 2;
            }
            shape.Cursor = System.Windows.Input.Cursors.SizeAll;
            Canvas.SetLeft(shape, rect.X);
            Canvas.SetTop(shape, rect.Y);
            MaskCanvas.Children.Add(shape);
        }
        MaskHint.Text = _masks.Count == 0 ? L("Drag to cover private details. No masks yet.")
            : L("Drag to mask or move. Drag the bottom-right corner to resize. Check for missed details.");
        MaskSave.IsEnabled = MaskCopy.IsEnabled = _masks.Count > 0;
        MaskUndo.IsEnabled = _masks.Count > 0 || _undoMasks.Count > 0;
        MaskDelete.IsEnabled = _chosen >= 0;
    }

    private void MaskUndo_Click(object sender, RoutedEventArgs e)
    {
        if (_drag != null) return;
        if (_undoMasks.Count > 0)
        {
            _masks = _undoMasks[^1].ToList();
            _undoMasks.RemoveAt(_undoMasks.Count - 1);
        }
        else if (_masks.Count > 0) _masks.RemoveAt(_masks.Count - 1);
        _chosen = -1;
        DrawMasks();
    }

    private void Mask_Start(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!MaskCanvas.CaptureMouse()) return;
        _start = e.GetPosition(MaskCanvas);
        _chosen = _masks.FindLastIndex(m => _start.X >= m.X && _start.X < m.X + m.Width &&
            _start.Y >= m.Y && _start.Y < m.Y + m.Height);
        DrawMasks();
        if (_chosen >= 0)
        {
            var m = _masks[_chosen];
            _resizing = m.X + m.Width - _start.X <= Math.Min(16, m.Width * 0.4) &&
                        m.Y + m.Height - _start.Y <= Math.Min(16, m.Height * 0.5);
            _drag = (System.Windows.Shapes.Rectangle)MaskCanvas.Children[_chosen];
            _drag.Cursor = _resizing ? System.Windows.Input.Cursors.SizeNWSE : System.Windows.Input.Cursors.SizeAll;
            e.Handled = true;
            return;
        }
        _drag = new System.Windows.Shapes.Rectangle { Fill = System.Windows.Media.Brushes.Black, Opacity = 0.65 };
        MaskCanvas.Children.Add(_drag);
        e.Handled = true;
    }

    private Rect DragBounds(Point current)
    {
        if (_chosen < 0) return Rect.Intersect(new Rect(_start, current), new Rect(MaskCanvas.RenderSize));
        var m = _masks[_chosen];
        var delta = current - _start;
        var w = ReviewImage.Width;
        var h = ReviewImage.Height;
        return _resizing
            ? new Rect(m.X, m.Y, Math.Clamp(m.Width + delta.X, 1, w - m.X), Math.Clamp(m.Height + delta.Y, 1, h - m.Y))
            : new Rect(Math.Clamp(m.X + delta.X, 0, w - m.Width), Math.Clamp(m.Y + delta.Y, 0, h - m.Height), m.Width, m.Height);
    }

    private void Mask_Move(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_drag is null) return;
        var rect = DragBounds(e.GetPosition(MaskCanvas));
        if (rect.IsEmpty) return;
        Canvas.SetLeft(_drag, rect.Left);
        Canvas.SetTop(_drag, rect.Top);
        _drag.Width = rect.Width;
        _drag.Height = rect.Height;
    }

    private void Mask_Finish(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_drag is null) return;
        var rect = DragBounds(e.GetPosition(MaskCanvas));
        if (!rect.IsEmpty && rect.Width >= 1 && rect.Height >= 1)
        {
            var next = new Int32Rect((int)rect.Left, (int)rect.Top, (int)Math.Ceiling(rect.Right) - (int)rect.Left,
                (int)Math.Ceiling(rect.Bottom) - (int)rect.Top);
            if (_chosen < 0) { SaveMasks(); _masks.Add(next); _chosen = _masks.Count - 1; }
            else if (_masks[_chosen] != next) { SaveMasks(); _masks[_chosen] = next; }
        }
        MaskCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Mask_Lost(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _drag = null;
        DrawMasks();
    }

    internal bool DismissReview()
    {
        if (Review.Visibility != Visibility.Visible) return false;
        Review.Visibility = Visibility.Collapsed;
        MaskCanvas.ReleaseMouseCapture();
        MaskCanvas.Children.Clear();
        _masks.Clear();
        _undoMasks.Clear();
        _chosen = -1;
        ReviewImage.Source = null;
        EditorHeader.Visibility = RecognitionLayout.Visibility = Visibility.Visible;
        MaskButton.Focus();
        return true;
    }

    private void Back_Click(object sender, RoutedEventArgs e) => DismissReview();

    private void CopyMasked_Click(object sender, RoutedEventArgs e)
    {
        if (ReviewImage.Source is not BitmapSource image || _masks.Count == 0 || _drag != null) return;
        try { ClipboardWriter.SetImage(RecognitionTools.Mask(image, _masks)); DismissReview(); StatusText.Text = L("Copied"); }
        catch (Exception ex) { MaskHint.Text = ex.Message; }
    }

    internal void ShowMessage(string message)
    {
        CancelCurrent();
        DismissReview();
        _words = [];
        _loaded = false;
        _image = null;
        _locations.Clear();
        WordMarks.Children.Clear();
        ConfidenceKey.Visibility = Visibility.Collapsed;
        ReviewNext.Visibility = Visibility.Collapsed;
        PreviewImage.Source = null;
        ResultBox.Clear();
        ResultBox.IsReadOnly = true;
        TableButton.IsEnabled = MaskButton.IsEnabled = ScanButton.IsEnabled = false;
        StatusText.Text = message;
        UpdateResultActions();
    }

    internal event EventHandler<RecognitionCompletedEventArgs>? RecognitionCompleted;
    internal event EventHandler? Cancelled;

    internal event EventHandler? PreviewDoubleClicked;

    public RecognitionControl()
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        LanguageBox.SelectedValue = SettingsService.Load().OcrLanguage;
        if (LanguageBox.SelectedIndex < 0) LanguageBox.SelectedIndex = 3;
        PreviewKeyDown += (_, e) =>
        {
            if (e.IsRepeat && e.Key == System.Windows.Input.Key.C && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                e.Handled = true;
                return;
            }
            if (Review.Visibility != Visibility.Visible && e.Key == System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            { if (!e.IsRepeat) Commands_Click(this, e); e.Handled = true; return; }
            if (Review.Visibility != Visibility.Visible && e.Key == System.Windows.Input.Key.F8)
            { Next_Click(this, e); e.Handled = true; return; }
            if (Review.Visibility == Visibility.Visible)
            {
                if (e.Key == System.Windows.Input.Key.Delete) { MaskDelete_Click(this, e); e.Handled = true; }
                if (e.Key == System.Windows.Input.Key.Z && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
                { MaskUndo_Click(this, e); e.Handled = true; }
                if (e.Key == System.Windows.Input.Key.Escape) { DismissReview(); e.Handled = true; }
                if (e.Key == System.Windows.Input.Key.C && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
                { CopyMasked_Click(this, e); e.Handled = true; }
            }
            else if (e.Key == System.Windows.Input.Key.C && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control && CopyButton.IsEnabled)
            { Copy_Click(this, e); e.Handled = true; }
        };
        ResultBox.LostKeyboardFocus += (_, _) => HideWordTip();
        IsVisibleChanged += (_, _) => { if (!IsVisible) HideWordTip(); };
        ResultBox.GotKeyboardFocus += (_, _) => HighlightWord();
        Unloaded += (_, _) => CancelCurrent();
    }

    public Task LoadImageAsync(BitmapSource image) => LoadImageAsync(image, null);

    internal async Task LoadImageAsync(BitmapSource image, RecognitionResult? cachedResult, bool quickActions = false)
    {
        CancelCurrent();
        DismissReview();
        _image = image;
        _words = [];
        PreviewSurface.Width = image.PixelWidth;
        PreviewSurface.Height = image.PixelHeight;
        PreviewImage.Source = image;
        ScanButton.IsEnabled = true;
        _loaded = true;
        if (cachedResult is not null) ApplyResult(cachedResult);
        else await ScanAsync(quickActions);
    }

    internal void CancelCurrent()
    {
        HideWordTip();
        _cancellation?.Cancel();
        _cancellation = null;
        ScanButton.IsEnabled = true;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async Task ScanAsync(bool quickActions = false)
    {
        if (!_loaded || _image is null) return;
        _cancellation?.Cancel();
        var cancellation = _cancellation = new CancellationTokenSource();
        ReviewNext.Visibility = Visibility.Collapsed;
        ScanButton.IsEnabled = TableButton.IsEnabled = MaskButton.IsEnabled = false;
        _words = [];
        _locations.Clear();
        WordMarks.Children.Clear();
        ConfidenceKey.Visibility = Visibility.Collapsed;
        CopyButton.IsEnabled = SearchButton.IsEnabled = OpenButton.IsEnabled = false;
        ResultBox.IsReadOnly = true;
        StatusText.Text = L("Recognizing locally…");
        ResultBox.Text = string.Empty;

        try
        {
            var language = LanguageBox.SelectedValue as string ?? "eng";
            var result = await RecognitionService.RecognizeAsync(_image, language, cancellation.Token);
            if (cancellation.IsCancellationRequested || !ReferenceEquals(_cancellation, cancellation)) return;
            ApplyResult(result);
            if (!quickActions) RecognitionCompleted?.Invoke(this, new RecognitionCompletedEventArgs(result));
        }
        catch (OperationCanceledException)
        {
            if (ReferenceEquals(_cancellation, cancellation)) StatusText.Text = L("Recognition cancelled.");
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_cancellation, cancellation)) StatusText.Text = LocalizationService.Format("Recognition failed: {0}", DeepestMessage(ex));
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation)) { ScanButton.IsEnabled = MaskButton.IsEnabled = true; _cancellation = null; ResultBox.IsReadOnly = false; UpdateResultActions(); }
            cancellation.Dispose();
        }
    }

    private void ApplyResult(RecognitionResult result)
    {
        _words = result.RecognizedWords;
        TableButton.IsEnabled = _words.Count != 0;
        MaskButton.IsEnabled = _image != null;
        ResultBox.Text = FormatResult(result);
        ResultBox.IsReadOnly = false;
        MapWords();
        StatusText.Text = result.HasContent ? BuildStatus(result)
            : string.IsNullOrWhiteSpace(result.ErrorMessage) ? L("No text or code was found.") : result.ErrorMessage;
        UpdateResultActions();
    }

    private void Result_TextChanged(object sender, TextChangedEventArgs e)
    {
        HideWordTip();
        if (CopyButton is not null) UpdateResultActions();
        if (!ResultBox.IsReadOnly && WordMarks != null) MapWords();
        if (StatusText is not null && !ResultBox.IsReadOnly)
            StatusText.Text = LocalizationService.Format("{0} text characters", ResultBox.Text.Length.ToString("N0"));
    }

    private void Result_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (CopyButton is not null) UpdateResultActions();
        HighlightWord();
    }

    private void UpdateResultActions()
    {
        var text = ActionText();
        CopyButton.IsEnabled = SearchButton.IsEnabled = !ResultBox.IsReadOnly && !string.IsNullOrWhiteSpace(text);
        OpenButton.IsEnabled = !ResultBox.IsReadOnly && TryGetWebUri(text, out _);
        OpenButton.Visibility = OpenButton.IsEnabled && !PrivateMode ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Control_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (PreviewFrame is null) return;
        var wide = ActualWidth >= 680;
        PreviewColumn.Width = wide ? new GridLength(2, GridUnitType.Star) : new GridLength(1, GridUnitType.Star);
        ResultColumn.Width = wide ? new GridLength(3, GridUnitType.Star) : new GridLength(0);
        var showPreview = wide || ActualHeight >= 540;
        PreviewFrame.Visibility = showPreview ? Visibility.Visible : Visibility.Collapsed;
        PreviewFrame.Margin = wide ? new Thickness(0, 0, 10, 0) : new Thickness(0, 0, 0, 10);
        PreviewRow.Height = wide || !showPreview ? new GridLength(1, GridUnitType.Star) : new GridLength(140);
        ResultRow.Height = wide || !showPreview ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(ResultFrame, wide ? 1 : 0);
        Grid.SetRow(ResultFrame, wide || !showPreview ? 0 : 1);
    }

    internal static string FormatResult(RecognitionResult result)
    {
        var sections = new List<string>();
        if (!string.IsNullOrWhiteSpace(result.Text)) sections.Add(result.Text.Trim());
        if (!string.IsNullOrWhiteSpace(result.BarcodeText))
            sections.Add($"[{(string.IsNullOrWhiteSpace(result.BarcodeFormat) ? "CODE" : result.BarcodeFormat)}]{Environment.NewLine}{result.BarcodeText.Trim()}");
        return string.Join($"{Environment.NewLine}{Environment.NewLine}", sections);
    }

    private static string BuildStatus(RecognitionResult result)
    {
        var pieces = new List<string>();
        if (!string.IsNullOrWhiteSpace(result.Text)) pieces.Add(LocalizationService.Format("{0} text characters", result.Text.Length.ToString("N0")));
        if (!string.IsNullOrWhiteSpace(result.BarcodeText)) pieces.Add(string.IsNullOrWhiteSpace(result.BarcodeFormat) ? L("code found") : LocalizationService.Format("{0} found", result.BarcodeFormat));
        return string.Join(" • ", pieces);
    }

    private static string DeepestMessage(Exception exception)
    {
        while (exception.InnerException is not null) exception = exception.InnerException;
        return exception.Message;
    }

    private static string L(string value) => LocalizationService.Current(value);

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var text = ActionText();
        if (!string.IsNullOrWhiteSpace(text)) CopyText(text);
    }

    internal void CopyText(string text)
    {
        try { ClipboardWriter.SetText(text); StatusText.Text = L("Copied"); }
        catch (System.Runtime.InteropServices.ExternalException) { StatusText.Text = L("Could not copy capture"); }
    }

    private void Search_Click(object sender, RoutedEventArgs e)
    {
        var text = ActionText().Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        var query = text.Length > 500 ? text[..500] : text;
        Process.Start(new ProcessStartInfo($"https://www.bing.com/search?q={Uri.EscapeDataString(query)}") { UseShellExecute = true });
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetWebUri(ActionText(), out var uri))
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private string ActionText() => ResultBox.SelectionLength > 0 ? ResultBox.SelectedText : ResultBox.Text;

    private static bool TryGetWebUri(string text, out Uri uri)
    {
        uri = null!;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                Uri.TryCreate(trimmed.ToString(), UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https")
            {
                uri = parsed;
                return true;
            }
        }
        return false;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        CancelCurrent();
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    private void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded) return;
        var settings = SettingsService.Load();
        settings.OcrLanguage = LanguageBox.SelectedValue as string ?? "eng";
        if (!PrivateMode && settings.OcrLanguage != "numbers") SettingsService.Save(settings);
        _ = ScanAsync();
    }
}
