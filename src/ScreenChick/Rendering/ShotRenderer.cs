using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;

namespace ScreenChick.Rendering;

/// <summary>Where the comments go on a saved picture, by mark index.</summary>
public sealed record CommentLayout(IReadOnlyList<CommentBubble> Bubbles, IReadOnlyList<int> Below);

public readonly record struct CommentBubble(int Mark, Rect Rect, bool Labeled);

/// <summary>
/// Draws annotations with one code path for the editor and the final image,
/// so what you see on the frozen screen is exactly what gets pasted.
/// </summary>
public static class ShotRenderer
{
    private const double BadgeFontSize = 13;
    private const double CommentMaxWidth = 320;
    private const double LetterMargin = 4;
    private const double BubblePaddingX = 6;
    private const double BubblePaddingY = 3;
    private const double BelowPadding = 8;
    private const double BlurSigmaPerLevel = 2;

    /// <summary>A pin has no area, so a blurred shot keeps this much clear around it.</summary>
    private const double PinClearRadius = 40;

    private static readonly Typeface BadgeFace =
        new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface CommentFace = new("Segoe UI");

    // The duckling's colors: orange for outlines, which have to show on any page, yellow for the badges.
    private static readonly Brush Accent = Frozen(Color.FromRgb(0xF4, 0x51, 0x1E));
    private static readonly Brush MarkBackground = Frozen(Color.FromRgb(0xFF, 0xC4, 0x00));
    private static readonly Brush MarkForeground = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
    private static readonly Brush RedactionBrush = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
    private static readonly Brush CommentBackground = Frozen(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly Brush CommentForeground = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
    private static readonly Brush CommentLabel = Frozen(Color.FromRgb(0xD8, 0x43, 0x15));
    private static readonly Brush LetterBackground = Frozen(Color.FromRgb(0x20, 0x21, 0x24));
    private static readonly Brush LetterForeground = Frozen(Color.FromRgb(0xFF, 0xC4, 0x00));

    public static void DrawAnnotations(
        DrawingContext dc, Shot shot, ShotState state, int shotIndex, bool forEditor,
        int hiddenCommentIndex = -1, int hiddenDrawingIndex = -1)
    {
        var s = shot.UiScale;
        var visible = state.Crop ?? shot.FullBounds;

        foreach (var stroke in state.Redactions) DrawRedaction(dc, stroke);
        DrawDrawings(dc, state.Drawings, visible, hiddenDrawingIndex);
        if (state.Watermark is { } wm) DrawingRenderer.DrawFullscreenWatermark(dc, wm, visible);

        var outline = OutlinePen(s);
        var badgeEdge = new Pen(Accent, 1 * s);
        badgeEdge.Freeze();

        for (var i = 0; i < state.Marks.Count; i++)
        {
            var mark = state.Marks[i];
            if (!mark.Area.IsPoint) DrawShape(dc, mark, visible, null, outline, s);

            var badge = BadgeRect(state, shotIndex, i, s, visible);
            DrawBadge(dc, ShotQueue.LabelOf(shotIndex, i), badge, MarkBackground, MarkForeground, badgeEdge, s);

            if (forEditor && i != hiddenCommentIndex && !string.IsNullOrWhiteSpace(mark.Comment))
                DrawCommentBubble(dc, mark.Comment, badge, s, visible);
        }

        DrawBadge(dc, ShotQueue.LetterOf(shotIndex).ToString(), LetterRect(state, shotIndex, s, visible), LetterBackground, LetterForeground, null, s);
    }

    public static Pen OutlinePen(double s)
    {
        var pen = new Pen(Accent, 2 * s) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    /// <summary>Whatever the crop cuts off a shape, its outline closes along the crop's edge.</summary>
    public static void DrawShape(DrawingContext dc, Mark mark, PixelRect visible, Brush? fill, Pen outline, double s)
    {
        if (mark.Shape == MarkShape.Rectangle)
        {
            dc.DrawRoundedRectangle(fill, outline, ToRect(mark.Area.ClampTo(visible)), 3 * s, 3 * s);
            return;
        }

        dc.DrawGeometry(fill, outline, ShapeGeometry(mark, visible, s));
    }

    private static Geometry ShapeGeometry(Mark mark, PixelRect visible, double s)
    {
        Geometry shape = mark.Shape switch
        {
            _ when mark.Area.IsPoint => new EllipseGeometry(new Point(mark.Area.X, mark.Area.Y), PinClearRadius * s, PinClearRadius * s),
            MarkShape.Ellipse => new EllipseGeometry(ToRect(mark.Area)),
            MarkShape.Lasso => LassoGeometry(mark),
            _ => new RectangleGeometry(ToRect(mark.Area.ClampTo(visible)), 3 * s, 3 * s),
        };
        return mark.Area.ClampTo(visible) == mark.Area
            ? shape
            : Geometry.Combine(shape, new RectangleGeometry(ToRect(visible)), GeometryCombineMode.Intersect, null);
    }

    /// <summary>The screenshot itself, with outside-mark blur and/or watermark blur stripes when enabled.</summary>
    public static void DrawPicture(DrawingContext dc, Shot shot, ShotState state)
    {
        dc.DrawImage(shot.Image, new Rect(0, 0, shot.Image.PixelWidth, shot.Image.PixelHeight));
        var visible = state.Crop ?? shot.FullBounds;

        if (state.Blur > 0 && !state.Marks.IsEmpty)
        {
            Geometry outside = new RectangleGeometry(ToRect(visible));
            foreach (var mark in state.Marks)
                outside = Geometry.Combine(outside, ShapeGeometry(mark, visible, shot.UiScale), GeometryCombineMode.Exclude, null);

            dc.PushClip(outside);
            dc.DrawImage(Blurred(shot, state, state.Blur * BlurSigmaPerLevel * shot.UiScale, BlurCache), ToRect(visible));
            dc.Pop();
        }

        if (state.Watermark is { BlurStripes: true } wm && !string.IsNullOrWhiteSpace(wm.Text))
        {
            var stripes = DrawingRenderer.WatermarkBlurStripes(visible, wm);
            dc.PushClip(stripes);
            dc.DrawImage(Blurred(shot, state, 4.5 * shot.UiScale, WatermarkBlurCache), ToRect(visible));
            dc.Pop();
        }
    }

    /// <summary>
    /// Blurring spreads pixels, so it starts from what the user left to see: cropped and already redacted.
    /// Otherwise traces of a redacted spot would show in the blur around it.
    /// </summary>
    private static BitmapSource Blurred(
        Shot shot, ShotState state, double sigma, ConditionalWeakTable<Shot, BlurredPicture> table)
    {
        var cache = table.GetOrCreateValue(shot);
        if (cache.Picture is { } ready && ReferenceEquals(cache.Redactions, state.Redactions)
            && cache.Crop == state.Crop && Math.Abs(cache.Sigma - sigma) < 0.01)
        {
            return ready;
        }

        var visible = state.Crop ?? shot.FullBounds;
        var source = Rasterize(Math.Max(1, visible.Width), Math.Max(1, visible.Height), dc =>
        {
            dc.PushTransform(new TranslateTransform(-visible.X, -visible.Y));
            dc.DrawImage(shot.Image, new Rect(0, 0, shot.Image.PixelWidth, shot.Image.PixelHeight));
            foreach (var stroke in state.Redactions) DrawRedaction(dc, stroke);
            dc.Pop();
        });

        (cache.Redactions, cache.Crop, cache.Sigma) = (state.Redactions, state.Crop, sigma);
        return cache.Picture = GaussianBlur.Apply(source, sigma);
    }

    /// <summary>Marks come and go while the blurred picture stays the same, and redrawing happens on every mouse move.</summary>
    private sealed class BlurredPicture
    {
        public BitmapSource? Picture;
        public object? Redactions;
        public PixelRect? Crop;
        public double Sigma;
    }

    private static readonly ConditionalWeakTable<Shot, BlurredPicture> BlurCache = [];
    private static readonly ConditionalWeakTable<Shot, BlurredPicture> WatermarkBlurCache = [];

    private static Geometry LassoGeometry(Mark mark)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            var points = mark.Outline.Select(p => new Point(p.X, p.Y)).ToList();
            ctx.BeginFigure(points[0], isFilled: true, isClosed: true);
            ctx.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: true);
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Flattens a shot into the pixels that leave the app. Nothing under a redaction survives.</summary>
    public static BitmapSource RenderFinal(Shot shot, int shotIndex) =>
        Flatten(shot, dc => DrawAnnotations(dc, shot, shot.State, shotIndex, forEditor: false));

    /// <summary>The screenshot without marks. Redactions, blur, drawings and watermark stay.</summary>
    public static BitmapSource RenderClean(Shot shot) => Flatten(shot, dc =>
    {
        foreach (var stroke in shot.State.Redactions) DrawRedaction(dc, stroke);
        DrawDrawings(dc, shot.State.Drawings, shot.VisibleBounds);
        if (shot.State.Watermark is { } wm) DrawingRenderer.DrawFullscreenWatermark(dc, wm, shot.VisibleBounds);
    });

    private static void DrawDrawings(
        DrawingContext dc, IReadOnlyList<DrawingItem> drawings, PixelRect visible, int hiddenIndex = -1)
    {
        if (drawings.Count == 0) return;

        dc.PushClip(new RectangleGeometry(ToRect(visible)));
        for (var i = 0; i < drawings.Count; i++)
        {
            if (i != hiddenIndex) DrawingRenderer.Draw(dc, drawings[i], visible);
        }
        dc.Pop();
    }

    /// <summary>Marks with their comments in full: beside the marks where there is room, the rest below the picture.</summary>
    public static BitmapSource RenderWithComments(Shot shot, int shotIndex)
    {
        var s = shot.UiScale;
        var visible = shot.VisibleBounds;
        var layout = LayoutComments(shot, shotIndex);
        var edge = new Pen(Accent, 1 * s);
        edge.Freeze();

        FormattedText Text(int mark, bool labeled, double maxWidth) =>
            CommentText(labeled ? ShotQueue.LabelOf(shotIndex, mark) : "", shot.State.Marks[mark].Comment, s, maxWidth);

        var picture = Flatten(shot, dc =>
        {
            DrawAnnotations(dc, shot, shot.State, shotIndex, forEditor: false);
            foreach (var (mark, rect, labeled) in layout.Bubbles)
            {
                dc.DrawRoundedRectangle(CommentBackground, edge, rect, 4 * s, 4 * s);
                dc.DrawText(Text(mark, labeled, BubbleTextWidth(s)), new Point(rect.X + BubblePaddingX * s, rect.Y + BubblePaddingY * s));
            }
        });
        if (layout.Below.Count == 0) return picture;

        var padding = BelowPadding * s;
        var width = Math.Max(visible.Width, (int)Math.Ceiling(CommentMaxWidth * s));
        var lines = layout.Below.Select(mark => Text(mark, labeled: true, width - 2 * padding)).ToList();
        var height = visible.Height + (int)Math.Ceiling(padding + lines.Sum(line => line.Height + padding));

        return Rasterize(width, height, dc =>
        {
            dc.DrawRectangle(CommentBackground, null, new Rect(0, 0, width, height));
            dc.DrawImage(picture, new Rect(0, 0, visible.Width, visible.Height));

            var y = visible.Height + padding;
            foreach (var line in lines)
            {
                dc.DrawText(line, new Point(padding, y));
                y += line.Height + padding;
            }
        });
    }

    /// <summary>
    /// Finds each comment a place beside its own mark where it covers no marked area, badge or other comment.
    /// Comments with no such place go below the picture.
    /// </summary>
    public static CommentLayout LayoutComments(Shot shot, int shotIndex)
    {
        var state = shot.State;
        var s = shot.UiScale;
        var visible = shot.VisibleBounds;
        var gap = LetterMargin * s;

        var badges = Enumerable.Range(0, state.Marks.Count).Select(m => BadgeRect(state, shotIndex, m, s, visible)).ToList();
        var taken = new List<Rect>(badges) { LetterRect(state, shotIndex, s, visible) };
        taken.AddRange(state.Marks.Where(m => !m.Area.IsPoint).Select(m => ToRect(m.Area.ClampTo(visible))));

        var bubbles = new List<CommentBubble>();
        var below = new List<int>();
        for (var i = 0; i < state.Marks.Count; i++)
        {
            var mark = state.Marks[i];
            if (string.IsNullOrWhiteSpace(mark.Comment)) continue;

            var label = ShotQueue.LabelOf(shotIndex, i);
            var area = mark.Area.IsPoint ? badges[i] : ToRect(mark.Area.ClampTo(visible));
            var others = badges.Where((_, b) => b != i).ToList();

            // A bubble right at its badge needs no label of its own, unless another badge is just as close.
            var place = PlaceBubble(BubbleSize("", mark.Comment, s), badges[i], area, gap, visible, taken,
                r => TouchesWithin(r, badges[i], gap) && !others.Any(o => TouchesWithin(r, o, gap)));
            var labeled = place == null;
            place ??= PlaceBubble(BubbleSize(label, mark.Comment, s), badges[i], area, gap, visible, taken, _ => true);

            if (place is { } rect)
            {
                bubbles.Add(new CommentBubble(i, rect, labeled));
                taken.Add(rect);
            }
            else
            {
                below.Add(i);
            }
        }
        return new CommentLayout(bubbles, below);
    }

    /// <summary>The free spot nearest to the badge or its area, or null when nothing around them is free.</summary>
    private static Rect? PlaceBubble(
        Size size, Rect badge, Rect area, double gap, PixelRect visible, List<Rect> taken, Func<Rect, bool> accept)
    {
        double[] xs = [badge.Right + gap, badge.X - gap - size.Width, area.Right + gap, area.X - gap - size.Width, area.X, area.Right - size.Width];
        double[] ys = [badge.Y, badge.Bottom - size.Height, badge.Bottom + gap, badge.Y - gap - size.Height, area.Bottom + gap, area.Y - gap - size.Height, area.Y, area.Bottom - size.Height];

        return xs
            .SelectMany(_ => ys, (x, y) => new Rect(new Point(ClampX(x, size, visible), ClampY(y, size, visible)), size))
            .Where(r => r.Right <= visible.Right && r.Bottom <= visible.Bottom)
            .Where(r => taken.All(t => OverlapArea(r, t) == 0))
            .Where(accept)
            .OrderBy(r => Math.Min(SquaredGap(r, badge), SquaredGap(r, area)))
            .Select(r => (Rect?)r)
            .FirstOrDefault();
    }

    private static bool TouchesWithin(Rect a, Rect b, double gap) => SquaredGap(a, b) <= (gap + 1) * (gap + 1);
    private static BitmapSource Flatten(Shot shot, Action<DrawingContext> drawOver)
    {
        var visible = shot.VisibleBounds;
        return Rasterize(Math.Max(1, visible.Width), Math.Max(1, visible.Height), dc =>
        {
            dc.PushTransform(new TranslateTransform(-visible.X, -visible.Y));
            DrawPicture(dc, shot, shot.State);
            drawOver(dc);
            dc.Pop();
        });
    }

    private static BitmapSource Rasterize(int width, int height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var dc = visual.RenderOpen()) draw(dc);

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static BitmapSource RenderThumbnail(Shot shot, int shotIndex, int maxWidth, int maxHeight)
    {
        var final = RenderFinal(shot, shotIndex);
        var scale = Math.Min(1.0, Math.Min((double)maxWidth / final.PixelWidth, (double)maxHeight / final.PixelHeight));
        var thumbnail = new TransformedBitmap(final, new ScaleTransform(scale, scale));
        thumbnail.Freeze();
        return thumbnail;
    }

    /// <summary>The mark under a point: badges first, then the smallest area, so nested marks stay reachable.</summary>
    public static int HitTest(ShotState state, int shotIndex, double uiScale, PixelRect visible, Point p)
    {
        if (BadgeAt(state, shotIndex, uiScale, visible, p) is >= 0 and var badge) return badge;

        var hit = -1;
        var hitArea = long.MaxValue;
        var point = new PixelPoint((int)p.X, (int)p.Y);
        for (var i = 0; i < state.Marks.Count; i++)
        {
            var mark = state.Marks[i];
            var size = (long)mark.Area.Width * mark.Area.Height;
            if (!mark.Area.IsPoint && mark.Contains(point) && size < hitArea)
            {
                hit = i;
                hitArea = size;
            }
        }
        return hit;
    }

    /// <summary>The mark whose badge is under a point, or -1.</summary>
    public static int BadgeAt(ShotState state, int shotIndex, double uiScale, PixelRect visible, Point p)
    {
        for (var i = state.Marks.Count - 1; i >= 0; i--)
        {
            if (BadgeRect(state, shotIndex, i, uiScale, visible).Contains(p)) return i;
        }
        return -1;
    }

    public static Rect BadgeRect(ShotState state, int shotIndex, int markIndex, double uiScale, PixelRect visible)
    {
        var mark = state.Marks[markIndex];
        var size = MeasureBadge(ShotQueue.LabelOf(shotIndex, markIndex), uiScale);
        var letter = LetterRect(state, shotIndex, uiScale, visible);
        var margin = LetterMargin * uiScale;
        var position = mark.Area.IsPoint
            ? PinBadgePosition(mark.Area, size, letter, margin, visible)
            : AreaBadgePosition(mark.Area, size, letter, margin, visible);
        return new Rect(position, size);
    }

    /// <summary>
    /// The shot's letter takes the first corner clear of the selected areas. Only an area
    /// reaching every corner, such as one selecting the whole crop, can leave it on top of a selection.
    /// </summary>
    public static Rect LetterRect(ShotState state, int shotIndex, double uiScale, PixelRect visible)
    {
        var size = MeasureBadge(ShotQueue.LetterOf(shotIndex).ToString(), uiScale);
        var margin = LetterMargin * uiScale;
        var left = visible.X + margin;
        var top = visible.Y + margin;
        var right = Math.Max(left, visible.Right - margin - size.Width);
        var bottom = Math.Max(top, visible.Bottom - margin - size.Height);

        var areas = state.Marks.Where(m => !m.Area.IsPoint).Select(m => ToRect(m.Area.ClampTo(visible))).ToList();
        Point[] corners = [new(left, top), new(right, top), new(left, bottom), new(right, bottom)];
        var corner = corners.OrderBy(c => areas.Sum(a => OverlapArea(new Rect(c, size), a))).First();
        return new Rect(corner, size);
    }

    /// <summary>A pin's badge sits on the click, moved off the letter by a fixed offset so nearby pins stay apart.</summary>
    private static Point PinBadgePosition(PixelRect pin, Size size, Rect letter, double margin, PixelRect visible)
    {
        var x = ClampX(pin.X - size.Width / 2, size, visible);
        var y = ClampY(pin.Y - size.Height / 2, size, visible);
        if (OverlapArea(new Rect(x, y, size.Width, size.Height), letter) == 0) return new Point(x, y);

        var awayX = letter.X + letter.Width / 2 < visible.X + visible.Width / 2.0 ? 1 : -1;
        var awayY = letter.Y + letter.Height / 2 < visible.Y + visible.Height / 2.0 ? 1 : -1;
        return new Point(
            ClampX(x + awayX * (letter.Width + 2 * margin), size, visible),
            ClampY(y + awayY * (letter.Height + 2 * margin), size, visible));
    }

    /// <summary>
    /// An area's badge sits above its top-left corner when it can, otherwise at the nearest spot
    /// clear of the area and the letter. Only an area leaving no room for the badge can end up under it.
    /// </summary>
    private static Point AreaBadgePosition(PixelRect mark, Size size, Rect letter, double margin, PixelRect visible)
    {
        var area = mark.ClampTo(visible);
        var target = ToRect(area);
        var preferred = new Point(area.X, area.Y - size.Height);

        double[] xs = [area.X, area.Right, area.X - size.Width, letter.Right + margin, letter.X - margin - size.Width, visible.X, visible.Right];
        double[] ys = [area.Y - size.Height, area.Bottom, area.Y, letter.Bottom + margin, letter.Y - margin - size.Height, visible.Y, visible.Bottom];

        return xs
            .SelectMany(_ => ys, (x, y) => new Point(ClampX(x, size, visible), ClampY(y, size, visible)))
            .OrderBy(p => OverlapArea(new Rect(p, size), target))
            .ThenBy(p => OverlapArea(new Rect(p, size), letter))
            .ThenBy(p => (p - preferred).LengthSquared)
            .First();
    }

    private static double ClampX(double x, Size size, PixelRect visible) =>
        Math.Clamp(x, visible.X, Math.Max(visible.X, visible.Right - size.Width));

    private static double ClampY(double y, Size size, PixelRect visible) =>
        Math.Clamp(y, visible.Y, Math.Max(visible.Y, visible.Bottom - size.Height));

    private static Rect ToRect(PixelRect r) => new(r.X, r.Y, r.Width, r.Height);

    /// <summary>Rounded to whole pixels, so badges that only touch an edge count as clear despite floating point.</summary>
    private static double OverlapArea(Rect a, Rect b)
    {
        var overlap = Rect.Intersect(a, b);
        return overlap.IsEmpty ? 0 : Math.Round(overlap.Width * overlap.Height);
    }

    private static void DrawRedaction(DrawingContext dc, RedactionStroke stroke)
    {
        if (stroke.Points.Length == 0) return;

        var first = stroke.Points[0];
        if (stroke.Points.Length == 1)
        {
            var radius = stroke.Thickness / 2.0;
            dc.DrawEllipse(RedactionBrush, null, new Point(first.X, first.Y), radius, radius);
            return;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(first.X, first.Y), false, false);
            for (var i = 1; i < stroke.Points.Length; i++)
                ctx.LineTo(new Point(stroke.Points[i].X, stroke.Points[i].Y), true, true);
        }
        geometry.Freeze();

        var pen = new Pen(RedactionBrush, stroke.Thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static Size MeasureBadge(string label, double s)
    {
        var text = BadgeText(label, s, MarkForeground);
        return new Size(text.WidthIncludingTrailingWhitespace + 12 * s, text.Height + 4 * s);
    }

    private static void DrawBadge(DrawingContext dc, string label, Rect rect, Brush background, Brush foreground, Pen? edge, double s)
    {
        dc.DrawRoundedRectangle(background, edge, rect, 4 * s, 4 * s);
        dc.DrawText(BadgeText(label, s, foreground), new Point(rect.X + 6 * s, rect.Y + 2 * s));
    }

    private static void DrawCommentBubble(DrawingContext dc, string comment, Rect badge, double s, PixelRect visible)
    {
        var text = new FormattedText(
            comment, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, CommentFace,
            BadgeFontSize * s, CommentForeground, 1.0)
        {
            MaxTextWidth = CommentMaxWidth * s,
            MaxLineCount = 4,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        var width = text.WidthIncludingTrailingWhitespace + 12 * s;
        var height = text.Height + 6 * s;
        var x = badge.Right + 4 * s;
        if (x + width > visible.Right) x = Math.Max(visible.X, badge.X - width - 4 * s);
        var y = Math.Clamp(badge.Y, visible.Y, Math.Max(visible.Y, visible.Bottom - height));

        // The outline keeps a white bubble readable on a white page.
        var edge = new Pen(Accent, 1 * s);
        edge.Freeze();
        dc.DrawRoundedRectangle(CommentBackground, edge, new Rect(x, y, width, height), 4 * s, 4 * s);
        dc.DrawText(text, new Point(x + 6 * s, y + 3 * s));
    }

    private static double BubbleTextWidth(double s) => (CommentMaxWidth - 2 * BubblePaddingX) * s;

    private static Size BubbleSize(string label, string comment, double s)
    {
        var text = CommentText(label, comment, s, BubbleTextWidth(s));
        return new Size(text.Width + 2 * BubblePaddingX * s, text.Height + 2 * BubblePaddingY * s);
    }

    /// <summary>A saved comment in full, after its label when there is one.</summary>
    private static FormattedText CommentText(string label, string comment, double s, double maxWidth)
    {
        var text = new FormattedText(
            label.Length == 0 ? comment.Trim() : $"{label}  {comment.Trim()}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, CommentFace,
            BadgeFontSize * s, CommentForeground, 1.0)
        {
            MaxTextWidth = maxWidth,
        };
        if (label.Length > 0)
        {
            text.SetFontWeight(FontWeights.Bold, 0, label.Length);
            text.SetForegroundBrush(CommentLabel, 0, label.Length);
        }
        return text;
    }

    private static double SquaredGap(Rect a, Rect b)
    {
        var dx = Math.Max(0, Math.Max(a.Left - b.Right, b.Left - a.Right));
        var dy = Math.Max(0, Math.Max(a.Top - b.Bottom, b.Top - a.Bottom));
        return dx * dx + dy * dy;
    }

    private static FormattedText BadgeText(string label, double s, Brush foreground) => new(
        label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, BadgeFace,
        BadgeFontSize * s, foreground, 1.0);

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
