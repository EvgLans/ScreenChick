using System.Collections.Immutable;

namespace ScreenChick.Model;

public enum MarkShape { Rectangle, Ellipse, Lasso }

/// <summary>
/// A numbered place on a shot. A zero-size area is a pin: a click rather than a drag.
/// Area bounds the shape whatever it is; Outline holds the lasso's points.
/// </summary>
public sealed record Mark(
    PixelRect Area, string Comment, MarkShape Shape = MarkShape.Rectangle, ImmutableArray<PixelPoint> Outline = default)
{
    /// <summary>A lasso drawn point by point; the last point joins the first.</summary>
    public static Mark Lasso(IReadOnlyList<PixelPoint> points)
    {
        var area = PixelRect.FromCorners(
            new PixelPoint(points.Min(p => p.X), points.Min(p => p.Y)),
            new PixelPoint(points.Max(p => p.X), points.Max(p => p.Y)));
        return new Mark(area, "", MarkShape.Lasso, [.. points]);
    }

    public bool Contains(PixelPoint p) => Area.Contains(p) && Shape switch
    {
        MarkShape.Ellipse => EllipseContains(p.X, p.Y),
        MarkShape.Lasso => LassoContains(p.X, p.Y),
        _ => true,
    };

    /// <summary>Whether any of the shape itself lies inside the rectangle, not just its bounds.</summary>
    public bool Intersects(PixelRect rect) => Area.Intersects(rect) && Shape switch
    {
        MarkShape.Ellipse => EllipseContains(
            Math.Clamp(Area.X + Area.Width / 2.0, rect.X, rect.Right),
            Math.Clamp(Area.Y + Area.Height / 2.0, rect.Y, rect.Bottom)),
        MarkShape.Lasso => LassoIntersects(rect),
        _ => true,
    };

    private bool EllipseContains(double x, double y)
    {
        // An ellipse squashed into a line has no inside, and its bounds are the line itself.
        if (Area.Width == 0 || Area.Height == 0) return true;
        var dx = (x - Area.X - Area.Width / 2.0) / (Area.Width / 2.0);
        var dy = (y - Area.Y - Area.Height / 2.0) / (Area.Height / 2.0);
        return dx * dx + dy * dy <= 1;
    }

    private bool LassoContains(double x, double y)
    {
        var inside = false;
        for (int i = 0, j = Outline.Length - 1; i < Outline.Length; j = i++)
        {
            var (a, b) = (Outline[i], Outline[j]);
            if (a.Y > y != b.Y > y && x < (double)(b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    private bool LassoIntersects(PixelRect rect)
    {
        for (int i = 0, j = Outline.Length - 1; i < Outline.Length; j = i++)
            if (SegmentTouches(Outline[j], Outline[i], rect)) return true;

        // No edge comes near the rectangle, so it is either wholly inside the lasso or wholly outside.
        return LassoContains(rect.X, rect.Y);
    }

    /// <summary>Liang–Barsky: the part of the segment within the rectangle is not empty.</summary>
    private static bool SegmentTouches(PixelPoint a, PixelPoint b, PixelRect rect)
    {
        double enter = 0, leave = 1;
        double dx = b.X - a.X, dy = b.Y - a.Y;

        bool Clip(double direction, double distance)
        {
            if (direction == 0) return distance >= 0;
            var t = distance / direction;
            if (direction < 0) enter = Math.Max(enter, t);
            else leave = Math.Min(leave, t);
            return enter <= leave;
        }

        return Clip(-dx, a.X - rect.X) && Clip(dx, rect.Right - a.X)
            && Clip(-dy, a.Y - rect.Y) && Clip(dy, rect.Bottom - a.Y);
    }
}
