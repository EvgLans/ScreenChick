using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Settings;

namespace ScreenChick.Rendering;

/// <summary>
/// Renders freehand/straight lines, straight/curved arrows in four preset styles,
/// vector stickers, styled text, and all watermark modes through one WPF DrawingContext path.
/// </summary>
public static class DrawingRenderer
{
    private static readonly Brush DarkOutline = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
    private static readonly Brush LightOutline = Frozen(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly Typeface WatermarkFace =
        new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static Color ToMediaColor(StrokeColor c) => Color.FromRgb(c.R, c.G, c.B);

    public static void Draw(DrawingContext dc, DrawingItem item, PixelRect visible, double opacity = 1.0)
    {
        if (opacity < 1.0) dc.PushOpacity(opacity);
        try
        {
            switch (item)
            {
                case DrawnLine line:
                    DrawLine(dc, line);
                    break;
                case DrawnShape shape:
                    DrawShapeItem(dc, shape);
                    break;
                case DrawnArrow arrow:
                    DrawArrow(dc, arrow);
                    break;
                case DrawnSticker sticker:
                    DrawSticker(dc, sticker);
                    break;
                case DrawnText text:
                    DrawText(dc, text);
                    break;
                case DrawnWatermarkStamp stamp:
                    DrawWatermarkStamp(dc, stamp);
                    break;
                case DrawnWatermarkBand band:
                    DrawWatermarkBand(dc, band, visible);
                    break;
            }
        }
        finally
        {
            if (opacity < 1.0) dc.Pop();
        }
    }

    public static void DrawFullscreenWatermark(DrawingContext dc, FullscreenWatermark watermark, PixelRect visible)
    {
        var label = watermark.Text.Trim();
        if (label.Length == 0) return;

        var opacity = Math.Clamp(watermark.Opacity, 0.05, 1.0);
        var fontSize = Math.Max(10, watermark.FontSize);
        var brush = Frozen(ToMediaColor(watermark.Color));
        var ft = MakeWatermarkText(label, fontSize, brush);
        var stepX = Math.Max(ft.Width + fontSize * 2.2, fontSize * 4.0);
        var stepY = WatermarkRowStep(fontSize, ft.Height);

        dc.PushClip(new RectangleGeometry(new Rect(visible.X, visible.Y, visible.Width, visible.Height)));
        dc.PushOpacity(opacity);

        if (watermark.Mode == WatermarkMode.TileDiagonal)
        {
            var cx = visible.X + visible.Width / 2.0;
            var cy = visible.Y + visible.Height / 2.0;
            var diag = Math.Sqrt((double)visible.Width * visible.Width + (double)visible.Height * visible.Height);
            var startX = cx - diag / 2.0 - stepX;
            var endX = cx + diag / 2.0 + stepX;
            var startY = cy - diag / 2.0 - stepY;
            var endY = cy + diag / 2.0 + stepY;

            dc.PushTransform(new RotateTransform(-45, cx, cy));
            var row = 0;
            for (var y = startY; y <= endY; y += stepY, row++)
            {
                var offset = (row % 2) * (stepX / 2.0);
                for (var x = startX - offset; x <= endX; x += stepX)
                    dc.DrawText(ft, new Point(x, y));
            }
            dc.Pop();
        }
        else
        {
            var row = 0;
            for (var y = visible.Y + stepY * 0.35; y < visible.Bottom + ft.Height; y += stepY, row++)
            {
                var offset = (row % 2) * (stepX / 2.0);
                for (var x = visible.X - offset; x < visible.Right + stepX; x += stepX)
                    dc.DrawText(ft, new Point(x, y - ft.Height / 2.0));
            }
        }

        dc.Pop();
        dc.Pop();
    }

    /// <summary>
    /// Alternating blurred bands matching the watermark orientation (horizontal or 45° diagonal)
    /// to make automated watermark removal harder.
    /// </summary>
    public static Geometry WatermarkBlurStripes(PixelRect visible, FullscreenWatermark watermark)
    {
        var group = new GeometryGroup();
        var fontSize = Math.Max(10, watermark.FontSize);
        var ft = MakeWatermarkText(string.IsNullOrWhiteSpace(watermark.Text) ? "A" : watermark.Text.Trim(), fontSize, DarkOutline);
        var stepY = WatermarkRowStep(fontSize, ft.Height);
        var stripeHeight = Math.Max(18.0, ft.Height * 1.45);

        if (watermark.Mode == WatermarkMode.TileDiagonal)
        {
            var cx = visible.X + visible.Width / 2.0;
            var cy = visible.Y + visible.Height / 2.0;
            var diag = Math.Sqrt((double)visible.Width * visible.Width + (double)visible.Height * visible.Height);
            var startX = cx - diag / 2.0 - 40;
            var width = diag + 80;
            var startY = cy - diag / 2.0 - stepY;
            var endY = cy + diag / 2.0 + stepY;

            var row = 0;
            for (var y = startY; y <= endY; y += stepY, row++)
            {
                if (row % 2 == 0)
                    group.Children.Add(new RectangleGeometry(new Rect(startX, y + ft.Height / 2.0 - stripeHeight / 2.0, width, stripeHeight)));
            }
            group.Transform = new RotateTransform(-45, cx, cy);
            group.Freeze();
            var clipped = Geometry.Combine(group, new RectangleGeometry(new Rect(visible.X, visible.Y, visible.Width, visible.Height)), GeometryCombineMode.Intersect, null);
            clipped.Freeze();
            return clipped;
        }

        var r = 0;
        for (var y = visible.Y + stepY * 0.35; y < visible.Bottom + stripeHeight; y += stepY, r++)
        {
            if (r % 2 == 0)
            {
                var top = Math.Max(visible.Y, y - stripeHeight / 2.0);
                var bottom = Math.Min(visible.Bottom, y + stripeHeight / 2.0);
                if (bottom > top)
                    group.Children.Add(new RectangleGeometry(new Rect(visible.X, top, visible.Width, bottom - top)));
            }
        }
        group.Freeze();
        return group;
    }

    public static double WatermarkRowStep(int fontSize, double textHeight) =>
        Math.Max(textHeight * 2.6, fontSize * 3.0);

    public static Rect TextBounds(DrawnText text)
    {
        var ft = MakeDrawnText(text);
        var pad = Math.Max(4, text.FontSize * 0.15);
        return new Rect(
            text.Position.X - pad,
            text.Position.Y - pad,
            Math.Max(16, ft.WidthIncludingTrailingWhitespace) + pad * 2,
            Math.Max(16, ft.Height) + pad * 2);
    }

    public static Rect WatermarkStampBounds(DrawnWatermarkStamp stamp)
    {
        var label = stamp.Text.Trim();
        var fontSize = Math.Max(10, stamp.FontSize);
        var ft = MakeStampText(label.Length > 0 ? label : " ", fontSize, DarkOutline, stamp.Frame);

        switch (stamp.Frame)
        {
            case WatermarkFrame.Circle:
            {
                var r = CircleStampRadius(ft, fontSize);
                return new Rect(stamp.Center.X - r, stamp.Center.Y - r, r * 2, r * 2);
            }
            case WatermarkFrame.Square:
            {
                var side = Math.Max(ft.Width, ft.Height) + fontSize * 1.1;
                return new Rect(stamp.Center.X - side / 2.0, stamp.Center.Y - side / 2.0, side, side);
            }
            case WatermarkFrame.Triangle:
            {
                var (side, height) = TriangleStampSize(ft, fontSize);
                return new Rect(stamp.Center.X - side / 2.0, stamp.Center.Y - height * 0.56, side, height);
            }
            default:
            {
                var w = Math.Max(20, ft.Width) + fontSize * 0.4;
                var h = Math.Max(16, ft.Height) + fontSize * 0.3;
                return new Rect(stamp.Center.X - w / 2.0, stamp.Center.Y - h / 2.0, w, h);
            }
        }
    }

    public static bool WatermarkBandContainsY(DrawnWatermarkBand band, int y)
    {
        var half = Math.Max(16.0, band.FontSize * 0.95);
        return Math.Abs(y - band.Y) <= half;
    }

    private static void DrawText(DrawingContext dc, DrawnText text)
    {
        if (string.IsNullOrWhiteSpace(text.Text)) return;
        dc.DrawText(MakeDrawnText(text), new Point(text.Position.X, text.Position.Y));
    }

    private static FormattedText MakeDrawnText(DrawnText text)
    {
        var family = (!string.IsNullOrWhiteSpace(text.CustomFontPath) ? CustomAssets.LoadFontFamily(text.CustomFontPath) : null)
            ?? new FontFamily(TextFontCatalog.FamilyName(text.Font));

        var typeface = new Typeface(
            family,
            FontStyles.Normal,
            text.Bold ? FontWeights.Bold : FontWeights.Normal,
            FontStretches.Normal);

        return new FormattedText(
            text.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            Math.Max(8, text.FontSize),
            Frozen(ToMediaColor(text.Color)),
            1.0);
    }

    private static void DrawWatermarkStamp(DrawingContext dc, DrawnWatermarkStamp stamp)
    {
        var label = stamp.Text.Trim();
        if (label.Length == 0) return;

        var opacity = Math.Clamp(stamp.Opacity, 0.05, 1.0);
        var fontSize = Math.Max(10, stamp.FontSize);
        var brush = Frozen(ToMediaColor(stamp.Color));
        var ft = MakeStampText(label, fontSize, brush, stamp.Frame);
        var strokeW = Math.Max(2.0, fontSize * 0.11);
        var pen = RoundPen(brush, strokeW);
        var thinPen = RoundPen(brush, Math.Max(1.0, strokeW * 0.45));
        var center = new Point(stamp.Center.X, stamp.Center.Y);

        dc.PushOpacity(opacity);
        try
        {
            switch (stamp.Frame)
            {
                case WatermarkFrame.Circle:
                {
                    var r = CircleStampRadius(ft, fontSize);
                    dc.DrawEllipse(null, pen, center, r, r);
                    if (r > strokeW * 5) dc.DrawEllipse(null, thinPen, center, r - strokeW * 2.2, r - strokeW * 2.2);
                    DrawCenteredFormattedText(dc, ft, center);
                    break;
                }
                case WatermarkFrame.Square:
                {
                    var side = Math.Max(ft.Width, ft.Height) + fontSize * 1.1;
                    var rect = new Rect(center.X - side / 2.0, center.Y - side / 2.0, side, side);
                    var corner = Math.Max(4, side * 0.06);
                    dc.DrawRoundedRectangle(null, pen, rect, corner, corner);
                    if (side > strokeW * 10)
                    {
                        var inset = strokeW * 2.2;
                        var inner = new Rect(rect.X + inset, rect.Y + inset, rect.Width - inset * 2, rect.Height - inset * 2);
                        dc.DrawRoundedRectangle(null, thinPen, inner, Math.Max(2, corner - inset * 0.5), Math.Max(2, corner - inset * 0.5));
                    }
                    DrawCenteredFormattedText(dc, ft, center);
                    break;
                }
                case WatermarkFrame.Triangle:
                {
                    var (side, height) = TriangleStampSize(ft, fontSize);
                    var topY = center.Y - height * 0.56;
                    var bottomY = topY + height;
                    var top = new Point(center.X, topY);
                    var left = new Point(center.X - side / 2.0, bottomY);
                    var right = new Point(center.X + side / 2.0, bottomY);

                    var tri = new StreamGeometry();
                    using (var ctx = tri.Open())
                    {
                        ctx.BeginFigure(top, isFilled: false, isClosed: true);
                        ctx.LineTo(right, true, true);
                        ctx.LineTo(left, true, true);
                    }
                    tri.Freeze();
                    dc.DrawGeometry(null, pen, tri);

                    // Sit the text in the wider lower-middle zone so it stays clear of the sloped sides.
                    var textCenter = new Point(center.X, bottomY - ft.Height / 2.0 - fontSize * 0.42);
                    DrawCenteredFormattedText(dc, ft, textCenter);
                    break;
                }
                default:
                    DrawCenteredFormattedText(dc, ft, center);
                    break;
            }
        }
        finally
        {
            dc.Pop();
        }
    }

    private static void DrawWatermarkBand(DrawingContext dc, DrawnWatermarkBand band, PixelRect visible)
    {
        var label = band.Text.Trim();
        if (label.Length == 0) return;

        var opacity = Math.Clamp(band.Opacity, 0.05, 1.0);
        var fontSize = Math.Max(10, band.FontSize);
        var brush = Frozen(ToMediaColor(band.Color));
        var ft = MakeWatermarkText(label, fontSize, brush);
        var stepX = Math.Max(ft.Width + fontSize * 2.0, fontSize * 4.0);
        var halfH = ft.Height * 0.68;

        dc.PushOpacity(opacity);
        var linePen = RoundPen(brush, Math.Max(1.0, fontSize * 0.06));
        dc.DrawLine(linePen, new Point(visible.X, band.Y - halfH), new Point(visible.Right, band.Y - halfH));
        dc.DrawLine(linePen, new Point(visible.X, band.Y + halfH), new Point(visible.Right, band.Y + halfH));

        for (var x = visible.X + fontSize * 0.5; x < visible.Right + stepX; x += stepX)
            dc.DrawText(ft, new Point(x, band.Y - ft.Height / 2.0));
        dc.Pop();
    }

    private static FormattedText MakeWatermarkText(string text, int fontSize, Brush brush) => new(
        text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, WatermarkFace, fontSize, brush, 1.0);

    private static FormattedText MakeStampText(string text, int fontSize, Brush brush, WatermarkFrame frame)
    {
        var ft = MakeWatermarkText(text, fontSize, brush);
        if (frame != WatermarkFrame.None)
        {
            ft.MaxTextWidth = Math.Max(120, fontSize * 7.5);
            ft.TextAlignment = TextAlignment.Center;
        }
        return ft;
    }

    private static void DrawCenteredFormattedText(DrawingContext dc, FormattedText ft, Point center)
    {
        // When TextAlignment == Center, DrawText aligns around [0, MaxTextWidth] instead of [0, Width].
        var originX = ft.TextAlignment == TextAlignment.Center && ft.MaxTextWidth > 0
            ? center.X - ft.MaxTextWidth / 2.0
            : center.X - ft.Width / 2.0;
        dc.DrawText(ft, new Point(originX, center.Y - ft.Height / 2.0));
    }

    private static double CircleStampRadius(FormattedText ft, int fontSize) =>
        Math.Max(fontSize * 1.4, Math.Sqrt(ft.Width * ft.Width + ft.Height * ft.Height) / 2.0 + fontSize * 0.55);

    private static (double Side, double Height) TriangleStampSize(FormattedText ft, int fontSize)
    {
        var pad = fontSize * 0.45;
        var baseOffset = fontSize * 0.42;
        var neededWidthAtTop = ft.Width + pad * 2;
        var heightAtTextTop = baseOffset + ft.Height + pad * 0.5;
        var side = Math.Max(fontSize * 3.4, neededWidthAtTop + 2.0 * heightAtTextTop / Math.Sqrt(3.0));
        var height = side * Math.Sqrt(3.0) / 2.0;
        return (side, height);
    }

    private static void DrawShapeItem(DrawingContext dc, DrawnShape shape)
    {
        if (shape.Bounds.Width <= 0 && shape.Bounds.Height <= 0) return;

        var brush = Frozen(ToMediaColor(shape.Color));
        var fill = shape.Filled ? brush : null;
        var pen = shape.Filled ? null : RoundPen(brush, Math.Max(1.0, shape.Thickness));
        var r = new Rect(shape.Bounds.X, shape.Bounds.Y, shape.Bounds.Width, shape.Bounds.Height);

        switch (shape.Kind)
        {
            case GeometricKind.Ellipse:
                dc.DrawEllipse(fill, pen, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2);
                break;
            case GeometricKind.Triangle:
                dc.DrawGeometry(fill, pen, Polygon(
                    new Point(r.X + r.Width / 2, r.Top),
                    new Point(r.Right, r.Bottom),
                    new Point(r.Left, r.Bottom)));
                break;
            case GeometricKind.Diamond:
                dc.DrawGeometry(fill, pen, Polygon(
                    new Point(r.X + r.Width / 2, r.Top),
                    new Point(r.Right, r.Y + r.Height / 2),
                    new Point(r.X + r.Width / 2, r.Bottom),
                    new Point(r.Left, r.Y + r.Height / 2)));
                break;
            case GeometricKind.Star:
                dc.DrawGeometry(fill, pen, StarPolygon(r));
                break;
            default:
                dc.DrawRoundedRectangle(fill, pen, r, 2, 2);
                break;
        }
    }

    private static Geometry Polygon(params Point[] pts)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(pts[0], true, true);
            ctx.PolyLineTo(pts[1..], true, true);
        }
        g.Freeze();
        return g;
    }

    private static Geometry StarPolygon(Rect r)
    {
        var cx = r.X + r.Width / 2;
        var cy = r.Y + r.Height / 2;
        var rx = r.Width / 2;
        var ry = r.Height / 2;
        var pts = new Point[10];
        for (var i = 0; i < 10; i++)
        {
            var scale = i % 2 == 0 ? 1.0 : 0.42;
            var angle = -Math.PI / 2 + i * Math.PI / 5;
            pts[i] = new Point(cx + rx * scale * Math.Cos(angle), cy + ry * scale * Math.Sin(angle));
        }
        return Polygon(pts);
    }

    private static void DrawLine(DrawingContext dc, DrawnLine line)
    {
        if (line.Points.Length == 0) return;

        var brush = Frozen(ToMediaColor(line.Color));
        var thickness = Math.Max(1.0, line.Thickness);
        var first = line.Points[0];

        if (line.Points.Length == 1)
        {
            var radius = thickness / 2.0;
            dc.DrawEllipse(brush, null, new Point(first.X, first.Y), radius, radius);
            return;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(first.X, first.Y), isFilled: false, isClosed: false);
            for (var i = 1; i < line.Points.Length; i++)
                ctx.LineTo(new Point(line.Points[i].X, line.Points[i].Y), isStroked: true, isSmoothJoin: true);
        }
        geometry.Freeze();

        dc.DrawGeometry(null, RoundPen(brush, thickness), geometry);
    }

    private static void DrawArrow(DrawingContext dc, DrawnArrow arrow)
    {
        var p0 = new Point(arrow.Start.X, arrow.Start.Y);
        var p2 = new Point(arrow.End.X, arrow.End.Y);
        var (cx, cy) = arrow.ControlPoint();
        var p1 = new Point(cx, cy);

        var arcLen = EstimateArcLength(p0, p1, p2);
        if (arcLen < 2.0) return;

        var brush = Frozen(ToMediaColor(arrow.Color));
        var w = Math.Max(1.0, arrow.Thickness);

        switch (arrow.Style)
        {
            case ArrowStyle.Open:
                DrawOpenArrow(dc, p0, p1, p2, arcLen, brush, w);
                break;
            case ArrowStyle.Double:
                DrawFilledHeadArrow(dc, p0, p1, p2, arcLen, brush, w, bothEnds: true);
                break;
            case ArrowStyle.Block:
                DrawBlockArrow(dc, p0, p1, p2, arcLen, brush, arrow.Color, w);
                break;
            default:
                DrawFilledHeadArrow(dc, p0, p1, p2, arcLen, brush, w, bothEnds: false);
                break;
        }
    }

    private static void DrawOpenArrow(DrawingContext dc, Point p0, Point p1, Point p2, double arcLen, Brush brush, double w)
    {
        var pen = RoundPen(brush, w);
        dc.DrawGeometry(null, pen, BezierCurve(p0, p1, p2));

        var dir = EndDirection(p0, p1, p2);
        var headLen = Math.Min(arcLen * 0.65, Math.Max(w * 3.2, 14.0));
        var angle = Math.Atan2(dir.Y, dir.X);
        const double spread = 0.56;

        var left = new Point(p2.X - headLen * Math.Cos(angle - spread), p2.Y - headLen * Math.Sin(angle - spread));
        var right = new Point(p2.X - headLen * Math.Cos(angle + spread), p2.Y - headLen * Math.Sin(angle + spread));

        var head = new StreamGeometry();
        using (var ctx = head.Open())
        {
            ctx.BeginFigure(left, false, false);
            ctx.LineTo(p2, true, true);
            ctx.LineTo(right, true, true);
        }
        head.Freeze();
        dc.DrawGeometry(null, pen, head);
    }

    private static void DrawFilledHeadArrow(
        DrawingContext dc, Point p0, Point p1, Point p2, double arcLen, Brush brush, double w, bool bothEnds)
    {
        var maxRatio = bothEnds ? 0.38 : 0.65;
        var headLen = Math.Min(arcLen * maxRatio, Math.Max(w * 4.1, 18.0));
        var headHalfW = headLen * 0.48;
        var trim = headLen * 0.72;

        var tStart = bothEnds ? ParamAtDistanceFromStart(p0, p1, p2, trim) : 0.0;
        var tEnd = ParamAtDistanceFromEnd(p0, p1, p2, trim);

        if (tEnd > tStart + 0.001)
        {
            var (s0, s1, s2) = SubBezier(p0, p1, p2, tStart, tEnd);
            dc.DrawGeometry(null, RoundPen(brush, w), BezierCurve(s0, s1, s2));
        }

        DrawArrowHead(dc, p2, EndDirection(p0, p1, p2), headLen, headHalfW, brush);
        if (bothEnds)
            DrawArrowHead(dc, p0, StartDirection(p0, p1, p2), headLen, headHalfW, brush);
    }

    private static void DrawArrowHead(DrawingContext dc, Point tip, Vector dir, double length, double halfWidth, Brush fill)
    {
        var perp = new Vector(-dir.Y, dir.X);
        var back = tip - dir * length;
        var notch = tip - dir * (length * 0.78);
        var left = back + perp * halfWidth;
        var right = back - perp * halfWidth;

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(tip, isFilled: true, isClosed: true);
            ctx.LineTo(left, true, true);
            ctx.LineTo(notch, true, true);
            ctx.LineTo(right, true, true);
        }
        g.Freeze();
        dc.DrawGeometry(fill, null, g);
    }

    private static void DrawBlockArrow(
        DrawingContext dc, Point p0, Point p1, Point p2, double arcLen, Brush fill, StrokeColor color, double w)
    {
        var neckHalfW = Math.Max(w * 1.45, 7.5);
        var tailHalfW = neckHalfW * 0.62;
        var headLen = Math.Min(arcLen * 0.55, Math.Max(w * 4.4, 24.0));
        var headHalfW = Math.Max(neckHalfW * 1.95, 14.0);

        var tNeck = ParamAtDistanceFromEnd(p0, p1, p2, headLen);
        var endDir = EndDirection(p0, p1, p2);
        var endPerp = new Vector(-endDir.Y, endDir.X);
        var neckCenter = EvalBezier(p0, p1, p2, tNeck);

        const int steps = 20;
        var leftEdge = new List<Point>(steps + 1);
        var rightEdge = new List<Point>(steps + 1);

        for (var i = 0; i <= steps; i++)
        {
            var u = (double)i / steps;
            var t = u * tNeck;
            var pt = EvalBezier(p0, p1, p2, t);
            var tan = TangentAt(p0, p1, p2, t);
            var perp = new Vector(-tan.Y, tan.X);
            var halfW = tailHalfW + (neckHalfW - tailHalfW) * u;
            leftEdge.Add(pt + perp * halfW);
            rightEdge.Add(pt - perp * halfW);
        }

        var leftShoulder = neckCenter + endPerp * headHalfW;
        var rightShoulder = neckCenter - endPerp * headHalfW;

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(leftEdge[0], isFilled: true, isClosed: true);
            for (var i = 1; i < leftEdge.Count; i++) ctx.LineTo(leftEdge[i], true, true);
            ctx.LineTo(leftShoulder, true, true);
            ctx.LineTo(p2, true, true);
            ctx.LineTo(rightShoulder, true, true);
            for (var i = rightEdge.Count - 1; i >= 0; i--) ctx.LineTo(rightEdge[i], true, true);
        }
        g.Freeze();

        var luma = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
        var outlineBrush = luma > 180 ? DarkOutline : LightOutline;
        var outlinePen = RoundPen(outlineBrush, Math.Max(1.5, w * 0.28));
        dc.DrawGeometry(fill, outlinePen, g);
    }

    private static void DrawSticker(DrawingContext dc, DrawnSticker sticker)
    {
        var size = Math.Max(8, sticker.Size);
        if (!string.IsNullOrWhiteSpace(sticker.CustomPath) && CustomAssets.LoadStickerBitmap(sticker.CustomPath) is { } bmp)
        {
            var scale = Math.Min((double)size / Math.Max(1, bmp.PixelWidth), (double)size / Math.Max(1, bmp.PixelHeight));
            var w = bmp.PixelWidth * scale;
            var h = bmp.PixelHeight * scale;
            dc.DrawImage(bmp, new Rect(sticker.Center.X - w / 2.0, sticker.Center.Y - h / 2.0, w, h));
            return;
        }

        var left = sticker.Center.X - size / 2.0;
        var top = sticker.Center.Y - size / 2.0;

        dc.PushTransform(new TranslateTransform(left, top));
        dc.PushTransform(new ScaleTransform(size / 100.0, size / 100.0));
        dc.DrawDrawing(StickerArt.Get(sticker.Kind));
        dc.Pop();
        dc.Pop();
    }

    // ---- Hit testing & highlight bounds for eraser / selection ----

    public static bool HitTestDrawing(DrawingItem item, PixelPoint p, PixelRect visible, out Rect bounds)
    {
        var pt = new Point(p.X, p.Y);
        switch (item)
        {
            case DrawnSticker s:
                var half = s.Size / 2.0;
                bounds = new Rect(s.Center.X - half, s.Center.Y - half, s.Size, s.Size);
                return s.Contains(p);

            case DrawnText t:
                bounds = TextBounds(t);
                return bounds.Contains(pt);

            case DrawnWatermarkStamp st:
                bounds = WatermarkStampBounds(st);
                return bounds.Contains(pt);

            case DrawnWatermarkBand band:
                var bandHalf = Math.Max(16.0, band.FontSize * 0.95);
                bounds = new Rect(visible.X, band.Y - bandHalf, visible.Width, bandHalf * 2);
                return WatermarkBandContainsY(band, p.Y);

            case DrawnLine line:
                return HitTestPolyline(line.Points, line.Thickness, pt, out bounds);

            case DrawnShape shape:
                var sp = shape.Filled ? 4.0 : shape.Thickness / 2.0 + 6.0;
                bounds = new Rect(shape.Bounds.X - sp, shape.Bounds.Y - sp, shape.Bounds.Width + sp * 2, shape.Bounds.Height + sp * 2);
                return bounds.Contains(pt);

            case DrawnArrow arrow:
                return HitTestArrow(arrow, pt, out bounds);

            default:
                bounds = Rect.Empty;
                return false;
        }
    }

    public static bool HitTestRedaction(RedactionStroke stroke, PixelPoint p, out Rect bounds) =>
        HitTestPolyline(stroke.Points, stroke.Thickness, new Point(p.X, p.Y), out bounds);

    private static bool HitTestPolyline(IReadOnlyList<PixelPoint> points, int thickness, Point pt, out Rect bounds)
    {
        if (points.Count == 0) { bounds = Rect.Empty; return false; }

        var hitRadius = thickness / 2.0 + 8.0;
        var minX = double.MaxValue;
        var minY = double.MaxValue;
        var maxX = double.MinValue;
        var maxY = double.MinValue;
        var minDist = double.MaxValue;

        for (var i = 0; i < points.Count; i++)
        {
            var cur = new Point(points[i].X, points[i].Y);
            if (cur.X < minX) minX = cur.X;
            if (cur.Y < minY) minY = cur.Y;
            if (cur.X > maxX) maxX = cur.X;
            if (cur.Y > maxY) maxY = cur.Y;

            if (i == 0) minDist = Math.Min(minDist, (pt - cur).Length);
            else minDist = Math.Min(minDist, DistanceToSegment(pt, new Point(points[i - 1].X, points[i - 1].Y), cur));
        }

        var pad = thickness / 2.0 + 4.0;
        bounds = new Rect(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
        return minDist <= hitRadius;
    }

    private static bool HitTestArrow(DrawnArrow arrow, Point pt, out Rect bounds)
    {
        var p0 = new Point(arrow.Start.X, arrow.Start.Y);
        var p2 = new Point(arrow.End.X, arrow.End.Y);
        var (cx, cy) = arrow.ControlPoint();
        var p1 = new Point(cx, cy);

        const int samples = 24;
        var prev = p0;
        double minX = p0.X, minY = p0.Y, maxX = p0.X, maxY = p0.Y;
        var minDist = double.MaxValue;

        for (var i = 1; i <= samples; i++)
        {
            var cur = EvalBezier(p0, p1, p2, (double)i / samples);
            minX = Math.Min(minX, cur.X);
            minY = Math.Min(minY, cur.Y);
            maxX = Math.Max(maxX, cur.X);
            maxY = Math.Max(maxY, cur.Y);
            minDist = Math.Min(minDist, DistanceToSegment(pt, prev, cur));
            prev = cur;
        }

        var pad = Math.Max(arrow.Thickness * 2.2, 16.0);
        bounds = new Rect(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
        var hitRadius = (arrow.Style == ArrowStyle.Block ? arrow.Thickness * 1.6 : arrow.Thickness * 0.7) + 10.0;
        return minDist <= hitRadius;
    }

    private static double DistanceToSegment(Point p, Point a, Point b)
    {
        var ab = b - a;
        var lenSq = ab.LengthSquared;
        if (lenSq < 1e-6) return (p - a).Length;
        var t = Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / lenSq, 0.0, 1.0);
        var proj = new Point(a.X + ab.X * t, a.Y + ab.Y * t);
        return (p - proj).Length;
    }

    // ---- Quadratic Bezier math ----

    private static Geometry BezierCurve(Point p0, Point p1, Point p2)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p0, isFilled: false, isClosed: false);
            ctx.QuadraticBezierTo(p1, p2, isStroked: true, isSmoothJoin: true);
        }
        g.Freeze();
        return g;
    }

    private static Point EvalBezier(Point p0, Point p1, Point p2, double t)
    {
        var mt = 1.0 - t;
        return new Point(
            mt * mt * p0.X + 2 * mt * t * p1.X + t * t * p2.X,
            mt * mt * p0.Y + 2 * mt * t * p1.Y + t * t * p2.Y);
    }

    private static Point Lerp(Point a, Point b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static (Point P0, Point P1, Point P2) SubBezier(Point p0, Point p1, Point p2, double t0, double t1)
    {
        var q0 = p0;
        var q1 = Lerp(p0, p1, t1);
        var q2 = EvalBezier(p0, p1, p2, t1);
        if (t0 <= 0.0 || t1 <= 0.0) return (q0, q1, q2);

        var u = Math.Clamp(t0 / t1, 0.0, 1.0);
        var r0 = EvalBezier(q0, q1, q2, u);
        var r1 = Lerp(q1, q2, u);
        return (r0, r1, q2);
    }

    private static Vector TangentAt(Point p0, Point p1, Point p2, double t)
    {
        var dx = 2 * (1 - t) * (p1.X - p0.X) + 2 * t * (p2.X - p1.X);
        var dy = 2 * (1 - t) * (p1.Y - p0.Y) + 2 * t * (p2.Y - p1.Y);
        var v = new Vector(dx, dy);
        if (v.Length > 1e-4) { v.Normalize(); return v; }

        var fallback = p2 - p0;
        if (fallback.Length > 1e-4) { fallback.Normalize(); return fallback; }
        return new Vector(1, 0);
    }

    private static Vector EndDirection(Point p0, Point p1, Point p2)
    {
        var v = p2 - p1;
        if (v.Length > 1e-3) { v.Normalize(); return v; }
        v = p2 - p0;
        if (v.Length > 1e-3) { v.Normalize(); return v; }
        return new Vector(1, 0);
    }

    private static Vector StartDirection(Point p0, Point p1, Point p2)
    {
        var v = p0 - p1;
        if (v.Length > 1e-3) { v.Normalize(); return v; }
        v = p0 - p2;
        if (v.Length > 1e-3) { v.Normalize(); return v; }
        return new Vector(-1, 0);
    }

    private static double EstimateArcLength(Point p0, Point p1, Point p2)
    {
        const int samples = 16;
        var prev = p0;
        var total = 0.0;
        for (var i = 1; i <= samples; i++)
        {
            var cur = EvalBezier(p0, p1, p2, (double)i / samples);
            total += (cur - prev).Length;
            prev = cur;
        }
        return total;
    }

    private static double ParamAtDistanceFromEnd(Point p0, Point p1, Point p2, double targetDist)
    {
        const int samples = 24;
        var prev = p2;
        var acc = 0.0;
        for (var i = samples - 1; i >= 0; i--)
        {
            var t = (double)i / samples;
            var cur = EvalBezier(p0, p1, p2, t);
            var seg = (cur - prev).Length;
            if (acc + seg >= targetDist && seg > 1e-6)
            {
                var frac = (targetDist - acc) / seg;
                return (i + 1 - frac) / samples;
            }
            acc += seg;
            prev = cur;
        }
        return 0.0;
    }

    private static double ParamAtDistanceFromStart(Point p0, Point p1, Point p2, double targetDist)
    {
        const int samples = 24;
        var prev = p0;
        var acc = 0.0;
        for (var i = 1; i <= samples; i++)
        {
            var t = (double)i / samples;
            var cur = EvalBezier(p0, p1, p2, t);
            var seg = (cur - prev).Length;
            if (acc + seg >= targetDist && seg > 1e-6)
            {
                var frac = (targetDist - acc) / seg;
                return (i - 1 + frac) / samples;
            }
            acc += seg;
            prev = cur;
        }
        return 1.0;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen RoundPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        pen.Freeze();
        return pen;
    }
}
