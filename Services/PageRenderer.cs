using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using SnapAnchor.Models;

namespace SnapAnchor.Services;

internal sealed record ExportStyle(int MaxWidth, int Frame, string Mark, bool Mask);

internal static class PageRenderer
{
    private static FormattedText Label(string text, double size, Brush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, 1);

    private static BitmapSource Draw(int w, int h, Action<DrawingContext> render)
    {
        if ((long)w * h > 48000000 || w > 65535 || h > 65535)
            throw new InvalidOperationException(LocalizationService.Current("Image too large"));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) render(dc);
        var image = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return image;
    }

    internal static BitmapSource Overlay(BitmapSource image, List<RecognizedWord>[] rows, string[] translations)
        => Draw(image.PixelWidth, image.PixelHeight, dc =>
        {
            dc.DrawImage(image, new Rect(0, 0, image.PixelWidth, image.PixelHeight));
            for (var i = 0; i < rows.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(translations[i])) continue;
                var row = rows[i];
                var x = row.Min(w => w.X);
                var y = row.Min(w => w.Y);
                var width = row.Max(w => w.X + w.Width) - x;
                var height = row.Max(w => w.Y + w.Height) - y;
                var text = Label(translations[i], Math.Clamp(height, 10, 100), Brushes.Black);
                var scale = Math.Min(width / Math.Max(1, text.Width), height / Math.Max(1, text.Height));
                dc.DrawRectangle(Brushes.White, null, new Rect(x, y, width, height));
                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.DrawText(text, new Point());
                dc.Pop(); dc.Pop();
            }
        });

    internal static BitmapSource Style(BitmapSource image, ExportStyle style)
    {
        if (style.MaxWidth == 0 && style.Frame == 0 && style.Mark.Length == 0) return image;
        var pad = style.Frame == 0 ? 0 : Math.Clamp(image.PixelWidth / 20, 12, 64);
        var title = style.Frame == 2 ? 30 : 0;
        var width = image.PixelWidth + 2 * pad;
        var height = image.PixelHeight + 2 * pad + title;
        var scale = style.MaxWidth > 0 ? Math.Min(1, (double)style.MaxWidth / width) : 1;
        int w = Math.Max(1, (int)Math.Round(width * scale)), h = Math.Max(1, (int)Math.Round(height * scale));
        return Draw(w, h, dc =>
        {
            dc.PushTransform(new ScaleTransform((double)w / width, (double)h / height));
            var frame = new Rect(pad, pad, image.PixelWidth, image.PixelHeight + title);
            if (pad > 0)
            {
                var brush = new LinearGradientBrush(Color.FromRgb(23, 75, 176), Color.FromRgb(112, 216, 218), 35);
                brush.GradientStops.Add(new GradientStop(Color.FromRgb(98, 112, 227), 0.51));
                dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
                var shadow = new SolidColorBrush(Color.FromArgb(6, 0, 14, 56));
                for (var i = 14; i > 0; i--)
                    dc.DrawRoundedRectangle(shadow, null, new Rect(pad-i/2.0, pad+5-i/2.0, frame.Width+i, frame.Height+i), 10+i/2.0, 10+i/2.0);
                dc.PushClip(new RectangleGeometry(frame, 10, 10));
                dc.DrawRectangle(Brushes.White, null, frame);
                if (title > 0)
                {
                    dc.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(pad, pad, image.PixelWidth, title));
                    if (image.PixelWidth > 72)
                        for (int i = 0; i < 3; i++) dc.DrawEllipse(Brushes.SlateGray, null, new Point(pad + 16 + i*14, pad+15), 3.5, 3.5);
                }
            }
            dc.DrawImage(image, new Rect(pad, pad + title, image.PixelWidth, image.PixelHeight));
            if (pad > 0) dc.Pop();
            if (style.Mark.Length > 0)
            {
                var text = Label(style.Mark, Math.Clamp(width / 42, 12, 48), Brushes.White);
                var ratio = Math.Min(1, Math.Min(width / (text.Width + 36), height / (text.Height + 28)));
                dc.PushTransform(new TranslateTransform(width - (text.Width + 28)*ratio, height - (text.Height + 20)*ratio));
                dc.PushTransform(new ScaleTransform(ratio, ratio));
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(180, 15, 23, 42)), null, new Rect(0,0,text.Width+20,text.Height+10),6,6);
                dc.DrawText(text, new Point(10,5));
                dc.Pop(); dc.Pop();
            }
            dc.Pop();
        });
    }

    internal static void Export(IReadOnlyList<BitmapSource> pages, string path, string format, int quality)
    {
        if (pages.Count == 0) throw new ArgumentException(nameof(pages));
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (format == "pdf")
            {
                using var pdf = SKDocument.CreatePdf(temp) ?? throw new IOException(path);
                foreach (var image in pages)
                {
                    using var bitmap = new SKBitmap(image.PixelWidth, image.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
                    BitmapSource source = image.Format == PixelFormats.Pbgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
                    source.CopyPixels(Int32Rect.Empty, bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
                    var scale = Math.Min(0.75f, 14000f / Math.Max(bitmap.Width, bitmap.Height));
                    var canvas = pdf.BeginPage(bitmap.Width * scale, bitmap.Height * scale);
                    canvas.Clear(SKColors.White);
                    canvas.Scale(scale);
                    canvas.DrawBitmap(bitmap, 0, 0);
                    pdf.EndPage();
                }
                pdf.Close();
            }
            else
            {
                Directory.CreateDirectory(temp);
                for (int i = 0; i < pages.Count; i++)
                    CaptureService.SaveImage(pages[i], Path.Combine(temp, $"SnapAnchor-{i+1:000}.{format}"), quality);
            }
            if (format == "pdf") File.Move(temp, path);
            else Directory.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (Directory.Exists(temp))
            {
                foreach (var file in Directory.EnumerateFiles(temp, "SnapAnchor-*")) File.Delete(file);
                Directory.Delete(temp);
            }
        }
    }
}
