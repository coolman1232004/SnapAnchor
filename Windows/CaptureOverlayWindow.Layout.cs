using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using SnapAnchor.Services;

namespace SnapAnchor.Windows;

/// <summary>
/// Selection chrome, action-bar placement, and overlay coordinate mapping.
/// </summary>
public partial class CaptureOverlayWindow
{
    private Point? _manualToolbarPosition;
    private Rect _toolbarPlacementSelection;

    private double _editZoom = 1;

    private bool CanZoom => _selection.Width >= 3 && _selection.Height >= 3 && !_dragging && !_resizing &&
        !_movingSelection && !_recordingRunning && !_ocrAreaSelectionMode && !_captureActionRunning &&
        _completionMode != CaptureCompletionMode.FullScreenDraw && ActionBar.Visibility == Visibility.Visible &&
        OcrPanel.Visibility != Visibility.Visible && Mouse.Captured is null;

    private void QuickMenu(object sender, MouseButtonEventArgs e)
    {
        if (!CanZoom || ActionBar.IsMouseOver || !EditBounds(ToolbarViewport()).Contains(e.GetPosition(OverlayCanvas))
            || e.OriginalSource is TextBox) return;
        var menu = CreateMenu(true);
        if (menu.Items.Count == 0) return;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void ZoomWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || !CanZoom || _drawingButtons.Count == 0) return;
        SetEditZoom(_editZoom + Math.Sign(e.Delta));
        e.Handled = true;
    }

    private void ZoomKey(object sender, KeyEventArgs e)
    {
        if (_editZoom > 1 && CanZoom && e.OriginalSource is not TextBox &&
            (e.Key == Key.Escape || (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D0)))
        {
            SetEditZoom(1);
            e.Handled = true;
        }
    }

    private Rect EditBounds(Rect viewport)
    {
        if (!_annotationMode || _editZoom <= 1) return _selection;
        var w = _selection.Width * _editZoom;
        var h = _selection.Height * _editZoom;
        return new Rect(viewport.Left + (viewport.Width - w) / 2, viewport.Top + (viewport.Height - h) / 2, w, h);
    }

    private void SetEditZoom(double requested)
    {
        var viewport = ToolbarViewport();
        var limit = Math.Min((viewport.Width - 32) / _selection.Width, (viewport.Height - 230) / _selection.Height);
        var zoom = Math.Clamp(requested, 1, Math.Clamp(limit, 1, 8));
        if (zoom == _editZoom) return;
        if (!_annotationMode) BeginInlineAnnotation();
        _editZoom = zoom;
        _manualToolbarPosition = null;
        RefreshZoomSurface();
        PositionActionBar();
    }

    private void RefreshZoomSurface()
    {
        var viewport = ToolbarViewport();
        var area = EditBounds(viewport);
        if (!viewport.Contains(area)) { _editZoom = 1; area = _selection; }
        CaptureInlineEditor.UpdateCaptureOverlayBounds(area, new Size(ActualWidth, ActualHeight), area);
        SelectionHandles.Visibility = _editZoom > 1 || OcrPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        ZoomBadge.Visibility = _editZoom > 1 ? Visibility.Visible : Visibility.Collapsed;
        ZoomBadge.Text = $"{_editZoom:0.#}×";
        Canvas.SetLeft(SelectionRect, area.Left);
        Canvas.SetTop(SelectionRect, area.Top);
        SelectionRect.Width = area.Width;
        SelectionRect.Height = area.Height;
        RenderSpotlightMask(area);
    }

    private void OrientBar(bool vertical)
    {
        var direction = vertical ? Orientation.Vertical : Orientation.Horizontal;
        CaptureBarFlow.Orientation = CaptureActionPanel.Orientation = CaptureAnnotationToolPanel.Orientation =
            AnnotationHistoryPanel.Orientation = direction;
        foreach (var line in CaptureBarFlow.Children.OfType<Border>().Concat(AnnotationHistoryPanel.Children.OfType<Border>()))
            line.Visibility = vertical ? Visibility.Collapsed : Visibility.Visible;
    }

    private void PositionActionBar()
    {
        if (ActualWidth <= 1 || ActualHeight <= 1) return;
        if (_toolbarPlacementSelection != _selection)
        {
            _manualToolbarPosition = null;
            _toolbarPlacementSelection = _selection;
        }
        _colorMagnifier.Visibility = Visibility.Collapsed;
        ShortcutHints.Visibility = CrossHorizontal.Visibility = CrossVertical.Visibility = Visibility.Collapsed;
        ShortcutDetails.Visibility = Visibility.Collapsed;
        var viewport = ToolbarViewport();
        var anchor = EditBounds(viewport);
        var availableWidth = Math.Max(1, viewport.Width - 16);
        var sideRoom = Math.Max(anchor.Left - viewport.Left, viewport.Right - anchor.Right) - 18;
        var vertical = Math.Max(anchor.Top - viewport.Top, viewport.Bottom - anchor.Bottom) < 66 &&
            sideRoom >= 52 && viewport.Height >= 430;
        OrientBar(vertical);
        ActionBar.MaxHeight = Math.Max(1, viewport.Height - 16);
        ActionBar.MaxWidth = availableWidth;
        var originalVisibility = ActionBar.Visibility;
        if (originalVisibility == Visibility.Collapsed) ActionBar.Visibility = Visibility.Hidden;
        ActionBar.Measure(new Size(availableWidth, ActionBar.MaxHeight));
        if (vertical && (ActionBar.DesiredSize.Height + 90 > viewport.Height || ActionBar.DesiredSize.Width > sideRoom))
        {
            OrientBar(false);
            ActionBar.Measure(new Size(availableWidth, ActionBar.MaxHeight));
        }
        var width = ActionBar.DesiredSize.Width;
        var height = ActionBar.DesiredSize.Height;
        var properties = _annotationMode && CaptureInlineEditor.Visibility == Visibility.Visible
            ? CaptureInlineEditor.MeasureCaptureToolbar(availableWidth)
            : new Size();
        var group = new Size(Math.Max(width, properties.Width), height + (properties.Height > 0 ? properties.Height + 2 : 0));
        var placement = _manualToolbarPosition is { } manual
            ? ClampToolbarPosition(manual, group, viewport)
            : OverlayLayoutService.PlaceOutsideAndKeepVisible(anchor, group, viewport, preferredGap: 10);
        Canvas.SetLeft(ActionBar, placement.X);
        Canvas.SetTop(ActionBar, placement.Y);
        ActionBar.Visibility = originalVisibility;
        PositionSizeBadge(viewport, new Rect(placement, group));
        if (_annotationMode && CaptureInlineEditor.Visibility == Visibility.Visible)
        {
            CaptureInlineEditor.UpdateCaptureToolbarPosition(placement.X, placement.Y + height + 2, availableWidth);
        }
    }

    private void PositionSizeBadge(Rect viewport, Rect toolbar)
    {
        SizeBadge.Visibility = _settings.ShowCaptureSize && !_annotationMode && OcrPanel.Visibility != Visibility.Visible
            ? Visibility.Hidden : Visibility.Collapsed;
        if (SizeBadge.Visibility == Visibility.Collapsed) return;
        SizeBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = SizeBadge.DesiredSize;
        var x = Math.Clamp(_selection.Left, viewport.Left + 4, Math.Max(viewport.Left + 4, viewport.Right - size.Width - 4));
        foreach (var y in new[] { _selection.Top - size.Height - 10, _selection.Bottom + 10, toolbar.Top - size.Height - 5, toolbar.Bottom + 5 })
        {
            var box = new Rect(new Point(x, y), size);
            if (!viewport.Contains(box) || toolbar.IntersectsWith(box) || _selection.IntersectsWith(box)) continue;
            Canvas.SetLeft(SizeBadge, x);
            Canvas.SetTop(SizeBadge, y);
            SizeBadge.Visibility = Visibility.Visible;
            return;
        }
        SizeBadge.Visibility = Visibility.Collapsed;
    }

    private static Point ClampToolbarPosition(Point point, Size panel, Rect viewport) => new(
        Math.Clamp(point.X, viewport.Left + 8, Math.Max(viewport.Left + 8, viewport.Right - panel.Width - 8)),
        Math.Clamp(point.Y, viewport.Top + 8, Math.Max(viewport.Top + 8, viewport.Bottom - panel.Height - 8)));

    private void ToolbarGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        _manualToolbarPosition = new Point(Canvas.GetLeft(ActionBar) + e.HorizontalChange, Canvas.GetTop(ActionBar) + e.VerticalChange);
        PositionActionBar();
        e.Handled = true;
    }

    private Rect ToolbarViewport()
    {
        // Choose the monitor before placing the group. Clamping afterwards can
        // move an otherwise safe toolbar back into the capture at a DPI seam.
        var selTopLeft = OverlayToScreen(_selection.TopLeft);
        var selBottomRight = OverlayToScreen(_selection.BottomRight);
        var selectionPhysical = new System.Drawing.Rectangle(
            (int)Math.Round(Math.Min(selTopLeft.X, selBottomRight.X)),
            (int)Math.Round(Math.Min(selTopLeft.Y, selBottomRight.Y)),
            Math.Max(1, (int)Math.Round(Math.Abs(selBottomRight.X - selTopLeft.X))),
            Math.Max(1, (int)Math.Round(Math.Abs(selBottomRight.Y - selTopLeft.Y))));

        var work = DisplayTopologyService.PanelAreaForSelection(selectionPhysical);
        var topLeft = ScreenToOverlay(new Point(work.Left, work.Top));
        var bottomRight = ScreenToOverlay(new Point(work.Right, work.Bottom));
        var area = Rect.Intersect(new Rect(new Point(), new Size(ActualWidth, ActualHeight)), new Rect(topLeft, bottomRight));
        return area.IsEmpty ? new Rect(0, 0, ActualWidth, ActualHeight) : area;
    }

    private Rect ActionBarBounds()
    {
        ActionBar.UpdateLayout();
        var width = ActionBar.ActualWidth > 1 ? ActionBar.ActualWidth : ActionBar.DesiredSize.Width;
        var height = ActionBar.ActualHeight > 1 ? ActionBar.ActualHeight : ActionBar.DesiredSize.Height;
        return new Rect(Canvas.GetLeft(ActionBar), Canvas.GetTop(ActionBar), Math.Max(1, width), Math.Max(1, height));
    }

    private void PositionSelectionHandles()
    {
        SelectionHandles.Width = Math.Max(1, ActualWidth);
        SelectionHandles.Height = Math.Max(1, ActualHeight);
        const double radius = 6.5;
        var centerX = _selection.X + _selection.Width / 2;
        var centerY = _selection.Y + _selection.Height / 2;
        SetHandle(HandleNW, _selection.Left - radius, _selection.Top - radius);
        SetHandle(HandleN, centerX - radius, _selection.Top - radius);
        SetHandle(HandleNE, _selection.Right - radius, _selection.Top - radius);
        SetHandle(HandleE, _selection.Right - radius, centerY - radius);
        SetHandle(HandleSE, _selection.Right - radius, _selection.Bottom - radius);
        SetHandle(HandleS, centerX - radius, _selection.Bottom - radius);
        SetHandle(HandleSW, _selection.Left - radius, _selection.Bottom - radius);
        SetHandle(HandleW, _selection.Left - radius, centerY - radius);
    }

    private void PositionHints()
    {
        ShortcutHints.Width = Math.Min(ShortcutDetails.Visibility == Visibility.Visible ? 330 : 254, Math.Max(220, ActualWidth - 32));
        Canvas.SetLeft(ShortcutHints, 16);
        ShortcutHints.Measure(new Size(ShortcutHints.Width, double.PositiveInfinity));
        Canvas.SetTop(ShortcutHints, Math.Max(16, ActualHeight - ShortcutHints.DesiredSize.Height - 18));
    }

    private void PositionFloatingPanels()
    {
        PositionHints();
        var hasSelection = _selection.Width >= 3 && _selection.Height >= 3;
        var viewport = hasSelection ? ToolbarViewport() : new Rect(0, 0, ActualWidth, ActualHeight);
        OcrPanel.Width = Math.Min(900, Math.Max(1, viewport.Width - 24));
        OcrPanel.Height = Math.Min(510, Math.Max(1, viewport.Height - 24));
        if (ActionBar.Visibility == Visibility.Visible && hasSelection) PositionActionBar();
        if (OcrPanel.Visibility == Visibility.Visible && hasSelection)
        {
            var placement = OverlayLayoutService.PlaceOutsideAndKeepVisible(
                _selection, new Size(OcrPanel.Width, OcrPanel.Height), viewport, preferredGap: 12);
            Canvas.SetLeft(OcrPanel, placement.X);
            Canvas.SetTop(OcrPanel, placement.Y);
        }
        else
        {
            Canvas.SetLeft(OcrPanel, Math.Max(10, ActualWidth - OcrPanel.Width - 18));
            Canvas.SetTop(OcrPanel, Math.Max(10, (ActualHeight - OcrPanel.Height) / 2));
        }
        PositionSelectionHandles();
        if (_selection.Width >= 3 && _selection.Height >= 3) RenderSpotlightMask(EditBounds(viewport));
    }

    private Int32Rect SelectedPixelRegion() => PixelRegion(_selection);

    private Int32Rect PixelRegion(Rect area)
    {
        var virtualBounds = DisplayTopologyService.VirtualBoundsPixels();
        var topLeft = OverlayToScreen(area.TopLeft);
        var bottomRight = OverlayToScreen(area.BottomRight);
        return CaptureCoordinateService.ToBitmapRegion(topLeft, bottomRight, virtualBounds, _screen.PixelWidth, _screen.PixelHeight);
    }

    private void FitToVirtualScreenPixels()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var bounds = DisplayTopologyService.VirtualBoundsPixels();
        if (handle != IntPtr.Zero)
            NativeMethods.SetWindowPos(handle, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
    }

    /// <summary>
    /// Physical screen rectangle of this overlay HWND. Spanning multi-monitor
    /// overlays must not use WPF PointToScreen/PointFromScreen — those break
    /// when the window covers monitors with different DPI.
    /// </summary>
    private System.Drawing.Rectangle OverlayHwndScreenRect()
    {
        var handle = _overlayHandle != IntPtr.Zero
            ? _overlayHandle
            : new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero && NativeMethods.GetWindowRect(handle, out var native) &&
            native.Width > 0 && native.Height > 0)
            return new System.Drawing.Rectangle(native.Left, native.Top, native.Width, native.Height);

        return DisplayTopologyService.VirtualBoundsPixels();
    }

    private Point OverlayToScreen(Point point) =>
        CaptureCoordinateService.OverlayToScreen(point, OverlayHwndScreenRect(), ActualWidth, ActualHeight);

    private Point ScreenToOverlay(Point point) =>
        CaptureCoordinateService.ScreenToOverlay(point, OverlayHwndScreenRect(), ActualWidth, ActualHeight);

    private IEnumerable<DependencyObject> CaptureToolbarHosts()
    {
        if (CaptureInlineEditor.Visibility == Visibility.Visible)
            yield return CaptureInlineEditor;
        yield return ActionBar;
    }
}
