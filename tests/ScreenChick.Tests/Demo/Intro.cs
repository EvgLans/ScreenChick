using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using ScreenChick.Rendering;
using static ScreenChick.Tests.Demo.Stage;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// The banner comes alive the way the app works: the word gets circled and marked, and the chick is pleased.
/// Supports a festive New Year / Christmas edition with falling snow, glowing garland, and a Santa hat on the chick.
/// All positions are in the banner's own pixels, so they follow make-art.ps1's layout.
/// </summary>
internal sealed class Intro
{
    private static readonly Int32Rect DuckPart = new(146, 86, 224, 224);
    private static readonly Int32Rect BracketsPart = new(110, 50, 300, 300);
    private static readonly Int32Rect ScreenPart = new(470, 140, 470, 140);
    private static readonly Int32Rect ChickPart = new(957, 146, 403, 134);
    private static readonly Int32Rect BadgePart = new(944, 84, 101, 54);
    private static readonly Rect Frame = new(951, 140, 414, 145);

    private readonly BitmapSource _brackets, _duck, _screen, _chick, _badge;
    private readonly Color _night;
    private readonly FormattedText _tagline;
    private readonly bool _festive;

    public readonly record struct Pose(
        double Outline, double Badge, double Lift, double Tilt, double Blink, double Tagline,
        Point? Cross, double CrossOpacity, double Phase = 0);

    public Intro(bool english, bool festive = true)
    {
        _festive = festive;

        var banner = new BitmapImage();
        banner.BeginInit();
        banner.CacheOption = BitmapCacheOption.OnLoad;
        banner.UriSource = new Uri(Path.Combine(Scenes.DocsFolder(), "banner.png"));
        banner.EndInit();
        banner.Freeze();

        var pixel = new byte[4];
        new FormatConvertedBitmap(banner, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(banner.PixelWidth / 2, 20, 1, 1), pixel, 4, 0);
        _night = Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        _brackets = Part(banner, BracketsPart, DuckPart);
        _duck = Part(banner, DuckPart);
        _screen = Part(banner, ScreenPart);
        _chick = Part(banner, ChickPart);
        _badge = Part(banner, BadgePart);
        _tagline = Text(english
            ? "Circle it, comment it, press Ctrl+V. The chat knows what you mean."
            : "Обвести, подписать, нажать Ctrl+V — и чат сразу поймёт суть.", 28, White, FontWeights.SemiBold);
    }

    /// <summary>A piece of the banner with its background cleared, so pieces can move over each other.</summary>
    private BitmapSource Part(BitmapSource banner, Int32Rect region, Int32Rect? cut = null)
    {
        var stride = region.Width * 4;
        var pixels = new byte[stride * region.Height];
        new FormatConvertedBitmap(banner, PixelFormats.Bgra32, null, 0).CopyPixels(region, pixels, stride, 0);

        for (var y = 0; y < region.Height; y++)
        for (var x = 0; x < region.Width; x++)
        {
            var i = y * stride + x * 4;
            var cleared = cut is { } c
                && region.X + x >= c.X && region.X + x < c.X + c.Width
                && region.Y + y >= c.Y && region.Y + y < c.Y + c.Height;
            if (cleared || (pixels[i] == _night.B && pixels[i + 1] == _night.G && pixels[i + 2] == _night.R)) pixels[i + 3] = 0;
        }

        var part = BitmapSource.Create(region.Width, region.Height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        part.Freeze();
        return part;
    }

    public IEnumerable<(BitmapSource Image, int Ticks)> Play(bool extended = false)
    {
        var pose = new Pose();
        var corner = new Point(Frame.X, Frame.Y);
        var farCorner = new Point(Frame.Right, Frame.Bottom);
        var tick = 0;

        if (_festive)
        {
            for (var i = 0; i < 10; i++) yield return (Draw(pose with { Phase = tick++ }), 1);
        }
        else
        {
            yield return (Draw(pose), 8);
        }

        const int approach = 10;
        for (var i = 1; i <= approach; i++)
        {
            var t = Smooth((double)i / approach);
            yield return (Draw(pose with { Cross = Between(new Point(830, 60), corner, t), CrossOpacity = t, Phase = tick++ }), 1);
        }

        const int drag = 14;
        for (var i = 1; i <= drag; i++)
        {
            var t = Smooth((double)i / drag);
            yield return (Draw(pose with { Outline = t, Cross = Between(corner, farCorner, t), CrossOpacity = 1, Phase = tick++ }), 1);
        }

        pose = pose with { Outline = 1 };
        const int hop = 18;
        for (var i = 1; i <= hop; i++)
        {
            var t = (double)i / hop;
            yield return (Draw(pose with
            {
                Badge = EaseOutBack(Math.Min(1, t * 2)),
                Lift = 20 * Math.Sin(Math.PI * t),
                Tilt = -5 * Math.Sin(2 * Math.PI * t),
                Cross = Between(farCorner, new Point(farCorner.X + 50, farCorner.Y + 30), Smooth(t)),
                CrossOpacity = 1 - Smooth(Math.Min(1, t * 2)),
                Phase = tick++,
            }), 1);
        }

        pose = pose with { Badge = 1 };
        for (var i = 1; i <= 10; i++) yield return (Draw(pose with { Tagline = Smooth(i / 10.0), Phase = tick++ }), 1);
        pose = pose with { Tagline = 1 };

        var holdFrames = extended ? 44 : 26;
        if (_festive)
        {
            // Keep snow gently drifting during the hold (2-tick steps keep GIF compact while silky smooth)
            var step = extended ? 1 : 2;
            for (var i = 0; i < holdFrames; i += step)
            {
                yield return (Draw(pose with { Phase = tick }), step);
                tick += step;
            }
        }
        else
        {
            yield return (Draw(pose), holdFrames);
        }

        foreach (var shut in new[] { 0.5, 1, 0.5 }) yield return (Draw(pose with { Blink = shut, Phase = tick++ }), 1);

        var endHold = extended ? 20 : 12;
        if (_festive)
        {
            var step = extended ? 1 : 2;
            for (var i = 0; i < endHold; i += step)
            {
                yield return (Draw(pose with { Phase = tick }), step);
                tick += step;
            }
        }
        else
        {
            yield return (Draw(pose), endHold);
        }
    }

    public BitmapSource Settled(double phase = 0) => Draw(new Pose { Outline = 1, Badge = 1, Phase = phase });

    private static double EaseOutBack(double t)
    {
        const double overshoot = 1.70158;
        var rest = t - 1;
        return 1 + (overshoot + 1) * rest * rest * rest + overshoot * rest * rest;
    }

    private BitmapSource Draw(Pose pose) => Stage.Draw(dc =>
    {
        const double scale = 0.7, offsetX = 80, offsetY = 156, eyeRadius = 14;
        var eye = new Point(294, 150);
        static Rect Place(Int32Rect region) => new(region.X, region.Y, region.Width, region.Height);

        if (_festive)
        {
            DrawFestiveBackdrop(dc, pose.Phase);
        }
        else
        {
            dc.DrawRectangle(Solid(_night.R, _night.G, _night.B), null, Bounds);
        }

        dc.PushTransform(new TranslateTransform(offsetX, offsetY));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawImage(_brackets, Place(BracketsPart));

        dc.PushTransform(new TranslateTransform(0, -pose.Lift));
        dc.PushTransform(new RotateTransform(pose.Tilt, 257, 305));
        dc.DrawImage(_duck, Place(DuckPart));
        if (pose.Blink > 0)
        {
            dc.PushClip(new RectangleGeometry(new Rect(eye.X - eyeRadius, eye.Y - eyeRadius, 2 * eyeRadius, 2 * eyeRadius * pose.Blink)));
            dc.DrawEllipse(Yellow, null, eye, eyeRadius, eyeRadius);
            dc.Pop();
            var lid = eye.Y - eyeRadius + 2 * eyeRadius * pose.Blink;
            dc.DrawLine(Stroke(Ink, 3), new Point(eye.X - eyeRadius + 2, lid), new Point(eye.X + eyeRadius - 2, lid));
        }
        if (_festive)
        {
            DrawBannerSantaHat(dc);
        }
        dc.Pop();
        dc.Pop();

        dc.DrawImage(_screen, Place(ScreenPart));
        dc.DrawImage(_chick, Place(ChickPart));

        if (pose.Outline > 0)
        {
            var drawn = new Rect(Frame.X, Frame.Y, Frame.Width * pose.Outline, Frame.Height * pose.Outline);
            var radius = Math.Min(12, Math.Min(drawn.Width, drawn.Height) / 2);
            dc.DrawRoundedRectangle(null, Stroke(Orange, 5.5), drawn, radius, radius);
            if (_festive && pose.Outline > 0.85)
            {
                // Delicate snow cap resting on the top-right edge of the orange Chick frame
                var cap = new StreamGeometry();
                using (var ctx = cap.Open())
                {
                    var rx = drawn.Right - 14;
                    var ty = drawn.Top;
                    ctx.BeginFigure(new Point(rx - 96, ty), true, true);
                    ctx.BezierTo(new Point(rx - 74, ty - 14), new Point(rx - 44, ty - 15), new Point(rx - 22, ty - 6), true, false);
                    ctx.BezierTo(new Point(rx - 8, ty - 2), new Point(rx + 4, ty - 1), new Point(rx + 6, ty + 8), true, false);
                    ctx.BezierTo(new Point(rx - 12, ty + 10), new Point(rx - 30, ty + 3), new Point(rx - 52, ty + 9), true, false);
                    ctx.BezierTo(new Point(rx - 72, ty + 14), new Point(rx - 86, ty + 5), new Point(rx - 96, ty), true, false);
                }
                cap.Freeze();
                dc.DrawGeometry(Solid(0xF5, 0xFA, 0xFF), null, cap);
            }
        }
        if (pose.Badge > 0)
        {
            dc.PushTransform(new ScaleTransform(pose.Badge, pose.Badge, BadgePart.X, BadgePart.Y + BadgePart.Height));
            dc.DrawImage(_badge, Place(BadgePart));
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();

        if (pose.Tagline > 0)
        {
            dc.PushOpacity(pose.Tagline);
            Centered(dc, _tagline, Width / 2.0, 488);
            dc.Pop();
        }
        if (pose.Cross is { } cross)
        {
            dc.PushOpacity(pose.CrossOpacity);
            Movie.DrawCrosshair(dc, new Point(offsetX + cross.X * scale, offsetY + cross.Y * scale));
            dc.Pop();
        }
    });

    /// <summary>Draws a festive winter midnight background with soft aurora, warm bokeh, twinkling garland and snow.</summary>
    public static void DrawFestiveBackdrop(DrawingContext dc, double phase)
    {
        var grad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0.85, 1),
        };
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x0B, 0x15, 0x30), 0.0));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x16, 0x26, 0x45), 0.52));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x1B, 0x1E, 0x2B), 1.0));
        grad.Freeze();
        dc.DrawRectangle(grad, null, Bounds);

        // Soft aurora & warm golden bokeh glows
        var aurora1 = new RadialGradientBrush(Color.FromArgb(0x2E, 0x26, 0xC6, 0xDA), Color.FromArgb(0, 0x26, 0xC6, 0xDA));
        aurora1.Freeze();
        dc.DrawEllipse(aurora1, null, new Point(Width * 0.24, Height * 0.14), Width * 0.42, Height * 0.30);

        var aurora2 = new RadialGradientBrush(Color.FromArgb(0x2A, 0xFF, 0xC4, 0x00), Color.FromArgb(0, 0xFF, 0xC4, 0x00));
        aurora2.Freeze();
        dc.DrawEllipse(aurora2, null, new Point(Width * 0.80, Height * 0.18), Width * 0.34, Height * 0.28);

        var warmBottom = new RadialGradientBrush(Color.FromArgb(0x22, 0xF4, 0x51, 0x1E), Color.FromArgb(0, 0xF4, 0x51, 0x1E));
        warmBottom.Freeze();
        dc.DrawEllipse(warmBottom, null, new Point(Width * 0.50, Height * 0.92), Width * 0.52, Height * 0.30);

        // Gentle falling snowflakes & snow specks (deterministic positions animated by phase)
        var rng = new Random(202612);
        var flake = StickerArt.Get(StickerKind.Snowflake);
        for (var i = 0; i < 16; i++)
        {
            var baseX = rng.NextDouble() * Width;
            var baseY = rng.NextDouble() * Height;
            var speed = 1.1 + rng.NextDouble() * 1.4;
            var drift = Math.Sin(phase * 0.08 + i * 1.3) * 14;
            var fx = (baseX + drift + Width) % Width;
            var fy = (baseY + phase * speed) % (Height + 60) - 30;
            var size = 20 + rng.NextDouble() * 34;
            var alpha = 0.16 + rng.NextDouble() * 0.22;
            dc.PushOpacity(alpha);
            dc.PushTransform(new TranslateTransform(fx - size / 2, fy - size / 2));
            dc.PushTransform(new ScaleTransform(size / 100.0, size / 100.0));
            dc.DrawDrawing(flake);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        var snowDot = Solid(0xFF, 0xFF, 0xFF, 0x70);
        var goldDot = Solid(0xFF, 0xE0, 0x82, 0x80);
        for (var i = 0; i < 55; i++)
        {
            var bx = rng.NextDouble() * Width;
            var by = rng.NextDouble() * Height;
            var sp = 0.8 + rng.NextDouble() * 1.6;
            var sx = (bx + Math.Sin(phase * 0.06 + i) * 8 + Width) % Width;
            var sy = (by + phase * sp) % Height;
            var r = 1.2 + rng.NextDouble() * 2.2;
            dc.DrawEllipse(i % 4 == 0 ? goldDot : snowDot, null, new Point(sx, sy), r, r);
        }

        // Subtle twinkling festive garland along the very top edge
        DrawTwinklingTopGarland(dc, phase);

        // Subtle golden winter frame
        var framePen = Stroke(Solid(0xFF, 0xD5, 0x4F, 0x55), 2.2);
        dc.DrawRoundedRectangle(null, framePen, new Rect(14, 14, Width - 28, Height - 28), 14, 14);
    }

    private static void DrawTwinklingTopGarland(DrawingContext dc, double phase)
    {
        var wirePen = Stroke(Solid(0x2E, 0x5B, 0x44, 0xCC), 3.0);
        var swags = 6;
        var swagW = Width / (double)swags;
        Color[] bulbColors =
        [
            Color.FromRgb(0xFF, 0xD5, 0x4F),
            Color.FromRgb(0xEF, 0x53, 0x50),
            Color.FromRgb(0x4F, 0xC3, 0xF7),
            Color.FromRgb(0x66, 0xBB, 0x6A),
            Color.FromRgb(0xFF, 0xA7, 0x26),
        ];

        for (var s = 0; s < swags; s++)
        {
            var x0 = s * swagW;
            var x1 = x0 + swagW;
            var midX = (x0 + x1) / 2;
            var sag = new StreamGeometry();
            using (var ctx = sag.Open())
            {
                ctx.BeginFigure(new Point(x0, 12), false, false);
                ctx.QuadraticBezierTo(new Point(midX, 56), new Point(x1, 12), true, false);
            }
            sag.Freeze();
            dc.DrawGeometry(null, wirePen, sag);

            for (var b = 1; b <= 4; b++)
            {
                var u = b / 5.0;
                var bx = x0 + swagW * u;
                var by = (1 - u) * (1 - u) * 12 + 2 * (1 - u) * u * 56 + u * u * 12;
                var idx = s * 4 + b;
                var c = bulbColors[idx % bulbColors.Length];
                var twinkle = 0.65 + 0.35 * Math.Sin(phase * 0.25 + idx * 1.1);

                var halo = new RadialGradientBrush(
                    Color.FromArgb((byte)(135 * twinkle), c.R, c.G, c.B),
                    Color.FromArgb(0, c.R, c.G, c.B));
                halo.Freeze();
                dc.DrawEllipse(halo, null, new Point(bx, by + 7), 16, 16);

                dc.DrawRectangle(Solid(0x37, 0x47, 0x4F), null, new Rect(bx - 2.5, by - 1, 5, 4));
                dc.DrawEllipse(Solid(c.R, c.G, c.B), null, new Point(bx, by + 7), 4.5, 6);
                dc.DrawEllipse(Solid(0xFF, 0xFF, 0xFF, 0xCC), null, new Point(bx - 1.5, by + 5), 1.4, 2.0);
            }
        }
    }

    /// <summary>Draws a cute tilted Santa hat right onto the banner duckling's head (banner coordinates).</summary>
    private static void DrawBannerSantaHat(DrawingContext dc)
    {
        // Duck head sits roughly centered around (272, 152) with top crest near y = 96..118
        dc.PushTransform(new TranslateTransform(266, 120));
        dc.PushTransform(new RotateTransform(-11));

        // Red hat body curving gently to the left with a drooping tip
        var hat = new StreamGeometry();
        using (var ctx = hat.Open())
        {
            ctx.BeginFigure(new Point(-42, 4), true, true);
            ctx.BezierTo(new Point(-34, -46), new Point(10, -68), new Point(44, -44), true, false);
            ctx.BezierTo(new Point(64, -30), new Point(76, -12), new Point(74, 4), true, false);
            ctx.BezierTo(new Point(58, -12), new Point(44, -18), new Point(36, 4), true, false);
        }
        hat.Freeze();
        dc.DrawGeometry(Solid(0xD9, 0x26, 0x26), Stroke(Solid(0x9E, 0x16, 0x16), 2.5), hat);

        // Soft highlight fold on the red hat
        var sheen = new StreamGeometry();
        using (var ctx = sheen.Open())
        {
            ctx.BeginFigure(new Point(-20, -16), false, false);
            ctx.QuadraticBezierTo(new Point(4, -46), new Point(30, -40), true, false);
        }
        sheen.Freeze();
        dc.DrawGeometry(null, Stroke(Solid(0xFF, 0x7A, 0x7A, 0x90), 5), sheen);

        // Fluffy white fur trim band
        dc.DrawRoundedRectangle(Solid(0xFA, 0xFC, 0xFF), Stroke(Solid(0xD8, 0xE2, 0xEC), 2), new Rect(-46, -4, 86, 20), 10, 10);

        // Fluffy pom-pom at the drooping tip
        dc.DrawEllipse(Solid(0xFA, 0xFC, 0xFF), Stroke(Solid(0xD8, 0xE2, 0xEC), 2), new Point(74, 8), 14, 14);
        dc.Pop();
        dc.Pop();
    }
}
