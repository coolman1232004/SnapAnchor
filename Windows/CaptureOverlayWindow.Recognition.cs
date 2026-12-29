using Microsoft.Win32;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using SnapAnchor.Services;
using SnapAnchor.Models;
using SnapAnchor.Controls;
using Forms = System.Windows.Forms;


namespace SnapAnchor.Windows;

public partial class CaptureOverlayWindow
{
    private async Task RunLongCaptureAsync()
    {
        if (IsPrivate || _longCaptureRunning || !EnsureSelection()) return;
        _longCaptureRunning = true;
        CaptureRecognition.CancelCurrent();
        var pixelRegion = SelectedPixelRegion();
        var virtualBounds = DisplayTopologyService.VirtualBoundsPixels();
        var screenRegion = new Rect(
            virtualBounds.Left + pixelRegion.X,
            virtualBounds.Top + pixelRegion.Y,
            pixelRegion.Width,
            pixelRegion.Height);
        var centerX = (int)Math.Round(screenRegion.X + screenRegion.Width / 2);
        var centerY = (int)Math.Round(screenRegion.Y + screenRegion.Height / 2);
        var originalCursor = Forms.Cursor.Position;
        var scrollPoint = new NativeMethods.NativePoint { X = centerX, Y = centerY };
        var scrollTarget = IntPtr.Zero;
        LongCaptureProgressWindow? progressWindow = null;
        var stopRequested = false;

        try
        {
            Hide();
            await Task.Delay(220);
            NativeMethods.SetCursorPos(centerX, centerY);
            scrollTarget = NativeMethods.WindowFromPoint(scrollPoint);
            if (scrollTarget != IntPtr.Zero)
            {
                var root = NativeMethods.GetAncestor(scrollTarget, NativeMethods.GaRoot);
                NativeMethods.SetForegroundWindow(root == IntPtr.Zero ? scrollTarget : root);
            }
            await Task.Delay(140);
            progressWindow = new LongCaptureProgressWindow(new Point(centerX, centerY));
            progressWindow.StopRequested += (_, _) => Volatile.Write(ref stopRequested, true);
            progressWindow.Show();
            var progress = new Progress<ScrollingCaptureProgress>(item => progressWindow?.Report(item));
            using var parts = new CaptureParts();
            var result = await ScrollingCaptureService.CaptureAsync(
                screenRegion,
                _settings,
                parts,
                scrollTarget,
                scrollPoint,
                progress: progress,
                stopRequested: () => Volatile.Read(ref stopRequested));
            progressWindow.Close();
            progressWindow = null;
            NativeMethods.SetCursorPos(originalCursor.X, originalCursor.Y);
            if (result.FrameCount <= 1 && !result.Cancelled)
                throw new InvalidOperationException(L("The selected content did not scroll. Place the pointer over a scrollable page and try again."));
            if (parts.Count > 0)
            {
                await Task.Run(() => parts.Append(result.Image));
                if (!await SaveLongCapturePartsAsync(parts, result)) { Show(); Activate(); return; }
                Close();
                return;
            }
            if (result.Strips is { Count: > 0 })
            {
                var review = new JoinReviewWindow(result);
                if (review.ShowDialog() != true) { Show(); Activate(); return; }
                result = result with { Image = review.Result };
            }
            ClipboardWriter.SetImage(result.Image);
            var record = await HistoryService.AddAsync(result.Image, sourceKind: "Scrolling");
            var pin = new PinnedImageWindow(result.Image, historyRecordId: record.Id);
            pin.Show();
            Close();
            System.Media.SystemSounds.Asterisk.Play();
        }
        catch (OperationCanceledException)
        {
            NativeMethods.SetCursorPos(originalCursor.X, originalCursor.Y);
            Show(); Activate();
        }
        catch (Exception ex)
        {
            NativeMethods.SetCursorPos(originalCursor.X, originalCursor.Y);
            Show(); Activate();
            MessageBox.Show(this, ex.Message, L("Long screenshot failed"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            progressWindow?.Close();
            _longCaptureRunning = false;
        }
    }

    private static async Task<bool> SaveLongCapturePartsAsync(CaptureParts parts, ScrollingCaptureResult result)
    {
        var title = L("SnapAnchor long capture");
        var summary = LocalizationService.Format("{0} frames · {1}", result.FrameCount, L(result.StopReason));
        var hint = LocalizationService.Format("This capture spans {0} PNG files. Choose a folder to save all parts in order. Cancel discards them.", parts.Count);
        if (MessageBox.Show(summary + "\n\n" + hint, title, MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK)
            return false;
        while (true)
        {
            var folder = new OpenFolderDialog { Title = L("Save all capture parts") };
            if (folder.ShowDialog() != true)
            {
                if (MessageBox.Show(L("Discard all captured parts?"), title, MessageBoxButton.YesNo, MessageBoxImage.Question,
                        MessageBoxResult.No) == MessageBoxResult.Yes) return false;
                continue;
            }
            string[] files;
            try { files = await Task.Run(() => parts.Save(folder.FolderName)); }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
                continue;
            }
            var message = LocalizationService.Format("Saved {0} PNG files in {1}", files.Length, Path.GetDirectoryName(files[0]));
            try
            {
                var paths = new System.Collections.Specialized.StringCollection();
                paths.AddRange(files);
                ClipboardWriter.SetFileDropList(paths);
            }
            catch (Exception ex) { message += "\n" + ex.Message; }
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
    }

    private void ShowOcrPanel()
    {
        ActionBar.Visibility = SelectionHandles.Visibility = SizeBadge.Visibility = Visibility.Collapsed;
        _colorMagnifier.Visibility = ShortcutHints.Visibility = CrossHorizontal.Visibility = CrossVertical.Visibility = Visibility.Collapsed;
        if (_annotationMode)
        {
            CaptureInlineEditor.SetCapturePropertiesToolbarVisible(false);
            CaptureInlineEditor.IsHitTestVisible = false;
        }
        OcrPanel.Visibility = Visibility.Visible;
        Cursor = Cursors.Arrow;
        PositionFloatingPanels();
        CaptureRecognition.Focus();
    }

    private bool _copyNextResult;
    private Int32Rect _recognizedRegion;
    private readonly SemaphoreSlim _ocrStoreGate = new(1, 1);
    private int _ocrSession;

    private async Task RunCaptureOcrAsync(bool copyWhenDone)
    {
        if (!EnsureSelection()) return;
        if (_editZoom > 1) SetEditZoom(1);
        ShowOcrPanel();
        _copyNextResult = copyWhenDone;
        var area = _ocrAreaSelection.Width >= 3 && _ocrAreaSelection.Height >= 3 ? _ocrAreaSelection : _selection;
        _recognizedRegion = PixelRegion(area);
        await CaptureRecognition.LoadImageAsync(CaptureService.Crop(_screen, _recognizedRegion));
    }

    private async void CaptureRecognitionCompleted(object? sender, RecognitionCompletedEventArgs e)
    {
        var result = e.Result;
        var copy = _copyNextResult || CaptureRecognition.AutoCopyEnabled;
        _copyNextResult = false;
        if (!result.HasContent) return;
        if (copy) CaptureRecognition.CopyText(RecognitionControl.FormatResult(result));
        if (IsPrivate) return;

        var region = _recognizedRegion;
        var session = _ocrSession;
        await _ocrStoreGate.WaitAsync();
        try
        {
            if (session != _ocrSession) return;
            var id = _ocrHistoryRecordId ?? (await HistoryService.AddAsync(CaptureService.Crop(_screen, region), region, _screen, "OCR")).Id;
            if (session == _ocrSession) _ocrHistoryRecordId = id;
            await PersistenceQueue.Run(() => HistoryService.UpdateRecognition(id, result.Text, result.BarcodeText, result.BarcodeFormat));
        }
        catch (Exception ex) { DiagnosticsService.Log("ocr-history", "Unable to store recognition.", ex); }
        finally { _ocrStoreGate.Release(); }
    }

    private void SelectOcrArea_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSelection()) return;
        CaptureRecognition.CancelCurrent();
        OcrPanel.Visibility = Visibility.Collapsed;
        _ocrSession++;
        _ocrHistoryRecordId = null;
        _ocrAreaSelectionMode = true;
        _ocrAreaDragging = false;
        _ocrAreaSelection = Rect.Empty;
        OcrAreaRect.Visibility = Visibility.Collapsed;
        OcrAreaHint.Visibility = Visibility.Visible;
        SelectionHandles.Visibility = Visibility.Collapsed;
        PositionOcrAreaHint();
        Focus();
        Cursor = Cursors.Cross;
    }

    private void BeginOcrAreaDrag(Point point)
    {
        var clamped = ClampToSelection(point);
        OcrAreaHint.Visibility = Visibility.Collapsed;
        _ocrAreaStart = clamped;
        _ocrAreaSelection = new Rect(clamped, clamped);
        _ocrAreaDragging = true;
        CaptureMouse();
        UpdateOcrAreaRect();
    }

    private void UpdateOcrAreaDrag(Point point)
    {
        var clamped = ClampToSelection(point);
        _ocrAreaSelection = OcrAreaWithin(_selection, _ocrAreaStart, clamped);
        UpdateOcrAreaRect();
    }

    private void FinishOcrAreaDrag(Point point)
    {
        if (!_ocrAreaDragging) return;
        UpdateOcrAreaDrag(point);
        _ocrAreaDragging = false;
        _ocrAreaSelectionMode = false;
        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;
        OcrAreaHint.Visibility = Visibility.Collapsed;
        if (_ocrAreaSelection.Width < 3 || _ocrAreaSelection.Height < 3)
        {
            _ocrAreaSelection = Rect.Empty;
            OcrAreaRect.Visibility = Visibility.Collapsed;
            ShowOcrPanel();
            CaptureRecognition.ShowMessage(L("The recognition area was too small. Select an area and try again."));
            return;
        }
        _ocrHistoryRecordId = null;
        _ = RunCaptureOcrAsync(false);
    }

    internal static Rect OcrAreaWithin(Rect selection, Point start, Point end)
        => Rect.Intersect(new Rect(start, end), selection);

    private Point ClampToSelection(Point point)
        => new(Math.Clamp(point.X, _selection.Left, _selection.Right),
            Math.Clamp(point.Y, _selection.Top, _selection.Bottom));

    private void UpdateOcrAreaRect()
    {
        if (_ocrAreaSelection.IsEmpty) return;
        Canvas.SetLeft(OcrAreaRect, _ocrAreaSelection.Left);
        Canvas.SetTop(OcrAreaRect, _ocrAreaSelection.Top);
        OcrAreaRect.Width = _ocrAreaSelection.Width;
        OcrAreaRect.Height = _ocrAreaSelection.Height;
        OcrAreaRect.Visibility = Visibility.Visible;
    }

    private void PositionOcrAreaHint()
    {
        OcrAreaHint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = OcrAreaHint.DesiredSize.Width;
        var height = OcrAreaHint.DesiredSize.Height;
        var left = Math.Clamp(_selection.Left + (_selection.Width - width) / 2, 8, Math.Max(8, ActualWidth - width - 8));
        var top = Math.Clamp(_selection.Top + 10, 8, Math.Max(8, ActualHeight - height - 8));
        Canvas.SetLeft(OcrAreaHint, left);
        Canvas.SetTop(OcrAreaHint, top);
    }

    private void CancelOcrAreaSelection()
    {
        var wasSelecting = _ocrAreaSelectionMode;
        _ocrAreaSelectionMode = false;
        _ocrAreaDragging = false;
        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;
        OcrAreaHint.Visibility = Visibility.Collapsed;
        _ocrAreaSelection = Rect.Empty;
        OcrAreaRect.Visibility = Visibility.Collapsed;
        if (wasSelecting) ShowOcrPanel();
        else Focus();
    }

    private bool EnsureSelection()
    {
        if (_selection.Width >= 3 && _selection.Height >= 3) return true;
        if (_detectedSelection.Width < 3 || _detectedSelection.Height < 3) return false;
        _selection = _detectedSelection;
        RenderSelection();
        PositionActionBar();
        ActionBar.Visibility = Visibility.Visible;
        return true;
    }

    private void CloseOcr_Click(object sender, RoutedEventArgs e)
    {
        CaptureRecognition.CancelCurrent();
        CancelOcrAreaSelection();
        _ocrAreaSelection = Rect.Empty;
        OcrAreaRect.Visibility = Visibility.Collapsed;
        SelectionHandles.Visibility = _selection.Width >= 3 && _selection.Height >= 3 ? Visibility.Visible : Visibility.Collapsed;
        OcrPanel.Visibility = Visibility.Collapsed;
        _ocrSession++;
        _ocrHistoryRecordId = null;
        Cursor = Cursors.Cross;
        ActionBar.Visibility = Visibility.Visible;
        if (_annotationMode)
        {
            CaptureInlineEditor.IsHitTestVisible = true;
            CaptureInlineEditor.SetCapturePropertiesToolbarVisible(true);
            CaptureInlineEditor.Focus();
        }
        else Focus();
        PositionActionBar();
    }

}
