using SkiaSharp;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Services;

internal sealed record StudioOptions(int Mode, int Gap, int Alignment, bool Trim, int Background, int Padding, int Radius, bool Shadow);

internal static class ImageStudio
{
    private static void Validate(long width, long height)
    {
        if (width < 1 || height < 1 || width > 65535 || height > 65535 || width * height > 40000000)
            throw new InvalidOperationException(LocalizationService.Current("Combined image too large. Select fewer images."));
    }

    private static BitmapSource Pixels(BitmapSource image) => image.Format == PixelFormats.Pbgra32
        ? image : new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);

    internal static BitmapSource Trim(BitmapSource source, CancellationToken token)
    {
        var image = Pixels(source);
        int width = image.PixelWidth, height = image.PixelHeight;
        int left = width, top = height, right = -1, bottom = -1;
        var row = new byte[4 * width];
        for (var y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            image.CopyPixels(new Int32Rect(0, y, width, 1), row, row.Length, 0);
            for (var i = 0; i < row.Length; i += 4)
            {
                if (row[i+3] == 0 || (row[i] == 255 && row[i+1] == 255 && row[i+2] == 255)) continue;
                left = Math.Min(left, i/4); right = Math.Max(right, i/4);
                top = Math.Min(top, y); bottom = y;
            }
        }
        if (right < left || (left == 0 && top == 0 && right == width-1 && bottom == height-1)) return source;
        return CaptureService.Crop(source, new Int32Rect(left, top, right-left+1, bottom-top+1));
    }

    internal static (BitmapSource Image, int Count) Difference(BitmapSource first, BitmapSource second, CancellationToken token)
    {
        int width = Math.Max(first.PixelWidth, second.PixelWidth), height = Math.Max(first.PixelHeight, second.PixelHeight);
        Validate(width, height);
        var output = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        var a = Pixels(first);
        var b = Pixels(second);
        var row = new int[width];
        var reference = new int[width];
        var changed = 0;
        for (int y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            Array.Clear(row);
            Array.Clear(reference);
            if (y < a.PixelHeight) a.CopyPixels(new Int32Rect(0, y, a.PixelWidth, 1), reference, width * 4, 0);
            if (y < b.PixelHeight) b.CopyPixels(new Int32Rect(0, y, b.PixelWidth, 1), row, width * 4, 0);
            for (var x = 0; x < width; x++)
            {
                var hasA = y < a.PixelHeight && x < a.PixelWidth;
                var hasB = y < b.PixelHeight && x < b.PixelWidth;
                if (!hasA && !hasB) continue;
                if (hasA != hasB || row[x] != reference[x])
                {
                    changed++;
                    row[x] = unchecked((int)0xffe21a41);
                }
                else
                {
                    var value = row[x];
                    var gray = 144 + ((value & 255) + ((value >> 8) & 255) + ((value >> 16) & 255)) / 7;
                    row[x] = unchecked((int)0xff000000) | gray * 0x010101;
                }
            }
            output.WritePixels(new Int32Rect(0, y, width, 1), row, width * 4, 0);
        }
        output.Freeze();
        return (output, changed);
    }

    internal static BitmapSource Compose(BitmapSource[] sources, StudioOptions options, CancellationToken token)
    {
        var images = options.Trim ? sources.Select(i => Trim(i, token)).ToArray() : sources;
        if (images.Length == 1 && options is { Background: 0, Padding: 0, Radius: 0, Shadow: false }) return images[0];
        int cols = options.Mode switch { 2 => images.Length, 4 => (int)Math.Ceiling(Math.Sqrt(images.Length)), _ => 1 };
        int rows = (images.Length + cols - 1) / cols;
        var widths = new int[cols];
        var heights = new int[rows];
        for (int i = 0; i < images.Length; i++)
        {
            widths[i%cols] = Math.Max(widths[i%cols], images[i].PixelWidth);
            heights[i/cols] = Math.Max(heights[i/cols], images[i].PixelHeight);
        }
        var pad = options.Shadow ? Math.Max(options.Padding, 24) : options.Padding;
        var gap = options.Gap;
        long w = widths.Sum(x => (long)x) + gap * (cols-1L) + pad * 2;
        long h = heights.Sum(y => (long)y) + gap * (rows-1L) + pad * 2;
        Validate(w, h);
        token.ThrowIfCancellationRequested();
        using var output = new SKBitmap((int)w, (int)h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        canvas.Clear(options.Background switch
        {
            1 => SKColors.White, 2 => new SKColor(225, 236, 254), 3 => new SKColor(26, 34, 50), _ => SKColors.Transparent
        });
        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 7);
        using var shadow = new SKPaint { Color = new SKColor(12, 23, 45, 62), IsAntialias = true,
            MaskFilter = blur };
        int x = pad, y = pad;
        for (int i = 0; i < images.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var image = Pixels(images[i]);
            int col = i % cols, line = i / cols;
            int left = x + (widths[col] - image.PixelWidth) * options.Alignment / 2;
            int top = y + (heights[line] - image.PixelHeight) * options.Alignment / 2;
            var rect = SKRect.Create(left, top, image.PixelWidth, image.PixelHeight);
            var radius = Math.Min(options.Radius, Math.Min(image.PixelWidth, image.PixelHeight) / 2);
            if (options.Shadow)
                canvas.DrawRoundRect(SKRect.Create(left, top + 5, image.PixelWidth, image.PixelHeight), radius, radius, shadow);
            using var tile = new SKBitmap(image.PixelWidth, image.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
            image.CopyPixels(Int32Rect.Empty, tile.GetPixels(), tile.ByteCount, tile.RowBytes);
            canvas.Save();
            if (radius > 0)
            {
                using var clip = new SKRoundRect(rect, radius);
                canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
            }
            canvas.DrawBitmap(tile, left, top);
            canvas.Restore();
            x += widths[col] + gap;
            if (col == cols-1) { x = pad; y += heights[line] + gap; }
        }
        token.ThrowIfCancellationRequested();
        var result = BitmapSource.Create(output.Width, output.Height, 96, 96, PixelFormats.Pbgra32, null,
            output.GetPixels(), output.ByteCount, output.RowBytes);
        result.Freeze();
        return result;
    }
}
