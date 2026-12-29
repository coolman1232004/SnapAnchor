using Microsoft.Win32;
using SnapAnchor.Models;
using SnapAnchor.Services;
using SnapAnchor.Windows;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace SnapAnchor.Controls;

public partial class RecognitionControl
{
    private readonly List<(int Offset, RecognizedWord Word)> _locations = [];
    private Rectangle? _activeWord;

    private void MapWords()
    {
        WordMarks.Children.Clear();
        _activeWord = null;
        _locations.Clear();
        int offset = 0;
        var text = ResultBox.Text;
        var remainingMisses = 32;
        foreach (var word in _words)
        {
            if (string.IsNullOrWhiteSpace(word.Text)) continue;
            var at = text.IndexOf(word.Text, offset, StringComparison.Ordinal);
            if (at < 0)
            {
                if (--remainingMisses == 0) break;
                continue;
            }
            _locations.Add((at, word));
            offset = at + word.Text.Length;
            if (word.Confidence < 85 && WordMarks.Children.Count < 500)
                Mark(word, Color.FromRgb(235, 151, 12), 70);
        }
        var count = _locations.Count(x => x.Word.Confidence < 85);
        ReviewNext.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ReviewNext.Content = LocalizationService.Format("Review · {0}", count);
        ConfidenceKey.Visibility = WordMarks.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HighlightWord();
    }

    private Rectangle Mark(RecognizedWord word, Color colour, byte alpha)
    {
        var shape = new Rectangle { Width = word.Width + 4, Height = word.Height + 4, StrokeThickness = 2,
            Stroke = new SolidColorBrush(colour), Fill = new SolidColorBrush(Color.FromArgb(alpha, colour.R, colour.G, colour.B)) };
        Canvas.SetLeft(shape, word.X - 2);
        Canvas.SetTop(shape, word.Y - 2);
        WordMarks.Children.Add(shape);
        return shape;
    }

    private void HighlightWord()
    {
        if (_activeWord != null) WordMarks.Children.Remove(_activeWord);
        _activeWord = null;
        if (ResultBox == null || !ResultBox.IsKeyboardFocusWithin) return;
        var at = ResultBox.SelectionStart;
        foreach (var location in _locations)
            if (at >= location.Offset && at < location.Offset + location.Word.Text.Length)
            {
                _activeWord = Mark(location.Word, Color.FromRgb(0, 118, 230), 55);
                break;
            }
    }

    private void Word_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && PreviewDoubleClicked != null)
        {
            e.Handled = true;
            PreviewDoubleClicked.Invoke(this, EventArgs.Empty);
            return;
        }
        var point = e.GetPosition(WordMarks);
        foreach (var (offset, word) in _locations)
            if (new Rect(word.X, word.Y, word.Width, word.Height).Contains(point))
            {
                ResultBox.Focus();
                ResultBox.Select(offset, word.Text.Length);
                var line = ResultBox.GetLineIndexFromCharacterIndex(offset);
                if (line >= 0) ResultBox.ScrollToLine(line);
                e.Handled = true;
                break;
            }
    }

    private void Inspect_Click(object sender, RoutedEventArgs e)
    {
        if (_image is not null) new ImageToolsWindow([_image], PrivateMode) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        var pending = _locations.Where(x => x.Word.Confidence < 85).ToList();
        if (pending.Count == 0) return;
        var offset = ResultBox.SelectionStart + ResultBox.SelectionLength;
        var index = pending.FindIndex(x => x.Offset >= offset);
        var (at, word) = pending[Math.Max(0, index)];
        ResultBox.Focus();
        ResultBox.Select(at, word.Text.Length);
        var line = ResultBox.GetLineIndexFromCharacterIndex(at);
        if (line >= 0) ResultBox.ScrollToLine(line);
        if (_image is null || !IsVisible) return;
        var x = Math.Max(0, word.X - 24);
        var y = Math.Max(0, word.Y - 12);
        var w = Math.Min(_image.PixelWidth - x, word.Width + 48);
        var h = Math.Min(_image.PixelHeight - y, word.Height + 24);
        if (w <= 0 || h <= 0) return;
        var crop = new Image { Source = CaptureService.Crop(_image, new Int32Rect(x, y, w, h)),
            Width = Math.Min(300, w * 3), MaxHeight = 105, Stretch = Stretch.Uniform };
        var tip = new System.Windows.Controls.Primitives.Popup { PlacementTarget = ReviewNext,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, Child = crop, IsHitTestVisible = false, StaysOpen = true };
        HideWordTip();
        _wordTip = tip;
        tip.IsOpen = true;
    }

    private System.Windows.Controls.Primitives.Popup? _wordTip;
    private void HideWordTip()
    {
        if (_wordTip == null) return;
        _wordTip.IsOpen = false;
        _wordTip = null;
    }

    private void TextTools_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        CleanText.IsEnabled = TranslateText.IsEnabled = CopyButton.IsEnabled;
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    internal void OpenActions() => Commands_Click(this, new RoutedEventArgs());

    private void Commands_Click(object sender, RoutedEventArgs e)
    {
        if (_image == null || ResultBox.IsReadOnly) return;
        var text = ActionText().Trim();
        var actions = new List<(string Label, Action Run)>();
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^[^\s@]+@[^\s@]+\.[^\s@]+$", System.Text.RegularExpressions.RegexOptions.NonBacktracking))
            actions.Add((L("Copy email address"), () => ClipboardWriter.SetText(text)));
        if (TryGetWebUri(text, out var url))
            actions.Add((L("Copy link"), () => ClipboardWriter.SetText(url.AbsoluteUri)));
        if (!PrivateMode && text.Length is > 3 and < 260 && char.IsAsciiLetter(text[0]) &&
            text[1] == ':' && text[2] == '\\' && !text.Contains('"') && !text.Any(char.IsControl))
        {
            try
            {
                var file = System.IO.Path.GetFullPath(text);
                if (new System.IO.DriveInfo(file[..3]).DriveType == System.IO.DriveType.Fixed && System.IO.File.Exists(file))
                    actions.Add((L("Show in folder"), () =>
                    {
                        var info = new System.Diagnostics.ProcessStartInfo("explorer.exe") { UseShellExecute = false };
                        info.ArgumentList.Add("/select,");
                        info.ArgumentList.Add(file);
                        System.Diagnostics.Process.Start(info);
                    }));
            }
            catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or NotSupportedException) { }
        }
        if (_words.Any(w => w.Confidence < 85))
            actions.Add((L("Next uncertain word (F8)"), () => Next_Click(this, e)));
        if (text.Contains('\n')) actions.Add((L("Clean line breaks"), () => Clean_Click(this, e)));
        if (text.Length > 0)
        {
            actions.Add((L("Copy"), () => Copy_Click(this, e)));
            actions.Add((L("Translate text"), () => Translate_Click(this, e)));
        }
        actions.Add((L("Review masks"), () => ReviewMasks_Click(this, e)));
        if (_words.Count > 0) actions.Add((L("Edit table"), () => Table_Click(this, e)));
        actions.Add((L("Local assistant"), () => Assistant_Click(this, e)));
        actions.Add((L("Export studio"), () => new ExportWindow([_image], PrivateMode) { Owner = Window.GetWindow(this) }.ShowDialog()));
        try { CommandWindow.Choose(Window.GetWindow(this), actions); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private void Assistant_Click(object sender, RoutedEventArgs e)
    {
        if (_image is not null) new AssistantWindow(ActionText(), _image) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Translate_Click(object sender, RoutedEventArgs e) =>
        new TranslationWindow(ActionText(), PrivateMode, _image, _words) { Owner = Window.GetWindow(this) }.ShowDialog();

    private void Clean_Click(object sender, RoutedEventArgs e)
    {
        if (ResultBox.IsReadOnly) return;
        if (ResultBox.SelectionLength == 0) ResultBox.SelectAll();
        ResultBox.SelectedText = RecognitionTools.CleanParagraphs(ResultBox.SelectedText);
        ResultBox.Focus();
    }

    private void SaveMasked_Click(object sender, RoutedEventArgs e)
    {
        if (ReviewImage.Source is not BitmapSource image || _masks.Count == 0 || _drag != null) return;
        var dialog = new SaveFileDialog { FileName = "SnapAnchor-masked.png", Filter = "PNG|*.png", DefaultExt = ".png" };
        try
        {
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            CaptureService.SavePng(RecognitionTools.Mask(image, _masks), dialog.FileName);
            MaskHint.Text = L("Saved");
        }
        catch (Exception ex) { MaskHint.Text = ex.Message; }
    }
}
