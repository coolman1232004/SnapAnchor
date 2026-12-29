using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Services;

internal sealed record ScrollingCaptureProgress(int FrameCount, int RejectedFrames, string Message, BitmapSource? Preview = null, int Part = 1);
internal sealed record ScrollingCaptureResult(BitmapSource Image, int FrameCount, bool Cancelled, int RejectedFrames = 0, string StopReason = "Completed", IReadOnlyList<JoinStrip>? Strips = null);
internal sealed record JoinStrip(BitmapSource Image, int Overlap);

internal static class ScrollingCaptureService
{
    private const int EscapeKey = 0x1B;
    internal const int FrameLimit = 500;

    public static Task<ScrollingCaptureResult> CaptureAsync(
        Rect screenRegion,
        AppSettings settings,
        CaptureParts parts,
        IntPtr scrollTarget = default,
        NativeMethods.NativePoint scrollPoint = default,
        CancellationToken cancellationToken = default,
        IProgress<ScrollingCaptureProgress>? progress = null,
        Func<bool>? stopRequested = null)
        => Task.Run(() => CaptureCoreAsync(settings, parts, () => CaptureService.CaptureScreenRect(screenRegion),
            (delta, system) => Scroll(scrollTarget, scrollPoint, delta, system),
            delay => Task.Delay(delay, cancellationToken),
            () => stopRequested?.Invoke() == true || (NativeMethods.GetAsyncKeyState(EscapeKey) & 0x8000) != 0,
            progress, cancellationToken, position: () => ElementDetectionService.ScrollPercentAsync(
                new Point(scrollPoint.X, scrollPoint.Y), scrollTarget)), cancellationToken);

    internal static async Task<ScrollingCaptureResult> CaptureCoreAsync(AppSettings settings, CaptureParts parts,
        Func<BitmapSource> capture, Action<int, bool> scroll, Func<int, Task> wait, Func<bool> stopRequested,
        IProgress<ScrollingCaptureProgress>? progress = null, CancellationToken cancellationToken = default,
        int? partHeight = null, Func<Task<double?>>? position = null)
    {
        var previousPixels = PixelFrame.From(capture());
        var segments = new List<PixelFrame> { previousPixels };
        var strips = new List<JoinStrip>();
        var extraBudget = 8 * 1024 * 1024;
        var frameCount = 1;
        var outputHeight = previousPixels.Height;
        var maximumHeight = Math.Max(outputHeight, partHeight ?? MaximumHeight(previousPixels.Width));
        var cancelled = false;
        var rejectedFrames = 0;
        var consecutiveDuplicates = 0;
        var consecutiveAlignmentFailures = 0;
        var automatic = settings.ScrollCaptureMaxFrames == 0;
        var stopReason = automatic ? "Safety limit reached. Continue from the last visible row." : "Frame limit reached. Enable automatic scrolling in Settings.";
        var maxFrames = automatic ? FrameLimit : Math.Clamp(settings.ScrollCaptureMaxFrames, 2, FrameLimit);
        var delay = Math.Clamp(settings.ScrollCaptureDelayMs, 150, 3000);
        // Short list panes can scroll more than one screen with the old five-click step.
        var activeWheelDelta = -120 * Math.Clamp(settings.ScrollCaptureWheelClicks, 1, Math.Clamp(outputHeight / 160, 1, 20));
        var lastPosition = position == null ? null : await position().ConfigureAwait(false);
        var observedMovement = false;
        var lastShift = 0;
        var previousDelta = 0d;
        var systemInput = false;

        progress?.Report(new ScrollingCaptureProgress(1, 0, LocalizationService.Current("Captured first frame"), Thumbnail(segments)));
        while (frameCount < maxFrames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (stopRequested())
            {
                cancelled = true;
                stopReason = "Stopped by user";
                break;
            }
            scroll(activeWheelDelta, systemInput);
            await wait(delay).ConfigureAwait(false);
            var currentPixels = PixelFrame.From(capture());
            if (currentPixels.Width != previousPixels.Width || currentPixels.Height != previousPixels.Height)
            {
                stopReason = "Capture size changed. Check the last row.";
                break;
            }
            var percent = position == null || lastPosition == null ? null : await position().ConfigureAwait(false);
            if (percent == null) lastPosition = null;
            var moved = percent > lastPosition;
            var alignment = FindVerticalAlignment(previousPixels, currentPixels, cancellationToken);
            // Wait in place before moving again so slow redraws cannot skip a full screen.
            if (alignment is null || alignment.Shift == 0 || (observedMovement && percent == lastPosition && percent != null))
            {
                await wait(Math.Max(100, delay / 2)).ConfigureAwait(false);
                currentPixels = PixelFrame.From(capture());
                if (currentPixels.Width != previousPixels.Width || currentPixels.Height != previousPixels.Height)
                {
                    stopReason = "Capture size changed. Check the last row.";
                    break;
                }
                if (position != null && lastPosition != null)
                {
                    percent = await position().ConfigureAwait(false);
                    moved = percent > lastPosition;
                    if (percent == null) lastPosition = null;
                }
                alignment = FindVerticalAlignment(previousPixels, currentPixels, cancellationToken);
            }
            if (observedMovement && percent != null && percent == lastPosition)
                alignment = new VerticalAlignment(0, 0, 1);
            // If the provider confirms motion but the pixels repeat, keep the last
            // measured step as a fallback for visually identical rows.
            if (moved && alignment?.Shift == 0 && lastShift > 0 && observedMovement && previousDelta > 0)
            {
                var scaled = (int)Math.Round(lastShift * (percent!.Value - lastPosition!.Value) / previousDelta);
                if (scaled > 0 && scaled < currentPixels.Height)
                    alignment = new VerticalAlignment(scaled, 0, 1);
            }
            if (alignment?.Shift == 0 && moved) alignment = null;
            if (alignment?.Shift == 0)
            {
                rejectedFrames++;
                consecutiveDuplicates++;
                progress?.Report(new ScrollingCaptureProgress(frameCount, rejectedFrames, LocalizationService.Current("Checking for more rows…"), Part: parts.Count + 1));
                if (consecutiveDuplicates >= 2)
                {
                    stopReason = "No more scrolling detected";
                    break;
                }
                systemInput = true;
                continue;
            }
            consecutiveDuplicates = 0;
            if (alignment is null)
            {
                rejectedFrames++;
                consecutiveAlignmentFailures++;
                // Roll back the failed wheel move and retry with a smaller
                // step. This prevents one transient mismatch from skipping a
                // section of the page.
                scroll(-activeWheelDelta, systemInput);
                await wait(delay).ConfigureAwait(false);
                activeWheelDelta = -120 * Math.Max(1, Math.Abs(activeWheelDelta) / 240);
                previousDelta = 0;
                progress?.Report(new ScrollingCaptureProgress(frameCount, rejectedFrames, LocalizationService.Current("Unmatched frame rolled back; retrying"), Part: parts.Count + 1));
                if (consecutiveAlignmentFailures >= 4)
                {
                    stopReason = "Could not find a reliable overlap";
                    break;
                }
                continue;
            }
            consecutiveAlignmentFailures = 0;
            cancellationToken.ThrowIfCancellationRequested();
            var addedRows = alignment.Shift;
            var start = currentPixels.Height - addedRows;
            // Split only between complete additions. Never discard the end of a frame.
            if (outputHeight + addedRows > maximumHeight)
            {
                strips.Clear();
                parts.Append(BuildImage(segments));
                segments.Clear();
                outputHeight = 0;
            }
            if (parts.Count == 0)
            {
                var extra = Math.Min(Math.Min(start, 64), extraBudget / currentPixels.Stride);
                extraBudget -= extra * currentPixels.Stride;
                var saved = currentPixels.Strip(start - extra, addedRows + extra);
                strips.Add(new JoinStrip(BuildImage([saved]), extra));
            }
            segments.Add(currentPixels.Strip(start, addedRows));
            outputHeight += addedRows;
            previousPixels = currentPixels;
            if (moved)
            {
                observedMovement = true;
                previousDelta = percent!.Value - lastPosition!.Value;
                lastShift = addedRows;
                lastPosition = percent;
            }
            frameCount++;
            progress?.Report(new ScrollingCaptureProgress(frameCount, rejectedFrames,
                LocalizationService.Format("Captured {0} frames", frameCount), Thumbnail(segments), parts.Count + 1));
            if (moved && percent >= 99.9999)
            {
                stopReason = "Reached the bottom";
                break;
            }
        }

        return new ScrollingCaptureResult(BuildImage(segments), frameCount, cancelled, rejectedFrames, stopReason, strips);
    }

    private static BitmapSource Thumbnail(List<PixelFrame> segments)
    {
        var width = segments[0].Width;
        var height = segments.Sum(s => s.Height);
        var scale = Math.Min(1, Math.Min(240d / width, 280d / height));
        var w = Math.Max(1, (int)(width*scale));
        var h = Math.Max(1, (int)(height*scale));
        var pixels = new byte[w*h*4];
        int offset = 0, index = 0;
        for (int y = 0; y < h; y++)
        {
            var row = y * height / h;
            while (row >= offset + segments[index].Height) offset += segments[index++].Height;
            var part = segments[index];
            for (int x = 0; x < w; x++)
                Buffer.BlockCopy(part.Bytes, (row - offset)*part.Stride + x*part.Width/w*4, pixels, (y*w+x)*4, 4);
        }
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w*4);
        result.Freeze();
        return result;
    }

    internal static BitmapSource Adjust(ScrollingCaptureResult capture, int[] trims)
    {
        var strips = capture.Strips!;
        var first = capture.Image.PixelHeight - strips.Sum(s => s.Image.PixelHeight - s.Overlap);
        if (first <= 0 || trims.Length != strips.Count) throw new ArgumentException(nameof(trims));
        var frames = new List<PixelFrame> { PixelFrame.From(CaptureService.Crop(capture.Image, new Int32Rect(0,0,capture.Image.PixelWidth,first))) };
        for (int i = 0; i < trims.Length; i++)
        {
            var frame = PixelFrame.From(strips[i].Image);
            frames.Add(frame.Strip(trims[i], frame.Height - trims[i]));
        }
        if (frames.Sum(f => f.Height) > MaximumHeight(capture.Image.PixelWidth))
            throw new InvalidOperationException(LocalizationService.Current("Reached the image size limit"));
        return BuildImage(frames);
    }

    internal static BitmapSource StitchFrames(IReadOnlyList<BitmapSource> frames)
    {
        if (frames.Count == 0) throw new ArgumentException("At least one frame is required.", nameof(frames));
        if (frames.Count == 1) return frames[0];
        var previous = PixelFrame.From(frames[0]);
        var segments = new List<PixelFrame> { previous };
        var totalHeight = previous.Height;
        var maximumHeight = MaximumHeight(previous.Width);
        for (var index = 1; index < frames.Count && totalHeight < maximumHeight; index++)
        {
            var current = PixelFrame.From(frames[index]);
            var alignment = FindVerticalAlignment(previous, current);
            if (alignment is null) break;
            if (alignment.Shift == 0) continue;
            var rows = Math.Min(alignment.Shift, maximumHeight - totalHeight);
            segments.Add(current.Strip(current.Height - alignment.Shift, rows));
            totalHeight += rows;
            previous = current;
        }
        return BuildImage(segments);
    }

    // Bound each bitmap independently. Taller results spill to temporary PNG parts.
    private static int MaximumHeight(int width) => Math.Min(50000, Math.Max(1, 128 * 1024 * 1024 / checked(width * 4)));

    private static BitmapSource BuildImage(IReadOnlyList<PixelFrame> segments)
    {
        var width = segments.Min(segment => segment.Width);
        var height = segments.Sum(segment => segment.Height);
        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        var destinationRow = 0;
        foreach (var segment in segments)
        {
            bitmap.WritePixels(new Int32Rect(0, destinationRow, width, segment.Height), segment.Bytes, segment.Stride, 0);
            destinationRow += segment.Height;
        }
        bitmap.Freeze();
        return bitmap;
    }

    internal static int? FindVerticalShift(BitmapSource previous, BitmapSource current) =>
        FindVerticalAlignment(PixelFrame.From(previous), PixelFrame.From(current))?.Shift;

    private sealed record VerticalAlignment(int Shift, double Score, double Confidence);

    private static VerticalAlignment? FindVerticalAlignment(PixelFrame previous, PixelFrame current, CancellationToken cancellationToken = default)
    {
        var width = Math.Min(previous.Width, current.Width);
        var height = Math.Min(previous.Height, current.Height);
        if (width < 24 || height < 40) return null;
        // Include zero (live counters can change while the list stays still) and
        // every small final shift. Sampling every Nth shift misses one-pixel text strokes.
        if (previous.Bytes.AsSpan().SequenceEqual(current.Bytes)) return new VerticalAlignment(0, 0, 1);
        var stationary = AlignmentScore(previous, current, width, height, 0);
        if (stationary == 0) return new VerticalAlignment(0, 0, 1);
        var scores = new List<(int Shift, double Score)>();
        var maximumShift = Math.Min(height - 24, (int)(height * 0.9));
        for (var shift = 1; shift <= maximumShift; shift++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            scores.Add((shift, AlignmentScore(previous, current, width, height, shift, quick: true)));
        }
        double bestScore = double.PositiveInfinity, secondScore = double.PositiveInfinity;
        var bestShift = 0;
        foreach (var candidate in scores.OrderBy(pair => pair.Score).Take(10))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var score = AlignmentScore(previous, current, width, height, candidate.Shift);
            if (score < bestScore)
            {
                secondScore = bestScore;
                bestScore = score;
                bestShift = candidate.Shift;
            }
            else secondScore = Math.Min(secondScore, score);
        }

        if (stationary <= bestScore * 1.12 + 0.02 && stationary < 14)
            return new VerticalAlignment(0, stationary, 1);
        if (bestShift == 0 || bestScore >= stationary * 0.97) return null;
        var confidence = double.IsFinite(secondScore)
            ? Math.Clamp((secondScore - bestScore) / Math.Max(1, secondScore), 0, 1)
            : 1;
        // Highly similar frames can have several neighbouring candidates;
        // score is authoritative there. Ambiguous, noisy frames require a
        // stronger margin over the runner-up.
        if (bestScore > 34 || (bestScore > 18 && confidence < 0.025)) return null;
        return new VerticalAlignment(bestShift, bestScore, confidence);
    }

    private static double AlignmentScore(PixelFrame previous, PixelFrame current, int width, int height, int shift, bool quick = false)
    {
        var overlap = height - shift;
        if (overlap < Math.Max(24, height / 12)) return double.PositiveInfinity;
        var xMargin = Math.Min(width / 6, 28);
        var yMargin = Math.Min(overlap / 6, Math.Max(3, height / 18));
        // Sticky app headers occupy the top of both frames equally and confuse
        // overlap matching; bias the score toward content below that band.
        var stickySkip = Math.Min(overlap / 4, Math.Max(12, height / 10));
        var yStart = yMargin + stickySkip;
        var xStep = Math.Max(2, width / (quick ? 48 : 180));
        var yStep = Math.Max(1, overlap / (quick ? 38 : 120));
        // Process names and icons are more stable than CPU and memory numbers.
        // Give the more consistent side extra weight when both sides have texture.
        var split = width / 2;
        double left = 0, right = 0, leftTexture = 0, rightTexture = 0;
        var leftCount = 0;
        var rightCount = 0;
        double total = 0;
        double weightTotal = 0;

        for (var y = yStart; y < overlap - yMargin; y += yStep)
        {
            double rowTotal = 0;
            double rowGradient = 0;
            var rowSamples = 0;
            for (var x = xMargin; x < width - xMargin; x += xStep)
            {
                var a = Luma(previous, x, y + shift);
                var b = Luma(current, x, y);
                var gradientA = Math.Abs(a - Luma(previous, Math.Min(width - 1, x + xStep), y + shift));
                var gradientB = Math.Abs(b - Luma(current, Math.Min(width - 1, x + xStep), y));
                // Truncation prevents a blinking caret or small animation from
                // dominating an otherwise exact page match.
                var error = Math.Min(64, Math.Abs(a - b)) + 0.35 * Math.Min(64, Math.Abs(gradientA - gradientB));
                rowTotal += error;
                if (x < split) { left += error; leftTexture += gradientA; leftCount++; }
                else { right += error; rightTexture += gradientA; rightCount++; }
                rowGradient += Math.Max(gradientA, gradientB);
                rowSamples++;
            }
            if (rowSamples == 0) continue;
            var textureWeight = Math.Clamp(rowGradient / (rowSamples * 12.0), 0.2, 1.0);
            total += (rowTotal / rowSamples) * textureWeight;
            weightTotal += textureWeight;
        }
        if (weightTotal <= 0) return double.PositiveInfinity;
        var score = total / weightTotal;
        if (leftTexture > leftCount && rightTexture > rightCount)
            score = score * 0.35 + Math.Min(left / leftCount, right / rightCount) * 0.65;
        return score;
    }

    private static int Luma(PixelFrame frame, int x, int y)
    {
        var offset = y * frame.Stride + x * 4;
        return (frame.Bytes[offset] * 29 + frame.Bytes[offset + 1] * 150 + frame.Bytes[offset + 2] * 77) >> 8;
    }

    private static void Scroll(IntPtr target, NativeMethods.NativePoint point, int wheelDelta, bool useSystemInput)
    {
        if (target != IntPtr.Zero && !useSystemInput)
        {
            var wheelParameter = new IntPtr(unchecked(wheelDelta << 16));
            var pointParameter = new IntPtr(unchecked((point.Y << 16) | (point.X & 0xFFFF)));
            if (NativeMethods.PostMessage(target, NativeMethods.WmMouseWheel, wheelParameter, pointParameter)) return;
        }

        if (target != IntPtr.Zero)
        {
            // A fallback wheel event follows the real pointer. Never redirect it to another window.
            if (!NativeMethods.GetCursorPos(out var cursor) ||
                NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(cursor), NativeMethods.GaRoot) !=
                NativeMethods.GetAncestor(target, NativeMethods.GaRoot)) return;
        }
        var inputs = new[]
        {
            new NativeMethods.Input
            {
                Type = NativeMethods.InputMouse,
                Data = new NativeMethods.InputUnion { Mouse = new NativeMethods.MouseInput { MouseData = unchecked((uint)wheelDelta), Flags = NativeMethods.MouseEventWheel } }
            }
        };
        NativeMethods.SendInput(1, inputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.Input>());
    }

    private sealed record PixelFrame(int Width, int Height, int Stride, byte[] Bytes)
    {
        internal PixelFrame Strip(int start, int rows)
        {
            var strip = new byte[checked(Stride * rows)];
            Buffer.BlockCopy(Bytes, start * Stride, strip, 0, strip.Length);
            return new PixelFrame(Width, rows, Stride, strip);
        }
        internal static PixelFrame From(BitmapSource source)
        {
            var converted = source.Format == PixelFormats.Bgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            var stride = converted.PixelWidth * 4;
            var bytes = new byte[stride * converted.PixelHeight];
            converted.CopyPixels(bytes, stride, 0);
            return new PixelFrame(converted.PixelWidth, converted.PixelHeight, stride, bytes);
        }
    }
}
