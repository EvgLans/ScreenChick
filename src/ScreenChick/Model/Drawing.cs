using System.Collections.Immutable;

namespace ScreenChick.Model;

public readonly record struct StrokeColor(byte R, byte G, byte B)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public static bool TryParseHex(string? text, out StrokeColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 3)
        {
            s = new string([s[0], s[0], s[1], s[1], s[2], s[2]]);
        }
        if (s.Length != 6) return false;
        if (byte.TryParse(s[0..2], System.Globalization.NumberStyles.HexNumber, null, out var r)
            && byte.TryParse(s[2..4], System.Globalization.NumberStyles.HexNumber, null, out var g)
            && byte.TryParse(s[4..6], System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            color = new StrokeColor(r, g, b);
            return true;
        }
        return false;
    }

    /// <summary>Converts RGB to HSV where H is [0, 360), S is [0, 1], V is [0, 1].</summary>
    public (double H, double S, double V) ToHsv()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double h = 0;
        if (delta > 1e-6)
        {
            if (max == r) h = 60 * (((g - b) / delta) % 6);
            else if (max == g) h = 60 * ((b - r) / delta + 2);
            else h = 60 * ((r - g) / delta + 4);
            if (h < 0) h += 360;
        }
        var s = max > 1e-6 ? delta / max : 0;
        return (h, s, max);
    }

    public static StrokeColor FromHsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        v = Math.Clamp(v, 0, 1);

        var c = v * s;
        var x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        var m = v - c;

        var (r1, g1, b1) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return new StrokeColor(
            (byte)Math.Clamp(Math.Round((r1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((g1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((b1 + m) * 255), 0, 255));
    }
}

public enum ToolbarDock { Top, Bottom, Left, Right }

public static class DrawingPalette
{
    public static readonly StrokeColor Orange = new(0xF4, 0x51, 0x1E);
    public static readonly StrokeColor Yellow = new(0xFF, 0xC4, 0x00);
    public static readonly StrokeColor Red = new(0xE5, 0x39, 0x35);
    public static readonly StrokeColor Green = new(0x43, 0xA0, 0x47);
    public static readonly StrokeColor Blue = new(0x1E, 0x88, 0xE5);
    public static readonly StrokeColor Purple = new(0x8E, 0x24, 0xAA);
    public static readonly StrokeColor White = new(0xFF, 0xFF, 0xFF);
    public static readonly StrokeColor Dark = new(0x20, 0x21, 0x24);

    public static readonly ImmutableArray<StrokeColor> Colors =
    [
        Orange, Yellow, Red, Green, Blue, Purple, White, Dark,
    ];
}

/// <summary>Shared MRU list of recently picked custom / eyedropper colors across pickers.</summary>
public static class RecentColors
{
    public const int MaxCount = 8;
    private static readonly List<StrokeColor> Items = [];

    public static IReadOnlyList<StrokeColor> All => Items;

    public static void Record(StrokeColor color)
    {
        Items.Remove(color);
        Items.Insert(0, color);
        if (Items.Count > MaxCount) Items.RemoveAt(Items.Count - 1);
    }

    public static void Clear() => Items.Clear();
}

public enum GeometricKind
{
    Rectangle,
    Ellipse,
    Triangle,
    Diamond,
    Star,
}

public enum LineMode { Freehand, Straight }

public enum ArrowStyle
{
    Classic,
    Open,
    Double,
    Block,
}

public enum StickerCategory { Popular, Cute, Holiday, Custom }

public enum StickerKind
{
    // Popular (starts with the ScreenChick duckling logo)
    DuckLogo,
    Smile,
    Laugh,
    ThumbsUp,
    Fire,
    Check,
    Cross,
    Warning,
    Idea,

    // Cute
    Blush,
    HeartEyes,
    Cat,
    Paw,
    Sparkles,
    Heart,
    DuckHeart,

    // Holiday (New Year & Christmas)
    SantaDuck,
    Tree,
    Snowman,
    Gift,
    Snowflake,
    SantaHat,
    Bell,
    Tinsel,
    Garland,
}

public static class StickerCatalog
{
    public static readonly ImmutableArray<StickerKind> Popular =
    [
        StickerKind.DuckLogo,
        StickerKind.Smile,
        StickerKind.Laugh,
        StickerKind.ThumbsUp,
        StickerKind.Fire,
        StickerKind.Check,
        StickerKind.Cross,
        StickerKind.Warning,
        StickerKind.Idea,
    ];

    public static readonly ImmutableArray<StickerKind> Cute =
    [
        StickerKind.Blush,
        StickerKind.HeartEyes,
        StickerKind.Cat,
        StickerKind.Paw,
        StickerKind.Sparkles,
        StickerKind.Heart,
        StickerKind.DuckHeart,
    ];

    public static readonly ImmutableArray<StickerKind> Holiday =
    [
        StickerKind.SantaDuck,
        StickerKind.Tree,
        StickerKind.Snowman,
        StickerKind.Gift,
        StickerKind.Snowflake,
        StickerKind.SantaHat,
        StickerKind.Bell,
        StickerKind.Tinsel,
        StickerKind.Garland,
    ];

    public static ImmutableArray<StickerKind> Of(StickerCategory category) => category switch
    {
        StickerCategory.Cute => Cute,
        StickerCategory.Holiday => Holiday,
        _ => Popular,
    };

    public static StickerCategory CategoryOf(StickerKind kind) =>
        Cute.Contains(kind) ? StickerCategory.Cute
        : Holiday.Contains(kind) ? StickerCategory.Holiday
        : StickerCategory.Popular;

    /// <summary>Stickers designed to tile horizontally edge-to-edge into a continuous chain.</summary>
    public static bool IsChainable(StickerKind kind) => kind is StickerKind.Tinsel or StickerKind.Garland;
}

public enum TextFont
{
    Sans,
    Serif,
    Mono,
    Handwriting,
    Display,
}

public static class TextFontCatalog
{
    public static string FamilyName(TextFont font) => font switch
    {
        TextFont.Serif => "Georgia",
        TextFont.Mono => "Consolas",
        TextFont.Handwriting => "Segoe Print",
        TextFont.Display => "Impact",
        _ => "Segoe UI",
    };
}

public enum WatermarkMode
{
    Single,
    Band,
    TileHorizontal,
    TileDiagonal,
}

public enum WatermarkFrame
{
    None,
    Circle,
    Triangle,
    Square,
}

/// <summary>A freeform graphic drawn on top of a shot: line, arrow, sticker, text, or placed watermark.</summary>
public abstract record DrawingItem;

public sealed record DrawnLine(
    ImmutableArray<PixelPoint> Points,
    StrokeColor Color,
    int Thickness) : DrawingItem;

public sealed record DrawnShape(
    PixelRect Bounds,
    GeometricKind Kind,
    StrokeColor Color,
    int Thickness,
    bool Filled) : DrawingItem;

/// <summary>
/// A straight or curved arrow. When BendPoint is set, it lies on the curve itself at t = 0.5,
/// so dragging a handle at BendPoint bends the arc directly through the pointer.
/// </summary>
public sealed record DrawnArrow(
    PixelPoint Start,
    PixelPoint End,
    PixelPoint? BendPoint,
    ArrowStyle Style,
    StrokeColor Color,
    int Thickness) : DrawingItem
{
    public bool IsCurved => BendPoint.HasValue;

    /// <summary>A gentle default arc bending to the left of Start -> End, kept inside the visible shot.</summary>
    public static PixelPoint DefaultBendPoint(PixelPoint start, PixelPoint end, PixelRect bounds)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var midX = (start.X + end.X) / 2.0;
        var midY = (start.Y + end.Y) / 2.0;
        if (length < 1) return new PixelPoint((int)Math.Round(midX), (int)Math.Round(midY));

        var offset = Math.Min(length * 0.22, 140.0);
        var nx = dy / length;
        var ny = -dx / length;
        var candidate = new PixelPoint((int)Math.Round(midX + nx * offset), (int)Math.Round(midY + ny * offset));
        if (bounds.Contains(candidate)) return candidate;

        var flipped = new PixelPoint((int)Math.Round(midX - nx * offset), (int)Math.Round(midY - ny * offset));
        return bounds.Contains(flipped) ? flipped : bounds.Clamp(candidate);
    }

    /// <summary>Quadratic Bezier control point corresponding to a curve passing through BendPoint at t = 0.5.</summary>
    public (double X, double Y) ControlPoint()
    {
        var midX = (Start.X + End.X) / 2.0;
        var midY = (Start.Y + End.Y) / 2.0;
        if (BendPoint is not { } bend) return (midX, midY);
        return (2 * bend.X - midX, 2 * bend.Y - midY);
    }

    /// <summary>Moves Start while shifting a curved arrow's bend point along smoothly.</summary>
    public DrawnArrow MoveStart(PixelPoint newStart, PixelRect bounds)
    {
        if (BendPoint is not { } bend) return this with { Start = newStart };
        var dx = newStart.X - Start.X;
        var dy = newStart.Y - Start.Y;
        var shifted = bounds.Clamp(new PixelPoint(bend.X + dx / 2, bend.Y + dy / 2));
        return this with { Start = newStart, BendPoint = shifted };
    }

    /// <summary>Moves End while shifting a curved arrow's bend point along smoothly.</summary>
    public DrawnArrow MoveEnd(PixelPoint newEnd, PixelRect bounds)
    {
        if (BendPoint is not { } bend) return this with { End = newEnd };
        var dx = newEnd.X - End.X;
        var dy = newEnd.Y - End.Y;
        var shifted = bounds.Clamp(new PixelPoint(bend.X + dx / 2, bend.Y + dy / 2));
        return this with { End = newEnd, BendPoint = shifted };
    }
}

public sealed record DrawnSticker(
    StickerKind Kind,
    PixelPoint Center,
    int Size,
    string? CustomPath = null) : DrawingItem
{
    public bool IsCustom => !string.IsNullOrWhiteSpace(CustomPath);

    public bool Contains(PixelPoint p)
    {
        var half = Size / 2.0;
        return Math.Abs(p.X - Center.X) <= half && Math.Abs(p.Y - Center.Y) <= half;
    }
}

public sealed record DrawnText(
    string Text,
    PixelPoint Position,
    TextFont Font,
    int FontSize,
    StrokeColor Color,
    bool Bold = false,
    string? CustomFontPath = null) : DrawingItem;

public sealed record DrawnWatermarkStamp(
    string Text,
    PixelPoint Center,
    WatermarkFrame Frame,
    int FontSize,
    StrokeColor Color,
    double Opacity) : DrawingItem;

public sealed record DrawnWatermarkBand(
    string Text,
    int Y,
    int FontSize,
    StrokeColor Color,
    double Opacity) : DrawingItem;

/// <summary>Full-shot repeating watermark pattern (horizontal or 45° diagonal), optionally with blurred stripes.</summary>
public sealed record FullscreenWatermark(
    string Text,
    WatermarkMode Mode,
    int FontSize,
    StrokeColor Color,
    double Opacity,
    bool BlurStripes = false);

/// <summary>User's current drawing tool preferences, carried over from one shot to the next.</summary>
public sealed record DrawingOptions(
    StrokeColor Color,
    LineMode LineMode = LineMode.Freehand,
    int LineThickness = 5,
    ArrowStyle ArrowStyle = ArrowStyle.Classic,
    bool ArrowCurved = false,
    int ArrowThickness = 5,
    StickerKind Sticker = StickerKind.DuckLogo,
    int StickerSize = 64,
    TextFont TextFont = TextFont.Sans,
    int TextSize = 24,
    bool TextBold = false,
    string WatermarkText = "",
    WatermarkMode WatermarkMode = WatermarkMode.Single,
    WatermarkFrame WatermarkFrame = WatermarkFrame.None,
    int WatermarkSize = 26,
    StrokeColor? WatermarkColor = null,
    double WatermarkOpacity = 0.40,
    bool WatermarkBlur = false,
    string? CustomStickerPath = null,
    string? CustomFontPath = null,
    GeometricKind ShapeKind = GeometricKind.Rectangle,
    bool ShapeFilled = false,
    int ShapeThickness = 4)
{
    public StrokeColor EffectiveWatermarkColor => WatermarkColor ?? DrawingPalette.Dark;

    public static readonly DrawingOptions Default = new(DrawingPalette.Orange);
}
