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
        var point = e.GetPosition(WordMarks);
        foreach (var (offset, word) in _locations)
            if (new Rect(word.X, word.Y, word.Width, word.Height).Contains(point))
            {
                ResultBox.Focus();
                ResultBox.Select(offset, word.Text.Length);
                ResultBox.ScrollToLine(ResultBox.GetLineIndexFromCharacterIndex(offset));
                e.Handled = true;
                break;
            }
    }

    private void TextTools_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        CleanText.IsEnabled = TranslateText.IsEnabled = CopyButton.IsEnabled;
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void Translate_Click(object sender, RoutedEventArgs e) =>
        new TranslationWindow(ActionText(), PrivateMode) { Owner = Window.GetWindow(this) }.ShowDialog();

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
