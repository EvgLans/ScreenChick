using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;

namespace ScreenChick.Rendering;

/// <summary>
/// Vector stickers on a 100x100 canvas, cached as frozen DrawingGroups so the toolbar icons,
/// live hover preview, and final flattened screenshots all render identically at any DPI.
/// </summary>
public static class StickerArt
{
    private static readonly ConcurrentDictionary<StickerKind, DrawingGroup> Cache = new();

    // Brand colors (matching installer/make-art.ps1)
    private static readonly Brush DuckYellow = Frozen(0xFF, 0xC4, 0x00);
    private static readonly Brush DuckShade = Frozen(0xF2, 0xA9, 0x00);
    private static readonly Brush DuckEdge = Frozen(0xD9, 0x8A, 0x00);
    private static readonly Brush DuckBeak = Frozen(0xF4, 0x51, 0x1E);
    private static readonly Brush Ink = Frozen(0x20, 0x21, 0x24);
    private static readonly Brush White = Frozen(0xFF, 0xFF, 0xFF);
    private static readonly Brush SoftWhite = Frozen(0xF5, 0xF7, 0xFA);

    // Expressive sticker palette
    private static readonly Brush FaceYellow = Frozen(0xFF, 0xD5, 0x4F);
    private static readonly Brush FaceEdge = Frozen(0xE0, 0x9F, 0x00);
    private static readonly Brush BlushPink = Frozen(0xFF, 0x8A, 0xA8);
    private static readonly Brush HeartRed = Frozen(0xE5, 0x39, 0x35);
    private static readonly Brush HeartDark = Frozen(0xB7, 0x1C, 0x1C);
    private static readonly Brush TearBlue = Frozen(0x29, 0xB6, 0xF6);
    private static readonly Brush TearEdge = Frozen(0x02, 0x88, 0xD1);
    private static readonly Brush CuffBlue = Frozen(0x1E, 0x88, 0xE5);
    private static readonly Brush CuffDark = Frozen(0x15, 0x65, 0xC0);
    private static readonly Brush FireOuter = Frozen(0xF4, 0x51, 0x1E);
    private static readonly Brush FireMid = Frozen(0xFF, 0x98, 0x00);
    private static readonly Brush FireInner = Frozen(0xFF, 0xEB, 0x3B);
    private static readonly Brush GreenFill = Frozen(0x43, 0xA0, 0x47);
    private static readonly Brush GreenDark = Frozen(0x2E, 0x7D, 0x32);
    private static readonly Brush TreeLight = Frozen(0x4C, 0xAF, 0x50);
    private static readonly Brush TreeDark = Frozen(0x1B, 0x5E, 0x20);
    private static readonly Brush TrunkBrown = Frozen(0x79, 0x55, 0x48);
    private static readonly Brush CatOrange = Frozen(0xFF, 0xB7, 0x4D);
    private static readonly Brush CatEdge = Frozen(0xE6, 0x8A, 0x00);
    private static readonly Brush PawBase = Frozen(0xFF, 0xCC, 0xBC);
    private static readonly Brush PawPad = Frozen(0xF0, 0x62, 0x92);
    private static readonly Brush PawEdge = Frozen(0xD8, 0x43, 0x70);
    private static readonly Brush GoldFill = Frozen(0xFF, 0xCA, 0x28);
    private static readonly Brush GoldEdge = Frozen(0xD4, 0x8B, 0x00);
    private static readonly Brush SnowBlue = Frozen(0x4F, 0xC3, 0xF7);
    private static readonly Brush SnowEdge = Frozen(0x02, 0x77, 0xBD);
    private static readonly Brush SnowBody = Frozen(0xF4, 0xF8, 0xFC);
    private static readonly Brush SnowOutline = Frozen(0x90, 0xA4, 0xAE);
    private static readonly Brush BulbGray = Frozen(0x78, 0x90, 0x9C);
    private static readonly Brush BulbDark = Frozen(0x45, 0x5A, 0x64);
    private static readonly Brush MagentaFill = Frozen(0xEC, 0x40, 0x7A);
    private static readonly Brush MagentaEdge = Frozen(0xAD, 0x14, 0x57);
    private static readonly Brush MintSpark = Frozen(0x80, 0xDE, 0xEA);

    public static DrawingGroup Get(StickerKind kind) => Cache.GetOrAdd(kind, Build);

    public static ImageSource ToImage(StickerKind kind)
    {
        var img = new DrawingImage(Get(kind));
        img.Freeze();
        return img;
    }

    private static DrawingGroup Build(StickerKind kind)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            // Keep a fixed 100x100 bounding box so every sticker centers and scales predictably.
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 100));

            switch (kind)
            {
                case StickerKind.DuckLogo: DrawDuck(dc); break;
                case StickerKind.Smile: DrawSmile(dc); break;
                case StickerKind.Laugh: DrawLaugh(dc); break;
                case StickerKind.ThumbsUp: DrawThumbsUp(dc); break;
                case StickerKind.Fire: DrawFire(dc); break;
                case StickerKind.Check: DrawCheck(dc); break;
                case StickerKind.Cross: DrawCross(dc); break;
                case StickerKind.Warning: DrawWarning(dc); break;
                case StickerKind.Idea: DrawIdea(dc); break;

                case StickerKind.Blush: DrawBlush(dc); break;
                case StickerKind.HeartEyes: DrawHeartEyes(dc); break;
                case StickerKind.Cat: DrawCat(dc); break;
                case StickerKind.Paw: DrawPaw(dc); break;
                case StickerKind.Sparkles: DrawSparkles(dc); break;
                case StickerKind.Heart: DrawHeart(dc, 50, 52, 42); break;
                case StickerKind.DuckHeart: DrawDuckHeart(dc); break;

                case StickerKind.SantaDuck: DrawSantaDuck(dc); break;
                case StickerKind.Tree: DrawTree(dc); break;
                case StickerKind.Snowman: DrawSnowman(dc); break;
                case StickerKind.Gift: DrawGift(dc); break;
                case StickerKind.Snowflake: DrawSnowflake(dc); break;
                case StickerKind.SantaHat: DrawSantaHat(dc); break;
                case StickerKind.Bell: DrawBell(dc); break;
                case StickerKind.Tinsel: DrawTinsel(dc); break;
                case StickerKind.Garland: DrawGarland(dc); break;
            }
        }
        group.Freeze();
        return group;
    }

    // ---- Brand duckling (matches installer/make-art.ps1) ----

    private static void DrawDuck(DrawingContext dc, bool blush = false)
    {
        var body = new GeometryGroup { FillRule = FillRule.Nonzero };
        body.Children.Add(new EllipseGeometry(new Rect(6, 48, 80, 46)));
        body.Children.Add(new EllipseGeometry(new Rect(34, 8, 48, 48)));
        body.Children.Add(Polygon(new(2, 50), new(26, 56), new(14, 72)));
        body.Children.Add(Polygon(new(50, 12), new(54, 1), new(60, 10), new(67, 2), new(68, 13)));
        body.Freeze();

        // Stroke first, then fill over it, so only the outer contour shows.
        dc.DrawGeometry(null, PenOf(DuckEdge, 5), body);
        dc.DrawGeometry(DuckYellow, null, body);

        // Wing
        dc.DrawEllipse(DuckShade, null, new Point(42, 70), 20, 12);

        // Beak
        dc.DrawEllipse(DuckBeak, null, new Point(85, 33.5), 13, 5.5);
        dc.DrawEllipse(DuckBeak, null, new Point(83.5, 39.5), 9.5, 4.5);

        // Eye + highlight
        dc.DrawEllipse(Ink, null, new Point(65.5, 25.5), 5.5, 5.5);
        dc.DrawEllipse(White, null, new Point(67.7, 23.7), 1.8, 1.8);

        if (blush)
        {
            dc.PushOpacity(0.65);
            dc.DrawEllipse(BlushPink, null, new Point(60, 36), 6.5, 4);
            dc.Pop();
        }
    }

    private static void DrawDuckHeart(DrawingContext dc)
    {
        dc.PushTransform(new TranslateTransform(0, 8));
        dc.PushTransform(new ScaleTransform(0.88, 0.88, 50, 50));
        DrawDuck(dc, blush: true);
        dc.Pop();
        dc.Pop();

        DrawHeart(dc, 25, 24, 18);
    }

    private static void DrawSantaDuck(DrawingContext dc)
    {
        dc.PushTransform(new TranslateTransform(0, 10));
        dc.PushTransform(new ScaleTransform(0.88, 0.88, 50, 50));
        DrawDuck(dc, blush: true);
        dc.Pop();
        dc.Pop();

        // Mini Santa hat perched centered on the duck's head
        var hat = Path("M37,25 C43,5 67,2 79,15 C84,20 87,26 85,29 C72,21 51,21 37,25 Z");
        dc.DrawGeometry(HeartRed, PenOf(HeartDark, 2.5), hat);
        // White fluffy brim
        dc.DrawRoundedRectangle(SoftWhite, PenOf(SnowOutline, 2), new Rect(34, 19, 43, 10), 5, 5);
        // Pom-pom
        dc.DrawEllipse(SoftWhite, PenOf(SnowOutline, 2), new Point(87, 27), 6, 6);
    }

    // ---- Popular ----

    private static void DrawFaceBase(DrawingContext dc)
    {
        dc.DrawEllipse(FaceYellow, PenOf(FaceEdge, 4), new Point(50, 50), 43, 43);
        dc.PushOpacity(0.28);
        dc.DrawEllipse(White, null, new Point(37, 28), 16, 9);
        dc.Pop();
    }

    private static void DrawSmile(DrawingContext dc)
    {
        DrawFaceBase(dc);

        // Soft rosy cheeks
        dc.PushOpacity(0.5);
        dc.DrawEllipse(BlushPink, null, new Point(25, 58), 7, 4.5);
        dc.DrawEllipse(BlushPink, null, new Point(75, 58), 7, 4.5);
        dc.Pop();

        // Eyes
        dc.DrawEllipse(Ink, null, new Point(35, 42), 5.5, 6.5);
        dc.DrawEllipse(Ink, null, new Point(65, 42), 5.5, 6.5);
        dc.DrawEllipse(White, null, new Point(36.8, 39.8), 1.8, 1.8);
        dc.DrawEllipse(White, null, new Point(66.8, 39.8), 1.8, 1.8);

        // Big warm smile
        dc.DrawGeometry(null, PenOf(Ink, 5), Path("M29,59 C36,75 64,75 71,59"));
    }

    private static void DrawLaugh(DrawingContext dc)
    {
        DrawFaceBase(dc);

        // Squinting laughing eyes > <
        var eyePen = PenOf(Ink, 4.8);
        dc.DrawGeometry(null, eyePen, Path("M24,35 L39,42 L24,48"));
        dc.DrawGeometry(null, eyePen, Path("M76,35 L61,42 L76,48"));

        // Wide open mouth + teeth
        var mouth = Path("M25,56 Q50,58 75,56 C73,78 27,78 25,56 Z");
        dc.DrawGeometry(HeartDark, PenOf(Ink, 3.5), mouth);
        var teeth = Path("M29,57 Q50,59 71,57 L69,63 Q50,64 31,63 Z");
        dc.DrawGeometry(White, null, teeth);

        // Two blue tears of joy
        DrawTear(dc, 16, 56, -28);
        DrawTear(dc, 84, 56, 28);
    }

    private static void DrawTear(DrawingContext dc, double cx, double cy, double angle)
    {
        dc.PushTransform(new RotateTransform(angle, cx, cy));
        var tear = new StreamGeometry();
        using (var ctx = tear.Open())
        {
            ctx.BeginFigure(new Point(cx, cy - 11), true, true);
            ctx.BezierTo(new Point(cx + 9, cy + 2), new Point(cx + 8, cy + 11), new Point(cx, cy + 11), true, true);
            ctx.BezierTo(new Point(cx - 8, cy + 11), new Point(cx - 9, cy + 2), new Point(cx, cy - 11), true, true);
        }
        tear.Freeze();
        dc.DrawGeometry(TearBlue, PenOf(TearEdge, 2.5), tear);
        dc.DrawEllipse(White, null, new Point(cx - 2, cy + 2), 1.8, 2.8);
        dc.Pop();
    }

    private static void DrawThumbsUp(DrawingContext dc)
    {
        // Hand silhouette
        var hand = Path(
            "M34,46 L46,19 C49,12 58,12 60,19 C61,25 58,34 55,40 L76,40 C83,40 87,45 86,51 " +
            "C87,56 85,61 81,64 C83,69 80,74 75,76 C75,82 70,86 63,86 L34,86 Z");
        dc.DrawGeometry(FaceYellow, PenOf(FaceEdge, 4), hand);

        // Subtle finger crease lines
        var crease = PenOf(FaceEdge, 2.5);
        dc.DrawLine(crease, new Point(62, 52), new Point(82, 52));
        dc.DrawLine(crease, new Point(61, 64), new Point(79, 64));
        dc.DrawLine(crease, new Point(59, 75), new Point(74, 75));

        // Blue sleeve cuff
        dc.DrawRoundedRectangle(CuffBlue, PenOf(CuffDark, 3.5), new Rect(11, 44, 24, 44), 6, 6);
        dc.DrawEllipse(White, null, new Point(23, 76), 3.5, 3.5);
    }

    private static void DrawFire(DrawingContext dc)
    {
        var outer = Path("M50,7 C66,24 84,41 84,63 C84,82 69,93 50,93 C31,93 16,82 16,63 C16,46 26,35 32,27 C31,37 36,42 39,40 C37,26 42,15 50,7 Z");
        dc.DrawGeometry(FireOuter, PenOf(HeartDark, 3), outer);

        var mid = Path("M51,29 C63,41 72,52 72,66 C72,79 62,88 50,88 C38,88 28,79 28,66 C28,55 35,47 39,42 C39,48 42,51 45,49 C44,41 47,34 51,29 Z");
        dc.DrawGeometry(FireMid, null, mid);

        var inner = Path("M50,52 C57,60 61,67 61,74 C61,81 56,86 50,86 C44,86 39,81 39,74 C39,67 43,60 50,52 Z");
        dc.DrawGeometry(FireInner, null, inner);
    }

    private static void DrawCheck(DrawingContext dc)
    {
        dc.DrawEllipse(GreenFill, PenOf(GreenDark, 4), new Point(50, 50), 42, 42);
        dc.DrawGeometry(null, PenOf(White, 10), Path("M28,52 L44,68 L73,34"));
    }

    private static void DrawCross(DrawingContext dc)
    {
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 4), new Point(50, 50), 42, 42);
        var pen = PenOf(White, 10);
        dc.DrawLine(pen, new Point(32, 32), new Point(68, 68));
        dc.DrawLine(pen, new Point(68, 32), new Point(32, 68));
    }

    private static void DrawWarning(DrawingContext dc)
    {
        var tri = Path("M44,14 C47,9 53,9 56,14 L90,78 C93,83 89,89 83,89 L17,89 C11,89 7,83 10,78 Z");
        dc.DrawGeometry(DuckYellow, PenOf(DuckBeak, 5), tri);
        dc.DrawLine(PenOf(Ink, 9), new Point(50, 35), new Point(50, 61));
        dc.DrawEllipse(Ink, null, new Point(50, 75), 5.2, 5.2);
    }

    private static void DrawIdea(DrawingContext dc)
    {
        // Rays
        var rayPen = PenOf(DuckYellow, 4.5);
        dc.DrawLine(rayPen, new Point(50, 6), new Point(50, 14));
        dc.DrawLine(rayPen, new Point(16, 20), new Point(23, 26));
        dc.DrawLine(rayPen, new Point(84, 20), new Point(77, 26));
        dc.DrawLine(rayPen, new Point(10, 48), new Point(19, 48));
        dc.DrawLine(rayPen, new Point(90, 48), new Point(81, 48));

        // Glass bulb
        var bulb = Path("M50,19 C33,19 23,31 23,46 C23,56 30,63 35,70 L36,76 L64,76 L65,70 C70,63 77,56 77,46 C77,31 67,19 50,19 Z");
        dc.DrawGeometry(FireInner, PenOf(FaceEdge, 4), bulb);

        // Highlight & filament
        dc.PushOpacity(0.55);
        dc.DrawEllipse(White, null, new Point(39, 36), 6, 10);
        dc.Pop();
        dc.DrawGeometry(null, PenOf(DuckBeak, 3), Path("M42,74 L44,54 Q50,48 56,54 L58,74"));

        // Screw base
        dc.DrawRoundedRectangle(BulbGray, PenOf(BulbDark, 3), new Rect(36, 76, 28, 11), 3, 3);
        dc.DrawRoundedRectangle(BulbDark, null, new Rect(41, 87, 18, 6), 3, 3);
    }

    // ---- Cute ----

    private static void DrawBlush(DrawingContext dc)
    {
        DrawFaceBase(dc);

        // Big rosy cheeks
        dc.PushOpacity(0.72);
        dc.DrawEllipse(BlushPink, null, new Point(24, 57), 9.5, 6);
        dc.DrawEllipse(BlushPink, null, new Point(76, 57), 9.5, 6);
        dc.Pop();

        // Happy closed eyes ^ ^
        var pen = PenOf(Ink, 4.8);
        dc.DrawGeometry(null, pen, Path("M25,45 C29,34 41,34 44,45"));
        dc.DrawGeometry(null, pen, Path("M56,45 C59,34 71,34 75,45"));

        // Sweet tiny "w" smile
        dc.DrawGeometry(null, PenOf(Ink, 4.2), Path("M39,62 C43,68 48,68 50,62 C52,68 57,68 61,62"));
    }

    private static void DrawHeartEyes(DrawingContext dc)
    {
        DrawFaceBase(dc);

        DrawHeart(dc, 34, 42, 13.5);
        DrawHeart(dc, 66, 42, 13.5);

        // Joyful smile
        var mouth = Path("M32,62 Q50,65 68,62 C65,78 35,78 32,62 Z");
        dc.DrawGeometry(HeartDark, PenOf(Ink, 3.5), mouth);
    }

    private static void DrawCat(DrawingContext dc)
    {
        // Ears + head unified (same clockwise winding for both ears so Nonzero fill has no holes)
        var head = new GeometryGroup { FillRule = FillRule.Nonzero };
        head.Children.Add(Polygon(new(16, 48), new(18, 12), new(46, 30)));
        head.Children.Add(Polygon(new(54, 30), new(82, 12), new(84, 48)));
        head.Children.Add(new EllipseGeometry(new Point(50, 56), 39, 34));
        head.Freeze();

        dc.DrawGeometry(null, PenOf(CatEdge, 5), head);
        dc.DrawGeometry(CatOrange, null, head);

        // Inner pink ears
        dc.DrawGeometry(BlushPink, null, Polygon(new(22, 41), new(23, 21), new(39, 32)));
        dc.DrawGeometry(BlushPink, null, Polygon(new(78, 41), new(77, 21), new(61, 32)));

        // Forehead stripes
        var stripe = PenOf(CatEdge, 3.5);
        dc.DrawLine(stripe, new Point(50, 24), new Point(50, 34));
        dc.DrawLine(stripe, new Point(42, 26), new Point(44, 34));
        dc.DrawLine(stripe, new Point(58, 26), new Point(56, 34));

        // Big cute eyes
        dc.DrawEllipse(Ink, null, new Point(35, 52), 5.5, 6.5);
        dc.DrawEllipse(Ink, null, new Point(65, 52), 5.5, 6.5);
        dc.DrawEllipse(White, null, new Point(36.8, 49.8), 2, 2);
        dc.DrawEllipse(White, null, new Point(66.8, 49.8), 2, 2);

        // Blush
        dc.PushOpacity(0.55);
        dc.DrawEllipse(BlushPink, null, new Point(23, 62), 6, 3.5);
        dc.DrawEllipse(BlushPink, null, new Point(77, 62), 6, 3.5);
        dc.Pop();

        // Pink triangle nose + :3 mouth
        dc.DrawGeometry(PawPad, null, Polygon(new(45, 60), new(55, 60), new(50, 66)));
        dc.DrawGeometry(null, PenOf(Ink, 3.5), Path("M40,70 C44,75 49,74 50,67 C51,74 56,75 60,70"));

        // Whiskers
        var whisker = PenOf(Ink, 2.5);
        dc.DrawLine(whisker, new Point(7, 58), new Point(22, 60));
        dc.DrawLine(whisker, new Point(8, 67), new Point(22, 65));
        dc.DrawLine(whisker, new Point(93, 58), new Point(78, 60));
        dc.DrawLine(whisker, new Point(92, 67), new Point(78, 65));
    }

    private static void DrawPaw(DrawingContext dc)
    {
        var edge = PenOf(PawEdge, 3.5);
        // Four toes
        DrawTiltedEllipse(dc, 22, 42, 10, 14, -22, PawBase, edge);
        DrawTiltedEllipse(dc, 40, 26, 10, 14, -8, PawBase, edge);
        DrawTiltedEllipse(dc, 60, 26, 10, 14, 8, PawBase, edge);
        DrawTiltedEllipse(dc, 78, 42, 10, 14, 22, PawBase, edge);

        // Inner pink toe pads
        DrawTiltedEllipse(dc, 22, 43, 5.5, 8, -22, PawPad, null);
        DrawTiltedEllipse(dc, 40, 27, 5.5, 8, -8, PawPad, null);
        DrawTiltedEllipse(dc, 60, 27, 5.5, 8, 8, PawPad, null);
        DrawTiltedEllipse(dc, 78, 43, 5.5, 8, 22, PawPad, null);

        // Main palm
        var palm = Path("M50,45 C31,45 19,59 22,74 C25,86 38,91 50,86 C62,91 75,86 78,74 C81,59 69,45 50,45 Z");
        dc.DrawGeometry(PawBase, edge, palm);

        // Cute heart-shaped central pad
        DrawHeart(dc, 50, 68, 14, PawPad, null);
    }

    private static void DrawSparkles(DrawingContext dc)
    {
        DrawFourPointStar(dc, 42, 46, 32, GoldFill, PenOf(GoldEdge, 3.5));
        DrawFourPointStar(dc, 78, 24, 17, FireInner, PenOf(GoldEdge, 2.8));
        DrawFourPointStar(dc, 74, 76, 15, FireInner, PenOf(GoldEdge, 2.8));
    }

    private static void DrawFourPointStar(DrawingContext dc, double cx, double cy, double r, Brush fill, Pen? pen)
    {
        var inner = r * 0.28 * 0.4;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(cx, cy - r), true, true);
            ctx.QuadraticBezierTo(new Point(cx + inner, cy - inner), new Point(cx + r, cy), true, true);
            ctx.QuadraticBezierTo(new Point(cx + inner, cy + inner), new Point(cx, cy + r), true, true);
            ctx.QuadraticBezierTo(new Point(cx - inner, cy + inner), new Point(cx - r, cy), true, true);
            ctx.QuadraticBezierTo(new Point(cx - inner, cy - inner), new Point(cx, cy - r), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(fill, pen, g);
    }

    private static void DrawHeart(DrawingContext dc, double cx, double cy, double radius, Brush? fill = null, Pen? pen = null)
    {
        fill ??= HeartRed;
        pen ??= radius >= 20 ? PenOf(HeartDark, 3.5) : PenOf(HeartDark, 2);
        var w = radius;
        var h = radius * 0.92;
        var top = cy - h * 0.35;
        var bottom = cy + h * 0.95;

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(cx, bottom), true, true);
            ctx.BezierTo(new Point(cx - w * 1.25, cy + h * 0.25), new Point(cx - w * 1.15, top - h * 0.75), new Point(cx, top - h * 0.12), true, true);
            ctx.BezierTo(new Point(cx + w * 1.15, top - h * 0.75), new Point(cx + w * 1.25, cy + h * 0.25), new Point(cx, bottom), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(fill, pen, g);

        if (radius >= 20)
        {
            dc.PushOpacity(0.45);
            DrawTiltedEllipse(dc, cx - w * 0.42, top - h * 0.05, w * 0.18, h * 0.11, -30, White, null);
            dc.Pop();
        }
    }

    // ---- Holiday (New Year & Christmas) ----

    private static void DrawTree(DrawingContext dc)
    {
        // Trunk
        dc.DrawRoundedRectangle(TrunkBrown, PenOf(Ink, 2.5), new Rect(42, 76, 16, 18), 3, 3);

        // Three foliage tiers
        var edge = PenOf(TreeDark, 3.2);
        dc.DrawGeometry(GreenFill, edge, Path("M14,80 L50,44 L86,80 Z"));
        dc.DrawGeometry(TreeLight, edge, Path("M20,62 L50,30 L80,62 Z"));
        dc.DrawGeometry(GreenFill, edge, Path("M28,44 L50,18 L72,44 Z"));

        // Ornaments
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 1.5), new Point(42, 39), 4.2, 4.2);
        dc.DrawEllipse(GoldFill, PenOf(GoldEdge, 1.5), new Point(59, 46), 4.2, 4.2);
        dc.DrawEllipse(TearBlue, PenOf(TearEdge, 1.5), new Point(36, 57), 4.5, 4.5);
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 1.5), new Point(62, 65), 4.8, 4.8);
        dc.DrawEllipse(GoldFill, PenOf(GoldEdge, 1.5), new Point(44, 72), 4.5, 4.5);
        dc.DrawEllipse(TearBlue, PenOf(TearEdge, 1.5), new Point(28, 74), 4.2, 4.2);

        // Star on top
        DrawFivePointStar(dc, 50, 15, 11, 5, GoldFill, PenOf(GoldEdge, 2));
    }

    private static void DrawFivePointStar(DrawingContext dc, double cx, double cy, double outerR, double innerR, Brush fill, Pen pen)
    {
        var pts = new Point[10];
        for (var i = 0; i < 10; i++)
        {
            var r = i % 2 == 0 ? outerR : innerR;
            var angle = -Math.PI / 2 + i * Math.PI / 5;
            pts[i] = new Point(cx + r * Math.Cos(angle), cy + r * Math.Sin(angle));
        }
        dc.DrawGeometry(fill, pen, Polygon(pts));
    }

    private static void DrawSnowman(DrawingContext dc)
    {
        var edge = PenOf(SnowOutline, 3);
        // Twig arms
        var twig = PenOf(TrunkBrown, 3.5);
        dc.DrawLine(twig, new Point(25, 62), new Point(9, 51));
        dc.DrawLine(twig, new Point(15, 55), new Point(11, 46));
        dc.DrawLine(twig, new Point(75, 62), new Point(91, 51));
        dc.DrawLine(twig, new Point(85, 55), new Point(89, 46));

        // Body & head
        dc.DrawEllipse(SnowBody, edge, new Point(50, 72), 26, 22);
        dc.DrawEllipse(SnowBody, edge, new Point(50, 42), 18, 17);

        // Red scarf
        dc.DrawRoundedRectangle(HeartRed, PenOf(HeartDark, 2), new Rect(33, 52, 34, 8), 4, 4);
        dc.DrawRoundedRectangle(HeartRed, PenOf(HeartDark, 2), new Rect(55, 56, 9, 19), 3, 3);

        // Coal eyes, buttons & smile
        dc.DrawEllipse(Ink, null, new Point(43, 39), 2.7, 2.7);
        dc.DrawEllipse(Ink, null, new Point(57, 39), 2.7, 2.7);
        dc.DrawEllipse(Ink, null, new Point(50, 69), 2.8, 2.8);
        dc.DrawEllipse(Ink, null, new Point(50, 79), 2.8, 2.8);

        // Carrot nose
        dc.DrawGeometry(DuckBeak, null, Polygon(new(50, 42), new(68, 46), new(50, 48)));

        // Top hat
        dc.DrawRoundedRectangle(Ink, null, new Rect(35, 8, 30, 18), 3, 3);
        dc.DrawRectangle(HeartRed, null, new Rect(35, 20, 30, 4.5));
        dc.DrawRoundedRectangle(Ink, null, new Rect(28, 24, 44, 5.5), 2.5, 2.5);
    }

    private static void DrawGift(DrawingContext dc)
    {
        var boxEdge = PenOf(HeartDark, 3.2);
        // Box body
        dc.DrawRoundedRectangle(HeartRed, boxEdge, new Rect(16, 42, 68, 48), 6, 6);
        // Lid
        dc.DrawRoundedRectangle(HeartRed, boxEdge, new Rect(11, 30, 78, 16), 5, 5);

        // Gold ribbons
        var ribbonEdge = PenOf(GoldEdge, 2);
        dc.DrawRectangle(GoldFill, ribbonEdge, new Rect(43, 30, 14, 60));
        dc.DrawRectangle(GoldFill, ribbonEdge, new Rect(16, 60, 68, 12));

        // Bow loops on top
        dc.DrawGeometry(GoldFill, PenOf(GoldEdge, 2.8), Path("M50,30 C36,9 18,14 23,27 C26,33 38,31 50,30 Z"));
        dc.DrawGeometry(GoldFill, PenOf(GoldEdge, 2.8), Path("M50,30 C64,9 82,14 77,27 C74,33 62,31 50,30 Z"));
        dc.DrawEllipse(GoldFill, PenOf(GoldEdge, 2.5), new Point(50, 29), 6, 5);
    }

    private static void DrawSnowflake(DrawingContext dc)
    {
        // Draw thick white halo first so the snowflake reads clearly on both dark and light screenshots.
        DrawSnowflakeStrokes(dc, PenOf(White, 10));
        DrawSnowflakeStrokes(dc, PenOf(SnowEdge, 6.2));
        DrawSnowflakeStrokes(dc, PenOf(SnowBlue, 3.5));
        dc.DrawEllipse(White, PenOf(SnowEdge, 2), new Point(50, 50), 6, 6);
    }

    private static void DrawSnowflakeStrokes(DrawingContext dc, Pen pen)
    {
        for (var i = 0; i < 6; i++)
        {
            var angle = i * Math.PI / 3.0;
            var dx = Math.Cos(angle);
            var dy = Math.Sin(angle);
            dc.DrawLine(pen, new Point(50, 50), new Point(50 + dx * 39, 50 + dy * 39));

            // V-shaped branches on each arm
            var bx = 50 + dx * 24;
            var by = 50 + dy * 24;
            var a1 = angle + Math.PI / 4;
            var a2 = angle - Math.PI / 4;
            dc.DrawLine(pen, new Point(bx, by), new Point(bx + Math.Cos(a1) * 12, by + Math.Sin(a1) * 12));
            dc.DrawLine(pen, new Point(bx, by), new Point(bx + Math.Cos(a2) * 12, by + Math.Sin(a2) * 12));
        }
    }

    private static void DrawSantaHat(DrawingContext dc)
    {
        // Red drooping cap
        var cap = Path("M14,66 C20,24 52,12 72,26 C84,35 88,52 84,59 C72,44 50,48 14,66 Z");
        dc.DrawGeometry(HeartRed, PenOf(HeartDark, 3.5), cap);

        // Fluffy white brim
        dc.DrawRoundedRectangle(SoftWhite, PenOf(SnowOutline, 3), new Rect(10, 58, 66, 20), 10, 10);

        // Fluffy pom-pom
        dc.DrawEllipse(SoftWhite, PenOf(SnowOutline, 3), new Point(84, 58), 11, 11);
    }

    private static void DrawBell(DrawingContext dc)
    {
        // Clapper
        dc.DrawEllipse(GoldEdge, PenOf(Ink, 2), new Point(50, 82), 8, 8);

        // Golden bell body
        var bell = Path("M50,18 C32,18 24,33 23,55 C22,67 14,72 13,77 L87,77 C86,72 78,67 77,55 C76,33 68,18 50,18 Z");
        dc.DrawGeometry(GoldFill, PenOf(GoldEdge, 4), bell);

        // Highlight
        dc.PushOpacity(0.45);
        dc.DrawGeometry(null, PenOf(White, 5), Path("M35,34 C32,44 31,55 27,65"));
        dc.Pop();

        // Holly leaves & red bow at top
        dc.DrawGeometry(GreenFill, PenOf(TreeDark, 2.2), Path("M50,22 C37,10 24,14 28,25 C34,27 43,26 50,22 Z"));
        dc.DrawGeometry(GreenFill, PenOf(TreeDark, 2.2), Path("M50,22 C63,10 76,14 72,25 C66,27 57,26 50,22 Z"));
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 2), new Point(45, 21), 5, 5);
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 2), new Point(55, 21), 5, 5);
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 2), new Point(50, 16), 5, 5);
    }

    private static void DrawGarland(DrawingContext dc)
    {
        // Festive braided wire + pine needles entering at (0, 26) and exiting at (100, 26) for seamless chaining.
        var wire = Path("M0,26 Q50,64 100,26");
        dc.DrawGeometry(null, PenOf(TreeDark, 5.2), wire);

        // Subtle golden spiral twist along the wire
        var twistPen = PenOf(GoldFill, 1.8);
        for (var i = 0; i < 16; i++)
        {
            var t1 = i / 16.0;
            var t2 = (i + 0.5) / 16.0;
            var p1 = QuadPoint(0, 26, 50, 64, 100, 26, t1);
            var p2 = QuadPoint(0, 26, 50, 64, 100, 26, t2);
            dc.DrawLine(twistPen, new Point(p1.X, p1.Y - 1.5), new Point(p2.X, p2.Y + 1.5));
        }

        // Half pine sprig + holly bow on both ends (0, 26) and (100, 26): chaining forms full bows at every joint!
        dc.DrawGeometry(GreenFill, PenOf(TreeDark, 1.6), Path("M0,26 C6,15 14,15 13,25 C10,27 5,27 0,26 Z"));
        dc.DrawGeometry(GreenFill, PenOf(TreeDark, 1.6), Path("M100,26 C94,15 86,15 87,25 C90,27 95,27 100,26 Z"));
        dc.DrawGeometry(HeartRed, PenOf(HeartDark, 1.4), Path("M0,26 L9,21 L7,31 Z"));
        dc.DrawGeometry(HeartRed, PenOf(HeartDark, 1.4), Path("M100,26 L91,21 L93,31 Z"));
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 1.2), new Point(2, 26), 3.4, 3.4);
        dc.DrawEllipse(HeartRed, PenOf(HeartDark, 1.2), new Point(98, 26), 3.4, 3.4);

        (double T, Brush Fill, Brush Edge, double Tilt)[] bulbs =
        [
            (0.13, HeartRed, HeartDark, -22),
            (0.31, GoldFill, GoldEdge, -11),
            (0.50, TearBlue, TearEdge, 0),
            (0.69, TreeLight, TreeDark, 11),
            (0.87, MagentaFill, MagentaEdge, 22),
        ];

        foreach (var (t, fill, edge, tilt) in bulbs)
        {
            var pt = QuadPoint(0, 26, 50, 64, 100, 26, t);
            dc.PushTransform(new RotateTransform(tilt, pt.X, pt.Y));

            // Double layered warm glow halo
            dc.PushOpacity(0.20);
            dc.DrawEllipse(fill, null, new Point(pt.X, pt.Y + 18), 16, 17);
            dc.Pop();
            dc.PushOpacity(0.34);
            dc.DrawEllipse(FireInner, null, new Point(pt.X, pt.Y + 18), 10.5, 12.5);
            dc.Pop();

            // Ribbed metallic socket
            dc.DrawRoundedRectangle(BulbDark, PenOf(Ink, 1.2), new Rect(pt.X - 4.2, pt.Y - 1, 8.4, 7.5), 2, 2);
            dc.DrawLine(PenOf(GoldFill, 1.2), new Point(pt.X - 3, pt.Y + 2.5), new Point(pt.X + 3, pt.Y + 2.5));

            // Faceted teardrop bulb
            var bulb = new StreamGeometry();
            using (var ctx = bulb.Open())
            {
                ctx.BeginFigure(new Point(pt.X - 4, pt.Y + 6), true, true);
                ctx.BezierTo(new Point(pt.X - 9, pt.Y + 14), new Point(pt.X - 7, pt.Y + 26), new Point(pt.X, pt.Y + 28), true, true);
                ctx.BezierTo(new Point(pt.X + 7, pt.Y + 26), new Point(pt.X + 9, pt.Y + 14), new Point(pt.X + 4, pt.Y + 6), true, true);
            }
            bulb.Freeze();
            dc.DrawGeometry(fill, PenOf(edge, 1.8), bulb);

            // Bright specular highlight + tiny star twinkle
            dc.PushOpacity(0.82);
            dc.DrawEllipse(White, null, new Point(pt.X - 2.3, pt.Y + 14), 1.9, 4.2);
            dc.Pop();

            dc.Pop();
        }

        // Cute floating light sparkles
        DrawFourPointStar(dc, 23, 76, 6.5, FireInner, PenOf(GoldEdge, 1.1));
        DrawFourPointStar(dc, 50, 86, 7.5, White, PenOf(SnowEdge, 1.1));
        DrawFourPointStar(dc, 77, 76, 6.5, FireInner, PenOf(GoldEdge, 1.1));
    }

    private static Point QuadPoint(double x0, double y0, double cx, double cy, double x1, double y1, double t)
    {
        var mt = 1 - t;
        return new Point(
            mt * mt * x0 + 2 * mt * t * cx + t * t * x1,
            mt * mt * y0 + 2 * mt * t * cy + t * t * y1);
    }

    private static void DrawTinsel(DrawingContext dc)
    {
        // Lush, fluffy multi-layered festive tinsel wave entering and exiting at y = 50 for seamless chaining.
        const int steps = 38;
        Brush[] outerBrushes = [TreeDark, GreenFill, SnowEdge, TreeLight, CuffBlue, GoldEdge];
        Brush[] innerBrushes = [TreeLight, GoldFill, MintSpark, White, FireInner, SnowBlue];

        double WaveY(double x) => 50.0 - 16.0 * Math.Sin(2 * Math.PI * x / 100.0);

        var spine = new StreamGeometry();
        using (var ctx = spine.Open())
        {
            ctx.BeginFigure(new Point(0, WaveY(0)), false, false);
            for (var i = 1; i <= steps; i++)
            {
                var x = 100.0 * i / steps;
                ctx.LineTo(new Point(x, WaveY(x)), true, true);
            }
        }
        spine.Freeze();

        // Deep pine base cord
        dc.DrawGeometry(null, PenOf(TreeDark, 15), spine);

        // Layer 1: long rich outer bristles
        for (var i = 0; i <= steps; i++)
        {
            var x = 100.0 * i / steps;
            var y = WaveY(x);
            var pen = PenOf(outerBrushes[i % outerBrushes.Length], 3.2);
            for (var side = -1; side <= 1; side += 2)
            {
                var jitter = ((i * 7 + (side > 0 ? 3 : 0)) % 5 - 2) * 0.16;
                var angle = side * (Math.PI / 2.3) + jitter;
                var len = 17 + (i % 4) * 2.6;
                dc.DrawLine(pen, new Point(x, y), new Point(x + Math.Cos(angle) * len * 0.55, y + Math.Sin(angle) * len));
            }
        }

        // Layer 2: shorter bright shimmering inner needles
        for (var i = 0; i <= steps; i++)
        {
            var x = 100.0 * i / steps;
            var y = WaveY(x);
            var pen = PenOf(innerBrushes[i % innerBrushes.Length], 2.4);
            for (var side = -1; side <= 1; side += 2)
            {
                var jitter = ((i * 5 + (side > 0 ? 1 : 4)) % 5 - 2) * 0.22;
                var angle = side * (Math.PI / 2.8) + jitter;
                var len = 11 + ((i + 1) % 3) * 2.8;
                dc.DrawLine(pen, new Point(x, y), new Point(x + Math.Cos(angle) * len * 0.65, y + Math.Sin(angle) * len));
            }
        }

        // Golden bead chain woven along the tinsel core
        for (var i = 1; i < 16; i++)
        {
            var x = i * (100.0 / 16.0);
            var y = WaveY(x) + Math.Sin(i * 1.4) * 3.5;
            dc.DrawEllipse(GoldFill, PenOf(GoldEdge, 1.0), new Point(x, y), 2.7, 2.7);
        }

        // Mini glossy ornaments nestled inside the tinsel!
        DrawMiniBauble(dc, 22, WaveY(22) + 2, 7.2, HeartRed, HeartDark);
        DrawMiniBauble(dc, 50, WaveY(50) - 1, 6.8, GoldFill, GoldEdge);
        DrawMiniBauble(dc, 78, WaveY(78) - 2, 7.2, MagentaFill, MagentaEdge);

        // Sparkling confetti stars
        DrawFourPointStar(dc, 10, 32, 8.0, White, PenOf(SnowEdge, 1.2));
        DrawFourPointStar(dc, 36, 26, 9.0, FireInner, PenOf(GoldEdge, 1.3));
        DrawFourPointStar(dc, 64, 74, 9.0, FireInner, PenOf(GoldEdge, 1.3));
        DrawFourPointStar(dc, 90, 68, 7.5, White, PenOf(SnowEdge, 1.2));
    }

    private static void DrawMiniBauble(DrawingContext dc, double cx, double cy, double r, Brush fill, Brush edge)
    {
        dc.DrawEllipse(fill, PenOf(edge, 1.8), new Point(cx, cy), r, r);
        dc.PushOpacity(0.8);
        dc.DrawEllipse(White, null, new Point(cx - r * 0.32, cy - r * 0.32), r * 0.28, r * 0.22);
        dc.Pop();
    }

    // ---- Helpers ----

    private static void DrawTiltedEllipse(DrawingContext dc, double cx, double cy, double rx, double ry, double angle, Brush fill, Pen? pen)
    {
        dc.PushTransform(new RotateTransform(angle, cx, cy));
        dc.DrawEllipse(fill, pen, new Point(cx, cy), rx, ry);
        dc.Pop();
    }

    private static Geometry Path(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    private static Geometry Polygon(params Point[] points)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(points[0], true, true);
            ctx.PolyLineTo(points[1..], true, true);
        }
        g.Freeze();
        return g;
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen PenOf(Brush brush, double thickness)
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
