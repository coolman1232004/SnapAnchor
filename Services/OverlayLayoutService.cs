using System.Windows;

namespace SnapAnchor.Services;

internal static class OverlayLayoutService
{
    /// <summary>
    /// Prefers a panel below the selection, then above or beside it. The whole
    /// panel (including annotation properties) must fit outside the selection.
    /// </summary>
    public static Point PlaceBelowAndKeepVisible(Rect anchor, Size panel, Size viewport, double edgeMargin = 8, double preferredGap = 2)
    {
        return PlaceOutsideAndKeepVisible(anchor, panel, new Rect(new Point(), viewport), edgeMargin, preferredGap);
    }

    internal static Point PlaceOutsideAndKeepVisible(Rect anchor, Size panel, Rect viewport, double edgeMargin = 8, double preferredGap = 2)
    {
        var leftEdge = viewport.Left + edgeMargin;
        var topEdge = viewport.Top + edgeMargin;
        var maximumLeft = Math.Max(leftEdge, viewport.Right - panel.Width - edgeMargin);
        var maximumTop = Math.Max(topEdge, viewport.Bottom - panel.Height - edgeMargin);
        Point Clamp(Point point) => new(Math.Clamp(point.X, leftEdge, maximumLeft), Math.Clamp(point.Y, topEdge, maximumTop));
        var left = Math.Clamp(anchor.Right - panel.Width, leftEdge, maximumLeft);
        var top = Math.Clamp(anchor.Bottom - panel.Height, topEdge, maximumTop);
        var candidates = new[]
        {
            new Point(left, anchor.Bottom + preferredGap),
            new Point(left, anchor.Top - panel.Height - preferredGap),
            new Point(anchor.Right + preferredGap, top),
            new Point(anchor.Left - panel.Width - preferredGap, top)
        };
        double Overlap(Point point)
        {
            var intersection = Rect.Intersect(anchor, new Rect(point, panel));
            return intersection.IsEmpty ? 0 : intersection.Width * intersection.Height;
        }
        foreach (var candidate in candidates)
            if (candidate.X >= leftEdge && candidate.X <= maximumLeft && candidate.Y >= topEdge && candidate.Y <= maximumTop && Overlap(candidate) == 0)
                return candidate;
        // Full-screen selections have no outside space. Keep the least-covered
        // candidate visible; the user can move it with the toolbar grip.
        return candidates.Select(Clamp).OrderBy(Overlap).First();
    }
}
