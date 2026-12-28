using Microsoft.Win32;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using SnapAnchor.Services;
using SnapAnchor.Models;
using SnapAnchor.Controls;
using Forms = System.Windows.Forms;

namespace SnapAnchor.Windows;

public enum CaptureCompletionMode
{
    Interactive,
    CopyOnSelection,
    RecordOnSelection,
    FullScreenDraw,
    ColorPicker,
    Private,
    Continuous
}

public partial class CaptureOverlayWindow : Window
{
    private enum RecordingReviewChoice { KeepFull, SaveTrimmed, Discard }

    internal bool ContinueRequested { get; private set; }
    private bool IsPrivate => _completionMode == CaptureCompletionMode.Private;
    private void FinishOutput(string? feedback = null)
    {
        ContinueRequested = _completionMode == CaptureCompletionMode.Continuous;
        Close();
        if (!ContinueRequested && feedback != null && _settings.ShowSaveNotification)
            CaptureFeedback.ShowStatus(feedback);
    }

    internal bool IsDrawingInline => _completionMode == CaptureCompletionMode.FullScreenDraw && _annotationMode;
    internal Rect CurrentSelection => _selection;

    private readonly BitmapSource _screen;
    private readonly AppSettings _settings;
    private readonly CaptureCompletionMode _completionMode;
    private readonly CaptureOptions _options;
    private System.Windows.Point _start;
    private Rect _selection;
    private Rect _detectedSelection;
    private Rect _pressTarget;
    private bool _movingSelection;
    private bool _dragging;
    private bool _resizing;
    private string _resizeHandle = string.Empty;
    private Point _resizeStart;
    private Rect _resizeStartRect;
    private IReadOnlyList<DetectedScreenRegion> _detectionCandidates = [];
    private int _detectionIndex;
    private bool _detectElements;
    private string? _ocrHistoryRecordId;
    private bool _ocrAreaSelectionMode;
    private bool _ocrAreaDragging;
    private Point _ocrAreaStart;
    private Rect _ocrAreaSelection;
    private bool _initialized;
    private bool _longCaptureRunning;
    private bool _recordingRunning;
    private bool _recordingPaused;
    private bool _recordingStopRequested;
    private CancellationTokenSource? _recordingCancellation;
    private AdvancedRecordingSession? _advancedRecording;
    private bool _recordingReviewRunning;
    private bool _recordingPreviewPlaying;
    private bool _recordingReviewDragging;
    private bool _recordingReviewPositioned;
    private Point _recordingReviewDragStart;
    private Point _recordingReviewStart;
    private TaskCompletionSource<RecordingReviewChoice>? _recordingReviewChoice;
    private IntPtr _recordingTargetWindow;
    private IntPtr _overlayHandle;
    private readonly Stopwatch _detectionClock = Stopwatch.StartNew();
    private Point _lastDetectionOverlayPoint = new(double.NaN, double.NaN);
    private Point _lastDetectionScreenPoint = new(double.NaN, double.NaN);
    private bool _annotationMode;
    private string? _annotationHistoryRecordId;
    private IReadOnlyList<AnnotationItem>? _annotationResizeItems;
    private Int32Rect _annotationResizePixelRegion;
    private readonly IReadOnlyList<CaptureRegion> _regionHistory;
    private int _regionHistoryIndex = -1;
    private readonly ColorMagnifierControl _colorMagnifier = new();
    private bool _colorMagnifierUseHex;
    private bool _colorPickerMode;

    public CaptureOverlayWindow(BitmapSource screen, CaptureCompletionMode completionMode = CaptureCompletionMode.Interactive, CaptureOptions? options = null)
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        _screen = screen;
        var layout = HistoryService.DisplayLayout();
        _regionHistory = HistoryService.RecentRegions().Where(r => HistoryService.CanRepeat(r, layout, screen.PixelWidth, screen.PixelHeight)).ToList();
        _settings = SettingsService.Load();
        ToolbarThemeService.ApplyTo(Resources, _settings.ToolbarSizeMode);
        _completionMode = completionMode;
        if (IsPrivate || completionMode == CaptureCompletionMode.Continuous)
        {
            ModeBadge.Visibility = Visibility.Visible;
            ModeBadge.Text = IsPrivate ? L("Private") : L("Continuous");
            ModeBadge.ToolTip = IsPrivate ? L("No capture history or auto-save") : L("Copy, save or pin to continue. Esc stops.");
        }
        ApplyCaptureAnnotationToolbarConfiguration(_settings.AnnotationToolbarOrder, _settings.AnnotationToolbarEnabled);
        ApplyCaptureToolbarConfiguration(_settings.CaptureToolbarOrder, _settings.CaptureToolbarEnabled);
        _options = options ?? new CaptureOptions();
        _colorPickerMode = completionMode == CaptureCompletionMode.ColorPicker;
        // Window-first by default for smooth multi-monitor hover; optional UI refine.
        _detectElements = _settings.DetectUiElements;
        _colorMagnifierUseHex = _settings.ColorMagnifierUseHex;
        _colorMagnifier.SetUseHex(_colorMagnifierUseHex);
        Panel.SetZIndex(_colorMagnifier, 3700);
        OverlayCanvas.Children.Add(_colorMagnifier);
        ScreenImage.Source = screen;
        CaptureInlineEditor.Applied += ApplyCaptureAnnotation;
        CaptureInlineEditor.DocumentStored += StoreCaptureAnnotation;
        CaptureInlineEditor.Cancelled += (_, _) => Close();
        CaptureInlineEditor.HistoryChanged += (_, _) => UpdateCaptureAnnotationHistoryButtons();
        CaptureInlineEditor.CaptureToolbarLayoutChanged += (_, _) =>
        {
            if (!_annotationMode) return;
            SetCaptureAnnotationActiveTool(CaptureInlineEditor.ActiveTool);
            PositionActionBar();
        };
        SelectionRect.StrokeThickness = _settings.CaptureBorderWidth;
        var selectionColor = _settings.CaptureBorderColor.Equals("#63E6BE", StringComparison.OrdinalIgnoreCase) ? "#3388FF" : _settings.CaptureBorderColor;
        TrySetBrush(SelectionRect, System.Windows.Shapes.Shape.StrokeProperty, selectionColor);
        TrySetBrush(MaskLayer, System.Windows.Shapes.Shape.FillProperty, _settings.CaptureMaskColor);
        foreach (var mask in new[] { MaskTop, MaskLeft, MaskRight, MaskBottom })
            TrySetBrush(mask, System.Windows.Shapes.Shape.FillProperty, _settings.CaptureMaskColor);
        CrossHorizontal.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        CrossVertical.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        SourceInitialized += (_, _) => FitToVirtualScreenPixels();
        CaptureRecognition.ConfigureCapture(_settings.OcrAutoCopy, IsPrivate);
        CaptureRecognition.AreaRequested += SelectOcrArea_Click;
        CaptureRecognition.Cancelled += (_, _) => CloseOcr_Click(this, new RoutedEventArgs());
        CaptureRecognition.RecognitionCompleted += CaptureRecognitionCompleted;
        ShortcutHints.Visibility = CaptureHintsVisibility;
        var detectionOn = _settings.ShowElementDetection != false;
        DetectionWheelHint.Visibility = detectionOn && _detectElements ? Visibility.Visible : Visibility.Collapsed;
        DetectionTabHint.Visibility = detectionOn ? Visibility.Visible : Visibility.Collapsed;
        DetectionModeText.Visibility = detectionOn ? Visibility.Visible : Visibility.Collapsed;
        if (detectionOn)
            DetectionModeText.Text = $"{L("Mode")}: {L(_detectElements ? "UI element" : "Window")}";
        Loaded += (_, _) =>
        {
            _overlayHandle = new WindowInteropHelper(this).Handle;
            NativeMethods.SetWindowDisplayAffinity(_overlayHandle, NativeMethods.WdaExcludeFromCapture);
            _initialized = true;
            UpdateCaptureOverflow(null);
            // Window rectangles only (milliseconds). UI Automation elements are
            // loaded lazily per hovered window — never a full-desktop tree walk.
            if (_settings.ShowElementDetection != false && !_colorPickerMode)
            {
                try { ElementDetectionService.RebuildWindowCache(_overlayHandle); }
                catch { /* detection remains best-effort */ }
            }
            PositionFloatingPanels();
            AccessibilityService.ApplyToolbar(ActionBar);
            Focus();
            if (_completionMode == CaptureCompletionMode.FullScreenDraw)
                Dispatcher.BeginInvoke(InitializeFullScreenDrawing);
            if (_colorPickerMode)
                Dispatcher.BeginInvoke(() =>
                {
                    ShortcutHints.Visibility = Visibility.Collapsed;
                    ActionBar.Visibility = Visibility.Collapsed;
                    ClearDetectionHighlight();
                    UpdateColorMagnifier(Mouse.GetPosition(OverlayCanvas));
                });
            else if (_settings.ShowElementDetection != false)
                Dispatcher.BeginInvoke(DispatcherPriority.Background,
                    () => UpdateDetectedRegion(Mouse.GetPosition(OverlayCanvas)));
        };
        Closed += (_, _) =>
        {
            CaptureRecognition.CancelCurrent();
            _recordingCancellation?.Cancel();
        };
    }

    private List<Button> _drawingButtons = [];
    private List<Button> _outputButtons = [];

    internal void ApplyCaptureToolbarConfiguration(IEnumerable<string>? order, IEnumerable<string>? enabled)
    {
        var actions = CaptureToolbarCatalog.NormalizeEnabled(enabled);
        if (IsPrivate)
        {
            actions.RemoveAll(key => key.ToUpperInvariant() is "PIN" or "PINTHUMBNAIL" or "RECORD" or "LONGCAPTURE" or "QUICKSAVE");
            if (!actions.Contains("Copy")) actions.Add("Copy");
        }
        _outputButtons = ArrangeButtons(CaptureActionPanel, CaptureToolbarCatalog.NormalizeOrder(order), actions);
        UpdateCaptureOverflow(null);
    }

    internal void ApplyCaptureAnnotationToolbarConfiguration(IEnumerable<string>? order, IEnumerable<string>? enabled)
    {
        _drawingButtons = ArrangeButtons(CaptureAnnotationToolPanel, AnnotationToolbarCatalog.NormalizeOrder(order),
            AnnotationToolbarCatalog.NormalizeEnabled(enabled));
        UpdateCaptureOverflow(null);
    }

    private static List<Button> ArrangeButtons(Panel panel, List<string> order, List<string> enabled)
    {
        var buttons = panel.Children.OfType<Button>()
            .ToDictionary(button => (string)button.Tag, StringComparer.OrdinalIgnoreCase);
        var configured = new List<Button>();
        panel.Children.Clear();
        foreach (var key in order)
        {
            if (!buttons.TryGetValue(key, out var button)) continue;
            button.Visibility = Visibility.Collapsed;
            panel.Children.Add(button);
            if (enabled.Contains(key, StringComparer.OrdinalIgnoreCase)) configured.Add(button);
        }
        return configured;
    }

    private void UpdateCaptureOverflow(string? activeTool)
    {
        // Keep the user's ordering. Only the factory layout has a curated shortlist.
        var compact = !_settings.ShowAllCaptureTools && ActualWidth is > 0 and < 620;
        ShowPrimary(_drawingButtons, compact ? 3 : 6, AnnotationToolbarCatalog.DefaultOrder,
            ["Rectangle", "Arrow", "Pencil", "Marker", "Blur", "Text"], activeTool);
        ShowPrimary(_outputButtons, compact ? 3 : 5, CaptureToolbarCatalog.DefaultOrder,
            compact ? ["Cancel", "Copy", "OCR"] : ["Cancel", "Pin", "Save", "Copy", "OCR"], null);
        MoreCaptureToolsButton.Visibility = _drawingButtons.Concat(_outputButtons).Any(b => b.Visibility == Visibility.Collapsed)
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowPrimary(List<Button> buttons, int limit, string[] defaultOrder, string[] favourites, string? active)
    {
        var primary = buttons.Take(limit).ToList();
        if (!_settings.ShowAllCaptureTools && buttons.Count > limit)
        {
            var panel = (Panel)buttons[0].Parent;
            if (panel.Children.OfType<Button>().Select(b => (string)b.Tag).SequenceEqual(defaultOrder))
                primary = buttons.OrderByDescending(b => favourites.Contains((string)b.Tag)).Take(limit).ToList();
            // Reserve one visible slot for the current tool, including keyboard selections.
            var selected = buttons.Find(b => string.Equals((string)b.Tag, active, StringComparison.OrdinalIgnoreCase));
            if (selected != null && !primary.Contains(selected)) primary[^1] = selected;
        }
        foreach (var button in buttons)
            button.Visibility = _settings.ShowAllCaptureTools || primary.Contains(button) ? Visibility.Visible : Visibility.Collapsed;
    }

    private ContextMenu BuildCaptureMenu() => CreateMenu(false);

    private ContextMenu CreateMenu(bool quick)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = MoreCaptureToolsButton,
            Placement = Canvas.GetTop(ActionBar) < _selection.Top
                ? System.Windows.Controls.Primitives.PlacementMode.Top
                : System.Windows.Controls.Primitives.PlacementMode.Bottom
        };
        if (!SystemParameters.HighContrast) menu.SetResourceReference(StyleProperty, "CaptureContextMenu");
        if (quick)
        {
            menu.PlacementTarget = this;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        }
        foreach (var group in quick ? new[] { _outputButtons } : new[] { _drawingButtons, _outputButtons })
        {
            var first = true;
            foreach (var button in group.Where(b => quick ? (string)b.Tag is "Copy" or "Save" or "Pin" or "OCR" : b.Visibility == Visibility.Collapsed))
            {
                if (first && menu.Items.Count > 0) menu.Items.Add(new Separator());
                first = false;
                var item = new MenuItem { Header = button.ToolTip, Tag = button.Tag, IsEnabled = button.IsEnabled };
                if (button.Content is System.Windows.Shapes.Path icon)
                    item.Icon = ToolbarThemeService.MenuIcon(icon.Data, icon.StrokeThickness == 0);
                item.Click += (_, _) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                menu.Items.Add(item);
            }
        }
        if (quick && _drawingButtons.Count > 0 && _completionMode != CaptureCompletionMode.FullScreenDraw)
        {
            if (menu.Items.Count > 0) menu.Items.Add(new Separator());
            var viewport = ToolbarViewport();
            var zoom = new MenuItem { Header = L("Enlarge for annotation"), InputGestureText = L("Ctrl + wheel"), IsChecked = _editZoom > 1,
                IsEnabled = _editZoom > 1 || (_selection.Width < viewport.Width - 32 && _selection.Height < viewport.Height - 230) };
            zoom.Click += (_, _) => SetEditZoom(_editZoom > 1 ? 1 : 3);
            menu.Items.Add(zoom);
        }
        if (quick)
        {
            var quickActions = new MenuItem { Header = L("Quick actions"), InputGestureText = "Ctrl+K" };
            quickActions.Click += (_, _) => OpenQuickActions();
            menu.Items.Add(quickActions);
            var studio = new MenuItem { Header = L("Export studio"), InputGestureText = "Ctrl+Shift+E" };
            studio.Click += (_, _) => OpenStudio();
            menu.Items.Add(studio);
        }
        return menu;
    }

    private async void OpenQuickActions()
    {
        if (!EnsureSelection() || _captureActionRunning) return;
        try
        {
            if (_editZoom > 1) SetEditZoom(1);
            var snapshot = _annotationMode ? CaptureInlineEditor.SnapshotDocument().FlattenedImage : SelectedImage();
            ShowOcrPanel();
            _copyNextResult = false;
            _recognizedRegion = SelectedPixelRegion();
            var stamp = ++_ocrSession;
            _ocrHistoryRecordId = null;
            await CaptureRecognition.LoadImageAsync(snapshot, null, quickActions: true);
            if (IsVisible && stamp == _ocrSession && OcrPanel.Visibility == Visibility.Visible)
                CaptureRecognition.OpenActions();
        }
        catch (Exception ex) { if (IsVisible) CaptureRecognition.ShowMessage(ex.Message); }
    }

    private async void OpenStudio()
    {
        if (!EnsureSelection()) return;
        await RunCaptureActionAsync(() =>
        {
            var image = _annotationMode ? CaptureInlineEditor.SnapshotDocument().FlattenedImage : SelectedImage();
            var dialog = new ExportWindow([image], IsPrivate) { Owner = this };
            dialog.ShowDialog();
            if (dialog.Completed) FinishOutput();
            return Task.CompletedTask;
        });
    }

    private void MoreCaptureTools_Click(object sender, RoutedEventArgs e) => BuildCaptureMenu().IsOpen = true;

    private Visibility CaptureHintsVisibility => _settings.ShowCaptureHints ? Visibility.Visible : Visibility.Collapsed;

    private void InitializeFullScreenDrawing()
    {
        if (!IsVisible || ActualWidth < 1 || ActualHeight < 1) return;
        _selection = new Rect(0, 0, ActualWidth, ActualHeight);
        RenderSelection();
        BeginInlineAnnotation();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_ocrAreaSelectionMode)
        {
            BeginOcrAreaDrag(e.GetPosition(OverlayCanvas));
            e.Handled = true;
            return;
        }
        if (_annotationMode || _captureActionRunning || _dragging || _movingSelection || _resizing) return;
        if (_colorPickerMode)
        {
            _lastMagnifierTick = 0;
            UpdateColorMagnifier(e.GetPosition(OverlayCanvas));
            _colorMagnifier.TryCopyColor();
            e.Handled = true;
            return;
        }
        if (_recordingRunning || ActionBar.IsMouseOver || OcrPanel.IsMouseOver || RecordingBar.IsMouseOver || RecordingReviewPanel.IsMouseOver || e.OriginalSource is System.Windows.Controls.Button) return;
        if (OcrPanel.Visibility == Visibility.Visible)
        {
            CloseOcr_Click(this, e);
            e.Handled = true;
            return;
        }
        StartSelection(e.GetPosition(OverlayCanvas));
    }

    private void StartSelection(Point point)
    {
        _start = point;
        _pressTarget = _detectedSelection.Contains(point) ? _detectedSelection : Rect.Empty;
        ShortcutHints.Visibility = Visibility.Collapsed;
        if (_selection.Width >= 3 && _selection.Height >= 3 && _selection.Contains(point))
        {
            _movingSelection = true;
            _resizeStartRect = _selection;
            ActionBar.Visibility = Visibility.Collapsed;
            CaptureMouse();
            return;
        }
        CrossHorizontal.Visibility = CrossVertical.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        _ocrAreaSelection = Rect.Empty;
        _ocrHistoryRecordId = null;
        _dragging = true;
        _selection = new Rect(_start, _start);
        SelectionRect.Visibility = Visibility.Visible;
        SizeBadge.Visibility = _settings.ShowCaptureSize ? Visibility.Visible : Visibility.Collapsed;
        ActionBar.Visibility = Visibility.Collapsed;
        SelectionHandles.Visibility = Visibility.Collapsed;
        ClearDetectionHighlight();
        CaptureMouse();
        UpdateSelection(point);
    }

    private void MoveSelection(Point point)
    {
        var delta = point - _start;
        _selection = new Rect(
            Math.Clamp(_resizeStartRect.X + delta.X, 0, Math.Max(0, ActualWidth - _resizeStartRect.Width)),
            Math.Clamp(_resizeStartRect.Y + delta.Y, 0, Math.Max(0, ActualHeight - _resizeStartRect.Height)),
            _resizeStartRect.Width, _resizeStartRect.Height);
        RenderSelection();
    }

    private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var point = e.GetPosition(OverlayCanvas);
        if (_movingSelection) { MoveSelection(point); return; }
        if (_ocrAreaSelectionMode)
        {
            if (_ocrAreaDragging) UpdateOcrAreaDrag(point);
            return;
        }
        if (_annotationMode)
        {
            if (_resizing) UpdateResize(point);
            return;
        }
        if (OcrPanel.Visibility == Visibility.Visible || _recordingRunning) return;
        if (!_resizing && !_dragging && ActionBar.Visibility == Visibility.Visible)
        {
            Cursor = _selection.Contains(point) ? Cursors.SizeAll : Cursors.Cross;
            return;
        }
        if (_settings.ShowCrossLines)
        {
            CrossHorizontal.X1 = 0;
            CrossHorizontal.X2 = ActualWidth;
            CrossHorizontal.Y1 = CrossHorizontal.Y2 = point.Y;
            CrossVertical.Y1 = 0;
            CrossVertical.Y2 = ActualHeight;
            CrossVertical.X1 = CrossVertical.X2 = point.X;
        }
        UpdateColorMagnifier(point);
        if (_colorPickerMode)
            return;
        if (_resizing)
            UpdateResize(point);
        else if (_dragging)
            UpdateSelection(point);
        else if (_settings.ShowElementDetection != false && _selection.Width < 3 && _selection.Height < 3)
        {
            UpdateDetectedRegion(point);
        }
        else if (_selection.Width >= 3 || _settings.ShowElementDetection == false)
        {
            ClearDetectionHighlight();
        }
    }

    private bool ColorMagnifierEnabled =>
        _settings.EnableColorMagnifier || _colorPickerMode;

    private long _lastMagnifierTick;

    private void UpdateColorMagnifier(Point overlayPoint)
    {
        if (!ColorMagnifierEnabled || _annotationMode || _recordingRunning || _ocrAreaSelectionMode || ActionBar.Visibility == Visibility.Visible)
        {
            _colorMagnifier.Visibility = Visibility.Collapsed;
            return;
        }

        // Pixel sampling is expensive; keep it light so detection stays smooth.
        var now = Environment.TickCount64;
        var minInterval = _settings.ShowElementDetection != false ? 48 : 28;
        if (now - _lastMagnifierTick < minInterval && _colorMagnifier.Visibility == Visibility.Visible)
        {
            PlaceColorMagnifier(overlayPoint);
            return;
        }
        _lastMagnifierTick = now;

        _colorMagnifier.UpdateFromCapture(_screen, overlayPoint, ActualWidth, ActualHeight);
        _colorMagnifier.Visibility = Visibility.Visible;
        PlaceColorMagnifier(overlayPoint);
    }

    private void PlaceColorMagnifier(Point overlayPoint)
    {
        _colorMagnifier.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _colorMagnifier.DesiredSize;
        var left = overlayPoint.X + 22;
        var top = overlayPoint.Y + 22;
        if (left + size.Width > ActualWidth - 8)
            left = overlayPoint.X - size.Width - 16;
        if (top + size.Height > ActualHeight - 8)
            top = overlayPoint.Y - size.Height - 16;
        left = Math.Clamp(left, 8, Math.Max(8, ActualWidth - size.Width - 8));
        top = Math.Clamp(top, 8, Math.Max(8, ActualHeight - size.Height - 8));
        Canvas.SetLeft(_colorMagnifier, left);
        Canvas.SetTop(_colorMagnifier, top);
    }

    private void PersistColorMagnifierFormat()
    {
        if (_settings.ColorMagnifierUseHex == _colorMagnifierUseHex) return;
        _settings.ColorMagnifierUseHex = _colorMagnifierUseHex;
        try { SettingsService.Save(_settings); } catch { /* non-fatal */ }
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_movingSelection)
        {
            MoveSelection(e.GetPosition(OverlayCanvas));
            _movingSelection = false;
            ReleaseMouseCapture();
            ActionBar.Visibility = Visibility.Visible;
            PositionActionBar();
            e.Handled = true;
            return;
        }
        if (_annotationMode && !_ocrAreaSelectionMode)
        {
            if (_resizing)
            {
                _resizing = false;
                ReleaseMouseCapture();
                RefreshInlineAnnotationAfterResize();
                SetResizeToolbarsVisible(true);
                PositionActionBar();
                e.Handled = true;
            }
            return;
        }
        if (_ocrAreaSelectionMode)
        {
            FinishOcrAreaDrag(e.GetPosition(OverlayCanvas));
            e.Handled = true;
            return;
        }
        if (_resizing)
        {
            _resizing = false;
            ReleaseMouseCapture();
            RenderSelection();
            SetResizeToolbarsVisible(true);
            PositionActionBar();
            e.Handled = true;
            return;
        }
        if (!_dragging) return;
        FinishSelection(e.GetPosition(OverlayCanvas));
    }

    private void FinishSelection(Point point)
    {
        _dragging = false;
        ReleaseMouseCapture();
        UpdateSelection(point);
        if (_selection.Width < 3 || _selection.Height < 3)
        {
            if (_pressTarget.Width >= 3 && _pressTarget.Height >= 3 &&
                Math.Abs(point.X - _start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(point.Y - _start.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                _selection = _pressTarget;
                RenderSelection();
            }
            else
            {
                ResetSelection();
                return;
            }
        }

        if (_completionMode == CaptureCompletionMode.CopyOnSelection)
        {
            CompleteCopy();
            return;
        }
        if (_completionMode == CaptureCompletionMode.RecordOnSelection)
        {
            _ = RunRecordingAsync();
            return;
        }
        ClearDetectionHighlight();
        ActionBar.Visibility = Visibility.Visible;
        PositionActionBar();
    }

    private void UpdateSelection(System.Windows.Point current)
    {
        var width = Math.Abs(current.X - _start.X);
        var height = Math.Abs(current.Y - _start.Y);
        var fixedWidth = _options.FixedWidth > 0 ? _options.FixedWidth * ActualWidth / _screen.PixelWidth : 0;
        var fixedHeight = _options.FixedHeight > 0 ? _options.FixedHeight * ActualHeight / _screen.PixelHeight : 0;
        if (fixedWidth > 0) width = fixedWidth;
        if (fixedHeight > 0) height = fixedHeight;

        if (_options.AspectRatio > 0)
        {
            var displayRatio = _options.AspectRatio * ActualWidth / _screen.PixelWidth / (ActualHeight / _screen.PixelHeight);
            if (fixedWidth > 0 && fixedHeight <= 0)
                height = width / displayRatio;
            else if (fixedHeight > 0 && fixedWidth <= 0)
                width = height * displayRatio;
            else if (fixedWidth <= 0 || fixedHeight <= 0)
            {
                if (height <= 0 || width / height >= displayRatio) height = width / displayRatio;
                else width = height * displayRatio;
            }
        }

        var x = current.X >= _start.X ? _start.X : _start.X - width;
        var y = current.Y >= _start.Y ? _start.Y : _start.Y - height;
        x = Math.Clamp(x, 0, ActualWidth);
        y = Math.Clamp(y, 0, ActualHeight);
        width = Math.Min(width, ActualWidth - x);
        height = Math.Min(height, ActualHeight - y);
        _selection = new Rect(x, y, Math.Max(0, width), Math.Max(0, height));

        RenderSelection();
    }

    private void RenderSelection()
    {
        if (_selection.Width >= 3 && _selection.Height >= 3)
        {
            DetectionRect.Visibility = Visibility.Collapsed;
            _detectedSelection = Rect.Empty;
            _detectionCandidates = [];
        }
        Canvas.SetLeft(SelectionRect, _selection.X);
        Canvas.SetTop(SelectionRect, _selection.Y);
        SelectionRect.Width = _selection.Width;
        SelectionRect.Height = _selection.Height;
        SelectionRect.Visibility = Visibility.Visible;
        SelectionHandles.Visibility = Visibility.Visible;
        PositionSelectionHandles();
        RenderSelectionMask();

        var pixelRegion = SelectedPixelRegion();
        var virtualBounds = DisplayTopologyService.VirtualBoundsPixels();
        SizeText.Text = $"{virtualBounds.Left + pixelRegion.X}, {virtualBounds.Top + pixelRegion.Y}   {pixelRegion.Width} × {pixelRegion.Height} px";
        SizeBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(SizeBadge, Math.Clamp(_selection.X, 4, Math.Max(4, ActualWidth - SizeBadge.DesiredSize.Width - 4)));
        Canvas.SetTop(SizeBadge, Math.Max(4, _selection.Y - SizeBadge.DesiredSize.Height - 9));
    }


    private void RenderSelectionMask() => RenderSpotlightMask(_selection);

    /// <summary>
    /// Dim the full-screen capture everywhere except <paramref name="lit"/>,
    /// so the highlighted region appears at full captured brightness.
    /// </summary>
    private void RenderSpotlightMask(Rect lit)
    {
        MaskLayer.Visibility = Visibility.Collapsed;
        SelectionMask.Visibility = Visibility.Visible;
        SelectionMask.Width = Math.Max(1, ActualWidth);
        SelectionMask.Height = Math.Max(1, ActualHeight);
        var hole = Rect.Intersect(new Rect(0, 0, ActualWidth, ActualHeight), lit);
        if (hole.IsEmpty)
        {
            SetMask(MaskTop, 0, 0, ActualWidth, ActualHeight);
            SetMask(MaskBottom, 0, 0, 0, 0);
            SetMask(MaskLeft, 0, 0, 0, 0);
            SetMask(MaskRight, 0, 0, 0, 0);
            return;
        }

        SetMask(MaskTop, 0, 0, ActualWidth, hole.Top);
        SetMask(MaskBottom, 0, hole.Bottom, ActualWidth, Math.Max(0, ActualHeight - hole.Bottom));
        SetMask(MaskLeft, 0, hole.Top, hole.Left, hole.Height);
        SetMask(MaskRight, hole.Right, hole.Top, Math.Max(0, ActualWidth - hole.Right), hole.Height);
    }

    private static void SetMask(FrameworkElement mask, double left, double top, double width, double height)
    {
        Canvas.SetLeft(mask, left); Canvas.SetTop(mask, top);
        mask.Width = Math.Max(0, width); mask.Height = Math.Max(0, height);
    }

    private static void SetHandle(FrameworkElement handle, double left, double top)
    {
        Canvas.SetLeft(handle, left);
        Canvas.SetTop(handle, top);
    }

    private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string handle } || _captureActionRunning) return;
        if (OcrPanel.Visibility == Visibility.Visible) CloseOcr_Click(this, e);
        if (_annotationMode)
        {
            var document = CaptureInlineEditor.SnapshotDocument();
            _annotationResizeItems = document.Items.Select(item => item.Clone()).ToList();
            _annotationResizePixelRegion = SelectedPixelRegion();
        }
        _resizing = true;
        SizeBadge.Visibility = _settings.ShowCaptureSize ? Visibility.Visible : Visibility.Collapsed;
        _resizeHandle = handle;
        _resizeStart = e.GetPosition(OverlayCanvas);
        _resizeStartRect = _selection;
        SetResizeToolbarsVisible(false);
        CaptureMouse();
        e.Handled = true;
    }

    private void SetResizeToolbarsVisible(bool visible)
    {
        ActionBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_annotationMode)
            CaptureInlineEditor.SetCapturePropertiesToolbarVisible(visible);
    }

    private void RefreshInlineAnnotationAfterResize()
    {
        if (!_annotationMode || _annotationResizeItems is null) return;
        var newPixelRegion = SelectedPixelRegion();
        var shiftedItems = ShiftAnnotationsForRecrop(_annotationResizeItems, _annotationResizePixelRegion, newPixelRegion);
        _annotationResizeItems = null;
        CaptureInlineEditor.LoadImage(SelectedImage(), shiftedItems);
        CaptureInlineEditor.UpdateCaptureOverlayBounds(_selection, new Size(ActualWidth, ActualHeight), _selection);
        SelectionRect.Fill = Brushes.Transparent;
        SelectionRect.Visibility = Visibility.Visible;
        SelectionHandles.Visibility = Visibility.Visible;
        RenderSelection();
        CaptureInlineEditor.Focus();
    }

    internal static IReadOnlyList<AnnotationItem> ShiftAnnotationsForRecrop(
        IEnumerable<AnnotationItem> items, Int32Rect oldPixelRegion, Int32Rect newPixelRegion)
    {
        var offsetX = oldPixelRegion.X - newPixelRegion.X;
        var offsetY = oldPixelRegion.Y - newPixelRegion.Y;
        return items.Select(item =>
        {
            var shifted = item.Clone();
            shifted.X += offsetX;
            shifted.Y += offsetY;
            shifted.Points = shifted.Points.Select(point => new Point(point.X + offsetX, point.Y + offsetY)).ToList();
            return shifted;
        }).ToList();
    }

    private void UpdateResize(Point point)
    {
        var dx = point.X - _resizeStart.X;
        var dy = point.Y - _resizeStart.Y;
        var left = _resizeStartRect.Left;
        var right = _resizeStartRect.Right;
        var top = _resizeStartRect.Top;
        var bottom = _resizeStartRect.Bottom;
        if (_resizeHandle.Contains('W')) left = Math.Clamp(left + dx, 0, right - 3);
        if (_resizeHandle.Contains('E')) right = Math.Clamp(right + dx, left + 3, ActualWidth);
        if (_resizeHandle.Contains('N')) top = Math.Clamp(top + dy, 0, bottom - 3);
        if (_resizeHandle.Contains('S')) bottom = Math.Clamp(bottom + dy, top + 3, ActualHeight);
        _selection = new Rect(left, top, right - left, bottom - top);
        RenderSelection();
    }


    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_initialized) UpdateCaptureOverflow(_annotationMode ? CaptureInlineEditor.ActiveTool : null);
        PositionFloatingPanels();
        if (_recordingRunning || _recordingReviewRunning) PositionRecordingControls();
        if (_annotationMode)
        {
            RefreshZoomSurface();
        }
    }

    private BitmapSource SelectedImage()
        => CaptureService.Crop(_screen, SelectedPixelRegion());


    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        CompleteCopy();
    }

    private void QuickAnnotation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tool }) return;
        if (_annotationMode)
        {
            CaptureInlineEditor.ToggleConfiguredTool(tool);
            SetCaptureAnnotationActiveTool(
                CaptureInlineEditor.ActiveTool.Equals("None", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : CaptureInlineEditor.ActiveTool);
            CaptureInlineEditor.Focus();
            return;
        }
        BeginInlineAnnotation(tool);
    }

    private void Recapture_Click(object sender, RoutedEventArgs e)
    {
        CaptureRecognition.CancelCurrent();
        OcrPanel.Visibility = Visibility.Collapsed;
        _annotationHistoryRecordId = null;
        _ocrHistoryRecordId = null;
        if (_annotationMode)
        {
            _editZoom = 1;
            ZoomBadge.Visibility = Visibility.Collapsed;
            _annotationMode = false;
            CaptureInlineEditor.Visibility = Visibility.Collapsed;
            SetCaptureAnnotationActiveTool(null);
            UpdateCaptureAnnotationHistoryButtons();
        }
        ResetSelection();
        Focus();
    }

    private void BeginInlineAnnotation(string? initialTool = null)
    {
        if (_annotationMode || !EnsureSelection()) return;
        // Measure the property row with the primary bar so both stay outside
        // the capture, including when a tool opens at a monitor edge.
        PositionActionBar();
        var toolbarLeft = Canvas.GetLeft(ActionBar);
        var toolbarTop = Canvas.GetTop(ActionBar);
        _annotationMode = true;
        _colorMagnifier.Visibility = Visibility.Collapsed;
        CaptureRecognition.CancelCurrent();
        OcrPanel.Visibility = Visibility.Collapsed;
        ActionBar.Visibility = Visibility.Visible;
        ActionBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var actionWidth = ActionBar.DesiredSize.Width;
        var actionHeight = ActionBar.DesiredSize.Height;
        Canvas.SetLeft(ActionBar, Math.Clamp(toolbarLeft, 8, Math.Max(8, ActualWidth - actionWidth - 8)));
        Canvas.SetTop(ActionBar, toolbarTop);
        var actionBounds = ActionBarBounds();
        SelectionRect.Fill = Brushes.Transparent;
        SelectionHandles.Visibility = Visibility.Visible;
        SelectionRect.Visibility = Visibility.Visible;
        DetectionRect.Visibility = Visibility.Collapsed;
        SizeBadge.Visibility = Visibility.Collapsed;
        ShortcutHints.Visibility = Visibility.Collapsed;
        CrossHorizontal.Visibility = Visibility.Collapsed;
        CrossVertical.Visibility = Visibility.Collapsed;
        CaptureInlineEditor.Visibility = Visibility.Visible;
        Canvas.SetLeft(CaptureInlineEditor, 0);
        Canvas.SetTop(CaptureInlineEditor, 0);
        // Overflow tools remain enabled in the editor and keep their keyboard shortcuts.
        var captureToolOrder = CaptureAnnotationToolPanel.Children.OfType<Button>().Select(b => (string)b.Tag);
        var captureToolEnabled = _drawingButtons.Select(b => (string)b.Tag).ToList();
        CaptureInlineEditor.ApplyToolbarConfiguration(captureToolOrder, captureToolEnabled);
        CaptureInlineEditor.LoadImage(SelectedImage());
        CaptureInlineEditor.ConfigureCaptureOverlay(_selection, new Size(ActualWidth, ActualHeight), _selection,
            showActions: false, toolbarLeft: actionBounds.Left, toolbarTop: actionBounds.Bottom + 2,
            showPrimaryToolbar: false, allowToolToggleOff: true);
        AccessibilityService.ApplyToolbar(ActionBar);
        AccessibilityService.ApplyToolbar(CaptureInlineEditor);
        UpdateCaptureAnnotationHistoryButtons();
        RenderSelection();
        initialTool ??= captureToolEnabled.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(initialTool))
        {
            CaptureInlineEditor.ActivateConfiguredTool(initialTool);
            SetCaptureAnnotationActiveTool(initialTool);
        }
        PositionActionBar();
        CaptureInlineEditor.Focus();
    }

    private void SetCaptureAnnotationActiveTool(string? activeTool)
    {
        UpdateCaptureOverflow(activeTool);
        foreach (var button in CaptureAnnotationToolPanel.Children.OfType<Button>())
        {
            var isActive = activeTool is not null &&
                string.Equals(button.Tag as string, activeTool, StringComparison.OrdinalIgnoreCase);
            button.Background = isActive
                ? (TryFindResource("ToolbarActiveBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(204, 251, 241)))
                : Brushes.Transparent;
            button.Foreground = isActive
                ? (TryFindResource("ToolbarActiveInkBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(13, 148, 136)))
                : (TryFindResource("ToolbarInkBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(51, 65, 85)));
        }
    }

    private void AnnotationUndo_Click(object sender, RoutedEventArgs e)
    {
        CaptureInlineEditor.UndoForCapture();
        CaptureInlineEditor.Focus();
    }

    private void AnnotationRedo_Click(object sender, RoutedEventArgs e)
    {
        CaptureInlineEditor.RedoForCapture();
        CaptureInlineEditor.Focus();
    }

    private void UpdateCaptureAnnotationHistoryButtons()
    {
        CaptureUndoButton.IsEnabled = _annotationMode && CaptureInlineEditor.CanUndo;
        CaptureRedoButton.IsEnabled = _annotationMode && CaptureInlineEditor.CanRedo;
    }

    private void ExitInlineAnnotation()
    {
        if (!_annotationMode) return;
        if (_completionMode == CaptureCompletionMode.FullScreenDraw)
        {
            Close();
            return;
        }
        _editZoom = 1;
        ZoomBadge.Visibility = Visibility.Collapsed;
        _annotationMode = false;
        CaptureInlineEditor.Visibility = Visibility.Collapsed;
        SetCaptureAnnotationActiveTool(null);
        UpdateCaptureAnnotationHistoryButtons();
        SelectionRect.Fill = new SolidColorBrush(Color.FromArgb(5, 255, 255, 255));
        SelectionRect.Visibility = Visibility.Visible;
        SelectionHandles.Visibility = Visibility.Visible;
        ShortcutHints.Visibility = CaptureHintsVisibility;
        CrossHorizontal.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        CrossVertical.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        ActionBar.Visibility = Visibility.Visible;
        RenderSelection();
        PositionActionBar();
        Focus();
    }

    private readonly SemaphoreSlim _annotationStoreGate = new(1, 1);
    private bool _captureActionRunning;

    private async void StoreCaptureAnnotation(AnnotationAppliedEventArgs document)
        => await RunCaptureActionAsync(() => StoreCaptureAnnotationAsync(document, "Edited"));

    private async Task StoreCaptureAnnotationAsync(AnnotationAppliedEventArgs document, string sourceKind)
    {
        if (IsPrivate) return;
        var region = SelectedPixelRegion();
        await _annotationStoreGate.WaitAsync();
        try
        {
            _annotationHistoryRecordId = await HistoryService.StoreDocumentAsync(_annotationHistoryRecordId,
                document.BaseImage, document.FlattenedImage, document.Items, sourceKind, region, _screen);
        }
        finally { _annotationStoreGate.Release(); }
    }

    private async void ApplyCaptureAnnotation(AnnotationAppliedEventArgs document)
        => await RunCaptureActionAsync(async () =>
        {
            await StoreCaptureAnnotationAsync(document, "Edited");
            await AutoSaveAsync(document.FlattenedImage);
            FinishOutput();
        });

    private async Task<(BitmapSource Image, bool AnnotationStored)> CurrentResultImageAsync(string sourceKind)
    {
        if (!_annotationMode) return (SelectedImage(), false);
        var document = CaptureInlineEditor.SnapshotDocument();
        await StoreCaptureAnnotationAsync(document, sourceKind);
        return (document.FlattenedImage, true);
    }

    private async Task RunCaptureActionAsync(Func<Task> action)
    {
        if (_captureActionRunning) return;
        _captureActionRunning = true;
        ActionBar.IsEnabled = false;
        CaptureInlineEditor.IsEnabled = false;
        try { await action(); }
        catch (Exception ex)
        {
            DiagnosticsService.Log("capture-save", "Could not save the capture.", ex);
            MessageBox.Show(ex.Message, L("SnapAnchor"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally { _captureActionRunning = false; ActionBar.IsEnabled = true; CaptureInlineEditor.IsEnabled = true; }
    }

    private void Pin_Click(object sender, RoutedEventArgs e) => PinSelection(asThumbnail: false);

    private void PinThumbnail_Click(object sender, RoutedEventArgs e) => PinSelection(asThumbnail: true);

    private async void PinSelection(bool asThumbnail)
    {
        if (IsPrivate) return;
        await RunCaptureActionAsync(async () =>
        {
            var pixelRegion = SelectedPixelRegion();
            var (image, annotationStored) = await CurrentResultImageAsync("Pinned");
            ClipboardWriter.SetImage(image);
            string? historyRecordId;
            if (!annotationStored)
                historyRecordId = (await HistoryService.AddAsync(image, pixelRegion, _screen, "Pinned")).Id;
            else
            {
                historyRecordId = _annotationHistoryRecordId;
            }
            await AutoSaveAsync(image);
            var virtualBounds = DisplayTopologyService.VirtualBoundsPixels();
            var pinBounds = new System.Drawing.Rectangle(
                virtualBounds.Left + pixelRegion.X,
                virtualBounds.Top + pixelRegion.Y,
                pixelRegion.Width,
                pixelRegion.Height);
            FinishOutput();
            var pin = new PinnedImageWindow(image, historyRecordId: historyRecordId, initialScreenPixelBounds: pinBounds);
            pin.Show();
            if (asThumbnail) pin.SetThumbnailMode(true);
        });
    }

    private void CycleRegionHistory(int direction)
    {
        if (_regionHistory.Count == 0) return;
        _regionHistoryIndex = _regionHistoryIndex < 0
            ? direction >= 0 ? 0 : _regionHistory.Count - 1
            : (_regionHistoryIndex + direction + _regionHistory.Count) % _regionHistory.Count;
        var region = _regionHistory[_regionHistoryIndex];
        var virtualBounds = DisplayTopologyService.VirtualBoundsPixels();
        var topLeft = ScreenToOverlay(new Point(virtualBounds.Left + region.X, virtualBounds.Top + region.Y));
        var bottomRight = ScreenToOverlay(new Point(virtualBounds.Left + region.X + region.Width, virtualBounds.Top + region.Y + region.Height));
        _selection = Rect.Intersect(new Rect(0, 0, ActualWidth, ActualHeight), new Rect(topLeft, bottomRight));
        if (_selection.Width < 3 || _selection.Height < 3) return;
        _annotationHistoryRecordId = null;
        _ocrHistoryRecordId = null;
        RenderSelection();
        PositionActionBar();
        ActionBar.Visibility = Visibility.Visible;
    }

    private async void Recognize_Click(object sender, RoutedEventArgs e) => await RunCaptureOcrAsync(false);

    private async void LongCapture_Click(object sender, RoutedEventArgs e) => await RunLongCaptureAsync();

    private Microsoft.Win32.SaveFileDialog CreateImageSaveDialog()
    {
        var suggested = SettingsService.CreateOutputPath(
            Directory.Exists(_settings.QuickSaveFolder) ? _settings.QuickSaveFolder : Path.GetTempPath(),
            _settings.OutputFileName);
        return new Microsoft.Win32.SaveFileDialog
        {
            Filter = CaptureService.ImageSaveFilter,
            DefaultExt = CaptureService.ExtensionForFormat(_settings.OutputFormat),
            FilterIndex = CaptureService.FilterIndexForFormat(_settings.OutputFormat),
            AddExtension = true,
            InitialDirectory = Path.GetDirectoryName(suggested) ?? _settings.QuickSaveFolder,
            FileName = Path.GetFileName(suggested)
        };
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = CreateImageSaveDialog();
        if (dialog.ShowDialog(this) != true) return;
        await RunCaptureActionAsync(async () =>
        {
            var region = SelectedPixelRegion();
            var (image, annotationStored) = await CurrentResultImageAsync("Saved");
            await SaveOutputAsync(image, dialog.FileName);
            if (!IsPrivate && !annotationStored) await HistoryService.AddAsync(image, region, _screen, "Saved");
            FinishOutput(L("Saved"));
        });
    }

    private async void QuickSave_Click(object sender, RoutedEventArgs e)
    {
        if (IsPrivate) return;
        await RunCaptureActionAsync(async () =>
        {
            var region = SelectedPixelRegion();
            var (image, annotationStored) = await CurrentResultImageAsync("Saved");
            var path = SettingsService.CreateOutputPath(_settings.QuickSaveFolder, _settings.OutputFileName);
            await SaveOutputAsync(image, path);
            ClipboardWriter.SetImage(image);
            if (!annotationStored) await HistoryService.AddAsync(image, region, _screen, "Saved");
            FinishOutput(L("Saved"));
        });
    }

    private async void CompleteCopy()
    {
        await RunCaptureActionAsync(async () =>
        {
            var region = SelectedPixelRegion();
            var (image, annotationStored) = await CurrentResultImageAsync("Copied");
            ClipboardWriter.SetImage(image);
            if (!IsPrivate && !annotationStored) await HistoryService.AddAsync(image, region, _screen, "Copied");
            await AutoSaveAsync(image);
            FinishOutput(L("Copied"));
        });
    }

    private Task AutoSaveAsync(BitmapSource image)
    {
        if (IsPrivate || !_settings.AutoSave || string.IsNullOrWhiteSpace(_settings.AutoSaveFolder)) return Task.CompletedTask;
        return SaveOutputAsync(image, SettingsService.CreateOutputPath(_settings.AutoSaveFolder, _settings.OutputFileName));
    }

    private Task SaveOutputAsync(BitmapSource image, string path)
    {
        var settings = SettingsService.Load();
        if (!image.IsFrozen) { image = image.Clone(); image.Freeze(); }
        return PersistenceQueue.Run(() => CaptureService.SaveImage(image, path, settings.ImageQuality, settings));
    }

    private static void TrySetBrush(DependencyObject target, DependencyProperty property, string value)
    {
        try
        {
            if (new BrushConverter().ConvertFromString(value) is Brush brush) target.SetValue(property, brush);
        }
        catch
        {
            // Keep the built-in color if the custom value is invalid.
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_ocrAreaSelectionMode)
        {
            if (e.Key == Key.Escape) CancelOcrAreaSelection();
            e.Handled = true;
            return;
        }
        if (OcrPanel.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape) { if (!e.IsRepeat && !CaptureRecognition.DismissReview()) CloseOcr_Click(this, e); e.Handled = true; }
            return;
        }
        if (e.OriginalSource is TextBox or ComboBox && e.Key != Key.Escape) return;
        if (_captureActionRunning) { e.Handled = true; return; }
        if (!_recordingRunning && !_colorPickerMode && !_dragging && !_movingSelection && !_resizing &&
            _selection.Width >= 3 && _selection.Height >= 3)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K)
            {
                e.Handled = true;
                if (!e.IsRepeat) OpenQuickActions();
                return;
            }
            if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.E)
            {
                e.Handled = true;
                if (!e.IsRepeat) OpenStudio();
                return;
            }
            if ((Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C) ||
                (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Enter && e.OriginalSource is not Button))
            {
                e.Handled = true;
                CompleteCopy();
                return;
            }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S)
            {
                e.Handled = true;
                if (!e.IsRepeat) Save_Click(this, e);
                return;
            }
        }
        if (_annotationMode)
        {
            if (AccessibilityService.TryHandleToolbarNavigation(e, CaptureToolbarHosts)) return;
            if (e.Key == Key.Escape && !e.IsRepeat && !CaptureInlineEditor.DismissCaptureTool()) Close();
            e.Handled = true;
            return;
        }
        if (_recordingRunning)
        {
            if (_recordingReviewRunning)
            {
                if (e.Key == Key.Space) RecordingPreviewPlay_Click(this, new RoutedEventArgs());
                else if (e.Key == Key.Escape) DiscardRecording_Click(this, new RoutedEventArgs());
            }
            else if (e.Key == Key.Space) RecordingPause_Click(this, new RoutedEventArgs());
            else if (e.Key is Key.Escape or Key.R) RecordingStop_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }
        if (AccessibilityService.TryHandleToolbarNavigation(e, CaptureToolbarHosts))
            return;
        if (e.Key == Key.F1 && !_colorPickerMode && !_dragging && !_resizing && !_movingSelection)
        {
            if (e.IsRepeat) { e.Handled = true; return; }
            var expand = ShortcutHints.Visibility != Visibility.Visible || ShortcutDetails.Visibility != Visibility.Visible;
            ShortcutDetails.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            ShortcutHints.Visibility = expand ? Visibility.Visible : (_selection.Width >= 3 ? Visibility.Collapsed : CaptureHintsVisibility);
            PositionHints();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Tab && _selection.Width < 3)
        {
            if (_settings.ShowElementDetection == false)
            {
                ClearDetectionHighlight();
                e.Handled = true;
                return;
            }
            _detectElements = !_detectElements;
            DetectionWheelHint.Visibility = _detectElements ? Visibility.Visible : Visibility.Collapsed;
            _lastDetectionScreenPoint = new Point(double.NaN, double.NaN);
            _detectionClock.Reset();
            _detectionClock.Start();
            UpdateDetectedRegion(Mouse.GetPosition(OverlayCanvas));
            DetectionModeText.Text = $"{L("Mode")}: {L(_detectElements ? "UI element" : "Window")}";
            e.Handled = true;
            return;
        }
        if (!_dragging && !_resizing && !_movingSelection && e.Key is Key.OemComma or Key.OemPeriod)
        {
            CycleRegionHistory(e.Key == Key.OemComma ? 1 : -1);
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ~ModifierKeys.Shift) == 0 && e.Key is Key.W or Key.A or Key.S or Key.D)
        {
            var cursor = Forms.Cursor.Position;
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
            if (e.Key == Key.W) cursor.Y -= step;
            if (e.Key == Key.S) cursor.Y += step;
            if (e.Key == Key.A) cursor.X -= step;
            if (e.Key == Key.D) cursor.X += step;
            NativeMethods.SetCursorPos(cursor.X, cursor.Y);
            e.Handled = true;
            return;
        }
        if (e.Key is Key.LeftShift or Key.RightShift)
        {
            if (ColorMagnifierEnabled && _colorMagnifier.Visibility == Visibility.Visible &&
                (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0)
            {
                _colorMagnifier.ToggleFormat();
                _colorMagnifierUseHex = _colorMagnifier.UseHexFormat;
                PersistColorMagnifierFormat();
                e.Handled = true;
                return;
            }
        }
        if (e.Key == Key.C && (Keyboard.Modifiers & ~ModifierKeys.Shift) == 0)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                if (!_colorPickerMode && !_dragging && !_movingSelection && !_resizing)
                    _ = RunCaptureOcrAsync(true);
            }
            else if (ColorMagnifierEnabled)
            {
                _colorMagnifier.UpdateFromCapture(_screen, Mouse.GetPosition(OverlayCanvas), ActualWidth, ActualHeight);
                _colorMagnifier.TryCopyColor();
            }
            e.Handled = true;
            return;
        }
        if (_dragging || _movingSelection || _resizing) return;
        if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.None)
        {
            _ = RunLongCaptureAsync();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.None)
        {
            _ = RunRecordingAsync();
            e.Handled = true;
            return;
        }
        if (_selection.Width >= 3 && e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            var pixelX = ActualWidth / Math.Max(1, _screen.PixelWidth);
            var pixelY = ActualHeight / Math.Max(1, _screen.PixelHeight);
            var multiplier = (Keyboard.Modifiers & ModifierKeys.Alt) != 0 ? 10 : 1;
            pixelX *= multiplier;
            pixelY *= multiplier;
            var dx = e.Key == Key.Left ? -pixelX : e.Key == Key.Right ? pixelX : 0;
            var dy = e.Key == Key.Up ? -pixelY : e.Key == Key.Down ? pixelY : 0;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                // Ctrl adjusts the top/left edge while preserving the opposite edge.
                if (dx != 0)
                {
                    var right = _selection.Right;
                    _selection.X = Math.Clamp(_selection.X + dx, 0, Math.Max(0, right - Math.Max(3, pixelX / multiplier)));
                    _selection.Width = right - _selection.X;
                }
                if (dy != 0)
                {
                    var bottom = _selection.Bottom;
                    _selection.Y = Math.Clamp(_selection.Y + dy, 0, Math.Max(0, bottom - Math.Max(3, pixelY / multiplier)));
                    _selection.Height = bottom - _selection.Y;
                }
            }
            else if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                _selection.Width = Math.Clamp(_selection.Width + dx, 3, Math.Max(3, ActualWidth - _selection.X));
                _selection.Height = Math.Clamp(_selection.Height + dy, 3, Math.Max(3, ActualHeight - _selection.Y));
            }
            else
            {
                _selection.X = Math.Clamp(_selection.X + dx, 0, Math.Max(0, ActualWidth - _selection.Width));
                _selection.Y = Math.Clamp(_selection.Y + dy, 0, Math.Max(0, ActualHeight - _selection.Height));
            }
            RenderSelection();
            PositionActionBar();
            e.Handled = true;
        }
    }

    private void ResetSelection()
    {
        _selection = Rect.Empty;
        Cursor = Cursors.Cross;
        ShortcutHints.Visibility = CaptureHintsVisibility;
        CrossHorizontal.Visibility = CrossVertical.Visibility = _settings.ShowCrossLines ? Visibility.Visible : Visibility.Collapsed;
        PositionHints();
        _detectionCandidates = [];
        _lastDetectionScreenPoint = new Point(double.NaN, double.NaN);
        SelectionRect.Visibility = Visibility.Collapsed;
        SelectionHandles.Visibility = Visibility.Collapsed;
        SizeBadge.Visibility = Visibility.Collapsed;
        ActionBar.Visibility = Visibility.Collapsed;
        ClearDetectionHighlight();
        if (!_colorPickerMode)
            _colorMagnifier.Visibility = Visibility.Collapsed;
    }

    private static string L(string value) => LocalizationService.Current(value);
}
