using SnapAnchor.Services;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static SnapAnchor.RecognitionSmoke.SmokeAssert;

namespace SnapAnchor.RecognitionSmoke;

internal static class ScrollCaptureSmoke
{
    internal static void Run()
    {
        Require(new AppSettings().ScrollCaptureMaxFrames == 0 &&
            SettingsService.Normalize(new AppSettings { SettingsSchemaVersion = 2, ScrollCaptureMaxFrames = 12 }).ScrollCaptureMaxFrames == 0 &&
            SettingsService.Normalize(new AppSettings { SettingsSchemaVersion = 2, ScrollCaptureMaxFrames = 27 }).ScrollCaptureMaxFrames == 27 &&
            SettingsService.Normalize(new AppSettings { SettingsSchemaVersion = 3, ScrollCaptureMaxFrames = 12 }).ScrollCaptureMaxFrames == 12,
            "new and legacy defaults scroll to end, explicit limits persist");

        const int width = 368, height = 264, step = 113, final = step * 68 + 7;
        var data = new byte[width * (final + height) * 4];
        new Random(4152).NextBytes(data);
        for (var i = 3; i < data.Length; i += 4) data[i] = 255;
        BitmapSource Frame(int offset, bool live, int tick)
        {
            var bytes = data.AsSpan(offset * width * 4, height * width * 4).ToArray();
            if (live)
            {
                // Fixed header, sparse app names and icons on the left, live counters on the right.
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var index = (y * width + x) * 4;
                    var line = (offset + y) % 22;
                    var color = y < 26 ? 205 : 250;
                    if (y >= 26 && line is >= 5 and < 17)
                    {
                        if (x is >= 18 and < 130 && bytes[index] < 64) color = 32;
                        if (x > 190 && x % 48 > 18 && (x * 17 + y * 7 + tick * 23) % 53 < 13) color = 75;
                    }
                    bytes[index] = bytes[index + 1] = bytes[index + 2] = (byte)color;
                }
            }
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bytes, width * 4);
            image.Freeze();
            return image;
        }

        ScrollingCaptureResult RunList(CaptureParts parts, int limit, bool live, int? maxHeight = null, int stopAt = int.MaxValue, bool reportPosition = false)
        {
            int pos = 0, moves = 0, ticks = 0;
            var result = ScrollingCaptureService.CaptureCoreAsync(new AppSettings { ScrollCaptureMaxFrames = limit }, parts,
                () => Frame(pos, live, ticks++),
                (wheel, _) =>
                {
                    pos = Math.Clamp(pos - Math.Sign(wheel) * step, 0, final);
                    if (++moves > 80) throw new InvalidOperationException("stationary list kept scrolling");
                }, _ => Task.CompletedTask, () => moves >= stopAt, partHeight: maxHeight,
                position: reportPosition ? () => Task.FromResult<double?>(100d * pos / final) : null).GetAwaiter().GetResult();
            if (limit == 0 && stopAt == int.MaxValue)
                Require(result.FrameCount == 70 && result.RejectedFrames == (reportPosition ? 0 : 2) && pos == final &&
                    result.StopReason == (reportPosition ? "Reached the bottom" : "No more scrolling detected"),
                    $"long list reached last row, live={live}, frames={result.FrameCount}, pos={pos}, skipped={result.RejectedFrames}, reason={result.StopReason}");
            return result;
        }

        using var single = new CaptureParts();
        var whole = RunList(single, 0, false);
        var output = new byte[data.Length];
        whole.Image.CopyPixels(output, width * 4, 0);
        Require(whole.Image.PixelHeight == final + height && output.SequenceEqual(data), "all 70 frames stitched pixel for pixel");
        Require(RunList(single, 0, true).Image.PixelHeight == final + height, "live list preserves short final movement");
        Require(RunList(single, 0, true, reportPosition: true).Image.PixelHeight == final + height, "stop on confirmed bottom after keeping final frame");
        Require(RunList(single, 5, false).FrameCount == 5, "custom frame cap");
        Require(RunList(single, 0, false, stopAt: 4) is { FrameCount: 5, Cancelled: true }, "manual stop preserves partial result");

        using var parts = new CaptureParts();
        var last = RunList(parts, 0, false, 1010);
        Require(parts.Count > 1, "long outputs are split instead of truncated");
        parts.Append(last.Image);
        var files = parts.Save(DiagnosticsService.DataDirectory);
        Array.Clear(output);
        int row = 0;
        foreach (var path in files)
        {
            using var file = File.OpenRead(path);
            var image = BitmapFrame.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            image.CopyPixels(output, width * 4, row * width * 4);
            row += image.PixelHeight;
        }
        Require(row == final + height && data.SequenceEqual(output), "PNG parts preserve every pixel in order");
        Console.WriteLine($"SCROLL: 70 frames, changing counters, 7px final shift, automatic end, manual limit, stop and {files.Length} lossless PNG parts verified");
    }
}
