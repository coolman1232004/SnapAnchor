using SnapAnchor.Controls;
using SnapAnchor.Models;
using SnapAnchor.Services;
using SnapAnchor.Windows;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;

namespace SnapAnchor.RecognitionSmoke;

internal static class CaptureUsabilitySmoke
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static int Run()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/SnapAnchor;component/Resources/ToolbarResources.xaml", UriKind.Relative) });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/SnapAnchor;component/Resources/ApplicationTheme.xaml", UriKind.Relative) });
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var root = Path.Combine(Path.GetTempPath(), $"snapanchor-usability-{Guid.NewGuid():N}");
        var previous = Environment.GetEnvironmentVariable("SNAPANCHOR_HISTORY_ROOT");
        Environment.SetEnvironmentVariable("SNAPANCHOR_HISTORY_ROOT", root);
        try
        {
            LocalizationService.Configure(LocalizationService.English);
            ApplicationThemeService.Apply("Light");
            VerifyPlacements();
            VerifySelectionGestures();
            VerifyCaptureToolbar();
            VerifyImageTools();
            VerifyStudio();
            VerifyReliability();
            VerifyZoom();
            VerifyVersionThree(root);
            VerifyRecognitionEditor();
            VerifySelectableText();
            VerifyOcrDoubleClick();
            RenderIconCatalog();
            Console.WriteLine("CAPTURE USABILITY: edge/corner placement, complete annotation properties, monitor bounds, draggable grip, unclipped text fields, themed/responsive OCR, edited selection and cached recognition verified.");
            return 0;
        }
        finally
        {
            application.Shutdown();
            Environment.SetEnvironmentVariable("SNAPANCHOR_HISTORY_ROOT", previous);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void VerifyPlacements()
    {
        foreach (var scale in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            var viewport = new Rect(-200, 40, 1440 / scale, 900 / scale);
            var panel = new Size(320, 86);
            foreach (var x in new[] { viewport.Left + 4, viewport.Left + viewport.Width / 2, viewport.Right - 84 })
            foreach (var y in new[] { viewport.Top + 4, viewport.Top + viewport.Height / 2, viewport.Bottom - 64 })
            {
                var selection = new Rect(x, y, 80, 60);
                var point = OverlayLayoutService.PlaceOutsideAndKeepVisible(selection, panel, viewport);
                var bounds = new Rect(point, panel);
                Require(viewport.Contains(bounds), "The complete toolbar stays in the monitor viewport.");
                Require(!selection.IntersectsWith(bounds), $"A small edge capture remains unobstructed at {scale:P0}: {selection} / {bounds}.");
            }
            var tall = new Rect(viewport.Left + 4, viewport.Top, 40, viewport.Height);
            Require(!tall.IntersectsWith(new Rect(OverlayLayoutService.PlaceOutsideAndKeepVisible(tall, panel, viewport), panel)), "Tall edge selections place the toolbar beside the capture.");
            var full = OverlayLayoutService.PlaceOutsideAndKeepVisible(viewport, panel, viewport);
            Require(viewport.Contains(new Rect(full, panel)), "An unavoidable full-screen toolbar remains reachable.");
        }
        var monitor = DisplayTopologyService.PanelAreaForSelection(new System.Drawing.Rectangle(-800, -200, 100, 100),
            [new System.Drawing.Rectangle(0, 0, 1920, 1080), new System.Drawing.Rectangle(-1280, -400, 1280, 1024)]);
        Require(monitor.Left == -1280 && monitor.Top == -400, "Monitor placement preserves negative desktop coordinates.");
    }

    private static void VerifySelectionGestures()
    {
        var overlay = new CaptureOverlayWindow(Sample()) { ShowActivated = false, Opacity = 0 };
        try
        {
            overlay.Show(); Drain();
            var viewport = (Rect)Call(overlay, "ToolbarViewport")!;
            var target = new Rect(viewport.Left + 30, viewport.Top + 20, 250, 160);
            Set(overlay, "_detectedSelection", target);
            var press = new Point(target.Left + 40, target.Top + 40);
            Call(overlay, "StartSelection", press);
            Call(overlay, "FinishSelection", press);
            Drain();
            Require(overlay.CurrentSelection == target, "A click selects the highlighted window after the detection outline is cleared.");
            var bar = (Border)overlay.FindName("ActionBar");
            var badge = (Border)overlay.FindName("SizeBadge");
            var badgeRect = new Rect(new Point(Canvas.GetLeft(badge), Canvas.GetTop(badge)), badge.RenderSize);
            Require(!target.IntersectsWith(badgeRect) && !badgeRect.IntersectsWith(new Rect(new Point(Canvas.GetLeft(bar), Canvas.GetTop(bar)), bar.RenderSize)),
                "The size badge avoids both the toolbar and the capture near the top edge.");
            var magnifier = (ColorMagnifierControl)overlay.GetType().GetField("_colorMagnifier", Private)!.GetValue(overlay)!;
            Call(overlay, "UpdateColorMagnifier", press);
            Require(magnifier.Visibility == Visibility.Collapsed && ((Border)overlay.FindName("ShortcutHints")).Visibility == Visibility.Collapsed,
                "The completed selection stays clear of hints and the color picker.");
            Call(overlay, "StartSelection", press);
            Call(overlay, "MoveSelection", press + new Vector(20, 30));
            target.Offset(20, 30);
            Require(overlay.CurrentSelection == target, "Dragging inside a capture moves it without changing its dimensions.");
            Call(overlay, "MoveSelection", new Point(-500, -500));
            Require(overlay.CurrentSelection.TopLeft == new Point() && overlay.CurrentSelection.Size == target.Size, "Movement stops at the desktop boundary.");
            overlay.ReleaseMouseCapture();
        }
        finally { overlay.Close(); }
    }

    private static void VerifyCaptureToolbar()
    {
        var overlay = new CaptureOverlayWindow(Sample()) { ShowActivated = false, Opacity = 0 };
        try
        {
            overlay.Show(); Drain();
            var viewport = (Rect)Call(overlay, "ToolbarViewport")!;
            var selection = new Rect(viewport.Right - 380, viewport.Bottom - 170, 360, 150);
            Set(overlay, "_selection", selection);
            Call(overlay, "RenderSelection");
            var action = (Border)overlay.FindName("ActionBar");
            action.Visibility = Visibility.Visible;
            Call(overlay, "PositionActionBar"); Drain();
            Require(!selection.IntersectsWith(new Rect(new Point(Canvas.GetLeft(action), Canvas.GetTop(action)), action.RenderSize)), "The bottom-edge action bar moves above the capture.");
            var menu = (ContextMenu)Call(overlay, "BuildCaptureMenu")!;
            Require(menu.Items.OfType<MenuItem>().Select(i => i.Tag as string).SequenceEqual(new[] { "Ellipse", "Line", "Number", "Eraser", "Magnify", "LongCapture" }),
                "More contains only configured tools beyond the shortlist.");
            Require(menu.Placement == PlacementMode.Top && action.ActualWidth < 500, "More opens away from the bottom-edge capture.");
            Render(action, "capture-toolbar", action.RenderSize, 2);
            RenderMenu(menu, "capture-more");
            var magnifier = (ColorMagnifierControl)overlay.GetType().GetField("_colorMagnifier", Private)!.GetValue(overlay)!;
            magnifier.Visibility = Visibility.Visible;
            menu.Items.OfType<MenuItem>().Single(i => i.Tag as string == "Ellipse").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Drain();
            var drawing = ((Panel)overlay.FindName("CaptureAnnotationToolPanel")).Children.OfType<Button>();
            var inline = (AnnotationEditorControl)overlay.FindName("CaptureInlineEditor");
            Require(inline.ActiveTool == "Ellipse" && drawing.Single(b => b.Tag as string == "Ellipse").IsVisible,
                "Starting an annotation through More brings the active tool onto the bar.");
            Call(inline, "TrySelectToolFromKey", System.Windows.Input.Key.T); Drain();
            Require(inline.ActiveTool == "Text" && drawing.Single(b => b.Tag as string == "Text").IsVisible, "Keyboard restores the displaced tool.");
            Require(magnifier.Visibility == Visibility.Collapsed, "The color magnifier closes when annotation starts, rather than obscuring the editor.");
            Call(overlay, "PositionActionBar"); Drain();
            var editor = (AnnotationEditorControl)overlay.FindName("CaptureInlineEditor");
            var properties = (Border)editor.FindName("PropertiesToolbarFrame");
            var propertyBounds = properties.TransformToAncestor((Visual)overlay.Content).TransformBounds(new Rect(properties.RenderSize));
            Require(properties.Visibility == Visibility.Visible && !selection.IntersectsWith(propertyBounds), $"Annotation properties stay outside the capture: {propertyBounds} / {selection}.");
            Require(viewport.Contains(propertyBounds), "Annotation properties stay on the selected monitor.");
            Render((FrameworkElement)overlay.Content, "capture-bottom-edge", ((FrameworkElement)overlay.Content).RenderSize, 0.8);
            var undo = (Button)overlay.FindName("CaptureUndoButton");
            var redo = (Button)overlay.FindName("CaptureRedoButton");
            Require(!undo.IsEnabled && !redo.IsEnabled, "Empty annotation history is muted.");
            Call(editor, "BeginTextEditor", new Point(5, 5), null);
            var text = (TextBox)editor.GetType().GetField("_textEditor", Private)!.GetValue(editor)!;
            text.Text = "Example";
            Call(editor, "CommitTextEditor");
            Require(undo.IsEnabled && !redo.IsEnabled, "Drawing enables undo only.");
            editor.UndoForCapture();
            Require(!undo.IsEnabled && redo.IsEnabled, "Undo exposes redo.");
            editor.RedoForCapture();
            Require(undo.IsEnabled && !redo.IsEnabled, "Redo restores the edit.");
            Call(editor, "TrySelectToolFromKey", System.Windows.Input.Key.P);
            var tools = ((Panel)overlay.FindName("CaptureAnnotationToolPanel")).Children.OfType<Button>();
            Require(tools.Single(b => b.Tag as string == "Pencil").Foreground == overlay.FindResource("ToolbarActiveInkBrush"),
                "The visible toolbar follows keyboard tool changes.");
            Call(overlay, "ShowOcrPanel"); Drain();
            var ocr = (Border)overlay.FindName("OcrPanel");
            var shared = (RecognitionControl)overlay.FindName("CaptureRecognition");
            shared.LoadImageAsync(Sample(), Result()).GetAwaiter().GetResult();
            var resultBox = (TextBox)shared.FindName("ResultBox");
            resultBox.IsReadOnly = false;
            resultBox.Text = "SnapAnchor makes capture simple.";
            Layout(ocr, new Size(ocr.Width, ocr.Height));
            Require(action.Visibility == Visibility.Collapsed && !editor.IsHitTestVisible && ocr.Visibility == Visibility.Visible, "OCR owns input over annotations.");
            Require(viewport.Contains(new Rect(new Point(Canvas.GetLeft(ocr), Canvas.GetTop(ocr)), ocr.RenderSize)), "OCR stays on the active monitor.");
            Render(ocr, "capture-ocr", ocr.RenderSize);
            Call(overlay, "SelectOcrArea_Click", overlay, new RoutedEventArgs());
            Require(ocr.Visibility == Visibility.Collapsed, "OCR area dragging exposes the capture.");
            Call(overlay, "CancelOcrAreaSelection");
            Require(ocr.Visibility == Visibility.Visible, "Escape restores the OCR editor.");
            Call(overlay, "CloseOcr_Click", overlay, new RoutedEventArgs()); Drain();
            Require(editor.IsHitTestVisible && action.Visibility == Visibility.Visible && editor.ActiveTool == "Pencil" && undo.IsEnabled,
                "Closing OCR restores the current tool and edit history.");
            var original = new Point(Canvas.GetLeft(action), Canvas.GetTop(action));
            ((Thumb)overlay.FindName("ToolbarGrip")).RaiseEvent(new DragDeltaEventArgs(-30, -20) { RoutedEvent = Thumb.DragDeltaEvent });
            Drain();
            var moved = new Point(Canvas.GetLeft(action), Canvas.GetTop(action));
            Require(moved != original, "The grip moves the real capture toolbar.");
            Call(overlay, "PositionActionBar");
            Require(new Point(Canvas.GetLeft(action), Canvas.GetTop(action)) == moved, "A manual toolbar position persists while the selection is unchanged.");
            Require(editor.DismissCaptureTool() && editor.ActiveTool == "None" && undo.IsEnabled && !editor.DismissCaptureTool(),
                "First Escape deactivates the tool and preserves edits. Second Escape may exit.");
            string[] custom = ["Magnify", "Number", "Line", "Text", "Marker", "Callout", "Pencil"];
            overlay.ApplyCaptureAnnotationToolbarConfiguration(custom, custom);
            Require(drawing.Where(b => b.IsVisible).Select(b => (string)b.Tag).SequenceEqual(custom.Take(6)),
                "A custom order keeps the first six enabled tools on the bar.");
            overlay.ApplyCaptureToolbarConfiguration(["OCR"], ["OCR"]);
            overlay.ApplyCaptureAnnotationToolbarConfiguration(["Arrow"], ["Arrow"]);
            Require(((Button)overlay.FindName("MoreCaptureToolsButton")).Visibility == Visibility.Collapsed, "No empty More menu for short toolbars.");
        }
        finally { overlay.Close(); }
    }

    private static void VerifyReliability()
    {
        int attempts = 0;
        ClipboardWriter.Retry(() =>
        {
            if (++attempts < 3) throw new System.Runtime.InteropServices.COMException("busy", unchecked((int)0x800401D0));
        });
        Require(attempts == 3, "Clipboard contention is retried.");
        var frame = Sample();
        Require(CaptureService.ReadFrame(true, () => throw new System.ComponentModel.Win32Exception(6), () => frame) == frame,
            "Invalid GDI handles can recover with a DXGI frame.");
        foreach (var item in new[] { (Enabled: false, Error: 6), (Enabled: true, Error: 5) })
        {
            try
            {
                CaptureService.ReadFrame(item.Enabled, () => throw new System.ComponentModel.Win32Exception(item.Error),
                    () => throw new InvalidOperationException("Unexpected fallback"));
                throw new InvalidOperationException("Expected the original capture error.");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == item.Error) { }
        }
        var region = new CaptureRegion { Layout = "A", X = 10, Y = 10, Width = 500, Height = 400 };
        Require(HistoryService.CanRepeat(region, "A", 900, 600) && !HistoryService.CanRepeat(region, "B", 900, 600) &&
            !HistoryService.CanRepeat(region, "A", 500, 400), "Disconnected displays invalidate repeat capture.");
        Require(RecognitionTools.CleanParagraphs("First  line\ncontinued\n\n截\n圖") == "First line continued" + Environment.NewLine + Environment.NewLine + "截圖", "Paragraph cleanup.");
        var sensitive = RecognitionTools.FindSensitive([new("AB123456(7)", 6, 5, 160, 18, 0, 99),
            new("4000 0000 0000 0002", 6, 55, 180, 18, 1, 99)], 200, 100);
        Require(sensitive.Count == 2, "ID and card-shaped text is suggested for review.");
        var local = new Uri("http://127.0.0.1:5000/translate");
        var remote = new Uri("https://example.org/translate");
        Require(TranslationWindow.Allowed(local, true) && !TranslationWindow.Allowed(remote, true) &&
            TranslationWindow.Allowed(remote, false) && !TranslationWindow.Allowed(new Uri("http://example.org/translate"), false),
            "Private OCR is loopback only.");
        using var client = new System.Net.Http.HttpClient(new TranslationFixture());
        var translated = Task.Run(() => TranslationWindow.RequestAsync(client, local, "hello", "zh", "", default)).GetAwaiter().GetResult();
        Require(translated == "你好", "Translation adapter parses the response.");
        var table = new TableWindow("Item\tAmount\nReceipt\t123.45\nBook\t19.00") { ShowActivated = false, Opacity = 0 };
        try
        {
            table.Show(); Drain();
            var cells = (DataGrid)table.FindName("Cells");
            ((System.Data.DataRowView)cells.Items[1])[0] = "=SUM(1)";
            Require(table.SerializeCells().Contains("'=SUM(1)\t123.45"), "Edited cells remain safe for spreadsheet paste.");
            var content = (FrameworkElement)table.Content;
            Render(content, "table-preview", content.RenderSize);
        }
        finally { table.Close(); }
        var translator = new TranslationWindow("Hello", true) { ShowActivated = false, Opacity = 0 };
        try
        {
            translator.Show(); Drain();
            var root = (FrameworkElement)translator.Content;
            Render(root, "translation", root.RenderSize);
        }
        finally { translator.Close(); }
        Console.WriteLine("2.7 RELIABILITY: fallback, clipboard retries, layout changes, editable tables, masks and simulated translation verified.");
    }

    private sealed class TranslationFixture : System.Net.Http.HttpMessageHandler
    {
        protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
        {
            var json = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            Require(json.RootElement.GetProperty("q").GetString() == "hello" && json.RootElement.GetProperty("target").GetString() == "zh",
                "Translation sends the requested text.");
            return new System.Net.Http.HttpResponseMessage { Content = new System.Net.Http.StringContent("{\"translatedText\":\"你好\"}") };
        }
    }

    private static void VerifyZoom()
    {
        var overlay = new CaptureOverlayWindow(Sample()) { ShowActivated = false, Opacity = 0 };
        try
        {
            overlay.Show(); Drain();
            var viewport = (Rect)Call(overlay, "ToolbarViewport")!;
            var action = (Border)overlay.FindName("ActionBar");
            action.Visibility = Visibility.Visible;
            var tall = new Rect(viewport.Left + 8, viewport.Top + 5, viewport.Width / 2, viewport.Height - 10);
            Set(overlay, "_selection", tall);
            Call(overlay, "PositionActionBar"); Drain();
            if (viewport.Height >= 760)
                Require(((WrapPanel)overlay.FindName("CaptureBarFlow")).Orientation == Orientation.Vertical &&
                    !tall.IntersectsWith(new Rect(new Point(Canvas.GetLeft(action), Canvas.GetTop(action)), action.RenderSize)), "Tall regions use a side toolbar.");
            var small = new Rect(viewport.Left + viewport.Width * 0.08, viewport.Top + viewport.Height * 0.12,
                Math.Min(245, viewport.Width * 0.3), Math.Min(112, viewport.Height * 0.16));
            Set(overlay, "_selection", small);
            Call(overlay, "RenderSelection");
            Call(overlay, "PositionActionBar"); Drain();
            var quick = (ContextMenu)Call(overlay, "CreateMenu", true)!;
            Require(quick.Items.OfType<MenuItem>().Any(i => i.Tag as string == "Copy"), "Right-click offers quick actions.");
            var before = (Int32Rect)Call(overlay, "SelectedPixelRegion")!;
            Call(overlay, "SetEditZoom", 3d); Drain();
            var editor = (AnnotationEditorControl)overlay.FindName("CaptureInlineEditor");
            var surface = (Border)editor.FindName("SurfaceHost");
            Require(surface.Width > small.Width && overlay.CurrentSelection == small, "Enlarged view preserves the source region.");
            var content = (FrameworkElement)overlay.Content;
            Render(content, "zoom", content.RenderSize, 0.8);
            var snapshot = editor.Flatten();
            Require(snapshot.PixelWidth == before.Width && snapshot.PixelHeight == before.Height, "Zoom keeps original output size.");
            editor.ActivateConfiguredTool("Magnify");
            Require(editor.ActiveTool == "Magnify" && (string)((ComboBox)editor.FindName("EffectShapeBox")).SelectedValue == "Ellipse",
                "The default magnifier uses a round lens.");
            editor.ActivateConfiguredTool("Arrow");
            ((Slider)editor.FindName("ObjectOpacitySlider")).Value = 65;
            ((Slider)editor.FindName("ThicknessSlider")).Value = 6;
            Call(editor, "SetSelectedColor", "#FF00BBCC"); Call(editor, "SaveStyleSettings");
            editor.ActivateConfiguredTool("Text"); editor.ActivateConfiguredTool("Arrow");
            Require(((Slider)editor.FindName("ObjectOpacitySlider")).Value == 65 && ((Slider)editor.FindName("ThicknessSlider")).Value == 6 &&
                (string)Call(editor, "SelectedColor")! == "#FF00BBCC", "Individual tool styles survive tool changes.");
            Call(overlay, "SetEditZoom", 1d); Drain();
            Require(surface.Width == small.Width, "Zoom restores the original surface.");
        }
        finally { overlay.Close(); }
    }

    private static void WaitForImage(Image source)
    {
        for (var i = 0; i < 200 && source.Source == null; i++) { Thread.Sleep(10); Drain(); }
        Require(source.Source != null, "Image rendering finished.");
        Drain();
    }

    private static void VerifyStudio()
    {
        var first = Sample();
        var second = RecognitionTools.Mask(first, [new Int32Rect(52, 64, 215, 42)]);
        var delta = ImageStudio.Difference(first, second, default);
        Console.WriteLine($"Pixel changes {delta.Count} expected {215*42}");
        Require(delta.Count == 215 * 42 && ImageStudio.Difference(first, first, default).Count == 0, "Pixel differences are exact.");
        var data = new int[12 * 10];
        Array.Fill(data, -1);
        data[5 * 12 + 3] = unchecked((int)0xff000000);
        var white = BitmapSource.Create(12, 10, 96, 96, PixelFormats.Bgra32, null, data, 48);
        white.Freeze();
        var trimmed = ImageStudio.Trim(white, default);
        Require(trimmed.PixelWidth == 1 && trimmed.PixelHeight == 1, "White borders are trimmed precisely.");
        var tool = new ImageToolsWindow([first, second]) { ShowActivated = false, Opacity = 0 };
        try
        {
            tool.Show(); Drain();
            var mode = (ComboBox)tool.FindName("Mode");
            var image = (Image)tool.FindName("First");
            mode.SelectedIndex = 3;
            WaitForImage(image);
            var content = (FrameworkElement)tool.Content;
            Render(content, "changes", content.RenderSize);
            mode.SelectedIndex = 4;
            tool.MoveImage(1, 0);
            var design = (ToggleButton)tool.FindName("Design");
            design.IsChecked = true;
            design.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Slider)tool.FindName("Inset")).Value = 44;
            ((Slider)tool.FindName("Gap")).Value = 24;
            ((Slider)tool.FindName("Radius")).Value = 32;
            ((ComboBox)tool.FindName("Backdrop")).SelectedIndex = 2;
            ((CheckBox)tool.FindName("Shadow")).IsChecked = true;
            ((Slider)tool.FindName("Gap")).Value = 28;
            WaitForImage(image);
            var joined = (BitmapSource)image.Source;
            Require(joined.PixelWidth == 1556 && joined.PixelHeight == 508, "Collage style and gap dimensions.");
            var pixel = new byte[4];
            joined.CopyPixels(new Int32Rect(144, 124, 1, 1), pixel, 4, 0);
            Require(pixel.SequenceEqual(new byte[] { 0, 0, 0, 255 }), "The reordered masked image appears first.");
            Render(content, "collage", content.RenderSize);
            LocalizationService.Apply(tool, LocalizationService.TraditionalChinese);
            Drain();
            Render(content, "collage-zh-hant", content.RenderSize);
        }
        finally { tool.Close(); }
    }

    private static void VerifyImageTools()
    {
        var image = Sample();
        var small = CaptureService.Crop(image, new Int32Rect(0, 0, 200, 100));
        var horizontal = ImageStudio.Compose([small, image], new StudioOptions(2, 0, 0, false, 0, 0, 0, false), default);
        var vertical = ImageStudio.Compose([image, small], new StudioOptions(1, 0, 0, false, 0, 0, 0, false), default);
        Require(horizontal.PixelWidth == image.PixelWidth + 200 && horizontal.PixelHeight == image.PixelHeight &&
            vertical.PixelHeight == image.PixelHeight + 100 && vertical.PixelWidth == image.PixelWidth, "Joins preserve source sizes.");
        var tool = new ImageToolsWindow([image, RecognitionTools.Mask(image, [new Int32Rect(60, 65, 150, 37)])]) { ShowActivated = false, Opacity = 0 };
        try
        {
            tool.Show(); Drain();
            ((Slider)tool.FindName("Scale")).Value = 125;
            Require(((Image)tool.FindName("First")).Width == image.PixelWidth * 1.25 &&
                ((Image)tool.FindName("Second")).Width == image.PixelWidth * 1.25, "Compare zoom is synchronized.");
            Call(tool, "Fit"); Drain();
            var content = (FrameworkElement)tool.Content;
            Render(content, "compare", content.RenderSize);
        }
        finally { tool.Close(); }

        RecognizedWord[] words = [new("Name", 8, 8, 50, 15, 0, 99), new("Total", 205, 8, 50, 15, 1, 98),
            new("Jane", 9, 36, 50, 16, 2, 97), new("=1+1", 207, 36, 48, 16, 3, 96)];
        Require(RecognitionTools.Table(words) == $"Name\tTotal{Environment.NewLine}Jane\t'=1+1", "OCR builds tabular rows and escapes formula cells.");
        var sensitive = RecognitionTools.FindSensitive([new("abc@example.com", 4, 5, 125, 18, 0, 99),
            new("+852", 3, 40, 40, 15, 1, 99), new("12345678", 50, 40, 110, 15, 1, 99)], 200, 100);
        Require(sensitive.Count == 2, "Local redaction finds email and split phone numbers.");
        var masked = RecognitionTools.Mask(small, sensitive);
        var pixel = new byte[4];
        masked.CopyPixels(new Int32Rect(40, 10, 1, 1), pixel, 4, 0);
        Require(pixel.SequenceEqual(new byte[] {0, 0, 0, 255}), "Redaction is opaque.");
        var privateOverlay = new CaptureOverlayWindow(image, CaptureCompletionMode.Private);
        try
        {
            var actions = (Panel)privateOverlay.FindName("CaptureActionPanel");
            Require(actions.Children.OfType<Button>().All(b => b.Visibility != Visibility.Visible || (string)b.Tag is "Save" or "Copy" or "Cancel" or "OCR" or "Recapture"),
                "Private captures do not offer persistent pin, scroll, recording or quick-save actions.");
            Require(!((RecognitionControl)privateOverlay.FindName("CaptureRecognition")).AutoCopyEnabled, "Private OCR disables automatic clipboard output.");
            var before = HistoryService.List().Count;
            Call(privateOverlay, "CaptureRecognitionCompleted", privateOverlay, new RecognitionCompletedEventArgs(Result()));
            Require(HistoryService.List().Count == before, "Private OCR skips history.");
        }
        finally { privateOverlay.Close(); }
        var continuous = new CaptureOverlayWindow(image, CaptureCompletionMode.Continuous);
        Require(!continuous.ContinueRequested, "Cancel stops continuous capture.");
        Call(continuous, "FinishOutput", (object?)null);
        Require(continuous.ContinueRequested, "A successful output requests a fresh overlay.");
        Console.WriteLine("2.7 TOOLS: private and continuous capture, Escape, spreadsheet cells, masks, join and comparison verified.");
    }

    private static void VerifyVersionThree(string root)
    {
        Directory.CreateDirectory(root);
        var source = Sample();
        var settings = SettingsService.Load();
        Require(!settings.IndexNewCaptures && !settings.RecordingModifiers && !settings.RecordingPointerHalo, "Background features require opt-in.");
        var capture = HistoryService.Add(source);
        HistoryService.CommitIndex(capture.Id, capture.FileName, Result());
        Require(string.IsNullOrEmpty(HistoryService.Find(capture.Id)!.RecognizedText), "Index opt-out blocks writes.");
        settings.IndexNewCaptures = true;
        SettingsService.Save(settings);
        HistoryService.CommitIndex(capture.Id, "old.png", Result());
        Require(string.IsNullOrEmpty(HistoryService.Find(capture.Id)!.RecognizedText), "Stale revisions are ignored.");
        HistoryService.CommitIndex(capture.Id, capture.FileName, Result());
        var stored = HistoryService.Find(capture.Id)!;
        Require(stored.RecognizedText == Result().Text && stored.SourceKind == capture.SourceKind, "Index preserves source.");
        settings.IndexNewCaptures = false;
        SettingsService.Save(settings);

        var area = new System.Drawing.Rectangle(-1920, -100, 1920, 1080);
        var tiles = Enumerable.Range(0, 7).Select(i => PinnedImageWindow.Tile(area,7,i,1000,800)).ToList();
        Require(tiles.All(r => area.Contains(r) && tiles.Count(other => r.IntersectsWith(other)) == 1), "Tiled pins fit without overlap.");
        var styled = PageRenderer.Style(source, new ExportStyle(480, 2, "SnapAnchor", false));
        Require(styled.PixelWidth == 480 && styled.PixelHeight > 280, "Frame, watermark and output size.");
        var pdf = Path.Combine(root, "test.pdf");
        PageRenderer.Export([source,styled], pdf, "pdf", 92);
        var content = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(pdf));
        Require(content.StartsWith("%PDF-") && content.Contains("/Count 2") && content.Contains("%%EOF"), "Two-page PDF is complete.");
        var batch = Path.Combine(root, "batch");
        PageRenderer.Export([source,styled], batch, "webp", 92);
        Require(Directory.GetFiles(batch, "*.webp").Length == 2, "Batch export writes each image.");
        try { PageRenderer.Export([source], pdf, "pdf", 92); throw new InvalidOperationException("Overwrote existing PDF."); }
        catch (IOException) { }
        Require(System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(pdf)) == content, "Existing output survives a collision.");

        var bottom = CaptureService.Crop(source, new Int32Rect(0, 190, 720, 230));
        var result = new ScrollingCaptureResult(source, 2, false, Strips: [new JoinStrip(bottom, 20)]);
        Require(ScrollingCaptureService.Adjust(result, [24]).PixelHeight == 416 &&
            ScrollingCaptureService.Adjust(result, [16]).PixelHeight == 424, "Join adjustment recovers or removes rows.");
        var overlay = PageRenderer.Overlay(source, RecognitionTools.Rows(Result().RecognizedWords).ToArray(), ["測試", "翻譯"]);
        Require(overlay.PixelWidth == source.PixelWidth && ImageStudio.Difference(source, overlay, default).Count > 0, "Translated rows change image content.");

        using var client = new System.Net.Http.HttpClient(new ModelFixture());
        var reply = Task.Run(() => AssistantWindow.GenerateAsync(client, "test", 0, "sample", source, default)).GetAwaiter().GetResult();
        Require(reply == "ok", "Local assistant handles the model reply.");
        var studio = new ExportWindow([source,styled]) { ShowActivated = false, Opacity = 0 };
        try
        {
            studio.Show();
            ((ComboBox)studio.FindName("Frame")).SelectedIndex = 2;
            ((TextBox)studio.FindName("Mark")).Text = "SnapAnchor";
            LocalizationService.Apply(studio, LocalizationService.TraditionalChinese);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!((Button)studio.FindName("Export")).IsEnabled || ((Image)studio.FindName("Preview")).Source == null)
            {
                Drain();
                if (timer.Elapsed.TotalSeconds > 8) throw new InvalidOperationException("Export preview timed out.");
                Thread.Sleep(10);
            }
            var panel = (FrameworkElement)studio.Content;
            panel.UpdateLayout();
            Render(panel, "export-zh-hant", panel.RenderSize);
            studio.Width = 680; studio.Height = 510; Drain(); panel.UpdateLayout();
            var button = (Button)studio.FindName("Export");
            Require(new Rect(panel.RenderSize).Contains(button.TransformToAncestor(panel).TransformBounds(new Rect(button.RenderSize))),
                "Export remains accessible in compact layout.");
        }
        finally { studio.Close(); }
        var privateStudio = new ExportWindow([source], privacy: true);
        Require(((Button)privateStudio.FindName("Remember")).Visibility == Visibility.Collapsed &&
            ((CheckBox)privateStudio.FindName("QuickFolder")).IsChecked == false, "Private exports require an explicit destination.");
        privateStudio.Close();
        var commands = new CommandWindow([("Copy link", () => { }), ("Export studio", () => { })]);
        ((TextBox)commands.FindName("Query")).Text = "studio ex";
        Require(((ListBox)commands.FindName("Results")).Items.Count == 1, "Command search matches tokens in any order.");
        commands.Close();
        var joins = new JoinReviewWindow(result) { ShowActivated = false, Opacity = 0 };
        try
        {
            joins.Show(); Drain();
            Require(((Button)joins.FindName("Accept")).IsEnabled && joins.Result.PixelHeight == 420, "Join review preserves the starting capture.");
            var layout = (FrameworkElement)joins.Content;
            Render(layout, "review-joins", layout.RenderSize);
        }
        finally { joins.Close(); }
        Console.WriteLine("3.0: commands, PDF and batch output, index opt-in, pin layout, seam edits, translation overlay and simulated local assistant verified.");
    }

    private sealed class ModelFixture : System.Net.Http.HttpMessageHandler
    {
        protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
        {
            Require(request.RequestUri?.IsLoopback == true && request.RequestUri.Port == 11434, "Only the local model endpoint is used.");
            using var json = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            Require(json.RootElement.GetProperty("prompt").GetString() == "sample" && !json.RootElement.TryGetProperty("images", out _),
                "Text tasks do not send image pixels.");
            return new System.Net.Http.HttpResponseMessage { Content = new System.Net.Http.StringContent("{\"response\":\"ok\"}") };
        }
    }

    private static void VerifyRecognitionEditor()
    {
        var control = new RecognitionControl();
        var host = new Window { Content = control };
        var uncertain = Result() with { Words = Result().RecognizedWords.Select((w,i) => i == 1 ? w with { Confidence = 45 } : w).ToList() };
        control.LoadImageAsync(Sample(), uncertain).GetAwaiter().GetResult();
        Require(((Canvas)control.FindName("WordMarks")).Children.Count == 1, "A low confidence word is marked on the source.");
        Render(control, "ocr-review", new Size(900, 510));
        var box = (TextBox)control.FindName("ResultBox");
        box.Select(0,0);
        Call(control, "Next_Click", control, new RoutedEventArgs());
        Require(box.SelectedText == "makes", "Review selects the uncertain word for correction.");
        Require(!box.IsReadOnly && box.Text.Contains("SnapAnchor"), "Cached OCR opens immediately as editable text.");
        Call(control, "ReviewMasks_Click", control, new RoutedEventArgs());
        Require(((Border)control.FindName("Review")).Visibility == Visibility.Visible && !((Button)control.FindName("MaskCopy")).IsEnabled,
            "An unmasked image cannot be copied as a redacted result.");
        Require(control.DismissReview(), "Review can be cancelled.");
        box.Text = "Corrected text\nhttps://example.com";
        box.Select(0, 9);
        Require((string)Call(control, "ActionText")! == "Corrected", "Copy/search use the edited selection.");
        Require(!((Button)control.FindName("OpenButton")).IsEnabled, "A non-link text selection disables Open link.");
        box.Select(0, 0);
        Require(((Button)control.FindName("OpenButton")).IsEnabled, "Web links are detected after editing, including later lines.");
        foreach (var theme in new[] { "Light", "Dark" })
        foreach (var size in new[] { new Size(960, 560), new Size(620, 580), new Size(460, 440) })
        {
            ApplicationThemeService.Apply(theme);
            Require(control.Background is SolidColorBrush background && background.Color == (theme == "Dark" ? Color.FromRgb(32, 33, 36) : Color.FromRgb(246, 247, 249)), "The OCR editor follows live theme changes.");
            Layout(control, size); Drain(); Layout(control, size);
            var result = (Border)control.FindName("ResultFrame");
            var bounds = result.TransformToAncestor(control).TransformBounds(new Rect(result.RenderSize));
            Require(new Rect(new Point(), size).Contains(bounds), "The OCR editor fits a compact window.");
            Require(box.ActualHeight >= 80 && ((Button)control.FindName("CopyButton")).ActualHeight >= 30, "OCR text and actions remain usable at compact sizes.");
            Render(control, $"ocr-editor-{theme.ToLowerInvariant()}-{size.Width:N0}", size);
        }
        box.Text = "";
        Require(!((Button)control.FindName("CopyButton")).IsEnabled, "Empty edited results cannot be copied.");
        ApplicationThemeService.Apply("Light");
        var contact = new RecognitionResult("Contact\nEmail   team@example.com", "", "", Words:
            [new("Contact", 70, 70, 90, 26, 0, 98), new("Email", 70, 130, 64, 26, 1, 98),
             new("team@example.com", 180, 130, 184, 26, 1, 98)]);
        control.LoadImageAsync(Sample(contact), contact).GetAwaiter().GetResult();
        Call(control, "ReviewMasks_Click", control, new RoutedEventArgs());
        Require(((Canvas)control.FindName("MaskCanvas")).Children.Count == 1 && ((Button)control.FindName("MaskCopy")).IsEnabled,
            "Review shows an email mask and enables copying.");
        Render(control, "ocr-masks", new Size(900, 570));
        Set(control, "_chosen", 0);
        Set(control, "_start", new Point(200, 140));
        var moved = (Rect)Call(control, "DragBounds", new Point(-200, -200))!;
        Require(moved.Left == 0 && moved.Top == 0, "Dragged masks stay inside the image.");
        Call(control, "MaskDelete_Click", control, new RoutedEventArgs());
        Require(!((Button)control.FindName("MaskCopy")).IsEnabled, "Removed masks cannot be copied.");
        Call(control, "MaskUndo_Click", control, new RoutedEventArgs());
        Require(((Button)control.FindName("MaskCopy")).IsEnabled, "Mask undo restores the removed area.");
        ((Button)control.FindName("MaskUndo")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!((Button)control.FindName("MaskCopy")).IsEnabled, "Undoing the last mask disables masked output.");
        host.Close();
    }

    private static void RenderMenu(ContextMenu menu, string name)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SNAPANCHOR_UI_RENDER_ROOT"))) return;
        menu.IsOpen = true;
        try
        {
            Drain();
            Render(menu, name, menu.RenderSize, 1.5);
            if (menu.Items.OfType<MenuItem>().FirstOrDefault(i => i.HasItems) is { } options)
            {
                options.IsSubmenuOpen = true;
                Drain();
                Require(options.Items[0] is MenuItem { IsVisible: true, ActualWidth: > 0 }, "Pin options open in a visible submenu.");
                options.IsSubmenuOpen = false;
            }
        }
        finally { menu.IsOpen = false; Drain(); }
    }

    private static void VerifyOcrDoubleClick()
    {
        foreach (var target in new[] { "SelectableTextLayer", "LongSelectableTextLayer", "WordMarks" })
        {
            var source = target == "LongSelectableTextLayer"
                ? CaptureService.Crop(Sample(), new Int32Rect(0, 0, 140, 420)) : Sample();
            var pin = new PinnedImageWindow(source, applyTextSelectableDefault: false) { Opacity = 0, ShowActivated = false };
            var closed = false;
            pin.Closed += (_, _) => closed = true;
            try
            {
                pin.Show();
                Set(pin, "_recognizedWords", Result().RecognizedWords);
                Set(pin, "_recognizedTextSource", source);
                Set(pin, "_selectableTextResult", Result());
                FrameworkElement surface;
                if (target == "WordMarks")
                {
                    pin.BeginRecognitionMode();
                    var editor = (RecognitionControl)pin.FindName("InlineRecognition");
                    surface = (FrameworkElement)editor.FindName("WordMarks");
                    var text = (TextBox)editor.FindName("ResultBox");
                    text.RaiseEvent(DoubleClick());
                    Require(!closed, "double-clicking editable OCR text keeps the pin open");
                }
                else
                {
                    ((Task)Call(pin, "SetTextSelectableAsync", true)!).GetAwaiter().GetResult();
                    surface = (FrameworkElement)pin.FindName(target);
                }
                Drain();
                var click = DoubleClick();
                surface.RaiseEvent(click);
                Require(click.Handled && closed, $"double-clicking {target} closes the OCR pin");
            }
            finally { if (!closed) pin.Close(); }
        }
        Console.WriteLine("PIN OCR: double-click closes regular pins, long pins and preview. The text editor stays open.");

        static System.Windows.Input.MouseButtonEventArgs DoubleClick()
        {
            var mouse = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                Environment.TickCount, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent };
            typeof(System.Windows.Input.MouseButtonEventArgs).GetProperty("ClickCount")!.SetValue(mouse, 2);
            return mouse;
        }
    }

    private static void VerifySelectableText()
    {
        var pin = new PinnedImageWindow(Sample(), applyTextSelectableDefault: false);
        try
        {
            var menu = (ContextMenu)Call(pin, "BuildPinMenu")!;
            Require(menu.Items.OfType<MenuItem>().Take(5).Select(i => i.InputGestureText).SequenceEqual(new[] { "Ctrl+C", "E", "C", "R", "Ctrl+S" }),
                "Pin menu shows shortcuts for copy, annotate, crop, OCR and save.");
            Set(pin, "_recognizedWords", Result().RecognizedWords);
            Set(pin, "_selectableTextResult", Result());
            Set(pin, "_recognizedTextSource", pin.GetType().GetField("_source", Private)!.GetValue(pin));
            Set(pin, "_textSelectable", true);
            var frame = (FrameworkElement)pin.Content;
            Layout(frame, new Size(720, 420));
            Call(pin, "RebuildSelectableTextLayers"); Drain(); Layout(frame, new Size(720, 420));
            Call(pin, "SelectAllRecognizedText");
            var bar = (Border)pin.FindName("TextSelectionToolbar");
            Layout(frame, new Size(720, 420));
            Require(bar.Visibility == Visibility.Visible && ((string)Call(pin, "SelectedRecognizedText")!).Contains("SnapAnchor"), "Ctrl+A selects the recognized text in reading order.");
            var selectedMenu = (ContextMenu)Call(pin, "BuildPinMenu")!;
            Require(selectedMenu.Items[0] is MenuItem { Header: "Copy selected text", InputGestureText: "Ctrl+C" } &&
                selectedMenu.Items[1] is MenuItem { Header: "Copy image", InputGestureText: "" }, "Selected text has priority over image copy.");
            Require(bar.Margin.Top + bar.ActualHeight <= 70, "The OCR toolbar does not cover the selected text.");
            foreach (var theme in new[] { "Light", "Dark" })
            {
                ApplicationThemeService.Apply(theme);
                Layout(frame, new Size(720, 420));
                Render(frame, $"ocr-selection-{theme.ToLowerInvariant()}", new Size(720, 420));
            }
            foreach (var language in new[] { LocalizationService.TraditionalChinese, LocalizationService.SimplifiedChinese })
            {
                LocalizationService.Apply(bar, language);
                Layout(frame, new Size(220, 240)); Call(pin, "PositionTextSelectionToolbar", true); Layout(frame, new Size(220, 240));
                Require(bar.ActualWidth <= 212 && bar.ActualHeight >= 30, "Localized OCR actions wrap inside a narrow pin.");
            }
            pin.ShowActivated = false;
            pin.Opacity = 0;
            pin.Show(); Drain();
            RenderMenu(menu, "pin-menu-dark");
            LocalizationService.Configure(LocalizationService.TraditionalChinese);
            RenderMenu((ContextMenu)Call(pin, "BuildPinMenu")!, "pin-menu-zh-hant");
            LocalizationService.Configure(LocalizationService.English);
            ApplicationThemeService.Apply("Light");
            RenderMenu(menu, "pin-menu");
            ApplicationThemeService.Apply("Dark");
            var handle = new WindowInteropHelper(pin).Handle;
            NativeMethods.GetWindowRect(handle, out var original);
            pin.BeginRecognitionMode(); Drain();
            NativeMethods.GetWindowRect(handle, out var editing);
            var work = DisplayTopologyService.WorkingAreaForWindowPixels(handle);
            Require(editing.Width >= Math.Min(640, work.Width - 24) && editing.Height >= Math.Min(440, work.Height - 24), "A small pin opens a usable text editor.");
            Require(work.Contains(new System.Drawing.Rectangle(editing.Left, editing.Top, editing.Width, editing.Height)), "The text editor fits in the monitor work area.");
            Call(pin, "ExitInlineMode"); Drain();
            NativeMethods.GetWindowRect(handle, out var restored);
            Require(Math.Abs(original.Left - restored.Left) <= 1 && Math.Abs(original.Top - restored.Top) <= 1 && Math.Abs(original.Width - restored.Width) <= 1 && Math.Abs(original.Height - restored.Height) <= 1,
                "Closing the OCR editor restores the original pin bounds.");
        }
        finally { pin.Close(); }
    }

    private static void RenderIconCatalog()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SNAPANCHOR_UI_RENDER_ROOT"))) return;
        ToolbarThemeService.Apply("Compact");
        var page = new StackPanel { Background = new SolidColorBrush(Color.FromRgb(238, 242, 247)), Margin = new Thickness(0) };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(30, 24, 30, 20) };
        var logo = new BitmapImage(new Uri("pack://application:,,,/SnapAnchor;component/Assets/SnapAnchor-icon-512.png"));
        header.Children.Add(new Image { Source = logo, Width = 70, Height = 70, Margin = new Thickness(0, 0, 18, 0) });
        var heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock { Text = "SnapAnchor", FontFamily = new FontFamily("Segoe UI"), FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(32, 33, 36)) });
        heading.Children.Add(new TextBlock { Text = "Capture · annotate · pin   /   Original icon redesign", FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(97, 103, 115)), Margin = new Thickness(0, 5, 0, 0) });
        header.Children.Add(heading);
        var sizes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(75, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var size in new[] { 16, 24, 32, 48 })
        {
            var sample = new StackPanel { Width = 64, VerticalAlignment = VerticalAlignment.Bottom };
            sample.Children.Add(new Image { Source = logo, Width = size, Height = size });
            sample.Children.Add(new TextBlock { Text = $"{size}px", FontSize = 11, Foreground = Brushes.DimGray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) });
            sizes.Children.Add(sample);
        }
        header.Children.Add(sizes); page.Children.Add(header);
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24, 0, 24, 0) };
        var icons = new[] { "Rectangle", "Ellipse", "Arrow", "Line", "Pencil", "Marker", "Blur", "Text", "Eraser", "Magnify", "Number", "Callout", "Undo", "Redo", "Pin", "PinThumbnail", "Copy", "Save", "QuickSave", "LongCapture", "Record", "Ocr", "Recapture", "Apply", "Cancel", "Workspace", "History", "Settings" };
        var labels = new[] { "Rectangle", "Ellipse", "Arrow", "Line", "Pencil", "Marker", "Blur", "Text", "Eraser", "Magnify", "Number", "Callout", "Undo", "Redo", "Pin", "Thumbnail", "Copy", "Save", "Quick save", "Scroll", "Record", "OCR", "Recapture", "Apply", "Cancel", "Workspace", "History", "Settings" };
        foreach (var theme in new[] { "Light", "Dark" })
        {
            ApplicationThemeService.Apply(theme);
            var card = new Border { Width = 466, CornerRadius = new CornerRadius(12), Padding = new Thickness(18), Margin = new Thickness(0, 0, 20, 0) };
            foreach (var key in Application.Current.Resources.Keys) card.Resources[key] = Application.Current.Resources[key];
            card.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
            var contents = new StackPanel(); card.Child = contents;
            var title = new TextBlock { Text = $"{theme} appearance", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush"); contents.Children.Add(title);
            var catalog = new UniformGrid { Columns = 6 };
            for (var index = 0; index < icons.Length; index++)
            {
                var item = new StackPanel { Height = 68 };
                var prefix = index >= 25 ? "Navigation" : "Toolbar";
                var glyph = new System.Windows.Shapes.Path { Data = (Geometry)Application.Current.FindResource(prefix + icons[index] + "Icon"), Width = 25, Height = 25, StrokeThickness = 1.6, Stretch = Stretch.Uniform, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent, Margin = new Thickness(0, 5, 0, 7) };
                glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextBrush");
                if (icons[index] == "QuickSave") { glyph.StrokeThickness = 0; glyph.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextBrush"); }
                item.Children.Add(glyph);
                var label = new TextBlock { Text = labels[index], FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush"); item.Children.Add(label); catalog.Children.Add(item);
            }
            contents.Children.Add(catalog);
            var caption = new TextBlock { Text = "Compact toolbar · actual control size", FontSize = 11, Margin = new Thickness(0, 8, 0, 10) };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush"); contents.Children.Add(caption);
            var toolbar = new Border { Style = (Style)Application.Current.FindResource("SnapAnchorToolbarFrameStyle"), HorizontalAlignment = HorizontalAlignment.Left };
            var row = new StackPanel { Orientation = Orientation.Horizontal }; toolbar.Child = row;
            foreach (var name in new[] { "Rectangle", "Arrow", "Pencil", "Blur", "Text", "Pin", "Save", "Copy", "Ocr", "Cancel" })
                row.Children.Add(new Button { Style = (Style)Application.Current.FindResource("SnapAnchorToolbarButtonStyle"), Content = new System.Windows.Shapes.Path { Style = (Style)Application.Current.FindResource("ToolbarIconPathStyle"), Data = (Geometry)Application.Current.FindResource("Toolbar" + name + "Icon") } });
            contents.Children.Add(toolbar); cards.Children.Add(card);
        }
        page.Children.Add(cards);
        Render(page, "icon-redesign", new Size(1000, 650));
        ApplicationThemeService.Apply("Light");
    }

    private static RecognitionResult Result() => new("SnapAnchor makes capture simple.\nSelect text, correct it and copy.", "", "", Words:
        [new("SnapAnchor", 70, 70, 130, 24, 0, 98), new("makes", 210, 70, 70, 24, 0, 98), new("capture", 290, 70, 90, 24, 0, 98), new("simple.", 390, 70, 80, 24, 0, 98), new("Select text, correct it and copy.", 70, 130, 400, 24, 1, 98)]);

    private static BitmapSource Sample(RecognitionResult? fixture = null)
    {
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(239, 243, 248)), null, new Rect(0, 0, 720, 420));
            drawing.DrawRoundedRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(223, 226, 231)), 1), new Rect(36, 36, 648, 348), 12, 12);
            foreach (var word in (fixture ?? Result()).RecognizedWords)
                drawing.DrawText(new FormattedText(word.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 20, new SolidColorBrush(Color.FromRgb(32, 33, 36)), 1), new Point(word.X, word.Y));
        }
        var image = new RenderTargetBitmap(720, 420, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual); image.Freeze(); return image;
    }

    private static void Layout(FrameworkElement element, Size size) { element.Measure(size); element.Arrange(new Rect(size)); element.UpdateLayout(); }
    internal static void Render(FrameworkElement element, string name, Size size, double scale = 1)
    {
        var output = Environment.GetEnvironmentVariable("SNAPANCHOR_UI_RENDER_ROOT");
        if (string.IsNullOrWhiteSpace(output)) return;
        Layout(element, size);
        var image = new RenderTargetBitmap((int)(size.Width * scale), (int)(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(element); RequireRendered(image);
        Directory.CreateDirectory(output); CaptureService.SavePng(image, Path.Combine(output, name + ".png"));
    }
    internal static void RequireRendered(BitmapSource image)
    {
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(pixels, image.PixelWidth * 4, 0);
        for (var index = 3; index < pixels.Length; index += 4) if (pixels[index] != 0) return;
        throw new InvalidOperationException("The UI compositor returned an empty render; visual verification is unavailable.");
    }
    private static void Drain() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    private static object? Call(object target, string method, params object?[] values) => target.GetType().GetMethod(method, Private)!.Invoke(target, values);
    private static void Set(object target, string field, object? value) => target.GetType().GetField(field, Private)!.SetValue(target, value);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
